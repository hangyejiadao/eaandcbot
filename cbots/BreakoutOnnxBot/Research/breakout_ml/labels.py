"""突破事件识别与真假突破标注（设计文档 §5.2/§7）。

事件只在已收盘K线上检测：通道由事件K线之前的 N 根已收盘K线构成，
突破确认用事件K线的实体（或收盘价，按模式）对该通道的穿越判定。
标签使用事件K线之后的 F 根已收盘K线；反向回落优先判定（保守处理：
同一根K线既达到盈利又达到回落时，先算反向回落，标为假突破）。
"""

from __future__ import annotations

import numpy as np
import pandas as pd

from . import config as cfg

# 事件表字段（不含标签；标签由 label_events 追加）
EVENT_COLUMNS = [
    "direction",
    "break_level",
    "prior_extreme",
    "breakout_atr_margin",
    "consolidation_len",
    "touch_count",
    "break_streak",
    "break_close_loc",
    "entity_break",
    "atr_ref",
    "ema50_up",
    "adx_ok",
    "passes_trend_filter",
]


def _evaluate_bar(df: pd.DataFrame, feats: pd.DataFrame, t: int) -> dict | None:
    """评估第 t 根已收盘K线是否构成突破事件。

    参数：
        df: OHLC 数据框（时间索引）。
        feats: features.py 输出的滚动特征框（同索引）。
        t: 待评估K线的行号。

    返回：
        dict | None: 事件特征字典（不含标签）；不满足突破条件或数据不足时返回 None。

    注意：
        特征 #12（breakout_atr_margin）按突破方向归一化（下破取镜像），
        恒为非负，含义是「沿突破方向的穿透深度（ATR 单位）」。
    """
    n = cfg.BREAKOUT_LOOKBACK
    if t < n:
        return None  # 通道未形成，无法评估
    o = df["open"].iloc[t]
    h = df["high"].iloc[t]
    l = df["low"].iloc[t]
    c = df["close"].iloc[t]
    atr = feats["_atr14"].iloc[t]
    if not np.isfinite(atr) or atr <= 0:
        return None  # ATR 无效，跳过（对应 cBot 端 NaN 防护）
    prior_high = feats["_high_n"].iloc[t]
    prior_low = feats["_low_n"].iloc[t]
    if not (np.isfinite(prior_high) and np.isfinite(prior_low)) or prior_high <= prior_low:
        return None

    # 突破价按模式取实体（body）或收盘价
    if cfg.BREAKOUT_MODE == "entity":
        body_h, body_l = max(o, c), min(o, c)
        up_level, dn_level = body_h, body_l
    else:  # "close"
        up_level = dn_level = c

    up = bool(up_level > prior_high) and (up_level - prior_high) >= cfg.MIN_BREAKOUT_ATR * atr
    dn = bool(dn_level < prior_low) and (prior_low - dn_level) >= cfg.MIN_BREAKOUT_ATR * atr
    if not (up or dn):
        return None

    # 同根K线理论上不会同时上破与下破；若极端数据出现，取穿透更深的方向
    margin_up = (up_level - prior_high) / atr if up else -np.inf
    margin_dn = (prior_low - dn_level) / atr if dn else -np.inf
    direction = 1 if margin_up >= margin_dn else -1
    break_level = up_level if direction == 1 else dn_level
    margin = max(margin_up, margin_dn)

    window_h = df["high"].iloc[t - n : t].to_numpy()
    window_l = df["low"].iloc[t - n : t].to_numpy()
    window_c = df["close"].iloc[t - n : t].to_numpy()

    if direction == 1:
        extreme = prior_high
        # 距通道高点最近一次刷新的K线数（并列时取最早一次，确定性近似）
        age = n - int(np.argmax(window_h))
        # 假突破前科：影线触及通道高点但收盘未破的K线数
        touches = int(np.sum((window_h >= prior_high * (1 - 1e-9)) & (window_c < prior_high)))
        streak = 0
        for k in range(n):
            # 统计连续刷新窗口新高的根数（含突破K线本身）
            ref = prior_high if k == 0 else df["high"].iloc[t - n : t - k].max()
            if df["high"].iloc[t - k] > ref:
                streak += 1
            else:
                break
    else:
        extreme = prior_low
        age = n - int(np.argmin(window_l))
        touches = int(np.sum((window_l <= prior_low * (1 + 1e-9)) & (window_c > prior_low)))
        streak = 0
        for k in range(n):
            ref = prior_low if k == 0 else df["low"].iloc[t - n : t - k].min()
            if df["low"].iloc[t - k] < ref:
                streak += 1
            else:
                break

    ema50 = feats["_ema50"].iloc[t]
    adx = feats["adx_14"].iloc[t]
    ema50_up = bool(c > ema50) if np.isfinite(ema50) else False
    adx_ok = bool(adx >= cfg.ADX_MIN_TREND) if np.isfinite(adx) else False
    # 趋势过滤（部署规则，非模型输入）：方向与 EMA50 对齐且 ADX 达标
    aligned = (direction == 1 and ema50_up) or (direction == -1 and not ema50_up)

    return {
        "direction": float(direction),
        "break_level": float(break_level),
        "prior_extreme": float(extreme),
        "breakout_atr_margin": float(margin),
        "consolidation_len": float(np.clip(age, 1, cfg.CONSOLIDATION_LEN_CLIP)),
        "touch_count": float(touches),
        "break_streak": float(streak),
        "break_close_loc": float((c - l) / (h - l + cfg.EPS)),
        "entity_break": 1.0 if cfg.BREAKOUT_MODE == "entity" else 0.0,
        "atr_ref": float(atr),
        "ema50_up": ema50_up,
        "adx_ok": adx_ok,
        "passes_trend_filter": adx_ok and aligned,
    }


