# -*- coding: utf-8 -*-
"""H1 头肩顶 / 头肩底 / M 顶 / W 底，以及 Pinbar 确认因子。

因果约束（信号 bar 只能使用当时已收盘的数据）：
- 摆动高/低在右侧 right 根 K 线收盘后才确认。形态信号不早于最后一个组成摆动点的确认 bar。
- Pinbar 只用当前 K 线与前一根（左眼）。
- 颈线突破用已收盘 close，阈值用确认时冻结的 ATR，不用未来 ATR。
- 确认窗口内已经发生的 Pinbar 或跌破，也要等到摆动点确认后才发信号。这会牺牲时效，但是可交易的。

因子符号：正值偏多，负值偏空。事件因子只在信号 bar 非零。
"""
from __future__ import annotations

from dataclasses import dataclass

import numpy as np
import pandas as pd


POINT = 0.001  # XAUUSDm H1 报价 3 位小数


@dataclass(frozen=True)
class Spec:
    """形态几何参数。扫描时只变摆动宽度、等高容忍和最小深度，出场规则不参与扫描。"""

    name: str
    left: int = 5
    right: int = 5
    tol_atr: float = 1.0
    depth_atr: float = 2.0
    prom_atr: float = 0.8
    neck_atr: float = 1.2
    mw_min: int = 8
    mw_max: int = 72
    hs_min: int = 16
    hs_max: int = 120
    atr_n: int = 14
    time_ratio_lo: float = 0.35
    time_ratio_hi: float = 2.8
    break_buf_atr: float = 0.10
    invalid_buf_atr: float = 0.30
    pin_near_atr: float = 0.80
    pin_lag: int = 2
    max_wait: int = 30
    retest_wait: int = 12
    stop_buf_atr: float = 0.20
    neck_stop_atr: float = 0.50
    min_range_atr: float = 0.80
    max_neck_slope_atr: float = 0.05

    @staticmethod
    def baseline() -> "Spec":
        return Spec(name="baseline")


@dataclass(frozen=True)
class Pivot:
    idx: int
    kind: str  # H / L
    price: float
    confirm: int


@dataclass
class Event:
    spec: str
    name: str
    pattern: str
    mode: str
    direction: int
    index: int
    quality: float
    sym: float
    depth_atr: float
    vol_ratio: float
    pin_strength: float
    atr: float
    stop_extreme: float
    stop_neck: float
    target_neck: float
    target_measured: float
    height: float
    lag_bars: int
    left_idx: int
    right_idx: int


def wilder_atr(high: np.ndarray, low: np.ndarray, close: np.ndarray, n: int = 14) -> np.ndarray:
    """Wilder ATR。前 n-1 根为 NaN，第 n 根（下标 n-1）起可用。"""
    prev = np.empty_like(close)
    prev[0] = close[0]
    prev[1:] = close[:-1]
    tr = np.maximum(high - low, np.maximum(np.abs(high - prev), np.abs(low - prev)))
    tr[0] = high[0] - low[0]
    out = np.full(len(close), np.nan)
    if len(close) < n:
        return out
    out[n - 1] = tr[:n].mean()
    for i in range(n, len(close)):
        out[i] = (out[i - 1] * (n - 1) + tr[i]) / n
    return out


def fractal_high(high: np.ndarray, left: int, right: int) -> np.ndarray:
    """摆动高在 pivot 下标上为 True。确认时刻是 pivot + right，调用方不得提前使用。"""
    n = len(high)
    out = np.zeros(n, dtype=bool)
    for i in range(left, n - right):
        hv = high[i]
        if hv > high[i - left:i].max() and hv > high[i + 1:i + right + 1].max():
            out[i] = True
    return out


def fractal_low(low: np.ndarray, left: int, right: int) -> np.ndarray:
    n = len(low)
    out = np.zeros(n, dtype=bool)
    for i in range(left, n - right):
        lv = low[i]
        if lv < low[i - left:i].min() and lv < low[i + 1:i + right + 1].min():
            out[i] = True
    return out


