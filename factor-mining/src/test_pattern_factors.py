# -*- coding: utf-8 -*-
"""Synthetic tests for H1 pattern factors. No market data required."""
import sys
from pathlib import Path

import numpy as np

SRC = Path(__file__).resolve().parent
sys.path.insert(0, str(SRC))

from pattern_factors import (  # noqa: E402
    Pivot,
    Spec,
    detect_segment,
    match_double,
    match_hs,
    pinbar_simple,
    pinbar_strict,
    wilder_atr,
)


def fail(msg):
    raise AssertionError(msg)


def test_pinbar_strict_bearish():
    o = np.array([105.0, 107.6])
    h = np.array([108.5, 112.0])
    l = np.array([104.5, 107.2])
    c = np.array([108.0, 107.4])
    out = pinbar_strict(o, h, l, c, point=0.001)
    if int(out[1]) != -1:
        fail(f"bearish strict pinbar not detected: {out}")


def test_pinbar_strict_bullish():
    # Mirror of the bearish fixture.
    o = np.array([108.0, 105.4])
    h = np.array([108.5, 105.8])
    l = np.array([104.5, 101.0])
    c = np.array([105.0, 105.6])
    out = pinbar_strict(o, h, l, c, point=0.001)
    if int(out[1]) != 1:
        fail(f"bullish strict pinbar not detected: {out}")


def test_pinbar_simple_needs_atr():
    o = np.array([100.0, 100.2])
    h = np.array([100.4, 103.0])
    l = np.array([99.6, 100.0])
    c = np.array([100.2, 100.1])
    atr = np.array([np.nan, 1.0])
    out = pinbar_simple(o, h, l, c, atr, min_range_atr=0.8, point=0.001)
    if int(out[1]) != -1:
        fail(f"simple bearish pinbar not detected: {out}")


def test_match_double_and_hs_geometry():
    spec = Spec(name="t", left=2, right=2, tol_atr=1.0, depth_atr=1.5, prom_atr=0.6, neck_atr=1.2, mw_min=6, mw_max=40, hs_min=10, hs_max=80)
    h1 = Pivot(10, "H", 112.0, 12)
    neck = Pivot(14, "L", 100.0, 16)
    h2 = Pivot(18, "H", 111.5, 20)
    matched = match_double(h1, neck, h2, atr=2.0, spec=spec)
    if matched is None or matched["pattern"] != "m_top" or matched["direction"] != -1:
        fail(f"M top geometry failed: {matched}")
    far = Pivot(18, "H", 120.0, 20)
    if match_double(h1, neck, far, atr=2.0, spec=spec) is not None:
        fail("second peak outside tolerance should not match")

    ls = Pivot(8, "H", 110.0, 10)
    nl1 = Pivot(14, "L", 100.0, 16)
    head = Pivot(22, "H", 118.0, 24)
    nl2 = Pivot(30, "L", 101.0, 32)
    rs = Pivot(38, "H", 109.5, 40)
    hs = match_hs(ls, nl1, head, nl2, rs, atr=2.0, spec=spec, top=True)
    if hs is None or hs["pattern"] != "hs_top":
        fail(f"HS top geometry failed: {hs}")
    # Head not above shoulders.
    flat = Pivot(22, "H", 110.2, 24)
    if match_hs(ls, nl1, flat, nl2, rs, atr=2.0, spec=spec, top=True) is not None:
        fail("flat head should not match HS top")

    bls = Pivot(8, "L", 100.0, 10)
    bnl1 = Pivot(14, "H", 112.0, 16)
    bhead = Pivot(22, "L", 92.0, 24)
    bnl2 = Pivot(30, "H", 111.0, 32)
    brs = Pivot(38, "L", 100.5, 40)
    hb = match_hs(bls, bnl1, bhead, bnl2, brs, atr=2.0, spec=spec, top=False)
    if hb is None or hb["pattern"] != "hs_bot" or hb["direction"] != 1:
        fail(f"HS bottom geometry failed: {hb}")


