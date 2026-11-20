"""Python/C# 双端一致的 28 项 M5/M15 特征。\n\n所有滚动量只使用当前及更早的已收盘 K 线；过去 20 根结构高低点明确排除当前根，\n防止把当前突破本身混入“前高/前低”。\n"""
from __future__ import annotations

import numpy as np
import pandas as pd

from .config import FEATURE_ORDER


def _ema(values: pd.Series, period: int) -> pd.Series:
    """按首值播种的递推公式计算 EMA，与 C# FeatureEngine 对齐。

    Args:
        values: 时间递增序列。
        period: EMA 周期，必须大于 0。

    Returns:
        与输入等长的 EMA 序列。

    Raises:
        ValueError: period 非正数。
    """
    if period <= 0:
        raise ValueError("EMA 周期必须为正")
    return values.ewm(alpha=2.0 / (period + 1.0), adjust=False).mean()


def _wilder(values: pd.Series, period: int) -> pd.Series:
    """执行 Wilder 平滑，使用首值作为递推种子。

    Args:
        values: 待平滑序列；首值必须已经填充。
        period: Wilder 周期。

    Returns:
        与输入等长的平滑序列。

    Raises:
        ValueError: period 非正数。
    """
    if period <= 0:
        raise ValueError("Wilder 周期必须为正")
    return values.ewm(alpha=1.0 / period, adjust=False).mean()


def _safe_div(a: pd.Series, b: pd.Series | float) -> pd.Series:
    """执行向量安全除法，分母接近零时返回 0。

    Args:
        a: 分子序列。
        b: 分母序列或标量。

    Returns:
        不含除零无穷值的序列；其他缺失值继续保留供预热行删除。
    """
    denominator = b if isinstance(b, pd.Series) else pd.Series(b, index=a.index)
    return a.div(denominator.where(denominator.abs() >= 1e-12)).replace([np.inf, -np.inf], np.nan).fillna(0.0)


def _atr(frame: pd.DataFrame, period: int = 14) -> pd.Series:
    """计算 Wilder ATR。

    Args:
        frame: 含 high、low、close 的 M5 行情。
        period: ATR 周期。

    Returns:
        ATR 价格序列；首根 TR 使用 high-low。
    """
    previous = frame["close"].shift(1)
    tr = pd.concat([
        frame["high"] - frame["low"],
        (frame["high"] - previous).abs(),
        (frame["low"] - previous).abs(),
    ], axis=1).max(axis=1)
    return _wilder(tr, period)


def _rsi(close: pd.Series, period: int = 14) -> pd.Series:
    """计算 Wilder RSI，并对平盘返回中性 50。

    Args:
        close: 收盘价序列。
        period: RSI 周期。

    Returns:
        0~100 的 RSI 序列。
    """
    delta = close.diff().fillna(0.0)
    gain = _wilder(delta.clip(lower=0.0), period)
    loss = _wilder((-delta).clip(lower=0.0), period)
    rs = gain / loss.where(loss >= 1e-12)
    rsi = 100.0 - 100.0 / (1.0 + rs)
    rsi = rsi.where(loss >= 1e-12, 100.0)
    return rsi.where((gain >= 1e-12) | (loss >= 1e-12), 50.0)


def _aggregate_m15(frame: pd.DataFrame) -> pd.DataFrame:
    """按 UTC 15 分钟桶聚合 M5，允许最后一个桶只含当前已收盘部分。

    Args:
        frame: 时间递增 M5 行情。

    Returns:
        以 bucket 为索引的 M15 OHLCV。
    """
    work = frame.copy()
    work["bucket"] = work["time"].dt.floor("15min")
    return work.groupby("bucket", sort=True).agg(
        open=("open", "first"), high=("high", "max"), low=("low", "min"),
        close=("close", "last"), volume=("volume", "sum"),
    )