def pinbar_strict(o: np.ndarray, h: np.ndarray, l: np.ndarray, c: np.ndarray, point: float = POINT) -> np.ndarray:
    """EarnForex PinbarDetector 默认参数。+1 看涨，-1 看跌，0 无。

    鼻子 = 当前 bar，左眼 = 前一根。看跌要求上影突出、实体在下 40%、左眼为阳线、
    鼻子实体落在左眼高低点内。看涨对称。
    """
    n = len(c)
    out = np.zeros(n, dtype=np.int8)
    if n < 2:
        return out
    nose_len = np.maximum(h - l, point)
    eye_h = np.roll(h, 1)
    eye_l = np.roll(l, 1)
    eye_o = np.roll(o, 1)
    eye_c = np.roll(c, 1)
    eye_len = np.maximum(eye_h - eye_l, point)
    nose_body = np.maximum(np.abs(c - o), point)
    eye_body = np.maximum(np.abs(eye_c - eye_o), point)
    upper = h - np.maximum(o, c)
    lower = np.minimum(o, c) - l
    body_top = np.maximum(o, c)
    body_bot = np.minimum(o, c)
    bear = (
        ((h - eye_h) >= nose_len * 0.5)
        & (nose_body / nose_len <= 0.33)
        & ((1.0 - upper / nose_len) < 0.4)
        & (eye_c > eye_o)
        & (body_top <= eye_h)
        & (body_bot >= eye_l)
        & (nose_body / eye_body <= 1.0)
        & ((l - eye_l) >= eye_len * 0.1)
        & ((h - l) >= point)
    )
    bull = (
        ((eye_l - l) >= nose_len * 0.5)
        & (nose_body / nose_len <= 0.33)
        & ((1.0 - lower / nose_len) < 0.4)
        & (eye_c < eye_o)
        & (body_top <= eye_h)
        & (body_bot >= eye_l)
        & (nose_body / eye_body <= 1.0)
        & ((eye_h - h) >= eye_len * 0.1)
        & ((h - l) >= point)
    )
    out[bull & ~bear] = 1
    out[bear & ~bull] = -1
    out[0] = 0
    return out


def pinbar_simple(
    o: np.ndarray,
    h: np.ndarray,
    l: np.ndarray,
    c: np.ndarray,
    atr: np.ndarray,
    min_range_atr: float = 0.8,
    point: float = POINT,
) -> np.ndarray:
    """影线/实体 >= 2、对侧影线 <= 主影线 35%、收盘在外端 30%、振幅 >= min_range_atr * ATR。"""
    n = len(c)
    out = np.zeros(n, dtype=np.int8)
    rng = np.maximum(h - l, point)
    body = np.maximum(np.abs(c - o), point)
    upper = h - np.maximum(o, c)
    lower = np.minimum(o, c) - l
    atr_ok = np.isfinite(atr) & (rng >= min_range_atr * atr)
    bull = (lower >= body * 2.0) & (upper <= lower * 0.35) & ((h - c) / rng <= 0.30) & atr_ok
    bear = (upper >= body * 2.0) & (lower <= upper * 0.35) & ((c - l) / rng <= 0.30) & atr_ok
    out[bull & ~bear] = 1
    out[bear & ~bull] = -1
    return out


def pin_strength(o, h, l, c, i: int, direction: int, atr: float) -> float:
    rng = float(h[i] - l[i])
    if rng <= 0 or not np.isfinite(atr) or atr <= 0:
        return 0.0
    wick = (h[i] - max(o[i], c[i])) if direction < 0 else (min(o[i], c[i]) - l[i])
    return float(np.clip(wick / rng, 0, 1) * min(rng / atr, 2.0) / 2.0)


def _clip01(x: float) -> float:
    return float(np.clip(x, 0.0, 1.0))


def form_quality(sym: float, depth_score: float, vol_score: float, time_score: float | None = None) -> float:
    if time_score is None:
        return _clip01(0.45 * sym + 0.35 * depth_score + 0.20 * vol_score)
    return _clip01(0.35 * sym + 0.30 * depth_score + 0.15 * vol_score + 0.20 * time_score)


def pin_quality(sym: float, depth_score: float, vol_score: float, strength: float, time_score: float | None = None) -> float:
    base = form_quality(sym, depth_score, vol_score, time_score)
    return _clip01(0.70 * base + 0.30 * strength)


