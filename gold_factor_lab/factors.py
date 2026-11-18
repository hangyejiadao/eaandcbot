# -*- coding: utf-8 -*-
"""
factors.py — 黄金中长线因子库。

所有因子都基于 XAUUSDm 日线（可叠加 DXYm 宏观过滤），输出为可直接用于
IC 检验 / 策略合成的横截面因子面板。

设计原则:
  1. 只使用当日及之前的数据（无未来函数）。
  2. 因子做横截面/时序标准化，便于加权合成。
  3. 参数尽量少、经济含义清晰，避免过拟合。
"""
import numpy as np
import pandas as pd


# -----------------------------------------------------------------------------
# 基础指标
# -----------------------------------------------------------------------------
def ema(s: pd.Series, n: int) -> pd.Series:
    return s.ewm(span=n, adjust=False, min_periods=n).mean()


def sma(s: pd.Series, n: int) -> pd.Series:
    return s.rolling(n, min_periods=n).mean()


def roc(s: pd.Series, n: int) -> pd.Series:
    return s / s.shift(n) - 1.0


def rsi(close: pd.Series, n: int = 14) -> pd.Series:
    delta = close.diff()
    up = delta.clip(lower=0.0)
    down = (-delta).clip(lower=0.0)
    # Wilder 平滑
    rs = ema(up, n) / ema(down, n)
    return 100.0 - 100.0 / (1.0 + rs)


def true_range(high, low, close) -> pd.Series:
    prev_close = close.shift(1)
    tr = pd.concat([high - low, (high - prev_close).abs(), (low - prev_close).abs()], axis=1).max(axis=1)
    return tr


def atr(high, low, close, n: int = 14) -> pd.Series:
    return ema(true_range(high, low, close), n)


def macd_hist(close, fast=12, slow=26, sig=9) -> pd.Series:
    return ema(close, fast) - ema(close, slow) - ema(ema(close, fast) - ema(close, slow), sig)


def adx(high, low, close, n: int = 14) -> pd.Series:
    up_move = high.diff()
    down_move = -low.diff()
    plus_dm = np.where((up_move > down_move) & (up_move > 0), up_move, 0.0)
    minus_dm = np.where((down_move > up_move) & (down_move > 0), down_move, 0.0)
    tr = true_range(high, low, close)
    atr_ = ema(tr, n)
    plus_di = 100.0 * ema(pd.Series(plus_dm, index=close.index), n) / atr_
    minus_di = 100.0 * ema(pd.Series(minus_dm, index=close.index), n) / atr_
    dx = 100.0 * (plus_di - minus_di).abs() / (plus_di + minus_di).replace(0.0, np.nan)
    return ema(dx, n)


def zscore(s: pd.Series, n: int) -> pd.Series:
    m = s.rolling(n, min_periods=n).mean()
    sd = s.rolling(n, min_periods=n).std(ddof=0)
    return (s - m) / sd.replace(0.0, np.nan)


def rolling_max(s, n): return s.rolling(n, min_periods=n).max()
def rolling_min(s, n): return s.rolling(n, min_periods=n).min()


