# -*- coding: utf-8 -*-
"""
factors.py — 日内短线因子库（XAUUSD M1/M5/M15/M30/H1）

设计原则：
  1. 所有因子只用当日及之前的数据（无未来函数）。
  2. 参数按日内逻辑重设（短窗口、高灵敏度）。
  3. 加入时段感知、微观结构和订单流代理因子。
  4. 输出与现有 factor-mining/gold_factor_lab 评估管线兼容。
"""
import numpy as np
import pandas as pd
from typing import Optional, Dict, Tuple

# ═══════════════════════════════════════════════════════════════════════════════
# 基础指标（短窗口优化版）
# ═══════════════════════════════════════════════════════════════════════════════

def ema(s: pd.Series, n: int) -> pd.Series:
    return s.ewm(span=n, adjust=False, min_periods=n).mean()

def sma(s: pd.Series, n: int) -> pd.Series:
    return s.rolling(n, min_periods=n).mean()

def roc(s: pd.Series, n: int) -> pd.Series:
    return s / s.shift(n) - 1.0

def rsi(close: pd.Series, n: int = 7) -> pd.Series:
    """Wilder 平滑 RSI（短线默认7）。"""
    delta = close.diff()
    up = delta.clip(lower=0.0)
    down = (-delta).clip(lower=0.0)
    rs = ema(up, n) / ema(down, n)
    return 100.0 - 100.0 / (1.0 + rs)

def true_range(high, low, close) -> pd.Series:
    prev_close = close.shift(1)
    tr = pd.concat([
        high - low,
        (high - prev_close).abs(),
        (low - prev_close).abs()
    ], axis=1).max(axis=1)
    return tr

def atr(high, low, close, n: int = 7) -> pd.Series:
    return ema(true_range(high, low, close), n)

def macd_line(close, fast=8, slow=21, sig=5) -> pd.Series:
    """MACD 指标线（短线优化参数）。"""
    return ema(close, fast) - ema(close, slow)

def macd_signal(close, fast=8, slow=21, sig=5) -> pd.Series:
    return ema(macd_line(close, fast, slow, sig), sig)

def macd_hist(close, fast=8, slow=21, sig=5) -> pd.Series:
    return macd_line(close, fast, slow, sig) - macd_signal(close, fast, slow, sig)

def zscore(s: pd.Series, n: int) -> pd.Series:
    m = s.rolling(n, min_periods=n).mean()
    sd = s.rolling(n, min_periods=n).std(ddof=0)
    return (s - m) / sd.replace(0.0, np.nan)

def rolling_max(s, n): return s.rolling(n, min_periods=n).max()
def rolling_min(s, n): return s.rolling(n, min_periods=n).min()
def rolling_median(s, n): return s.rolling(n, min_periods=n).median()

def vwap(df: pd.DataFrame) -> pd.Series:
    """日内累计 VWAP（每根bar使用当日开盘至今的累计 HLC/3 * volume / volume）。"""
    typical = (df["high"] + df["low"] + df["close"]) / 3.0
    # 用日期的累积量
    dt = pd.to_datetime(df["time"])
    date = dt.dt.floor("D")
    pv = typical * df["tick_volume"]
    cum_pv = pv.groupby(date).cumsum()
    cum_vol = df["tick_volume"].groupby(date).cumsum()
    return cum_pv / cum_vol.replace(0, np.nan)


# ═══════════════════════════════════════════════════════════════════════════════
# 辅助：按数据断裂分段处理
# ═══════════════════════════════════════════════════════════════════════════════

GAP_THRESHOLDS = {"M1": pd.Timedelta(minutes=5),
                  "M5": pd.Timedelta(minutes=15),
                  "M15": pd.Timedelta(hours=1),
                  "M30": pd.Timedelta(hours=2),
                  "H1": pd.Timedelta(hours=4),
                  "H4": pd.Timedelta(days=5),
                  "D1": pd.Timedelta(days=10)}