def _span_ok(gap_flags: np.ndarray, i: int, j: int) -> bool:
    if j <= i:
        return False
    return not bool(gap_flags[i + 1:j + 1].any())


def _vol_around(volume: np.ndarray, idx: int) -> float:
    a = max(0, idx - 1)
    b = min(len(volume), idx + 2)
    return float(volume[a:b].sum())


def match_double(left: Pivot, neck: Pivot, right: Pivot, atr: float, spec: Spec) -> dict | None:
    """M 顶（right 为高点）或 W 底（right 为低点）。neck 必须是两者之间的极值低/高。"""
    span = right.idx - left.idx
    if span < spec.mw_min or span > spec.mw_max or not np.isfinite(atr) or atr <= 0:
        return None
    if abs(left.price - right.price) > spec.tol_atr * atr:
        return None
    if right.kind == "H":
        depth = min(left.price, right.price) - neck.price
        if neck.price >= min(left.price, right.price):
            return None
        direction = -1
        pattern = "m_top"
        extreme = max(left.price, right.price)
    else:
        depth = neck.price - max(left.price, right.price)
        if neck.price <= max(left.price, right.price):
            return None
        direction = 1
        pattern = "w_bot"
        extreme = min(left.price, right.price)
    if depth < spec.depth_atr * atr:
        return None
    sym = 1.0 - min(1.0, abs(left.price - right.price) / (spec.tol_atr * atr))
    depth_score = min(1.0, (depth / atr) / 3.0)
    return {
        "pattern": pattern,
        "direction": direction,
        "left": left,
        "right": right,
        "neck_t1": neck.idx,
        "neck_p1": neck.price,
        "neck_t2": neck.idx,
        "neck_p2": neck.price,
        "extreme": extreme,
        "height": depth,
        "sym": sym,
        "depth_score": depth_score,
        "time_score": None,
        "depth_atr": depth / atr,
    }


def match_hs(
    ls: Pivot,
    nl1: Pivot,
    head: Pivot,
    nl2: Pivot,
    rs: Pivot,
    atr: float,
    spec: Spec,
    top: bool,
) -> dict | None:
    span = rs.idx - ls.idx
    if span < spec.hs_min or span > spec.hs_max or not np.isfinite(atr) or atr <= 0:
        return None
    left_dur = head.idx - ls.idx
    right_dur = rs.idx - head.idx
    if left_dur <= 0 or right_dur <= 0:
        return None
    ratio = left_dur / right_dur
    if ratio < spec.time_ratio_lo or ratio > spec.time_ratio_hi:
        return None
    slope = abs(nl2.price - nl1.price) / max(nl2.idx - nl1.idx, 1)
    if slope > spec.max_neck_slope_atr * atr:
        return None
    if abs(nl1.price - nl2.price) > spec.neck_atr * atr:
        return None
    if abs(ls.price - rs.price) > spec.tol_atr * atr:
        return None
    if top:
        if not (head.price > ls.price and head.price > rs.price):
            return None
        prom = head.price - max(ls.price, rs.price)
        if prom < spec.prom_atr * atr:
            return None
        if nl1.price >= min(ls.price, head.price) or nl2.price >= min(head.price, rs.price):
            return None
        depth = head.price - max(nl1.price, nl2.price)
        if depth < spec.depth_atr * atr:
            return None
        direction = -1
        pattern = "hs_top"
        extreme = head.price
    else:
        if not (head.price < ls.price and head.price < rs.price):
            return None
        prom = min(ls.price, rs.price) - head.price
        if prom < spec.prom_atr * atr:
            return None
        if nl1.price <= max(ls.price, head.price) or nl2.price <= max(head.price, rs.price):
            return None
        depth = min(nl1.price, nl2.price) - head.price
        if depth < spec.depth_atr * atr:
            return None
        direction = 1
        pattern = "hs_bot"
        extreme = head.price
    sym = 1.0 - min(1.0, abs(ls.price - rs.price) / (spec.tol_atr * atr))
    depth_score = min(1.0, (depth / atr) / 3.0)
    time_score = 1.0 - min(1.0, abs(np.log(ratio)) / np.log(1.0 / spec.time_ratio_lo))
    return {
        "pattern": pattern,
        "direction": direction,
        "left": ls,
        "right": rs,
        "head": head,
        "neck_t1": nl1.idx,
        "neck_p1": nl1.price,
        "neck_t2": nl2.idx,
        "neck_p2": nl2.price,
        "extreme": extreme,
        "height": depth,
        "sym": sym,
        "depth_score": depth_score,
        "time_score": float(time_score),
        "depth_atr": depth / atr,
    }


