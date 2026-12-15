# -*- coding: utf-8 -*-
"""
Round 11 (Cycle 2): 挖掘第二批黄金短线与剥头皮新因子家族 (严格使用 H1 ATR 波动率门控 + 全样本/样本外/4年跨期验证):
- Family K: 日内锚定 VWAP (00:00 UTC / 07:00 UTC 重置) 标准差带均值回归 & 顺势回踩 VWAP
- Family L: 美盘/COMEX 开盘区间突破 (NY_ORB: 09-12 / 10-12 / 11-12 UTC -> 13-19 UTC)
- Family M: 亚盘/欧盘假突破反转 (FailedBreakout Reversal)
- Family N: H1波动率门控下的高频时段均值回归 (z_vwap24 / z_bb10 / z_rsi5 + H1A>=25)
- Family O: 时段微结构漂移 + 动量过滤 (TOD 06/10 Long, 14-15 Short, 20-21 Long)
- Family P: M5/M15 VSA 放量吸收影线 & H1趋势回踩确认剥头皮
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
from mine_scalp_round4 import summarize_trades, build_h1_trend
from mine_scalp_round5 import backtest_trailing_or_wide
from mine_scalp_round7 import compute_h1_atr_bps


def compute_anchored_vwap(ts_utc, h, l, c, v, anchor_hour_utc=0):
    """计算从每日 anchor_hour_utc 重置的日内锚定 VWAP 与 VWAP 标准差 z-score (零未来函数)。"""
    n = len(c)
    tp = (h + l + c) / 3.0
    vv = np.maximum(v, 1.0)
    hours = get_hours_utc(ts_utc)
    dates = get_dates_utc(ts_utc)

    vwap = np.full(n, np.nan)
    vwap_z = np.full(n, np.nan)

    # Track session index starting each day at anchor_hour_utc
    cur_sess = -1
    cum_v = 0.0
    cum_pv = 0.0
    cum_p2v = 0.0
    bars_in_sess = 0

    for i in range(n):
        # Define session day shifted by anchor_hour_utc
        sess_id = (int(ts_utc[i]) - anchor_hour_utc * 3600) // 86400
        if sess_id != cur_sess:
            cur_sess = sess_id
            cum_v = 0.0
            cum_pv = 0.0
            cum_p2v = 0.0
            bars_in_sess = 0
        cum_v += vv[i]
        cum_pv += tp[i] * vv[i]
        cum_p2v += (tp[i] * tp[i]) * vv[i]
        bars_in_sess += 1
        if cum_v > 0 and bars_in_sess >= 4:
            mu = cum_pv / cum_v
            var = max(1e-6, cum_p2v / cum_v - mu * mu)
            sd = np.sqrt(var)
            vwap[i] = mu
            vwap_z[i] = (c[i] - mu) / max(sd, 0.25)
    return vwap, vwap_z


def run_round11(name: str, npz_path: str, split_iso: str, bars_per_hour: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)

    atr14 = compute_atr(h, l, c, 14)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    rsi5 = compute_rsi(c, 5)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)

    rng = np.maximum(h - l, 1e-9)
    body = c - o
    up_wick = h - np.maximum(o, c)
    lo_wick = np.minimum(o, c) - l
    clv = comp["clv"]
    v_ma20 = np.maximum(sma(v, 20), 1.0)
    vol_r = v / v_ma20
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)
    vol_gate25 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 25.0)
    vol_gate28 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 28.0)

    vwap0, vz0 = compute_anchored_vwap(ts, h, l, c, v, anchor_hour_utc=0)
    vwap7, vz7 = compute_anchored_vwap(ts, h, l, c, v, anchor_hour_utc=7)

    candidates = []

    # --- Family K: Session-Anchored VWAP Mean Reversion & Trend-Pullback ---
    for vname, vw, vz, w_mask in [
        ("AVWAP0_LON_NY", vwap0, vz0, (hours >= 8) & (hours <= 18)),
        ("AVWAP0_PEAK", vwap0, vz0, ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 17))),
        ("AVWAP7_NY", vwap7, vz7, (hours >= 12) & (hours <= 19)),
    ]:
        for z_thr in (1.5, 2.0, 2.5):
            for vg_name, vg in [("All", np.ones(len(c), dtype=bool)), ("VG25", vol_gate25)]:
                sig = np.zeros(len(c), dtype=np.int32)
                sig[(vz <= -z_thr) & w_mask & vg & sp_ok] = 1
                sig[(vz >= z_thr) & w_mask & vg & sp_ok] = -1
                for sl_a, tp_a, mh in [(2.5, 1.2, 6), (2.5, 1.5, 6), (2.0, 1.2, 4)]:
                    candidates.append((f"K_{vname}_{vg_name}_Z{z_thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig, sl_a * atr14, tp_a * atr14, mh, 0.0, 0.0, -1))

        # Trend pullback to Anchored VWAP (H1 uptrend + price touches below VWAP & bounces)
        sig_pb = np.zeros(len(c), dtype=np.int32)
        c_p = np.roll(c, 1); vz_p = np.roll(vz, 1)
        sig_pb[(h1_dir > 0) & (vz_p <= -0.5) & (c > vw) & (c > o) & w_mask & vol_gate25 & sp_ok] = 1
        sig_pb[(h1_dir < 0) & (vz_p >= 0.5) & (c < vw) & (c < o) & w_mask & vol_gate25 & sp_ok] = -1
        candidates.append((f"K_{vname}_TrendPullback", sig_pb, 1.5 * atr14, 2.2 * atr14, 12, 0.0, 0.0, -1))

    # --- Family L: NY / COMEX Opening Range Breakout (with H1 VolGate!) ---
    ny_boxes = [
        ("LonMid_09_12_EOD20", 9, 12, 13, 18, 20),
        ("PreUS_10_12_EOD20", 10, 12, 13, 18, 20),
        ("PreUS_11_12_EOD20", 11, 12, 13, 18, 20),
        ("USOpen_12_13_EOD20", 12, 13, 14, 19, 20),
    ]
    for bname, b_s, b_e, t_s, t_e, eod_hr in ny_boxes:
        for min_h1 in (0.0, 25.0, 28.0):
            for sl_b, tp_b in [(0.6, 1.1), (0.7, 1.2), (0.8, 1.4)]:
                sig_b = np.zeros(len(c), dtype=np.int32)
                sl_b_a = np.full(len(c), np.nan); tp_b_a = np.full(len(c), np.nan)
                cur_d = -1; bh = -1e9; bl = 1e9; done = False
                for idx in range(len(c)):
                    if dates[idx] != cur_d:
                        cur_d = dates[idx]; bh = -1e9; bl = 1e9; done = False
                    hr = hours[idx]
                    if b_s <= hr <= b_e:
                        bh = max(bh, h[idx]); bl = min(bl, l[idx])
                    elif t_s <= hr <= t_e and not done and bh > bl and np.isfinite(h1_atr_bps[idx]):
                        ar = bh - bl
                        ar_bps = ar / c[idx] * 1e4
                        if 12.0 <= ar_bps <= 220.0 and h1_atr_bps[idx] >= min_h1 and sp_ok[idx]:
                            if c[idx] > bh:
                                sig_b[idx] = 1; sl_b_a[idx] = sl_b * ar; tp_b_a[idx] = tp_b * ar; done = True
                            elif c[idx] < bl:
                                sig_b[idx] = -1; sl_b_a[idx] = sl_b * ar; tp_b_a[idx] = tp_b * ar; done = True
                candidates.append((f"L_{bname}_H1A{int(min_h1)}_SL{sl_b}_TP{tp_b}", sig_b, sl_b_a, tp_b_a, 10 * bars_per_hour, 0.0, 0.0, eod_hr))

    # --- Family M: Failed Asian Breakout Reversal (Sweep outside 00-05 box then close back inside!) ---
    for sl_b, tp_b in [(0.5, 0.9), (0.6, 1.0), (0.7, 1.2)]:
        sig_fb = np.zeros(len(c), dtype=np.int32)
        sl_fb = np.full(len(c), np.nan); tp_fb = np.full(len(c), np.nan)
        cur_d = -1; bh = -1e9; bl = 1e9; broke_up = False; broke_dn = False; done = False
        for idx in range(len(c)):
            if dates[idx] != cur_d:
                cur_d = dates[idx]; bh = -1e9; bl = 1e9; broke_up = False; broke_dn = False; done = False
            hr = hours[idx]
            if 0 <= hr <= 5:
                bh = max(bh, h[idx]); bl = min(bl, l[idx])
            elif 6 <= hr <= 14 and not done and bh > bl:
                ar = bh - bl; ar_bps = ar / c[idx] * 1e4
                if 18.0 <= ar_bps <= 220.0 and sp_ok[idx]:
                    if h[idx] > bh: broke_up = True
                    if l[idx] < bl: broke_dn = True
                    # Failed upside breakout closing back inside box
                    if broke_up and c[idx] < bh and c[idx] > bl and c[idx] < o[idx]:
                        sig_fb[idx] = -1; sl_fb[idx] = sl_b * ar; tp_fb[idx] = tp_b * ar; done = True
                    elif broke_dn and c[idx] > bl and c[idx] < bh and c[idx] > o[idx]:
                        sig_fb[idx] = 1; sl_fb[idx] = sl_b * ar; tp_fb[idx] = tp_b * ar; done = True
        candidates.append((f"M_FailedAsiaBrk_SL{sl_b}_TP{tp_b}", sig_fb, sl_fb, tp_fb, 10 * bars_per_hour, 0.0, 0.0, 16))

    # --- Family N: Volatility-Gated Mean-Reversion Scalp (z_vwap24 / z_bb10 / z_rsi5 + H1 ATR >= 25 bps) ---
    for fname, fv in [("z_vwap24", comp["z_vwap24"]), ("z_bb10", comp["z_bb10"]), ("z_rsi5", comp["z_rsi5"])]:
        for wname, wm in [
            ("LON09_11", (hours >= 9) & (hours <= 11)),
            ("NY14_16", (hours >= 14) & (hours <= 16)),
            ("PEAK0911_1416", ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))),
        ]:
            for thr in (1.8, 2.0, 2.2):
                sig_n = np.zeros(len(c), dtype=np.int32)
                sig_n[(fv >= thr) & wm & vol_gate25 & sp_ok] = 1
                sig_n[(fv <= -thr) & wm & vol_gate25 & sp_ok] = -1
                for sl_a, tp_a, mh in [(2.5, 1.5, 4), (3.0, 1.5, 4), (3.0, 1.2, 6)]:
                    candidates.append((f"N_{fname}_{wname}_VG25_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig_n, sl_a * atr14, tp_a * atr14, mh, 0.0, 0.0, -1))

    # --- Family O: Time-of-Day Microstructure Drift (06, 10, 20 Long; 14-15 Short) with H1 ATR Gate ---
    # Enter only once per hour on first bar of hour (i.e. bar closing at hour-1:45 / hour-1:55)
    hr_next = np.roll(hours, -1)
    is_hr_flip = hr_next != hours
    for use_vg in (False, True):
        vg_m = vol_gate25 if use_vg else np.ones(len(c), dtype=bool)
        sig_tod = np.zeros(len(c), dtype=np.int32)
        sig_tod[is_hr_flip & ((hr_next == 6) | (hr_next == 10) | (hr_next == 20)) & vg_m & sp_ok] = 1
        sig_tod[is_hr_flip & ((hr_next == 14) | (hr_next == 15)) & vg_m & sp_ok] = -1
        for sl_a, tp_a, mh in [(2.0, 1.5, bars_per_hour), (2.5, 2.0, 2 * bars_per_hour)]:
            candidates.append((f"O_TOD_Drift_{'VG25' if use_vg else 'All'}_SL{sl_a}_TP{tp_a}_H{mh}", sig_tod, sl_a * atr14, tp_a * atr14, mh, 0.0, 0.0, -1))

    # --- Family P: VSA Stopping Volume Absorption + H1 Trend Pullback ---
    hh20 = np.roll(rolling_max(h, 20), 1); ll20 = np.roll(rolling_min(l, 20), 1)
    sig_vsa = np.zeros(len(c), dtype=np.int32)
    # High volume + rejection wick at 20-bar low/high
    sig_vsa[(l <= ll20) & (vol_r >= 1.6) & (lo_wick >= 0.45 * rng) & (clv > 0.0) & ((hours >= 7) & (hours <= 19)) & vol_gate25 & sp_ok] = 1
    sig_vsa[(h >= hh20) & (vol_r >= 1.6) & (up_wick >= 0.45 * rng) & (clv < 0.0) & ((hours >= 7) & (hours <= 19)) & vol_gate25 & sp_ok] = -1
    candidates.append(("P_VSA_Absorption20_SL1.8_TP1.5", sig_vsa, 1.8 * atr14, 1.5 * atr14, 8, 0.0, 0.0, -1))
    candidates.append(("P_VSA_Absorption20_SL2.0_TP1.2", sig_vsa, 2.0 * atr14, 1.2 * atr14, 6, 0.0, 0.0, -1))

    # H1-Trend Pullback to EMA20 with RSI5 turn
    rsi5_p = np.roll(rsi5, 1)
    sig_tpb = np.zeros(len(c), dtype=np.int32)
    sig_tpb[(h1_dir > 0) & (ema20 > ema50) & (rsi5_p < 30) & (rsi5 > rsi5_p) & (c > o) & ((hours >= 7) & (hours <= 19)) & vol_gate25 & sp_ok] = 1
    sig_tpb[(h1_dir < 0) & (ema20 < ema50) & (rsi5_p > 70) & (rsi5 < rsi5_p) & (c < o) & ((hours >= 7) & (hours <= 19)) & vol_gate25 & sp_ok] = -1
    candidates.append(("P_H1_EMA_RSI5_Pullback_SL1.5_TP2.0", sig_tpb, 1.5 * atr14, 2.0 * atr14, 12, 0.0, 0.0, -1))
    candidates.append(("P_H1_EMA_RSI5_Pullback_SL1.8_TP1.5", sig_tpb, 1.8 * atr14, 1.5 * atr14, 10, 0.0, 0.0, -1))

    results = []
    for sname, sig, sl_a, tp_a, mh, tr_s, tr_d, eod_hr in candidates:
        res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, sl_a, tp_a, mh, split_ts, trail_start_r=tr_s, trail_dist_r=tr_d, eod_utc_hour=eod_hr)
        tr_list = res.pop("trades")
        results.append({"strategy": sname, **res, "_tr": tr_list})

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 35 and r["OOS"]["n"] >= 25]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"\n=== Round 11 ({name}): tested={len(results)}, PASSED(IS>0 & OOS>0)={len(passed)} ===")
    for r in passed[:20]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(
            f"  {r['strategy']:44s} | "
            f"IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | "
            f"OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},DD={oos_r['dd_r']:4.1f}R,L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})"
        )
    if "4yr" in name and passed:
        print("  --- Year-by-Year for Top 6 on 4yr DG ---")
        for r in passed[:6]:
            yrs = {}
            for t in r["_tr"]:
                y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
                yrs.setdefault(y, []).append(t[2])
            y_str = " | ".join([f"{y}:N={len(v)},E={np.mean(v):+.3f}R" for y, v in sorted(yrs.items())])
            print(f"    {r['strategy']:44s} -> {y_str}")
    for r in results:
        r.pop("_tr", None)
    return results


if __name__ == "__main__":
    r_m5 = run_round11("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", 12)
    r_m15 = run_round11("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", 4)
    r_dg = run_round11("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", 4)

    with open(os.path.join(OUT_DIR, "round11_results.json"), "w", encoding="utf-8") as f:
        json.dump({"M5": r_m5, "M15": r_m15, "DG_4YR_M15": r_dg}, f, indent=2)
