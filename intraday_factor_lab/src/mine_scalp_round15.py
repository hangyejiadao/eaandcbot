# -*- coding: utf-8 -*-
"""
Round 15 (Cycle 3): 挖掘第 3 批黄金短线因子家族 — 跨 2026 MT5 (M5/M15/M30) 与 2022-2026 四年 M15/M30:
- Family U: 突破回踩确认 (Breakout-Pullback-Retest) + H1 趋势与波动率门控
- Family V: 跨时段动量延续/反转 (AsiaRet->London, LonRet->NY, DayOpenDrift) + H1 VolGate
- Family W: M30 (由 M15 严格重采样) 顺 H1 趋势 RSI/BB 回调 & Keltner 突破
- Family X: 时段微结构漂移 + K线确认 (TOD 06/10/20-21 Long, 14-15 Short + VolGate)
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"

from mine_scalp_round1 import ema, sma, rolling_std, rolling_max, rolling_min, compute_atr, compute_rsi
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round3 import build_composite_alpha
from mine_scalp_round4 import build_h1_trend
from mine_scalp_round5 import backtest_trailing_or_wide
from mine_scalp_round7 import compute_h1_atr_bps


def resample_to_m30(ts_utc, o, h, l, c, v, sp):
    """严格按 30 分钟整点边界重采样 M15 -> M30 (无未来函数)。"""
    b30 = ts_utc // 1800
    n = len(c)
    out_ts, out_o, out_h, out_l, out_c, out_v, out_sp = [], [], [], [], [], [], []
    cur = b30[0]
    bo, bh, bl, bc, bv, bsp = o[0], h[0], l[0], c[0], v[0], sp[0]
    cnt = 1
    for i in range(1, n):
        if b30[i] != cur:
            if cnt == 2:
                out_ts.append(int(cur * 1800))
                out_o.append(bo); out_h.append(bh); out_l.append(bl); out_c.append(bc); out_v.append(bv); out_sp.append(bsp)
            cur = b30[i]
            bo, bh, bl, bc, bv, bsp = o[i], h[i], l[i], c[i], v[i], sp[i]
            cnt = 1
        else:
            bh = max(bh, h[i]); bl = min(bl, l[i]); bc = c[i]; bv += v[i]; bsp = max(bsp, sp[i])
            cnt += 1
    return (
        np.array(out_ts, dtype=np.int64),
        np.array(out_o, dtype=np.float64),
        np.array(out_h, dtype=np.float64),
        np.array(out_l, dtype=np.float64),
        np.array(out_c, dtype=np.float64),
        np.array(out_v, dtype=np.float64),
        np.array(out_sp, dtype=np.float64),
    )


def run_round15_on(name: str, ts, o, h, l, c, v, sp, split_iso: str, bars_per_hour: int):
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)

    atr14 = compute_atr(h, l, c, 14)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    rsi5 = compute_rsi(c, 5)
    rsi7 = compute_rsi(c, 7)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    clv = comp["clv"]
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)
    vg25 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 25.0)
    vg28 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 28.0)

    candidates = []

    # --- Family U: Breakout-Pullback-Retest ---
    hh20 = np.roll(rolling_max(h, 20), 1); ll20 = np.roll(rolling_min(l, 20), 1)
    broke_up_recent = np.zeros(len(c), dtype=bool)
    broke_dn_recent = np.zeros(len(c), dtype=bool)
    for k in range(1, 5):
        broke_up_recent |= (np.roll(c, k) > np.roll(hh20, k))
        broke_dn_recent |= (np.roll(c, k) < np.roll(ll20, k))
    sig_u = np.zeros(len(c), dtype=np.int32)
    # Retest near hh20/ll20 after recent breakout + confirm candle in H1 direction
    sig_u[broke_up_recent & (l <= hh20 + 0.35 * atr14) & (c > hh20) & (c > o) & (h1_dir > 0) & ((hours >= 7) & (hours <= 17)) & vg25 & sp_ok] = 1
    sig_u[broke_dn_recent & (h >= ll20 - 0.35 * atr14) & (c < ll20) & (c < o) & (h1_dir < 0) & ((hours >= 7) & (hours <= 17)) & vg25 & sp_ok] = -1
    candidates.append(("U_BrkRetest20_H1_SL1.5_TP2.0", sig_u, 1.5 * atr14, 2.0 * atr14, 12, -1))
    candidates.append(("U_BrkRetest20_H1_SL1.8_TP1.5", sig_u, 1.8 * atr14, 1.5 * atr14, 10, -1))

    # --- Family V: Session-to-Session Momentum & DayOpenDrift (with H1 ATR VolGate!) ---
    # V1: Asia Session (00-06 UTC) return > thr_bps -> trade London (07:00-15:00 UTC)
    for min_ret_bps in (15.0, 25.0, 35.0):
        for vg_n, vg in [("All", np.ones(len(c), dtype=bool)), ("VG25", vg25), ("VG28", vg28)]:
            for sl_a, tp_a, eod_hr in [(1.5, 2.0, 16), (2.0, 2.5, 16), (2.0, 2.0, 15)]:
                sig_v = np.zeros(len(c), dtype=np.int32)
                cur_d = -1; day_o = np.nan; asia_c = np.nan; traded = False
                for idx in range(len(c)):
                    if dates[idx] != cur_d:
                        cur_d = dates[idx]; day_o = o[idx]; asia_c = np.nan; traded = False
                    hr = hours[idx]
                    if 0 <= hr <= 6:
                        asia_c = c[idx]
                    elif hr == 7 and not traded and np.isfinite(asia_c) and day_o > 0 and vg[idx] and sp_ok[idx]:
                        ret_bps = (asia_c - day_o) / day_o * 1e4
                        if ret_bps >= min_ret_bps:
                            sig_v[idx] = 1; traded = True
                        elif ret_bps <= -min_ret_bps:
                            sig_v[idx] = -1; traded = True
                candidates.append((f"V_AsiaMom_{vg_n}_R{int(min_ret_bps)}_SL{sl_a}_TP{tp_a}_E{eod_hr}", sig_v, sl_a * atr14, tp_a * atr14, 12 * bars_per_hour, eod_hr))

    # V2: London Morning (07-11 UTC) return -> NY Afternoon (12-18 UTC) Cont OR Fade
    for mode in ("Cont", "Fade"):
        for min_ret_bps in (20.0, 35.0):
            sig_v2 = np.zeros(len(c), dtype=np.int32)
            cur_d = -1; lon_o = np.nan; lon_c = np.nan; traded = False
            for idx in range(len(c)):
                if dates[idx] != cur_d:
                    cur_d = dates[idx]; lon_o = np.nan; lon_c = np.nan; traded = False
                hr = hours[idx]
                if 7 <= hr <= 11:
                    if np.isnan(lon_o): lon_o = o[idx]
                    lon_c = c[idx]
                elif hr == 12 and not traded and np.isfinite(lon_o) and np.isfinite(lon_c) and vg25[idx] and sp_ok[idx]:
                    ret_bps = (lon_c - lon_o) / lon_o * 1e4
                    sgn = 1 if mode == "Cont" else -1
                    if ret_bps >= min_ret_bps:
                        sig_v2[idx] = sgn; traded = True
                    elif ret_bps <= -min_ret_bps:
                        sig_v2[idx] = -sgn; traded = True
            candidates.append((f"V_LonToNY_{mode}_R{int(min_ret_bps)}_SL1.8_TP2.0", sig_v2, 1.8 * atr14, 2.0 * atr14, 8 * bars_per_hour, 19))

    # --- Family W: H1-Trend Aligned Pullback (RSI5 / BB10 / VWAP24) across timeframes ---
    w_peak = ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))
    w_liq = (hours >= 8) & (hours <= 17)
    for wname, wm in [("PEAK", w_peak), ("LIQ", w_liq)]:
        for fname, fv in [("z_rsi5", comp["z_rsi5"]), ("z_bb10", comp["z_bb10"]), ("z_vwap24", comp["z_vwap24"])]:
            for thr in (1.5, 1.7, 2.0):
                for vg_n, vg in [("VG25", vg25), ("VG28", vg28)]:
                    sig_w = np.zeros(len(c), dtype=np.int32)
                    sig_w[(h1_dir > 0) & (fv >= thr) & wm & vg & sp_ok] = 1
                    sig_w[(h1_dir < 0) & (fv <= -thr) & wm & vg & sp_ok] = -1
                    for sl_a, tp_a, mh in [(2.5, 1.5, 6), (2.5, 1.5, 4), (3.0, 1.5, 6)]:
                        candidates.append((f"W_H1Dir_{fname}_{wname}_{vg_n}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig_w, sl_a * atr14, tp_a * atr14, mh, -1))

    # --- Family X: TOD Micro-Drift (06, 10, 20-21 Long / 14-15 Short) with H1 VolGate & Micro Confirmation ---
    hr_next = np.roll(hours, -1)
    is_hr_end = hr_next != hours
    for use_vg in (False, True):
        vg_m = vg25 if use_vg else np.ones(len(c), dtype=bool)
        # X1: 15:00 UTC Short + 06:00/10:00/20:00 Long (1h or 2h hold)
        sig_x = np.zeros(len(c), dtype=np.int32)
        sig_x[is_hr_end & ((hr_next == 6) | (hr_next == 10) | (hr_next == 20)) & vg_m & sp_ok] = 1
        sig_x[is_hr_end & (hr_next == 15) & vg_m & sp_ok] = -1
        for sl_a, tp_a, mh in [(2.0, 1.5, bars_per_hour), (2.5, 2.0, 2 * bars_per_hour)]:
            candidates.append((f"X_TOD_{'VG25' if use_vg else 'All'}_SL{sl_a}_TP{tp_a}_H{mh}", sig_x, sl_a * atr14, tp_a * atr14, mh, -1))

        # X2: TOD + H1 Trend filter!
        sig_xh = np.zeros(len(c), dtype=np.int32)
        sig_xh[is_hr_end & ((hr_next == 6) | (hr_next == 10) | (hr_next == 20)) & (h1_dir >= 0) & vg_m & sp_ok] = 1
        sig_xh[is_hr_end & (hr_next == 15) & (h1_dir <= 0) & vg_m & sp_ok] = -1
        candidates.append((f"X_TOD_H1Dir_{'VG25' if use_vg else 'All'}_SL2.0_TP1.5_H{bars_per_hour}", sig_xh, 2.0 * atr14, 1.5 * atr14, bars_per_hour, -1))

    results = []
    for sname, sig, sl_a, tp_a, mh, eod_hr in candidates:
        res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, sl_a, tp_a, mh, split_ts, trail_start_r=0.0, trail_dist_r=0.0, eod_utc_hour=eod_hr)
        tr_list = res.pop("trades")
        results.append({"strategy": sname, **res, "_tr": tr_list})

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 35 and r["OOS"]["n"] >= 25]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"\n=== Round 15 ({name}): tested={len(results)}, PASSED(IS>0 & OOS>0)={len(passed)} ===")
    for r in passed[:15]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(f"  {r['strategy']:52s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})")

    if "4yr" in name and passed:
        print("  --- Year-by-Year (Top 6 on 4yr DG) ---")
        for r in passed[:6]:
            yrs = {}
            for t in r["_tr"]:
                y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
                yrs.setdefault(y, []).append(t[2])
            y_str = " | ".join([f"{y}:N={len(v)},E={np.mean(v):+.3f}R" for y, v in sorted(yrs.items())])
            print(f"    {r['strategy']:52s} -> {y_str}")
    for r in results:
        r.pop("_tr", None)
    return results


if __name__ == "__main__":
    d15 = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    ddg = np.load(os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"))

    # Resample to M30
    ts30_26, o30_26, h30_26, l30_26, c30_26, v30_26, sp30_26 = resample_to_m30(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"])
    ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, v30_dg, sp30_dg = resample_to_m30(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"])

    r_m15 = run_round15_on("MT5 M15 (2026)", d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"], "2026-08-01T00:00:00", 4)
    r_m30 = run_round15_on("MT5 M30 (2026)", ts30_26, o30_26, h30_26, l30_26, c30_26, v30_26, sp30_26, "2026-08-01T00:00:00", 2)
    r_dg15 = run_round15_on("DG 4yr M15 (2022-2026)", ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"], "2025-07-01T00:00:00", 4)
    r_dg30 = run_round15_on("DG 4yr M30 (2022-2026)", ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, v30_dg, sp30_dg, "2025-07-01T00:00:00", 2)

    with open(os.path.join(OUT_DIR, "round15_results.json"), "w", encoding="utf-8") as f:
        json.dump({"M15": r_m15, "M30": r_m30, "DG_M15": r_dg15, "DG_M30": r_dg30}, f, indent=2)