def _neck_at(t1: int, p1: float, t2: int, p2: float, i: int) -> float:
    if t2 == t1:
        return p2
    return p1 + (p2 - p1) * ((i - t1) / (t2 - t1))


def _best_double(pivots: list[Pivot], atr: float, spec: Spec, gap_flags: np.ndarray) -> dict | None:
    right = pivots[-1]
    idxs = [i for i, p in enumerate(pivots) if p.kind == right.kind]
    best = None
    for i in idxs[-5:-1]:
        left = pivots[i]
        if not _span_ok(gap_flags, left.idx, right.idx):
            continue
        mid = pivots[i + 1:-1]
        necks = [p for p in mid if p.kind != right.kind]
        if not necks:
            continue
        same = [p for p in mid if p.kind == right.kind]
        if right.kind == "H":
            if any(p.price > max(left.price, right.price) + 0.25 * atr for p in same):
                continue
            neck = min(necks, key=lambda p: p.price)
        else:
            if any(p.price < min(left.price, right.price) - 0.25 * atr for p in same):
                continue
            neck = max(necks, key=lambda p: p.price)
        matched = match_double(left, neck, right, atr, spec)
        if matched is None:
            continue
        score = matched["sym"] + matched["depth_score"]
        if best is None or score > best[0]:
            best = (score, matched)
    return None if best is None else best[1]


def _best_hs(pivots: list[Pivot], atr: float, spec: Spec, gap_flags: np.ndarray, top: bool) -> dict | None:
    right = pivots[-1]
    kind = "H" if top else "L"
    if right.kind != kind:
        return None
    idxs = [i for i, p in enumerate(pivots) if p.kind == kind]
    best = None
    # 右肩刚确认。头和左肩从更早的同向摆动点里选，头必须是区间内极值。
    for head_i in idxs[-6:-1]:
        head = pivots[head_i]
        for ls_i in idxs[:-1]:
            if ls_i >= head_i:
                break
            ls = pivots[ls_i]
            if not _span_ok(gap_flags, ls.idx, right.idx):
                continue
            between_highs = [p for p in pivots[ls_i:len(pivots)] if p.kind == kind and ls.idx <= p.idx <= right.idx]
            if top:
                true_head = max(between_highs, key=lambda p: p.price)
            else:
                true_head = min(between_highs, key=lambda p: p.price)
            if true_head.idx != head.idx:
                continue
            lows_left = [p for p in pivots[ls_i + 1:head_i] if p.kind != kind]
            lows_right = [p for p in pivots[head_i + 1:-1] if p.kind != kind]
            if not lows_left or not lows_right:
                continue
            if top:
                nl1 = min(lows_left, key=lambda p: p.price)
                nl2 = min(lows_right, key=lambda p: p.price)
            else:
                nl1 = max(lows_left, key=lambda p: p.price)
                nl2 = max(lows_right, key=lambda p: p.price)
            matched = match_hs(ls, nl1, head, nl2, right, atr, spec, top=top)
            if matched is None:
                continue
            score = matched["sym"] + matched["depth_score"] + (matched["time_score"] or 0)
            if best is None or score > best[0]:
                best = (score, matched)
    return None if best is None else best[1]


