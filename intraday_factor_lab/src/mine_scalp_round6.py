# -*- coding: utf-8 -*-
"""
Round 6: 深入挖掘高频剥头皮因子与亚盘突破波动率门控 (测试 2022-2026 全年表现 + M5/M15 对比)。
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"
os.makedirs(OUT_DIR, exist_ok=True)

from mine_scalp_round1 import (
    ema, sma, rolling_std, rolling_max, rolling_min,
    compute_atr, compute_rsi, compute_stoch
)
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round3 import build_composite_alpha
from mine_scalp_round4 import summarize_trades, build_h1_trend
from mine_scalp_round5 import backtest_trailing_or_wide


def diagnose_mr_windows(name: str, npz_path: str, split_iso: str):
    """诊断均值回归因子在各小时纯持有 H 根 K 线的净 bps (验证为何高 IC 仍难过成本)。"""
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    mr = comp["mr_score"]
    is_m = ts < split_ts
    oos_m = ts >= split_ts

    print(f"\n=== MR Diagnostic (Pure H-bar Hold, Net of Spread + 0.95bp Comm/Slip): {name} ===")
    for H in (3, 6):
        fwd_bps = np.full_like(c, np.nan)
        fwd_bps[: len(c) - H] = (c[H:] - o[1 : len(c) - H + 1]) / o[1 : len(c) - H + 1] * 1e4
        cost_bps = (np.maximum(sp, 0.12) / c) * 1e4 + 0.95
        for hr_label, hmask in [
            ("UTC 09-11", (hours >= 9) & (hours <= 11)),
            ("UTC 14-16", (hours >= 14) & (hours <= 16)),
            ("UTC 19-21", (hours >= 19) & (hours <= 21)),
            ("UTC 08-20", (hours >= 8) & (hours <= 20)),
        ]:
            for thr in (1.2, 1.6, 2.0):
                lm = hmask & (mr >= thr) & np.isfinite(fwd_bps)
                sm = hmask & (mr <= -thr) & np.isfinite(fwd_bps)
                # Non-overlapping approx by step H
                is_net = np.concatenate([fwd_bps[lm & is_m] - cost_bps[lm & is_m], -fwd_bps[sm & is_m] - cost_bps[sm & is_m]])
                oos_net = np.concatenate([fwd_bps[lm & oos_m] - cost_bps[lm & oos_m], -fwd_bps[sm & oos_m] - cost_bps[sm & oos_m]])
                if len(is_net) > 20 and len(oos_net) > 15:
                    if np.mean(is_net) > 0 and np.mean(oos_net) > 0:
                        print(f"  H={H} {hr_label:9s} T>={thr:.1f} | IS(N={len(is_net):4d},Net={np.mean(is_net):+5.2f}bp) | OOS(N={len(oos_net):4d},Net={np.mean(oos_net):+5.2f}bp)")


def run_round6(name: str, npz_path: str, split_iso: str, bars_per_hour: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)

    atr14 = compute_atr(h, l, c, 14)
    atr50 = compute_atr(h, l, c, 50)
    atr200 = compute_atr(h, l, c, 200)
    ema10 = ema(c, 10)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    ema100 = ema(c, 100)
    ma20 = sma(c, 20); std20 = rolling_std(c, 20)
    rsi3 = compute_rsi(c, 3)
    rsi5 = compute_rsi(c, 5)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    mr = comp["mr_score"]
    clv = comp["clv"]
    rng = np.maximum(h - l, 1e-9)
    body = c - o
    v_ma20 = np.maximum(sma(v, 20), 1.0)
    vol_r = v / v_ma20
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)

    candidates = []

    # --- 1. Spike Fade Scalp (Single Bar > 2.2 * ATR14 with high volume -> fade back) ---
    for mult in (2.0, 2.5):
        for wname, wm in [("LON_LATE(08-20)", (hours >= 8) & (hours <= 20)), ("NY_LATE(13-20)", (hours >= 13) & (hours <= 20))]:
            sig = np.zeros(len(c), dtype=np.int32)
            sig[(body < -mult * atr14) & wm & sp_ok] = 1
            sig[(body > mult * atr14) & wm & sp_ok] = -1
            for sl_a, tp_a, mh in [(2.0, 1.2, 6), (2.5, 1.5, 8)]:
                candidates.append((f"SpikeFade_{wname}_M{mult}_SL{sl_a}_TP{tp_a}", sig, sl_a * atr14, tp_a * atr14, mh, 0.0, 0.0, -1))

    # --- 2. 2-Bar Pullback Continuation in H1 Trend + EMA20 > EMA50 ---
    c_p1 = np.roll(c, 1); o_p1 = np.roll(o, 1)
    c_p2 = np.roll(c, 2); o_p2 = np.roll(o, 2)
    liq = (hours >= 7) & (hours <= 19)
    sig_pb = np.zeros(len(c), dtype=np.int32)
    # Two red pullback bars near EMA20, then green confirmation bar closing above prev high
    h_p1 = np.roll(h, 1); l_p1 = np.roll(l, 1)
    pb_long = (h1_dir > 0) & (ema20 > ema50) & (c_p2 < o_p2) & (c_p1 < o_p1) & (c > o) & (c > h_p1) & (l_p1 <= ema20 + 0.3 * atr14) & (c > ema50)
    pb_short = (h1_dir < 0) & (ema20 < ema50) & (c_p2 > o_p2) & (c_p1 > o_p1) & (c < o) & (c < l_p1) & (h_p1 >= ema20 - 0.3 * atr14) & (c < ema50)
    sig_pb[pb_long & liq & sp_ok] = 1
    sig_pb[pb_short & liq & sp_ok] = -1
    candidates.append(("Pullback2Bar_H1_SL1.5_TP2.5", sig_pb, 1.5 * atr14, 2.5 * atr14, 16, 1.0, 0.8, -1))
    candidates.append(("Pullback2Bar_H1_Trail", sig_pb, 1.5 * atr14, 8.0 * atr14, 32, 1.0, 0.9, -1))

    # --- 3. Trend Ride (Outside 1.0 SD Bollinger in H1 Trend, Trail until EMA20/ATR trail) ---
    upper1 = ma20 + 1.0 * std20; lower1 = ma20 - 1.0 * std20
    u1_p = np.roll(upper1, 1); l1_p = np.roll(lower1, 1)
    sig_tr = np.zeros(len(c), dtype=np.int32)
    sig_tr[(h1_dir > 0) & (ema20 > ema50) & (c > upper1) & (c_p1 <= u1_p) & (vol_r > 1.1) & liq & sp_ok] = 1
    sig_tr[(h1_dir < 0) & (ema20 < ema50) & (c < lower1) & (c_p1 >= l1_p) & (vol_r > 1.1) & liq & sp_ok] = -1
    candidates.append(("BB1_TrendRide_H1_Trail", sig_tr, 1.8 * atr14, 10.0 * atr14, 36, 1.2, 1.0, -1))

    # --- 4. Peak-Window MR Scalps (specifically UTC 09-11 & UTC 19-21 where ALL datasets agree!) ---
    peak_w = ((hours >= 9) & (hours <= 11)) | ((hours >= 19) & (hours <= 21))
    lon_morn = (hours >= 9) & (hours <= 11)
    ny_late = (hours >= 19) & (hours <= 21)
    for wname, wm in [("Peak_09_11_19_21", peak_w), ("LonMorn_09_11", lon_morn), ("NYClose_19_21", ny_late)]:
        for thr in (1.2, 1.5, 1.8):
            sig_m = np.zeros(len(c), dtype=np.int32)
            sig_m[(mr >= thr) & wm & sp_ok] = 1
            sig_m[(mr <= -thr) & wm & sp_ok] = -1
            for sl_a, tp_a, mh in [(2.0, 1.0, 6), (2.5, 1.2, 6), (2.5, 1.5, 8)]:
                candidates.append((f"PeakMR_{wname}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig_m, sl_a * atr14, tp_a * atr14, mh, 0.0, 0.0, -1))

    # --- 5. Asian Box Breakout Enhanced: Test VolGate, Box-Compression, Body/CLV Confirmation, Retest/2ndEntry ---
    # Also compute daily ATR% (approx rolling 96*10 bars for M15, or 288*10 for M5) to gate low-vol years (2022-2023)!
    atr_pct = atr200 / np.maximum(c, 1e-9) * 1e4  # in bps per bar
    for box_end in (5, 6):
        for min_range_bps in (15.0, 22.0, 28.0):
            for max_range_bps in (220.0,):
                for min_atr_bps in (0.0, 12.0, 15.0):
                    for clv_req in (0.0, 0.15):
                        for sl_b, tp_b, eod_hr in [(0.6, 1.2, 16), (0.6, 1.0, 16), (0.8, 1.4, 16), (0.6, 1.2, 17)]:
                            sig_b = np.zeros(len(c), dtype=np.int32)
                            sl_b_arr = np.full(len(c), np.nan)
                            tp_b_arr = np.full(len(c), np.nan)
                            cur_d = -1; bh = -1e9; bl = 1e9; done = False
                            t_start = box_end + 1
                            for idx in range(len(c)):
                                if dates[idx] != cur_d:
                                    cur_d = dates[idx]; bh = -1e9; bl = 1e9; done = False
                                hr = hours[idx]
                                if 0 <= hr <= box_end:
                                    bh = max(bh, h[idx]); bl = min(bl, l[idx])
                                elif t_start <= hr <= 15 and not done and bh > bl and np.isfinite(atr200[idx]):
                                    ar = bh - bl
                                    ar_bps = ar / c[idx] * 1e4
                                    if min_range_bps <= ar_bps <= max_range_bps and atr_pct[idx] >= min_atr_bps and sp_ok[idx]:
                                        if c[idx] > bh and clv[idx] >= clv_req:
                                            sig_b[idx] = 1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = tp_b * ar; done = True
                                        elif c[idx] < bl and clv[idx] <= -clv_req:
                                            sig_b[idx] = -1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = tp_b * ar; done = True
                            candidates.append((
                                f"AsiaEnh_B{box_end}_R{int(min_range_bps)}_A{int(min_atr_bps)}_C{clv_req}_SL{sl_b}_TP{tp_b}_E{eod_hr}",
                                sig_b, sl_b_arr, tp_b_arr, 14 * bars_per_hour, 0.0, 0.0, eod_hr
                            ))

    # --- 6. Asian Box Breakout + Trailing BE Lock ---
    for box_end in (5, 6):
        for sl_b, tp_b, tr_s, tr_d in [(0.6, 1.5, 0.8, 0.6), (0.6, 1.8, 0.9, 0.7), (0.7, 1.5, 0.8, 0.6)]:
            sig_b = np.zeros(len(c), dtype=np.int32)
            sl_b_arr = np.full(len(c), np.nan)
            tp_b_arr = np.full(len(c), np.nan)
            cur_d = -1; bh = -1e9; bl = 1e9; done = False
            t_start = box_end + 1
            for idx in range(len(c)):
                if dates[idx] != cur_d:
                    cur_d = dates[idx]; bh = -1e9; bl = 1e9; done = False
                hr = hours[idx]
                if 0 <= hr <= box_end:
                    bh = max(bh, h[idx]); bl = min(bl, l[idx])
                elif t_start <= hr <= 15 and not done and bh > bl and np.isfinite(atr14[idx]):
                    ar = bh - bl
                    ar_bps = ar / c[idx] * 1e4
                    if 18.0 <= ar_bps <= 220.0 and sp_ok[idx]:
                        if c[idx] > bh:
                            sig_b[idx] = 1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = tp_b * ar; done = True
                        elif c[idx] < bl:
                            sig_b[idx] = -1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = tp_b * ar; done = True
            candidates.append((f"AsiaTrail_B{box_end}_SL{sl_b}_TP{tp_b}_TS{tr_s}_TD{tr_d}", sig_b, sl_b_arr, tp_b_arr, 14 * bars_per_hour, tr_s, tr_d, 16))

    results = []
    for sname, sig, sl_arr, tp_arr, mh, tr_s, tr_d, eod_hr in candidates:
        res = backtest_trailing_or_wide(
            ts, o, h, l, c, sp, sig, sl_arr, tp_arr, mh, split_ts,
            trail_start_r=tr_s, trail_dist_r=tr_d, eod_utc_hour=eod_hr
        )
        tr_list = res.pop("trades")
        results.append({"strategy": sname, **res, "_tr": tr_list})

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 35 and r["OOS"]["n"] >= 25]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"\n=== Round 6 Results ({name}): tested={len(results)}, PASSED(IS>0 & OOS>0)={len(passed)} ===")
    # Also separate non-AsiaBox scalpers vs AsiaBox!
    non_asia = [r for r in passed if not r["strategy"].startswith("Asia")]
    print(f"  Non-AsiaBox Scalping Strategies PASSED: {len(non_asia)}")
    for r in non_asia[:12]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(f"    [SCALP] {r['strategy']:38s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f})")

    print(f"  Top 15 Overall PASSED:")
    for r in passed[:15]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(f"    {r['strategy']:44s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},DD={oos_r['dd_r']:4.1f}R,L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})")

    if "4yr" in name:
        print(f"\n--- Year-by-Year for Top 5 on {name} ---")
        top_list = passed[:5] if passed else sorted(results, key=lambda x: x["ALL"]["exp_r"], reverse=True)[:5]
        for r in top_list:
            yrs = {}
            for t in r["_tr"]:
                y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
                yrs.setdefault(y, []).append(t[2])
            y_str = " | ".join([f"{y}:N={len(v)},E={np.mean(v):+.3f}R" for y, v in sorted(yrs.items())])
            print(f"  {r['strategy']:44s} -> {y_str}")

    for r in results:
        r.pop("_tr", None)
    return results


if __name__ == "__main__":
    diagnose_mr_windows("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00")
    diagnose_mr_windows("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00")
    diagnose_mr_windows("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00")

    r_m5 = run_round6("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", bars_per_hour=12)
    r_m15 = run_round6("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", bars_per_hour=4)
    r_dg = run_round6("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", bars_per_hour=4)

    with open(os.path.join(OUT_DIR, "round6_results.json"), "w", encoding="utf-8") as f:
        json.dump({"M5": r_m5, "M15": r_m15, "DG_4YR_M15": r_dg}, f, indent=2)