# -----------------------------------------------------------------------------
# 因子面板
# -----------------------------------------------------------------------------
def build_factor_panel(gold: pd.DataFrame, dxy: pd.DataFrame | None = None) -> pd.DataFrame:
    """
    gold: 必须含 time/open/high/low/close/volume，按 time 升序。
    dxy : 可选，DXYm 日线，用于宏观过滤因子。
    返回: 以 time 为索引的因子 DataFrame。
    """
    df = gold.copy().sort_values("time").reset_index(drop=True)
    h, l, c, v = df["high"], df["low"], df["close"], df["volume"]
    o = df["open"]

    a14 = atr(h, l, c, 14)
    a20 = atr(h, l, c, 20)
    px = c

    F = pd.DataFrame(index=df.index)
    F["time"] = df["time"]

    # --- 1) 趋势 / 均线 ---
    for n in (20, 50, 100, 200):
        F[f"dist_ma{n}"] = px / sma(px, n) - 1.0
        F[f"slope_ma{n}"] = sma(px, n) / sma(px, n).shift(10) - 1.0
    F["ma20_50"] = sma(px, 20) / sma(px, 50) - 1.0
    F["ma50_200"] = sma(px, 50) / sma(px, 200) - 1.0
    F["ma_align"] = (np.sign(F["dist_ma20"]) + np.sign(F["dist_ma50"]) +
                     np.sign(F["dist_ma100"]) + np.sign(F["dist_ma200"]))

    # --- 2) 突破 / 通道 ---
    F["donchian20"] = (px - rolling_max(h, 20)) / a20
    F["donchian55"] = (px - rolling_max(h, 55)) / a20
    F["donchian20_lo"] = (px - rolling_min(l, 20)) / a20
    F["bb_pos"] = (px - sma(px, 20)) / (2.0 * px.rolling(20, min_periods=20).std(ddof=0))

    # --- 3) 动量 ---
    for n in (5, 10, 20, 60, 120):
        F[f"roc{n}"] = roc(px, n)
    F["rsi14"] = rsi(c, 14)
    F["rsi30"] = rsi(c, 30)
    F["macd_hist"] = macd_hist(c) / a20
    F["macd_hist_prev"] = F["macd_hist"].shift(1)
    F["adx14"] = adx(h, l, c, 14)

    # --- 4) 波动率 / 风险 ---
    F["atr_pct"] = a14 / px
    F["atr_pct_z"] = zscore(F["atr_pct"], 60)
    F["rv20"] = px.pct_change().rolling(20, min_periods=20).std(ddof=0) * np.sqrt(252)
    F["rv60"] = px.pct_change().rolling(60, min_periods=60).std(ddof=0) * np.sqrt(252)
    F["rv_ratio"] = F["rv20"] / F["rv60"].replace(0.0, np.nan)
    F["bb_width"] = (px.rolling(20, min_periods=20).std(ddof=0) * 4) / sma(px, 20)
    F["vol_z"] = zscore(v, 60)

    # --- 5) 均值回归 / 极值 ---
    F["z_ma20"] = zscore(px / sma(px, 20) - 1.0, 60)
    F["z_ma50"] = zscore(px / sma(px, 50) - 1.0, 60)
    F["pct_from_high60"] = px / rolling_max(h, 60) - 1.0
    F["pct_from_low60"] = px / rolling_min(l, 60) - 1.0
    F["consec_up"] = _consec(px.diff() > 0)
    F["consec_dn"] = _consec(px.diff() < 0)

    # --- 6) 量能 ---
    F["obv"] = (np.sign(px.diff()).fillna(0.0) * v).cumsum()
    F["obv_slope"] = F["obv"] / sma(F["obv"], 20) - 1.0

    # --- 7) 日内/实体结构 ---
    F["body"] = (c - o) / a20
    F["upper_shadow"] = (h - np.maximum(o, c)) / a20
    F["lower_shadow"] = (np.minimum(o, c) - l) / a20

    # --- 8) 季节性 ---
    dt = pd.to_datetime(df["time"])
    F["month"] = dt.dt.month
    F["dow"] = dt.dt.dayofweek
    F["dom"] = dt.dt.day / 31.0

    # --- 9) 宏观: DXY ---
    if dxy is not None:
        d = dxy[["time", "close"]].rename(columns={"close": "dxy"}).sort_values("time")
        df = df.merge(d, on="time", how="left")
        df["dxy"] = df["dxy"].ffill()
        F["dxy_roc5"] = roc(df["dxy"], 5)
        F["dxy_roc20"] = roc(df["dxy"], 20)
        F["dxy_roc60"] = roc(df["dxy"], 60)
        F["dxy_dist_ma50"] = df["dxy"] / sma(df["dxy"], 50) - 1.0
        F["dxy_slope_ma50"] = sma(df["dxy"], 50) / sma(df["dxy"], 50).shift(10) - 1.0
        F["gold_dxy_ratio"] = roc(px, 20) - roc(df["dxy"], 20)

    return F


def _consec(mask: pd.Series) -> pd.Series:
    """连续 True 的计数（带符号：上涨为正，下跌为负）。"""
    grp = (mask != mask.shift()).cumsum()
    cnt = mask.groupby(grp).cumsum()
    return cnt.where(mask, -cnt)


# -----------------------------------------------------------------------------
# 前向收益
# -----------------------------------------------------------------------------
def add_forward_returns(gold: pd.DataFrame, horizons=(1, 5, 10, 20, 60)) -> pd.DataFrame:
    df = gold[["time", "close"]].sort_values("time").reset_index(drop=True)
    for n in horizons:
        df[f"fwd{n}"] = df["close"].shift(-n) / df["close"] - 1.0
    return df