def _levels(matched: dict, atr: float, spec: Spec) -> dict:
    direction = matched["direction"]
    # Trade stop sits beyond the trigger swing (second peak / right shoulder), not the head.
    # Pattern invalidation elsewhere still uses matched["extreme"] (head or higher peak).
    trigger = matched["right"].price
    neck0 = _neck_at(matched["neck_t1"], matched["neck_p1"], matched["neck_t2"], matched["neck_p2"], matched["right"].confirm)
    height = matched["height"]
    if direction < 0:
        stop_extreme = trigger + spec.stop_buf_atr * atr
        stop_neck = neck0 + spec.neck_stop_atr * atr
        target_neck = neck0
        target_measured = neck0 - height
    else:
        stop_extreme = trigger - spec.stop_buf_atr * atr
        stop_neck = neck0 - spec.neck_stop_atr * atr
        target_neck = neck0
        target_measured = neck0 + height
    return {
        "neck0": neck0,
        "stop_extreme": stop_extreme,
        "stop_neck": stop_neck,
        "target_neck": target_neck,
        "target_measured": target_measured,
    }


def _make_event(spec: Spec, matched: dict, mode: str, index: int, quality: float, pin_s: float, vol_ratio: float, levels: dict) -> Event:
    return Event(
        spec=spec.name,
        name=f"{matched['pattern']}_{mode}",
        pattern=matched["pattern"],
        mode=mode,
        direction=matched["direction"],
        index=index,
        quality=quality,
        sym=matched["sym"],
        depth_atr=matched["depth_atr"],
        vol_ratio=vol_ratio,
        pin_strength=pin_s,
        atr=float(levels["atr"]),
        stop_extreme=levels["stop_extreme"],
        stop_neck=levels["stop_neck"],
        target_neck=levels["target_neck"],
        target_measured=levels["target_measured"],
        height=matched["height"],
        lag_bars=index - matched["right"].idx,
        left_idx=matched["left"].idx,
        right_idx=matched["right"].idx,
    )


def _near_extreme(direction: int, h, l, nose: int, extreme: float, atr: float, spec: Spec) -> bool:
    if direction < 0:
        return float(h[nose]) >= extreme - spec.pin_near_atr * atr
    return float(l[nose]) <= extreme + spec.pin_near_atr * atr


class _Watch:
    def __init__(self, kind: str, matched: dict, levels: dict, vol_ratio: float, deadline: int):
        self.kind = kind
        self.matched = matched
        self.levels = levels
        self.vol_ratio = vol_ratio
        self.deadline = deadline
        self.right_idx = matched["right"].idx
        self.broken_at = None