def _series(n=80, price=100.0):
    o = np.full(n, price)
    h = np.full(n, price + 0.3)
    l = np.full(n, price - 0.3)
    c = np.full(n, price)
    v = np.full(n, 1000.0)
    return o, h, l, c, v


def _set(o, h, l, c, i, oo, hh, ll, cc):
    o[i], h[i], l[i], c[i] = oo, hh, ll, cc


def test_m_top_pin_is_causal():
    o, h, l, c, v = _series(70, 100.0)
    # Warm up ATR with modest ranges, then build an M top.
    for i in range(0, 8):
        _set(o, h, l, c, i, 100, 100.6, 99.4, 100.1)
    _set(o, h, l, c, 10, 108.0, 112.0, 107.0, 109.0)  # first peak
    _set(o, h, l, c, 8, 103.0, 104.0, 102.5, 103.5)
    _set(o, h, l, c, 9, 106.0, 107.0, 105.0, 106.5)
    _set(o, h, l, c, 11, 107.0, 108.0, 105.5, 106.0)
    _set(o, h, l, c, 12, 104.0, 105.0, 102.0, 103.0)
    _set(o, h, l, c, 13, 102.0, 103.0, 101.2, 101.6)
    _set(o, h, l, c, 14, 101.5, 102.0, 100.0, 100.4)  # valley
    _set(o, h, l, c, 15, 101.0, 103.0, 101.0, 102.5)
    _set(o, h, l, c, 16, 104.0, 106.0, 103.5, 105.5)
    _set(o, h, l, c, 17, 105.0, 108.5, 104.5, 108.0)  # bullish left eye
    _set(o, h, l, c, 18, 107.6, 111.5, 107.2, 107.4)  # bearish pinbar / second peak
    _set(o, h, l, c, 19, 107.0, 108.0, 105.5, 106.0)
    _set(o, h, l, c, 20, 105.0, 106.0, 104.0, 104.5)
    for i in range(21, 30):
        px = 104 - (i - 21) * 0.6
        _set(o, h, l, c, i, px + 0.2, px + 0.5, px - 0.4, px)
    gap = np.zeros(len(c), dtype=bool)
    spec = Spec(
        name="syn", left=2, right=2, tol_atr=1.5, depth_atr=1.2, prom_atr=0.5, neck_atr=1.5,
        mw_min=6, mw_max=40, hs_min=12, hs_max=60, atr_n=5, pin_near_atr=1.5, min_range_atr=0.3,
    )
    events = detect_segment(o, h, l, c, v, gap, spec)
    forms = [e for e in events if e.name == "m_top_form"]
    pins = [e for e in events if e.name == "m_top_pin_strict"]
    if not forms:
        fail(f"M top form missing, events={[e.name + '@' + str(e.index) for e in events]}")
    if forms[0].index != 20:
        fail(f"form should wait for confirm bar 20, got {forms[0].index}")
    if not pins:
        fail(f"strict pin confirmation missing, events={[e.name + '@' + str(e.index) for e in events]}")
    if pins[0].index != 20:
        fail(f"pin signal must be delayed to confirm bar, got {pins[0].index}")
    if pins[0].direction != -1:
        fail("M top pin direction must be short")

    # Truncating before the confirm bar must remove the signal.
    early = detect_segment(o[:20], h[:20], l[:20], c[:20], v[:20], gap[:20], spec)
    if any(e.name == "m_top_form" for e in early):
        fail("form fired before the swing was confirmed")

    # Extra future bars must not move the already confirmed signal.
    o2 = np.concatenate([o, np.full(15, 90.0)])
    h2 = np.concatenate([h, np.full(15, 90.4)])
    l2 = np.concatenate([l, np.full(15, 89.6)])
    c2 = np.concatenate([c, np.full(15, 90.0)])
    v2 = np.concatenate([v, np.full(15, 1000.0)])
    g2 = np.zeros(len(c2), dtype=bool)
    later = detect_segment(o2, h2, l2, c2, v2, g2, spec)
    later_pins = [e.index for e in later if e.name == "m_top_pin_strict" and e.index <= 20]
    if later_pins != [20]:
        fail(f"future bars changed the causal pin signal: {later_pins}")


