"""逐根滚动特征计算（设计文档 §6.2）。

所有特征只使用「当前特征K线及之前已收盘K线」的数据；dataset.py 的泄漏审计
会通过「截断重算比对」实测验证这一性质。事件级特征（breakout_atr_margin、
consolidation_len、touch_count、break_streak、break_close_loc、direction、
entity_break）由 labels.py 在事件行上补齐。

以 `_` 开头的列（_atr14、_ema50、_high_n、_low_n）是模块内部辅助列，
永远不属于模型输入契约（FEATURE_ORDER）。
"""

from __future__ import annotations

import numpy as np
import pandas as pd

from . import config as cfg


def _wilder_smooth(s: pd.Series, period: int) -> pd.Series:
    """Wilder 平滑（等效 EMA，alpha = 1/period），用于 ATR/ADX。

    参数：
        s: 待平滑序列。
        period: 平滑周期（ATR/ADX 固定 14）。

    返回：
        pd.Series: 平滑后的序列，长度与 s 一致（首段为渐进值，非 NaN）。
    """
    return s.ewm(alpha=1.0 / period, adjust=False).mean()


def _atr(df: pd.DataFrame, period: int) -> pd.Series:
    """Wilder ATR（真实波幅的 Wilder 平滑）。

    参数：
        df: 含 open/high/low/close 列的K线数据框。
        period: ATR 周期（固定 14）。

    返回：
        pd.Series: ATR 序列；首行之前为 NaN。
    """
    prev_close = df["close"].shift(1)
    # TR = max(高-低, |高-昨收|, |低-昨收|)，三者取最大值（含跳空缺口）
    tr = pd.concat(
        [
            df["high"] - df["low"],
            (df["high"] - prev_close).abs(),
            (df["low"] - prev_close).abs(),
        ],
        axis=1,
    ).max(axis=1)
    return _wilder_smooth(tr, period)


def _adx_di(df: pd.DataFrame, period: int):
    """Wilder ADX 与方向指标 DMI。

    参数：
        df: 含 open/high/low/close 列的K线数据框。
        period: ADX 周期（固定 14）。

    返回：
        (adx, plus_di, minus_di) 三个 pd.Series；DI 为百分数（0-100）。

    注意：
        本实现是 Python 训练端基准；后续 cBot 端实现必须与之逐值一致
        （设计文档 §5.1 待验证项）。
    """
    up_move = df["high"].diff()    # 当日高点较前一日高点的上行幅度
    down_move = -df["low"].diff()  # 当日低点较前一日低点的下行幅度
    # +DM/-DM 规则：同向且大于反向时才计入，否则为 0（Wilder 定义）
    plus_dm = np.where((up_move > down_move) & (up_move > 0), up_move, 0.0)
    minus_dm = np.where((down_move > up_move) & (down_move > 0), down_move, 0.0)
    atr = _atr(df, period)
    pdi = 100.0 * _wilder_smooth(pd.Series(plus_dm, index=df.index), period) / (atr + cfg.EPS)
    mdi = 100.0 * _wilder_smooth(pd.Series(minus_dm, index=df.index), period) / (atr + cfg.EPS)
    dx = 100.0 * (pdi - mdi).abs() / (pdi + mdi + cfg.EPS)  # 方向指数 DX
    adx = _wilder_smooth(dx, period)  # ADX = DX 的 Wilder 平滑
    return adx, pdi, mdi


def _linreg_slope(close: pd.Series, window: int) -> pd.Series:
    """近 window 根收盘价的最小二乘回归斜率。

    参数：
        close: 收盘价序列。
        window: 回归窗口（固定 10）。

    返回：
        pd.Series: 逐根回归斜率；前 window-1 根为 NaN。

    实现说明：
        对固定等间距 x 向量（0..window-1 去均值），斜率 = cov(x,y)/var(x)，
        滚动逐窗计算，天然只使用当前及之前的数据（无未来函数）。
    """
    x = np.arange(window, dtype=float)
    x = x - x.mean()
    x_var = float((x**2).sum())

    def slope(w: np.ndarray) -> float:
        """单窗斜率：y 去均值后与固定 x 的点积除以 x 的方差。"""
        y = w - w.mean()
        return float((x * y).sum() / x_var)

    return close.rolling(window).apply(slope, raw=True)