def detect_segment(
    o, h, l, c, volume, gap_flags, spec: Spec, point: float = POINT,
) -> list[Event]:
    """在一段连续 K 线上检测。gap_flags[k]=True 表示 k 与 k-1 之间有长假空洞。"""
    n = len(c)
    atr = wilder_atr(h, l, c, spec.atr_n)
    strict = pinbar_strict(o, h, l, c, point)
    simple = pinbar_simple(o, h, l, c, atr, spec.min_range_atr, point)
    hi = fractal_high(h, spec.left, spec.right)
    lo = fractal_low(l, spec.left, spec.right)
    by_confirm: dict[int, list[Pivot]] = {}
    for p in np.flatnonzero(hi):
        by_confirm.setdefault(int(p) + spec.right, []).append(Pivot(int(p), "H", float(h[p]), int(p) + spec.right))
    for p in np.flatnonzero(lo):
        by_confirm.setdefault(int(p) + spec.right, []).append(Pivot(int(p), "L", float(l[p]), int(p) + spec.right))

    pivots: list[Pivot] = []
    events: list[Event] = []
    watches: list[_Watch] = []
    seen: set[tuple] = set()

    def vol_ratio(left_idx: int, right_idx: int) -> float:
        v1 = _vol_around(volume, left_idx)
        v2 = _vol_around(volume, right_idx)
        if v1 <= 0:
            return 1.0
        return v2 / v1

    pin_seen: set[tuple] = set()

    def emit_pin(matched: dict, mode: str, index: int, quality: float, strength: float, vr: float, levels: dict) -> None:
        key = (matched["pattern"], matched["left"].idx, matched["right"].idx, mode)
        if key in pin_seen:
            return
        pin_seen.add(key)
        events.append(_make_event(spec, matched, mode, index, quality, strength, vr, levels))

    def pins_in(matched: dict, start_i: int, end_i: int, levels: dict) -> dict:
        """Return the strongest strict/simple pinbar whose nose is inside [start_i, end_i]."""
        direction = matched["direction"]
        atr_f = levels["atr"]
        found = {}
        last = min(end_i, n - 1)
        first = max(0, start_i)
        for mode, arr in (("pin_strict", strict), ("pin_simple", simple)):
            best = None
            for nose in range(first, last + 1):
                if arr[nose] != direction:
                    continue
                if not _near_extreme(direction, h, l, nose, matched["right"].price, atr_f, spec):
                    continue
                strength = pin_strength(o, h, l, c, nose, direction, atr_f)
                if best is None or strength > best[0]:
                    best = (strength, nose)
            if best is not None:
                found[mode] = best
        return found

    def emit_pins_at(matched: dict, index: int, found: dict, vr: float, levels: dict) -> None:
        vol_score = _clip01(1.0 - vr)
        for mode, (strength, _nose) in found.items():
            quality = pin_quality(
                matched["sym"], matched["depth_score"], vol_score, strength, matched["time_score"]
            )
            emit_pin(matched, mode, index, quality, strength, vr, levels)

    def emit_form_and_arm(matched: dict, bar: int, atr_now: float) -> None:
        key = (matched["pattern"], matched["left"].idx, matched["right"].idx)
        if key in seen:
            return
        seen.add(key)
        vr = vol_ratio(matched["left"].idx, matched["right"].idx)
        vol_score = _clip01(1.0 - vr) if np.isfinite(vr) else 0.5
        q = form_quality(matched["sym"], matched["depth_score"], vol_score, matched["time_score"])
        levels = _levels(matched, atr_now, spec)
        levels["atr"] = atr_now
        events.append(_make_event(spec, matched, "form", bar, q, 0.0, vr, levels))
        watches.append(_Watch("break", matched, levels, vr, bar + spec.max_wait))
        # Pinbar on the extreme is already closed, but the swing is only known now.
        # Emit at the confirm bar. Keep watching only modes that have not appeared yet.
        found = pins_in(matched, matched["right"].idx, bar, levels)
        emit_pins_at(matched, bar, found, vr, levels)
        pending = {"pin_strict", "pin_simple"} - set(found)
        if pending and spec.pin_lag > 0:
            watch = _Watch("pin", matched, levels, vr, bar + spec.pin_lag)
            watch.start_after = bar
            watch.pending = pending
            watches.append(watch)

    for bar in range(n):
        atr_now = float(atr[bar]) if np.isfinite(atr[bar]) else np.nan
        for pv in sorted(by_confirm.get(bar, []), key=lambda x: x.idx):
            if pivots and pivots[-1].kind == pv.kind:
                old = pivots[-1]
                more = pv.price >= old.price if pv.kind == "H" else pv.price <= old.price
                if more:
                    watches = [w for w in watches if w.right_idx != old.idx]
                    pivots[-1] = pv
                else:
                    continue
            else:
                pivots.append(pv)
            if len(pivots) > 40:
                pivots = pivots[-40:]
            if pivots[-1].confirm != bar or not np.isfinite(atr_now) or atr_now <= 0:
                continue
            found = []
            dbl = _best_double(pivots, atr_now, spec, gap_flags)
            if dbl:
                found.append(dbl)
            hs = _best_hs(pivots, atr_now, spec, gap_flags, top=(pivots[-1].kind == "H"))
            if hs:
                found.append(hs)
            for matched in found:
                emit_form_and_arm(matched, bar, atr_now)

        still = []
        for w in watches:
            if w.kind == "pin":
                if bar <= getattr(w, "start_after", -1):
                    if bar <= w.deadline:
                        still.append(w)
                    continue
                if bar > w.deadline or not getattr(w, "pending", None):
                    continue
                found = pins_in(w.matched, bar, bar, w.levels)
                hit = {mode: val for mode, val in found.items() if mode in w.pending}
                if hit:
                    emit_pins_at(w.matched, bar, hit, w.vol_ratio, w.levels)
                    w.pending -= set(hit)
                if w.pending and bar < w.deadline:
                    still.append(w)
                continue
            if w.kind == "break":
                if bar > w.deadline:
                    continue
                direction = w.matched["direction"]
                neck = _neck_at(w.matched["neck_t1"], w.matched["neck_p1"], w.matched["neck_t2"], w.matched["neck_p2"], bar)
                buf = spec.break_buf_atr * w.levels["atr"]
                inv = spec.invalid_buf_atr * w.levels["atr"]
                if direction < 0 and c[bar] > w.matched["extreme"] + inv:
                    continue
                if direction > 0 and c[bar] < w.matched["extreme"] - inv:
                    continue
                broke = (c[bar] < neck - buf) if direction < 0 else (c[bar] > neck + buf)
                if not broke:
                    still.append(w)
                    continue
                vol_score = _clip01(1.0 - w.vol_ratio)
                q = form_quality(w.matched["sym"], w.matched["depth_score"], vol_score, w.matched["time_score"])
                events.append(_make_event(spec, w.matched, "break", bar, q, 0.0, w.vol_ratio, w.levels))
                rw = _Watch("retest", w.matched, w.levels, w.vol_ratio, bar + spec.retest_wait)
                rw.broken_at = bar
                still.append(rw)
                continue
            if w.kind == "retest":
                if bar > w.deadline or bar <= (w.broken_at or bar):
                    if bar <= w.deadline:
                        still.append(w)
                    continue
                direction = w.matched["direction"]
                neck = _neck_at(w.matched["neck_t1"], w.matched["neck_p1"], w.matched["neck_t2"], w.matched["neck_p2"], bar)
                atr_f = w.levels["atr"]
                inv = spec.invalid_buf_atr * atr_f
                if direction < 0 and (c[bar] > w.matched["extreme"] + inv or h[bar] > w.matched["extreme"] + inv):
                    continue
                if direction > 0 and (c[bar] < w.matched["extreme"] - inv or l[bar] < w.matched["extreme"] - inv):
                    continue
                if direction < 0:
                    tagged = h[bar] >= neck - 0.30 * atr_f and c[bar] < neck
                    aligned = strict[bar] < 0 or simple[bar] < 0
                else:
                    tagged = l[bar] <= neck + 0.30 * atr_f and c[bar] > neck
                    aligned = strict[bar] > 0 or simple[bar] > 0
                if not (tagged and aligned):
                    still.append(w)
                    continue
                strength = pin_strength(o, h, l, c, bar, direction, atr_f)
                vol_score = _clip01(1.0 - w.vol_ratio)
                q = pin_quality(w.matched["sym"], w.matched["depth_score"], vol_score, strength, w.matched["time_score"])
                if strict[bar] == direction:
                    events.append(_make_event(spec, w.matched, "retest_strict", bar, q, strength, w.vol_ratio, w.levels))
                if simple[bar] == direction:
                    events.append(_make_event(spec, w.matched, "retest_simple", bar, q, strength, w.vol_ratio, w.levels))
                continue
        watches = still
    return events