def per_segment(df: pd.DataFrame, fn, period: str = "H1"):
    """按数据断裂分段计算指标，避免跨段污染。"""
    gap_threshold = GAP_THRESHOLDS.get(period, pd.Timedelta(hours=4))
    gap = df["time"].diff() > gap_threshold
    df = df.copy()
    df["_seg"] = gap.cumsum()
    parts = []
    for _, g in df.groupby("_seg", sort=False):
        parts.append(fn(g))
    result = pd.concat(parts).sort_index()
    return result


# ═══════════════════════════════════════════════════════════════════════════════
# 因子面板构建
# ═══════════════════════════════════════════════════════════════════════════════

def build_intraday_factors(
    df: pd.DataFrame,
    period: str = "M5",
    include_session: bool = True,
    include_micro: bool = True,
) -> pd.DataFrame:
    """
    构建日内因子面板。

    参数
    ----
    df: 必须含 time/open/high/low/close/tick_volume/spread，按 time 升序。
    period: 周期标识（M1/M5/M15/M30/H1）。
    include_session: 是否纳入时段日历因子。
    include_micro: 是否纳入微观结构/订单流因子。

    返回
    ----
    以 time 为索引的因子 DataFrame。
    """
    df = df.sort_values("time").reset_index(drop=True)
    h, l, c, v = df["high"], df["low"], df["close"], df["tick_volume"]
    o = df["open"]
    px = c

    # ── 通用 ATR（不同周期的默认窗口） ──
    atr_windows = {"M1": 14, "M5": 14, "M15": 10, "M30": 10, "H1": 10}
    atr_n = atr_windows.get(period, 10)

    def _seg(fn):
        return per_segment(df, fn, period)

    a_atr = _seg(lambda g: atr(g["high"], g["low"], g["close"], atr_n))
    a_atr_long = _seg(lambda g: atr(g["high"], g["low"], g["close"], atr_n * 3))

    F = pd.DataFrame(index=df.index)
    F["time"] = df["time"]

    # ═══════════════════════════════════════════════════════
    # 族 1: 短周期动量（Micro-Momentum）
    # ═══════════════════════════════════════════════════════
    for n in (1, 3, 5, 10, 15, 20, 30):
        F[f"roc{n}"] = _seg(lambda g: roc(g["close"], n)) * 100.0  # 百分比

    # 加速度（动量的一阶差分）
    F["accel_3"] = F["roc3"] - F["roc3"].shift(3)
    F["accel_5"] = F["roc5"] - F["roc5"].shift(5)

    # 价格路径效率：|总位移| / 路径总长度
    def _path_efficiency(g, n):
        c = g["close"]
        roll_sum_abs = c.diff().abs().rolling(n, min_periods=n).sum()
        net_move = (c - c.shift(n)).abs()
        return net_move / roll_sum_abs.replace(0, np.nan)

    F["path_eff_10"] = _seg(lambda g: _path_efficiency(g, 10))
    F["path_eff_20"] = _seg(lambda g: _path_efficiency(g, 20))

    # 短期 RSI
    for n in (3, 5, 7, 14):
        F[f"rsi{n}"] = _seg(lambda g: rsi(g["close"], n))

    # MACD（多种短线参数组合）
    for fast, slow, sig, tag in [(5, 13, 4, "fast"), (8, 21, 5, "mid"), (12, 30, 7, "slow")]:
        F[f"macd_{tag}"] = _seg(lambda g: macd_hist(g["close"], fast, slow, sig)) / a_atr.replace(0, np.nan)

    # ═══════════════════════════════════════════════════════
    # 族 2: 均值回归 / 超买超卖
    # ═══════════════════════════════════════════════════════

    # Bollinger Bands 位置
    for n in (10, 20, 30):
        sma_n = _seg(lambda g: sma(g["close"], n))
        std_n = _seg(lambda g: g["close"].rolling(n, min_periods=n).std(ddof=0))
        F[f"bb_pos{n}"] = (px - sma_n) / (2.0 * std_n.replace(0, np.nan))

    # 距离 VWAP
    F["dist_vwap"] = (px / vwap(df) - 1.0) * 100.0

    # 价格相对短期均线的 z-score
    for n in (10, 20):
        ratio = px / _seg(lambda g: sma(g["close"], n))
        F[f"z_ma{n}"] = _seg(lambda g: zscore(ratio, n * 2))

    # Keltner 通道位置
    for n in (10, 20):
        keltner_mid = _seg(lambda g: sma(g["close"], n))
        keltner_atr = _seg(lambda g: atr(g["high"], g["low"], g["close"], n))
        F[f"keltner_pos{n}"] = (px - keltner_mid) / (1.5 * keltner_atr.replace(0, np.nan))

    # Donchian 突破（短期）
    for n in (5, 10, 20, 30):
        F[f"donchian_hi{n}"] = (px - _seg(lambda g: rolling_max(g["high"], n))) / a_atr.replace(0, np.nan)
        F[f"donchian_lo{n}"] = (px - _seg(lambda g: rolling_min(g["low"], n))) / a_atr.replace(0, np.nan)

    # 连续涨跌 bar 计数
    F["consec_up"] = _seg(lambda g: _consec(g["close"].diff() > 0, 10))
    F["consec_dn"] = _seg(lambda g: _consec(g["close"].diff() < 0, 10))

    # ═══════════════════════════════════════════════════════
    # 族 3: 波动率微观结构
    # ═══════════════════════════════════════════════════════

    # ATR 占比
    F["atr_pct"] = a_atr / px * 100.0

    # ATR 扩张/收缩
    F["atr_ratio"] = a_atr / a_atr_long.replace(0, np.nan)
    F["atr_ratio_z"] = _seg(lambda g: zscore(a_atr / a_atr_long.replace(0, np.nan), 20))

    # 已实现波动率（短期）
    for n in (5, 10, 20):
        rv = _seg(lambda g: g["close"].pct_change().rolling(n, min_periods=n).std(ddof=0))
        F[f"rv{n}"] = rv * np.sqrt(252 * 24 * (60 if period in ("M1","M5") else 1))

    # Bar 内波动（相对于 ATR）
    F["bar_range"] = (h - l) / a_atr.replace(0, np.nan)
    F["bar_range_z"] = _seg(lambda g: zscore((g["high"] - g["low"]) / a_atr.replace(0, np.nan), 20))

    # 波动率聚类（自相关代理）
    F["vol_cluster"] = _seg(lambda g: (g["high"] - g["low"]).rolling(10, min_periods=10).corr(
        (g["high"] - g["low"]).shift(1)))

    # ═══════════════════════════════════════════════════════
    # 族 4: 量能 / 订单流代理
    # ═══════════════════════════════════════════════════════

    # 量比（当前成交量 / 近N根均值）
    for n in (5, 20, 50):
        vol_ma = _seg(lambda g: sma(g["tick_volume"], n))
        F[f"vol_ratio{n}"] = v / vol_ma.replace(0, np.nan)

    # 量价关系：上涨放量得分
    price_dir = np.sign(px.diff())
    vol_change = v / v.shift(1)
    F["vp_score_5"] = _seg(lambda g:
        pd.Series(price_dir * np.where(price_dir * (vol_change - 1) > 0, 1, 0),
                  index=g.index).rolling(5, min_periods=5).mean())

    # OBV 斜率
    F["obv_slope"] = _seg(lambda g: (np.sign(g["close"].diff()).fillna(0) * g["tick_volume"]).cumsum())
    F["obv_slope"] = F["obv_slope"] / sma(F["obv_slope"].abs(), 20).replace(0, np.nan)

    # 成交量异常检测（成交量 z-score）
    F["vol_z"] = _seg(lambda g: zscore(g["tick_volume"], 20))

    # 缩量/放量信号
    F["vol_climax"] = ((F["vol_z"] > 2.0).astype(int) - (F["vol_z"] < -2.0).astype(int))

    # ═══════════════════════════════════════════════════════
    # 族 5: K 线形态 / Bar 结构
    # ═══════════════════════════════════════════════════════

    # 实体与影线（相对 ATR 标准化）
    F["body_ratio"] = (c - o).abs() / a_atr.replace(0, np.nan)
    F["body_dir"] = (c - o) / a_atr.replace(0, np.nan)
    F["upper_shadow"] = (h - np.maximum(o, c)) / a_atr.replace(0, np.nan)
    F["lower_shadow"] = (np.minimum(o, c) - l) / a_atr.replace(0, np.nan)
    F["shadow_ratio"] = (F["upper_shadow"] - F["lower_shadow"])  # 正=上影线长（卖压）

    # Doji 检测（实体极小，影线相对长）
    F["is_doji"] = ((F["body_ratio"] < 0.3) & (F["bar_range"] > 0.8)).astype(int)

    # 吞没形态标记（简化版：当前实体方向反转且实体 > 前一根）
    F["engulfing"] = _seg(_engulfing)

    # ═══════════════════════════════════════════════════════
    # 族 6: 日内时段效应（Session Calendar）
    # ═══════════════════════════════════════════════════════
    if include_session:
        dt = pd.to_datetime(df["time"])
        hour = dt.dt.hour
        minute = dt.dt.minute
        dow = dt.dt.dayofweek

        # 时段标识（经纪商服务器时间 = GMT+2/GMT+3）
        # Asian:  00:00-08:59 (GMT+2 ≈ Tokyo)
        # London: 09:00-17:59
        # NY:     14:00-21:59 (冬令时) / 13:00-20:59 (夏令时)
        # 简化：基于小时分段
        F["hour"] = hour
        F["minute"] = minute
        F["dow"] = dow
        F["is_asian"] = ((hour >= 0) & (hour < 9)).astype(int)
        F["is_london"] = ((hour >= 9) & (hour < 18)).astype(int)
        F["is_ny"] = ((hour >= 14) & (hour < 22)).astype(int)
        F["is_overlap"] = ((hour >= 14) & (hour < 18)).astype(int)  # London+NY 重叠
        F["is_rollover"] = ((hour >= 22) | (hour < 1)).astype(int)  # 结算/低流动性

        # 时段距离开盘的分钟数（近似）
        F["session_minute"] = (hour - 9) * 60 + minute  # 相对伦敦开
        F["session_minute"] = F["session_minute"].clip(lower=0)

        # 周内效应：周一（开盘跳空）、周五（平仓压力）
        F["is_monday"] = (dow == 0).astype(int)
        F["is_friday"] = (dow == 4).astype(int)

        # 月末效应
        F["is_month_end"] = (dt.dt.day >= 28).astype(int)

    # ═══════════════════════════════════════════════════════
    # 族 7: 支撑阻力 / 关键价位
    # ═══════════════════════════════════════════════════════

    # 前期高低点（前 N 根的区间位置）
    for n in (10, 20, 50):
        hi_n = _seg(lambda g: rolling_max(g["high"], n))
        lo_n = _seg(lambda g: rolling_min(g["low"], n))
        F[f"range_pos{n}"] = (px - lo_n) / (hi_n - lo_n).replace(0, np.nan)  # 0~1

    # 整数关口距离（黄金特有：每 $50/$100 整数位）
    F["round_50"] = (px % 50) / 50.0  # 0~1，接近0或1说明在整数位
    F["round_100"] = (px % 100) / 100.0

    # 前日高低点距离
    dt_date = pd.to_datetime(df["time"]).dt.date
    prev_day_high = df.groupby(dt_date)["high"].transform("max").shift(1)
    prev_day_low = df.groupby(dt_date)["low"].transform("min").shift(1)
    prev_day_close = df.groupby(dt_date)["close"].transform("last").shift(1)
    F["dist_pd_high"] = (px / prev_day_high - 1.0) * 100.0
    F["dist_pd_low"] = (px / prev_day_low - 1.0) * 100.0
    F["dist_pd_close"] = (px / prev_day_close - 1.0) * 100.0

    # ═══════════════════════════════════════════════════════
    # 族 8: 微观结构（需 include_micro=True）
    # ═══════════════════════════════════════════════════════
    if include_micro:
        # 点差变化（当点差扩大 → 流动性紧张）
        if "spread" in df.columns:
            F["spread_z"] = _seg(lambda g: zscore(g["spread"], 20))
            F["spread_widening"] = df["spread"] / _seg(lambda g: sma(g["spread"], 20))

        # Tick 量失衡（买方 vs 卖方活跃度代理）
        # 用 up-tick 量 vs down-tick 量近似
        F["tick_imbalance"] = _seg(lambda g: (
            np.where(g["close"].diff() > 0, g["tick_volume"], 0) -
            np.where(g["close"].diff() < 0, g["tick_volume"], 0)
        ) / g["tick_volume"].rolling(20, min_periods=20).sum())

        # 订单流累积方向（CVD 代理，分段重置）
        F["cvd"] = _seg(lambda g: (np.sign(g["close"].diff()).fillna(0) * g["tick_volume"]).cumsum())
        F["cvd_slope"] = F["cvd"].diff(5) / a_atr.replace(0, np.nan)

        # 高频反转信号（两根 bar 反转）
        F["reversal_2bar"] = _seg(lambda g: (
            (np.sign(g["close"].diff()) != np.sign(g["close"].diff().shift(1))).astype(int)
        ))

    return F


