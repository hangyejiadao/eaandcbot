# -*- coding: utf-8 -*-
"""
Round 5: 突破右尾追踪(不设固定封顶TP) + 宽止损短持仓时段均值回归 + 多时段ORB/前日高低点 + 亚盘突破逐年稳定性挖掘。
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
    compute_atr, compute_rsi
)
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round3 import build_composite_alpha
from mine_scalp_round4 import summarize_trades, backtest_flexible, build_h1_trend


def get_years_utc(ts_utc: np.ndarray) -> np.ndarray:
    return np.array([datetime.fromtimestamp(int(t), tz=timezone.utc).year for t in ts_utc], dtype=np.int32)


def backtest_trailing_or_wide(
    ts_utc, o, h, l, c, sp,
    signals,
    sl_dist_arr,
    tp_dist_arr,      # pass 999.0*atr for uncapped trailing
    max_hold: int,
    split_ts: int,
    comm_bps_rt: float = 0.70,
    slip_bps_rt: float = 0.25,
    trail_start_r: float = 1.0,
    trail_dist_r: float = 1.0,
    eod_utc_hour: int = -1,
    cooldown_bars: int = 1,
    cost_mult: float = 1.0,
):
    n = len(c)
    hours = get_hours_utc(ts_utc)
    trades = []
    i = 50
    while i < n - 2:
        sig = int(signals[i])
        sl_dist = float(sl_dist_arr[i])
        tp_dist = float(tp_dist_arr[i])
        if sig == 0 or not np.isfinite(sl_dist) or sl_dist <= 0.10:
            i += 1
            continue

        entry_idx = i + 1
        entry_p = float(o[entry_idx])
        spread_usd = max(float(sp[entry_idx]), 0.12)
        notional_cost = entry_p * (comm_bps_rt + slip_bps_rt) / 1e4
        cost_usd = (spread_usd + notional_cost) * cost_mult

        sl_p = entry_p - sig * sl_dist
        tp_p = entry_p + sig * tp_dist
        best_p = entry_p
        exit_idx = min(entry_idx + max_hold - 1, n - 1)
        gross_usd = 0.0
        reason = "TIME"

        for j in range(entry_idx, min(entry_idx + max_hold, n)):
            if sig > 0:
                if l[j] <= sl_p:
                    gross_usd = sl_p - entry_p; exit_idx = j; reason = "SL"; break
                if h[j] >= tp_p:
                    gross_usd = tp_p - entry_p; exit_idx = j; reason = "TP"; break
                best_p = max(best_p, h[j])
                if trail_dist_r > 0 and (best_p - entry_p) >= trail_start_r * sl_dist:
                    sl_p = max(sl_p, best_p - trail_dist_r * sl_dist)
            else:
                if h[j] >= sl_p:
                    gross_usd = entry_p - sl_p; exit_idx = j; reason = "SL"; break
                if l[j] <= tp_p:
                    gross_usd = entry_p - tp_p; exit_idx = j; reason = "TP"; break
                best_p = min(best_p, l[j])
                if trail_dist_r > 0 and (entry_p - best_p) >= trail_start_r * sl_dist:
                    sl_p = min(sl_p, best_p + trail_dist_r * sl_dist)

            if eod_utc_hour >= 0 and hours[j] >= eod_utc_hour:
                gross_usd = (c[j] - entry_p) * sig
                exit_idx = j; reason = "EOD"; break
        else:
            gross_usd = (c[exit_idx] - entry_p) * sig

        net_usd = gross_usd - cost_usd
        net_r = net_usd / sl_dist
        net_bps = net_usd / entry_p * 1e4
        trades.append((int(ts_utc[entry_idx]), sig, net_r, net_bps, net_usd, reason))
        i = exit_idx + max(1, cooldown_bars)

    is_t = [x for x in trades if x[0] < split_ts]
    oos_t = [x for x in trades if x[0] >= split_ts]
    return {"ALL": summarize_trades(trades), "IS": summarize_trades(is_t), "OOS": summarize_trades(oos_t), "trades": trades}


def run_round5(name: str, npz_path: str, split_iso: str, bars_per_hour: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)

    atr14 = compute_atr(h, l, c, 14)
    atr20 = compute_atr(h, l, c, 20)
    atr5 = compute_atr(h, l, c, 5)
    ema10 = ema(c, 10)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    ema100 = ema(c, 100)
    ma20 = sma(c, 20); std20 = rolling_std(c, 20)
    rsi5 = compute_rsi(c, 5)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    mr = comp["mr_score"]
    clv = comp["clv"]
    rng = np.maximum(h - l, 1e-9)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)

    hh12 = rolling_max(h, 12); ll12 = rolling_min(l, 12)
    hh20 = rolling_max(h, 20); ll20 = rolling_min(l, 20)
    hh40 = rolling_max(h, 40); ll40 = rolling_min(l, 40)
    hh12_p = np.roll(hh12, 1); ll12_p = np.roll(ll12, 1)
    hh20_p = np.roll(hh20, 1); ll20_p = np.roll(ll20, 1)
    hh40_p = np.roll(hh40, 1); ll40_p = np.roll(ll40, 1)

    candidates = []

    # --- Family G: Multi-Session Opening Range Breakouts (Asia Box, London Box, NY Pre-Open Box) ---
    # G1: London Pre-Open Box (04-06 UTC) -> 07-11 UTC
    # G2: NY Pre-Open Box (09-12 UTC) -> 13-17 UTC
    # G3: Asia Box (00-06 UTC) -> 07-15 UTC (baseline + compression/trend/clv filters)
    box_configs = [
        ("AsiaBox_00_06", 0, 6, 7, 15, 17),
        ("AsiaBox_00_06_EOD16", 0, 6, 7, 15, 16),
        ("AsiaBox_00_05_EOD16", 0, 5, 6, 15, 16),
        ("LonPre_04_06_EOD15", 4, 6, 7, 12, 15),
        ("NYPre_09_12_EOD20", 9, 12, 13, 17, 20),
        ("NYPre_10_12_EOD20", 10, 12, 13, 17, 20),
    ]
    for bname, b_start, b_end, t_start, t_end, eod_hr in box_configs:
        for sl_b, tp_b in [(0.6, 1.0), (0.6, 1.2), (0.6, 1.5), (0.8, 1.5)]:
            sig_b = np.zeros(len(c), dtype=np.int32)
            sl_b_arr = np.full(len(c), np.nan)
            tp_b_arr = np.full(len(c), np.nan)
            cur_d = -1; bh = -1e9; bl = 1e9; done = False
            for idx in range(len(c)):
                if dates[idx] != cur_d:
                    cur_d = dates[idx]; bh = -1e9; bl = 1e9; done = False
                hr = hours[idx]
                if b_start <= hr <= b_end:
                    bh = max(bh, h[idx]); bl = min(bl, l[idx])
                elif t_start <= hr <= t_end and not done and bh > bl and np.isfinite(atr14[idx]):
                    ar = bh - bl
                    ar_bps = ar / c[idx] * 1e4
                    if 15.0 <= ar_bps <= 250.0 and sp_ok[idx]:
                        if c[idx] > bh:
                            sig_b[idx] = 1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = tp_b * ar; done = True
                        elif c[idx] < bl:
                            sig_b[idx] = -1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = tp_b * ar; done = True
            candidates.append((f"G_{bname}_SL{sl_b}_TP{tp_b}", sig_b, sl_b_arr, tp_b_arr, 14 * bars_per_hour, 0.0, 0.0, eod_hr))

    # G4: AsiaBox with Trailing Stop / Uncapped TP + EOD
    for sl_b, tr_s, tr_d in [(0.6, 0.8, 0.8), (0.6, 1.0, 0.8), (0.7, 1.0, 0.7)]:
        sig_b = np.zeros(len(c), dtype=np.int32)
        sl_b_arr = np.full(len(c), np.nan)
        tp_b_arr = np.full(len(c), np.nan)
        cur_d = -1; bh = -1e9; bl = 1e9; done = False
        for idx in range(len(c)):
            if dates[idx] != cur_d:
                cur_d = dates[idx]; bh = -1e9; bl = 1e9; done = False
            hr = hours[idx]
            if 0 <= hr <= 6:
                bh = max(bh, h[idx]); bl = min(bl, l[idx])
            elif 7 <= hr <= 15 and not done and bh > bl and np.isfinite(atr14[idx]):
                ar = bh - bl
                ar_bps = ar / c[idx] * 1e4
                if 15.0 <= ar_bps <= 250.0 and sp_ok[idx]:
                    if c[idx] > bh:
                        sig_b[idx] = 1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = 4.0 * ar; done = True
                    elif c[idx] < bl:
                        sig_b[idx] = -1; sl_b_arr[idx] = sl_b * ar; tp_b_arr[idx] = 4.0 * ar; done = True
        candidates.append((f"G_AsiaBoxTrail_SL{sl_b}_TS{tr_s}_TD{tr_d}", sig_b, sl_b_arr, tp_b_arr, 14 * bars_per_hour, tr_s, tr_d, 17))

    # --- Family G5: Previous Day High/Low (PDH/PDL) Breakout vs Sweep ---
    prev_day_h = np.full(len(c), np.nan); prev_day_l = np.full(len(c), np.nan)
    cur_d = -1; dh = -1e9; dl = 1e9; pdh = np.nan; pdl = np.nan
    for idx in range(len(c)):
        if dates[idx] != cur_d:
            if cur_d != -1 and dh > dl:
                pdh = dh; pdl = dl
            cur_d = dates[idx]; dh = h[idx]; dl = l[idx]
        else:
            dh = max(dh, h[idx]); dl = min(dl, l[idx])
        prev_day_h[idx] = pdh; prev_day_l[idx] = pdl

    c_prev = np.roll(c, 1); c_prev[0] = c[0]
    sig_pd_brk = np.zeros(len(c), dtype=np.int32)
    sig_pd_brk[(c > prev_day_h) & (c_prev <= prev_day_h) & ((hours >= 7) & (hours <= 16)) & sp_ok] = 1
    sig_pd_brk[(c < prev_day_l) & (c_prev >= prev_day_l) & ((hours >= 7) & (hours <= 16)) & sp_ok] = -1
    candidates.append(("G5_PDH_PDL_Breakout", sig_pd_brk, 1.5 * atr14, 3.0 * atr14, 24, 1.0, 1.0, 19))

    sig_pd_fade = np.zeros(len(c), dtype=np.int32)
    sig_pd_fade[(h > prev_day_h) & (c < prev_day_h) & (clv < -0.2) & ((hours >= 7) & (hours <= 18)) & sp_ok] = -1
    sig_pd_fade[(l < prev_day_l) & (c > prev_day_l) & (clv > 0.2) & ((hours >= 7) & (hours <= 18)) & sp_ok] = 1
    candidates.append(("G5_PDH_PDL_SweepFade", sig_pd_fade, 1.5 * atr14, 2.0 * atr14, 16, 0.0, 0.0, -1))

    # --- Family H: Uncapped-TP Trailing-Stop Breakout (Donchian / Keltner / Momentum) ---
    for look_name, hhp, llp in [("Donch20", hh20_p, ll20_p), ("Donch40", hh40_p, ll40_p)]:
        for use_h1 in (False, True):
            sig_t = np.zeros(len(c), dtype=np.int32)
            sig_t[(c > hhp) & (c_prev <= hhp) & (not use_h1 or (h1_dir > 0)) & ((hours >= 7) & (hours <= 16)) & sp_ok] = 1
            sig_t[(c < llp) & (c_prev >= llp) & (not use_h1 or (h1_dir < 0)) & ((hours >= 7) & (hours <= 16)) & sp_ok] = -1
            for sl_a, tr_s, tr_d in [(1.5, 1.0, 1.0), (2.0, 1.2, 1.0), (2.0, 1.5, 1.2)]:
                candidates.append((f"H_{look_name}{'_H1' if use_h1 else ''}_SL{sl_a}_TS{tr_s}_TD{tr_d}", sig_t, sl_a * atr14, 10.0 * atr14, 48, tr_s, tr_d, -1))

    # Keltner Channel Breakout (C > EMA20 + 1.5*ATR14) with Trailing Stop
    sig_kc = np.zeros(len(c), dtype=np.int32)
    kc_u = ema20 + 1.5 * atr14; kc_l = ema20 - 1.5 * atr14
    kc_u_p = np.roll(kc_u, 1); kc_l_p = np.roll(kc_l, 1)
    sig_kc[(c > kc_u) & (c_prev <= kc_u_p) & (h1_dir > 0) & ((hours >= 7) & (hours <= 16)) & sp_ok] = 1
    sig_kc[(c < kc_l) & (c_prev >= kc_l_p) & (h1_dir < 0) & ((hours >= 7) & (hours <= 16)) & sp_ok] = -1
    candidates.append(("H_Keltner1.5_H1_Trail", sig_kc, 1.8 * atr14, 10.0 * atr14, 48, 1.2, 1.0, -1))

    # --- Family I: Wide-SL Quick-Exit Session Mean Reversion (avoid getting wicked out on 1.5 ATR!) ---
    for wname, wm in [
        ("LON(08-11)", (hours >= 8) & (hours <= 11)),
        ("LON_LATE(08-20)", (hours >= 8) & (hours <= 20)),
        ("PEAK(09-11,19-21)", ((hours >= 9) & (hours <= 11)) | ((hours >= 19) & (hours <= 21))),
        ("LATE(19-21)", (hours >= 19) & (hours <= 21)),
    ]:
        for thr in (1.3, 1.6, 1.9):
            sig_mr = np.zeros(len(c), dtype=np.int32)
            sig_mr[(mr >= thr) & wm & sp_ok] = 1
            sig_mr[(mr <= -thr) & wm & sp_ok] = -1
            for sl_a, mh in [(2.5, 4), (3.0, 6), (3.0, 8)]:
                candidates.append((f"I_WideMR_{wname}_T{thr}_SL{sl_a}_H{mh}", sig_mr, sl_a * atr14, 2.0 * atr14, mh, 0.0, 0.0, -1))

    # --- Family J: Time-of-Day + Micro-Confirmation (06, 10, 20-21 Long / 14-15 Short) ---
    sig_tod = np.zeros(len(c), dtype=np.int32)
    # Enter only when minute==0 (start of hour, i.e., bar just before hour flip)
    hr_next = np.roll(hours, -1)
    is_hour_end = (hr_next != hours)
    sig_tod[is_hour_end & ((hr_next == 6) | (hr_next == 10) | (hr_next == 21)) & sp_ok] = 1
    sig_tod[is_hour_end & ((hr_next == 14) | (hr_next == 15)) & sp_ok] = -1
    candidates.append(("J_TOD_HourFlip_SL1.8_H4", sig_tod, 1.8 * atr14, 2.5 * atr14, bars_per_hour, 0.0, 0.0, -1))

    results = []
    best_dg_records = []
    for sname, sig, sl_arr, tp_arr, mh, tr_s, tr_d, eod_hr in candidates:
        res = backtest_trailing_or_wide(
            ts, o, h, l, c, sp, sig, sl_arr, tp_arr, mh, split_ts,
            trail_start_r=tr_s, trail_dist_r=tr_d, eod_utc_hour=eod_hr
        )
        tr_list = res.pop("trades")
        results.append({"strategy": sname, **res})
        if res["IS"]["exp_r"] > 0 and res["OOS"]["exp_r"] > 0:
            best_dg_records.append((sname, res, tr_list))

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 35 and r["OOS"]["n"] >= 25]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"\n=== Round 5 Results ({name}): tested={len(results)}, PASSED(IS>0 & OOS>0)={len(passed)} ===")
    for r in passed[:20]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(
            f"  {r['strategy']:38s} | "
            f"IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | "
            f"OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},DD={oos_r['dd_r']:4.1f}R,L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})"
        )
    if not passed:
        results.sort(key=lambda r: r["ALL"]["exp_r"], reverse=True)
        print("  None passed all gates; Top 10 by ALL exp_r:")
        for r in results[:10]:
            is_r, oos_r = r["IS"], r["OOS"]
            print(f"  {r['strategy']:38s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R)")

    # If DG 4yr, print year-by-year for top 3 strategies by ALL exp_r!
    if "4yr" in name:
        print(f"\n--- Year-by-Year Breakdown on {name} (Top 5 by ALL exp_r) ---")
        # Re-run top 5 to inspect yearly
        top5_names = [r["strategy"] for r in sorted(results, key=lambda x: x["ALL"]["exp_r"], reverse=True)[:5]]
        for sname, sig, sl_arr, tp_arr, mh, tr_s, tr_d, eod_hr in candidates:
            if sname in top5_names:
                r = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, sl_arr, tp_arr, mh, split_ts, trail_start_r=tr_s, trail_dist_r=tr_d, eod_utc_hour=eod_hr)
                tr_list = r["trades"]
                yrs = {}
                for t in tr_list:
                    y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
                    yrs.setdefault(y, []).append(t[2])
                y_str = " | ".join([f"{y}:N={len(v)},E={np.mean(v):+.3f}R" for y, v in sorted(yrs.items())])
                print(f"  {sname:35s} -> {y_str}")
    return results


if __name__ == "__main__":
    r_m5 = run_round5("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", bars_per_hour=12)
    r_m15 = run_round5("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", bars_per_hour=4)
    r_dg = run_round5("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", bars_per_hour=4)

    with open(os.path.join(OUT_DIR, "round5_results.json"), "w", encoding="utf-8") as f:
        json.dump({"M5": r_m5, "M15": r_m15, "DG_4YR_M15": r_dg}, f, indent=2)