def detect_breakout_events(df: pd.DataFrame, feats: pd.DataFrame) -> pd.DataFrame:
    """扫描全部已收盘K线，输出突破事件表（应用冷却期防重入）。

    参数：
        df: OHLC 数据框（时间索引）。
        feats: 滚动特征框（同索引）。

    返回：
        pd.DataFrame: 事件表；列为 event_time/bar_idx + EVENT_COLUMNS。
        无事件时返回空表（列结构一致）。

    冷却期语义：突破成立后通道基准重置为该突破K线（设计文档 §5.2 第 4 条），
    因此 COOLDOWN_BARS 根内不再产生新事件，等价于「同一区间不重复开仓」。
    """
    events: list[dict] = []
    last_event = -10**9
    for t in range(cfg.BREAKOUT_LOOKBACK, len(df)):
        if t - last_event < cfg.COOLDOWN_BARS:
            continue
        ev = _evaluate_bar(df, feats, t)
        if ev is None:
            continue
        ev["bar_idx"] = t
        ev["event_time"] = df.index[t]
        events.append(ev)
        last_event = t
    if not events:
        return pd.DataFrame(columns=["event_time", "bar_idx", *EVENT_COLUMNS])
    return pd.DataFrame(events, columns=["event_time", "bar_idx", *EVENT_COLUMNS])


def label_events(df: pd.DataFrame, events: pd.DataFrame) -> pd.DataFrame:
    """为每个突破事件标注真假突破标签（使用事件后 F 根已收盘K线）。

    参数：
        df: OHLC 数据框（时间索引）。
        events: detect_breakout_events 输出的事件表。

    返回：
        pd.DataFrame: 追加 label 列的事件表；未来K线不足的事件被丢弃。

    标注规则（设计文档 §7）：
        有效突破 = 沿方向推进 ≥ WIN_ATR×ATR 且未先反向回落 ≥ LOSS_ATR×ATR；
        先回落或 F 根内未达标 -> 假突破。反向判定优先（保守）。
    """
    if events.empty:
        return events
    rows: list[dict] = []
    for _, ev in events.iterrows():
        bar_idx = int(ev["bar_idx"])
        direction = int(ev["direction"])
        atr = float(ev["atr_ref"])
        level = float(ev["break_level"])
        if bar_idx + cfg.FORWARD_WINDOW >= len(df):
            continue  # 未来已收盘K线不足 F 根，无法标注
        label = 0
        for k in range(1, cfg.FORWARD_WINDOW + 1):
            hi = df["high"].iloc[bar_idx + k]
            lo = df["low"].iloc[bar_idx + k]
            if direction == 1:
                lost = (level - lo) >= cfg.LOSS_ATR * atr  # 反向回落先判定
                won = (hi - level) >= cfg.WIN_ATR * atr
            else:
                lost = (hi - level) >= cfg.LOSS_ATR * atr
                won = (level - lo) >= cfg.WIN_ATR * atr
            if lost:
                label = 0
                break
            if won:
                label = 1
                break
        row = ev.to_dict()
        row["label"] = label
        rows.append(row)
    if not rows:
        return pd.DataFrame()
    return pd.DataFrame(rows).reset_index(drop=True)