def test_w_bottom_online():
    o, h, l, c, v = _series(70, 110.0)
    for i in range(0, 8):
        _set(o, h, l, c, i, 110, 110.6, 109.4, 110.0)
    _set(o, h, l, c, 8, 106.0, 106.5, 105.0, 105.5)
    _set(o, h, l, c, 9, 104.0, 104.5, 103.0, 103.5)
    _set(o, h, l, c, 10, 102.0, 103.0, 98.0, 101.0)  # first trough
    _set(o, h, l, c, 11, 102.0, 104.0, 101.5, 103.5)
    _set(o, h, l, c, 12, 105.0, 107.0, 104.5, 106.5)
    _set(o, h, l, c, 13, 107.0, 109.0, 106.5, 108.5)
    _set(o, h, l, c, 14, 108.0, 112.0, 107.5, 111.0)  # neckline peak
    _set(o, h, l, c, 15, 109.0, 110.0, 106.0, 107.0)
    _set(o, h, l, c, 16, 105.0, 106.0, 103.5, 104.0)
    _set(o, h, l, c, 17, 104.0, 104.5, 100.5, 101.0)  # bearish left eye
    _set(o, h, l, c, 18, 101.4, 101.8, 98.5, 101.6)  # bullish pinbar / second trough
    _set(o, h, l, c, 19, 102.0, 104.0, 101.5, 103.5)
    _set(o, h, l, c, 20, 104.0, 105.5, 103.5, 105.0)
    gap = np.zeros(len(c), dtype=bool)
    spec = Spec(
        name="synw", left=2, right=2, tol_atr=1.5, depth_atr=1.2, prom_atr=0.5, neck_atr=1.5,
        mw_min=6, mw_max=40, hs_min=12, hs_max=60, atr_n=5, pin_near_atr=1.5, min_range_atr=0.3,
    )
    events = detect_segment(o, h, l, c, v, gap, spec)
    forms = [e for e in events if e.name == "w_bot_form"]
    pins = [e for e in events if e.name == "w_bot_pin_strict"]
    if not forms or forms[0].index != 20 or forms[0].direction != 1:
        fail(f"W bottom form failed: {[(e.name, e.index, e.direction) for e in events]}")
    if not pins or pins[0].index != 20 or pins[0].direction != 1:
        fail(f"W bottom pin failed: {[(e.name, e.index, e.direction) for e in events]}")


def test_no_bullish_pin_on_m_top():
    o, h, l, c, v = _series(40, 100.0)
    spec = Spec(name="none", left=2, right=2, mw_min=4, mw_max=30, atr_n=3, depth_atr=0.5, tol_atr=2.0)
    events = detect_segment(o, h, l, c, v, np.zeros(len(c), dtype=bool), spec)
    if events:
        fail(f"flat series should not emit patterns: {events[:3]}")


def main():
    test_pinbar_strict_bearish()
    test_pinbar_strict_bullish()
    test_pinbar_simple_needs_atr()
    test_match_double_and_hs_geometry()
    test_m_top_pin_is_causal()
    test_w_bottom_online()
    test_no_bullish_pin_on_m_top()
    atr = wilder_atr(np.array([1.0, 2.0, 1.5, 2.2, 1.4, 1.8]), np.array([0.2, 0.4, 0.3, 0.5, 0.2, 0.4]), np.array([0.8, 1.2, 1.0, 1.6, 1.0, 1.2]), 3)
    if not np.isnan(atr[1]) or np.isnan(atr[2]):
        fail(f"ATR warmup unexpected: {atr}")
    print("ok")


if __name__ == "__main__":
    main()