def compute_features(frame: pd.DataFrame) -> pd.DataFrame:
    """生成冻结的 28 项特征和标签所需 ATR。

    Args:
        frame: 经 data.audit_m5 审计的 M5 OHLCV。

    Returns:
        原行情加 28 项特征、atr14 和辅助形态列；预热不足行保留 NaN，
        由数据集构建阶段统一剔除。
    """
    out = frame.copy()
    open_, high, low, close, volume = (out[x] for x in ["open", "high", "low", "close", "volume"])
    price_range = (high - low).clip(lower=1e-12)
    body = (close - open_).abs()
    upper = high - pd.concat([open_, close], axis=1).max(axis=1)
    lower = pd.concat([open_, close], axis=1).min(axis=1) - low
    atr = _atr(out, 14)
    ema20 = _ema(close, 20)
    rsi = _rsi(close, 14)
    macd = _ema(close, 12) - _ema(close, 26)
    macd_signal = _ema(macd, 9)
    mean20 = close.rolling(20).mean()
    std20 = close.rolling(20).std(ddof=0)
    prior_high20 = high.shift(1).rolling(20).max()
    prior_low20 = low.shift(1).rolling(20).min()
    volume_mean20 = volume.rolling(20).mean()
    signed_volume = np.sign(close.diff().fillna(0.0)) * volume
    obv_slope5 = signed_volume.rolling(5).sum() / 5.0
    typical = (high + low + close) / 3.0
    vwap20 = (typical * volume).rolling(20).sum() / volume.rolling(20).sum().replace(0.0, np.nan)

    bull_pin = (close > open_) & (lower >= body * 2.0) & (upper <= body.clip(lower=1e-12))
    bear_pin = (close < open_) & (upper >= body * 2.0) & (lower <= body.clip(lower=1e-12))
    bull_engulf = ((close > open_) & (close.shift(1) < open_.shift(1)) &
                   (open_ <= close.shift(1)) & (close >= open_.shift(1)))
    bear_engulf = ((close < open_) & (close.shift(1) > open_.shift(1)) &
                   (open_ >= close.shift(1)) & (close <= open_.shift(1)))
    inside = (high < high.shift(1)) & (low > low.shift(1))

    m15 = _aggregate_m15(out)
    m15["ema20"] = _ema(m15["close"], 20)
    m15["ema50"] = _ema(m15["close"], 50)
    m15["ema200"] = _ema(m15["close"], 200)
    m15["trend"] = np.select([
        (m15["ema20"] > m15["ema50"]) & (m15["close"] > m15["ema200"]),
        (m15["ema20"] < m15["ema50"]) & (m15["close"] < m15["ema200"]),
    ], [1.0, -1.0], default=0.0)
    bucket = out["time"].dt.floor("15min")
    m15_map = m15.reindex(bucket).reset_index(drop=True)

    out["body_range_ratio"] = body / price_range
    out["upper_wick_ratio"] = upper / price_range
    out["lower_wick_ratio"] = lower / price_range
    out["return_1"] = close / close.shift(1) - 1.0
    out["return_3"] = close / close.shift(3) - 1.0
    out["distance_high20_atr"] = (prior_high20 - close) / atr
    out["distance_low20_atr"] = (close - prior_low20) / atr
    out["ema20_dist_atr"] = (close - ema20) / atr
    out["rsi14"] = rsi
    out["macd_atr"] = macd / atr
    out["macd_signal_atr"] = macd_signal / atr
    out["macd_hist_atr"] = (macd - macd_signal) / atr
    out["atr14_close"] = atr / close
    out["atr_change5"] = atr / atr.shift(5) - 1.0
    out["bb_position"] = (close - (mean20 - 2.0 * std20)) / (4.0 * std20).replace(0.0, np.nan)
    out["bb_width"] = 4.0 * std20 / mean20
    out["volume_ratio20"] = volume / volume_mean20.replace(0.0, np.nan)
    out["volume_change5"] = volume / volume.shift(5).replace(0.0, np.nan) - 1.0
    out["obv_slope5_norm"] = obv_slope5 / volume_mean20.replace(0.0, np.nan)
    out["vwap20_dist_atr"] = (close - vwap20) / atr
    out["bull_pin"] = bull_pin.astype(float)
    out["bear_pin"] = bear_pin.astype(float)
    out["bull_engulf"] = bull_engulf.astype(float)
    out["bear_engulf"] = bear_engulf.astype(float)
    out["inside_bar"] = inside.astype(float)
    out["m15_ema20_50_atr"] = (m15_map["ema20"].to_numpy() - m15_map["ema50"].to_numpy()) / atr.to_numpy()
    out["m15_close_ema200_atr"] = (m15_map["close"].to_numpy() - m15_map["ema200"].to_numpy()) / atr.to_numpy()
    out["m15_trend"] = m15_map["trend"].to_numpy()
    out["atr14"] = atr
    out["bullish_pattern"] = (bull_pin | bull_engulf | (inside & (close > open_)) | ((close - ema20).abs() <= 0.20 * atr)).astype(int)
    out["bearish_pattern"] = (bear_pin | bear_engulf | (inside & (close < open_)) | ((close - ema20).abs() <= 0.20 * atr)).astype(int)
    out[FEATURE_ORDER] = out[FEATURE_ORDER].replace([np.inf, -np.inf], np.nan)
    return out