def pinbar_only_events(o, h, l, c, atr, strict, simple, spec_name: str = "pinbar") -> list[Event]:
    """裸 Pinbar 对照。止损放在影线外侧 0.2 ATR，不预设形态目标。"""
    events = []
    for i in range(len(c)):
        if not np.isfinite(atr[i]) or atr[i] <= 0:
            continue
        for mode, arr in (("strict", strict), ("simple", simple)):
            direction = int(arr[i])
            if direction == 0:
                continue
            strength = pin_strength(o, h, l, c, i, direction, float(atr[i]))
            if direction < 0:
                stop = float(h[i] + 0.2 * atr[i])
            else:
                stop = float(l[i] - 0.2 * atr[i])
            events.append(Event(
                spec=spec_name,
                name=f"pinbar_{mode}",
                pattern="pinbar",
                mode=mode,
                direction=direction,
                index=i,
                quality=strength,
                sym=np.nan,
                depth_atr=np.nan,
                vol_ratio=np.nan,
                pin_strength=strength,
                atr=float(atr[i]),
                stop_extreme=stop,
                stop_neck=np.nan,
                target_neck=np.nan,
                target_measured=np.nan,
                height=np.nan,
                lag_bars=0,
                left_idx=i - 1,
                right_idx=i,
            ))
    return events