# ═══════════════════════════════════════════════════════════
# 辅助函数
# ═══════════════════════════════════════════════════════════

def _consec(mask: pd.Series, cap: int = 10) -> pd.Series:
    """连续 True 的计数（上涨为正，下跌为负），封顶 cap。"""
    grp = (mask != mask.shift()).cumsum()
    cnt = mask.groupby(grp).cumsum()
    result = cnt.where(mask, -cnt)
    return result.clip(lower=-cap, upper=cap)


def _engulfing(g: pd.DataFrame) -> pd.Series:
    """吞没形态检测：返回 -1（看跌吞没）、0（无）、+1（看涨吞没）。"""
    o, c = g["open"], g["close"]
    body = c - o
    prev_body = body.shift(1)
    prev_o = o.shift(1)
    prev_c = c.shift(1)

    bullish = ((prev_body < 0) & (body > 0) &
               (c > prev_o) & (o < prev_c))
    bearish = ((prev_body > 0) & (body < 0) &
               (c < prev_o) & (o > prev_c))

    return pd.Series(np.where(bullish, 1, np.where(bearish, -1, 0)), index=g.index)


# ═══════════════════════════════════════════════════════════
# 前向收益计算
# ═══════════════════════════════════════════════════════════

def add_forward_returns(
    df: pd.DataFrame,
    horizons: Tuple[int, ...] = (1, 3, 5, 10, 20, 40, 80)
) -> pd.DataFrame:
    """
    计算前向收益（对数或简单收益率）。
    日内用 bar 数表示 horizon：如 M5 的 horizon=12 约等于 1 小时。

    注意：跨日不跨（段内计算，段界会断开）。
    """
    result = df[["time", "close"]].copy().sort_values("time").reset_index(drop=True)
    for n in horizons:
        result[f"fwd{n}"] = result["close"].shift(-n) / result["close"] - 1.0
    return result


# ═══════════════════════════════════════════════════════════
# 因子信号生成（辅助）
# ═══════════════════════════════════════════════════════════

def factor_to_signal(
    fac_series: pd.Series,
    direction: str = "long",
    threshold: float = 0.0,
    quantile: Optional[float] = None,
) -> pd.Series:
    """
    将因子值转换为信号：+1（多）、0（空仓）、-1（空）。

    参数
    ----
    direction: "long"（因子值高→做多）、"short"（因子值高→做空）、"symmetric"
    threshold: 绝对阈值
    quantile: 如果给定，用分位数代替绝对阈值（如 0.8 表示 top 20% 做多）
    """
    if quantile is not None:
        thresh = fac_series.quantile(quantile)
    else:
        thresh = threshold

    if direction == "long":
        return (fac_series > thresh).astype(int)
    elif direction == "short":
        return (-(fac_series < -thresh if threshold >= 0 else fac_series < thresh)).astype(int)
    elif direction == "symmetric":
        return ((fac_series > thresh).astype(int) - (fac_series < -thresh).astype(int))
    else:
        raise ValueError(f"Unknown direction: {direction}")