def hours_to_friday_close(
    index: pd.DatetimeIndex, close_hour: int = cfg.FRIDAY_CLOSE_HOUR_UTC
) -> np.ndarray:
    """计算每根K线距下一个周五 close_hour(UTC) 的小时数，截断到 [0, 120]。

    参数：
        index: UTC 时间索引。
        close_hour: 周五收盘小时（UTC，默认 21 点）。

    返回：
        np.ndarray: 与 index 等长的浮点数组。

    用途：
        特征 #22（hours_to_friday_close），与 cBot 端周五禁单规则联动；
        周末没有K线，值为跨周末后的较大值，因此做上限截断避免离群。
    """
    dow = index.dayofweek.to_numpy()  # 周一=0 ... 周日=6
    days_to_friday = (4 - dow) % 7
    friday_close = (
        index.normalize()
        + pd.to_timedelta(days_to_friday, unit="D")
        + pd.Timedelta(hours=close_hour)
    )
    hours = (friday_close - index).total_seconds() / 3600.0
    return np.clip(hours, 0.0, 120.0)


def compute_rolling_features(df: pd.DataFrame) -> pd.DataFrame:
    """计算逐根滚动特征框（索引与 df 一致）。

    参数：
        df: 以时间为索引的 OHLC 数据框（open/high/low/close）。

    返回：
        pd.DataFrame: 每根K线一行的特征框，含 FEATURE_ORDER 中可逐根计算的特征
        （14 个）与内部辅助列（_atr14/_ema50/_high_n/_low_n）。

    注意：
        通道极值 high_n/low_n 用「前 N 根」的滚动窗口并 shift(1)，
        保证当前K线不进入自己的突破基准（防止未来函数）。
    """
    o, h, l, c = df["open"], df["high"], df["low"], df["close"]
    out = pd.DataFrame(index=df.index)

    atr14 = _atr(df, 14)
    ema20 = c.ewm(span=cfg.EMA_FAST, adjust=False).mean()
    ema50 = c.ewm(span=cfg.EMA_SLOW, adjust=False).mean()
    adx, pdi, mdi = _adx_di(df, cfg.ADX_PERIOD)

    # 突破通道：前 N 根已收盘K线的高低极值（shift 排除当前K线）
    high_n = h.rolling(cfg.BREAKOUT_LOOKBACK).max().shift(1)
    low_n = l.rolling(cfg.BREAKOUT_LOOKBACK).min().shift(1)

    # 趋势组（#1-#6）
    out["close_ema50_dist"] = (c - ema50) / (atr14 + cfg.EPS)
    out["ema20_ema50_dist"] = (ema20 - ema50) / (atr14 + cfg.EPS)
    out["adx_14"] = adx
    out["di_diff"] = (pdi - mdi) / 100.0
    out["donchian_position"] = (c - low_n) / (high_n - low_n + cfg.EPS)
    out["linreg_slope"] = _linreg_slope(c, cfg.LINREG_M) / (atr14 + cfg.EPS)

    # 波动组（#7-#11）
    out["atr_ratio"] = atr14 / (c + cfg.EPS)
    out["ret_std"] = np.log(c / c.shift(1)).rolling(cfg.RET_STD_M).std()
    avg_range = (h - l).rolling(cfg.RANGE_AVG_M).mean()
    out["range_expansion"] = (h - l) / (avg_range + cfg.EPS)
    out["atr_slope"] = atr14 / atr14.shift(cfg.ATR_SLOPE_LAG) - 1.0
    out["body_range_ratio"] = (c - o).abs() / (h - l + cfg.EPS)

    # 突破结构组中可逐根计算的部分（#14 区间宽度）
    out["range_width"] = (high_n - low_n) / (atr14 + cfg.EPS)

    # 市场状态组（#20-#22）
    out["session_hour"] = df.index.hour
    out["day_of_week"] = df.index.dayofweek
    out["hours_to_friday_close"] = hours_to_friday_close(df.index)

    # 内部辅助列（labels.py 使用，永不进入模型输入）
    out["_atr14"] = atr14
    out["_ema50"] = ema50
    out["_high_n"] = high_n
    out["_low_n"] = low_n
    return out