def prepare_frame(df: pd.DataFrame) -> pd.DataFrame:
    """剔除最后一根未收盘 K 线，并按超过 3 天的空洞分段。周末约 48 小时，不会被切开。"""
    out = df.copy()
    out["time"] = pd.to_datetime(out["time"])
    out = out.sort_values("time").iloc[:-1].reset_index(drop=True)
    gap = out["time"].diff() > pd.Timedelta(days=3)
    out["seg"] = gap.cumsum().astype(int)
    out["gap_flag"] = (out["time"].diff() > pd.Timedelta(days=2.5)).fillna(False).to_numpy()
    return out


def detect(df: pd.DataFrame, spec: Spec, point: float = POINT) -> list[Event]:
    """全样本检测。事件 index 是 prepare 之后的行号。"""
    events: list[Event] = []
    for _, g in df.groupby("seg", sort=False):
        idx = g.index.to_numpy()
        offset = int(idx[0])
        o = g["open"].to_numpy(float)
        h = g["high"].to_numpy(float)
        l = g["low"].to_numpy(float)
        c = g["close"].to_numpy(float)
        volume = g["volume"].to_numpy(float) if "volume" in g.columns else np.ones(len(g))
        gap_flags = g["gap_flag"].to_numpy(bool)
        for ev in detect_segment(o, h, l, c, volume, gap_flags, spec, point):
            ev.index += offset
            ev.left_idx += offset
            ev.right_idx += offset
            events.append(ev)
    events.sort(key=lambda e: (e.index, e.name))
    return events


def detect_pinbar_only(df: pd.DataFrame, atr_n: int = 14, min_range_atr: float = 0.8, point: float = POINT) -> list[Event]:
    events: list[Event] = []
    for _, g in df.groupby("seg", sort=False):
        offset = int(g.index[0])
        o = g["open"].to_numpy(float)
        h = g["high"].to_numpy(float)
        l = g["low"].to_numpy(float)
        c = g["close"].to_numpy(float)
        atr = wilder_atr(h, l, c, atr_n)
        strict = pinbar_strict(o, h, l, c, point)
        simple = pinbar_simple(o, h, l, c, atr, min_range_atr, point)
        for ev in pinbar_only_events(o, h, l, c, atr, strict, simple):
            ev.index += offset
            ev.left_idx += offset
            ev.right_idx += offset
            events.append(ev)
    events.sort(key=lambda e: (e.index, e.name))
    return events


FACTOR_GUIDE = [
    ("m_top_form", "M 顶", "两个摆动高点确认，中间有摆动低点作颈线。信号在第二顶确认 bar，方向为空。"),
    ("w_bot_form", "W 底", "两个摆动低点确认，中间有摆动高点作颈线。信号在第二底确认 bar，方向为多。"),
    ("hs_top_form", "头肩顶", "左肩-头-右肩三个摆动高点，头部最高，两段颈线低点不过分倾斜。信号在右肩确认 bar。"),
    ("hs_bot_form", "头肩底", "头肩顶的镜像。信号在右肩确认 bar，方向为多。"),
    ("*_pin_strict", "极值 Pinbar", "右极值附近出现与形态方向一致的严格 Pinbar（本仓库 PinbarDetector 默认参数）。早于确认的 Pinbar 延迟到确认 bar 才发。"),
    ("*_pin_simple", "极值简单 Pinbar", "影线至少 2 倍实体、收盘在外端 30%、振幅至少 0.8 ATR。同样受确认延迟约束。"),
    ("*_break", "颈线突破", "形态确认后，收盘越过颈线 0.1 ATR，且没有先收破极值而失效。"),
    ("*_retest_strict", "突破回抽 Pinbar", "颈线突破后，价格回抽到颈线附近，同时出现同向严格 Pinbar，收盘仍留在突破一侧。"),
    ("pinbar_strict", "裸 Pinbar", "不要求形态，只看 H1 严格 Pinbar。用来判断形态有没有在 Pinbar 之上提供增量。"),
    ("pinbar_simple", "裸简单 Pinbar", "不要求形态的简单 Pinbar 对照。"),
]