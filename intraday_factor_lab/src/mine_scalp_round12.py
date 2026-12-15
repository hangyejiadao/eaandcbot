# -*- coding: utf-8 -*-
"""
Round 12 (Cycle 2):
1) 对 Round 11 胜出的均值回归剥头皮因子 (z_vwap24, z_bb10, z_rsi5, AVWAP) 执行严格审计:
   - 1.0x / 1.5x / 2.0x 成本压测
   - Top-5 极值单剔除检验
   - M1 逐分钟盘内路径校验
   - 2022-2026 4年跨期与双月 Walk-Forward
   - 与 GoldAsianBreakoutBot 的日收益相关性检验
2) 挖掘新假设:
   - Q: 趋势过滤非对称均值回归 (H1趋势对齐 + 宽SL短TP均值回归几何!)
   - R: M5 周期 H1趋势对齐 + 波动率门控回踩剥头皮 (SL=2.5, TP=1.2-1.5, H=4..8)
   - S: 盘中6根窄幅压缩后顺H1趋势突破 (M5/M15)
   - T: 精选双因子/三因子高阈值均值回归组合 (0.5*z_vwap24 + 0.5*z_rsi5, VG25, T>=1.9)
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
from mine_scalp_round8 import build_asiabox_signals, backtest_exact, backtest_with_m1_resolution, summarize_r, audit_strategy
from mine_scalp_round11 import compute_anchored_vwap


def audit_round11_winners():
    m15_path = os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz")
    m5_path = os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz")
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")
    dg_path = os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz")

    d = np.load(m15_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)
    vg25 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 25.0)
    vwap0, vz0 = compute_anchored_vwap(ts, h, l, c, v, anchor_hour_utc=0)

    # AsiaBox benchmark trades for correlation
    sig_ab, sl_ab, tp_ab = build_asiabox_signals(ts, o, h, l, c, sp, box_end=5, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.15)
    tr_ab = backtest_exact(ts, o, h, l, c, sp, sig_ab, sl_ab, tp_ab, 56, eod_hr=16)
    ab_daily = {}
    for t in tr_ab: ab_daily[t[0] // 86400] = ab_daily.get(t[0] // 86400, 0.0) + t[3]

    winners = []
    # 1. z_vwap24 PEAK (09-11 & 14-16), T=2.0, SL=3.0, TP=1.5, H=4
    s1 = np.zeros(len(c), dtype=np.int32)
    w_peak = ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))
    s1[(comp["z_vwap24"] >= 2.0) & w_peak & vg25 & sp_ok] = 1
    s1[(comp["z_vwap24"] <= -2.0) & w_peak & vg25 & sp_ok] = -1
    winners.append(("M15_zVWAP24_PEAK_VG25_T2.0_SL3.0_TP1.5_H4", s1, 3.0 * atr14, 1.5 * atr14, 4))

    # 2. z_vwap24 LON (09-11), T=2.0, SL=3.0, TP=1.2, H=6
    s2 = np.zeros(len(c), dtype=np.int32)
    w_lon = (hours >= 9) & (hours <= 11)
    s2[(comp["z_vwap24"] >= 2.0) & w_lon & vg25 & sp_ok] = 1
    s2[(comp["z_vwap24"] <= -2.0) & w_lon & vg25 & sp_ok] = -1
    winners.append(("M15_zVWAP24_LON0911_VG25_T2.0_SL3.0_TP1.2_H6", s2, 3.0 * atr14, 1.2 * atr14, 6))

    # 3. z_bb10 NY (14-16), T=2.0, SL=2.5, TP=1.5, H=4
    s3 = np.zeros(len(c), dtype=np.int32)
    w_ny = (hours >= 14) & (hours <= 16)
    s3[(comp["z_bb10"] >= 2.0) & w_ny & vg25 & sp_ok] = 1
    s3[(comp["z_bb10"] <= -2.0) & w_ny & vg25 & sp_ok] = -1
    winners.append(("M15_zBB10_NY1416_VG25_T2.0_SL2.5_TP1.5_H4", s3, 2.5 * atr14, 1.5 * atr14, 4))

    # 4. AVWAP0 PEAK, Z=2.0, SL=2.5, TP=1.5, H=6
    s4 = np.zeros(len(c), dtype=np.int32)
    w_av = ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 17))
    s4[(vz0 <= -2.0) & w_av & vg25 & sp_ok] = 1
    s4[(vz0 >= 2.0) & w_av & vg25 & sp_ok] = -1
    winners.append(("M15_AVWAP0_PEAK_VG25_Z2.0_SL2.5_TP1.5_H6", s4, 2.5 * atr14, 1.5 * atr14, 6))

    for label, sig, sl_a, tp_a, mh in winners:
        audit_strategy(label, ts, o, h, l, c, sp, sig, sl_a, tp_a, mh, -1, split_26, m1_npz=m1_path, bar_sec=900)
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a, tp_a, mh)
        d_map = {}
        for t in tr: d_map[t[0] // 86400] = d_map.get(t[0] // 86400, 0.0) + t[3]
        days = sorted(set(ab_daily.keys()) | set(d_map.keys()))
        corr = float(np.corrcoef([ab_daily.get(k, 0.0) for k in days], [d_map.get(k, 0.0) for k in days])[0, 1])
        print(f"    Daily Corr vs AsiaBox: {corr:+.4f}")


def mine_round12_new_hypotheses(name: str, npz_path: str, split_iso: str, bars_per_hour: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    atr5 = compute_atr(h, l, c, 5)
    atr30 = compute_atr(h, l, c, 30)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    rsi5 = compute_rsi(c, 5)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)
    vg25 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 25.0)
    vg28 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 28.0)

    candidates = []

    # --- Q/R: H1 Trend-Aligned Dip/Rally Scalp WITH MR Geometry (SL=2.0-3.0, TP=1.0-1.5, H=4..8) ---
    # Key insight: buying oversold dips when H1 is uptrend, shorting overbought spikes when H1 is downtrend!
    for wname, wm in [
        ("LIQ07_19", (hours >= 7) & (hours <= 19)),
        ("LON_NY08_17", (hours >= 8) & (hours <= 17)),
        ("PEAK0911_1416", ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))),
    ]:
        for fname, fv in [
            ("z_vwap24", comp["z_vwap24"]),
            ("z_bb10", comp["z_bb10"]),
            ("z_rsi5", comp["z_rsi5"]),
            ("mr_vr", 0.5 * comp["z_vwap24"] + 0.5 * comp["z_rsi5"]),
            ("mr_vb", 0.5 * comp["z_vwap24"] + 0.5 * comp["z_bb10"]),
        ]:
            for thr in (1.4, 1.7, 2.0):
                for vg_n, vg in [("VG25", vg25), ("VG28", vg28)]:
                    # H1 Trend Aligned
                    sig_q = np.zeros(len(c), dtype=np.int32)
                    sig_q[(h1_dir > 0) & (fv >= thr) & wm & vg & sp_ok] = 1
                    sig_q[(h1_dir < 0) & (fv <= -thr) & wm & vg & sp_ok] = -1
                    for sl_a, tp_a, mh in [(2.5, 1.2, 6), (2.5, 1.5, 6), (2.0, 1.2, 4), (3.0, 1.5, 6)]:
                        candidates.append((f"Q_H1Dir_{fname}_{wname}_{vg_n}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig_q, sl_a * atr14, tp_a * atr14, mh))

                    # Long-Only MR (test asymmetric gold long dip bias!)
                    if vg_n == "VG25":
                        sig_l = np.zeros(len(c), dtype=np.int32)
                        sig_l[(fv >= thr) & wm & vg & sp_ok] = 1
                        candidates.append((f"Q_LongOnly_{fname}_{wname}_T{thr}_SL2.5_TP1.5_H6", sig_l, 2.5 * atr14, 1.5 * atr14, 6))

    # --- T: Symmetric Composite MR (0.5*z_vwap24 + 0.5*z_rsi5, and 0.4*z_vwap24 + 0.3*z_bb10 + 0.3*z_rsi5) ---
    mr_vr = 0.5 * comp["z_vwap24"] + 0.5 * comp["z_rsi5"]
    mr_3w = 0.4 * comp["z_vwap24"] + 0.3 * comp["z_bb10"] + 0.3 * comp["z_rsi5"]
    for cname, fv in [("MR_VR", mr_vr), ("MR_3W", mr_3w)]:
        for wname, wm in [
            ("LON09_11", (hours >= 9) & (hours <= 11)),
            ("NY14_16", (hours >= 14) & (hours <= 16)),
            ("PEAK0911_1416", ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))),
        ]:
            for thr in (1.7, 1.9, 2.1):
                sig_t = np.zeros(len(c), dtype=np.int32)
                sig_t[(fv >= thr) & wm & vg25 & sp_ok] = 1
                sig_t[(fv <= -thr) & wm & vg25 & sp_ok] = -1
                for sl_a, tp_a, mh in [(2.5, 1.5, 4), (3.0, 1.5, 4), (3.0, 1.2, 6)]:
                    candidates.append((f"T_{cname}_{wname}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig_t, sl_a * atr14, tp_a * atr14, mh))

    # --- S: Tight Micro-Compression Breakout in H1 Trend (ATR5/ATR30 < 0.72 -> break 6-bar High/Low) ---
    comp_prev = np.roll((atr5 / np.maximum(atr30, 1e-9)) < 0.72, 1); comp_prev[0] = False
    hh6 = np.roll(rolling_max(h, 6), 1); ll6 = np.roll(rolling_min(l, 6), 1)
    for sl_a, tp_a, mh in [(1.5, 2.2, 12), (1.8, 2.5, 16)]:
        sig_s = np.zeros(len(c), dtype=np.int32)
        sig_s[comp_prev & (c > hh6) & (h1_dir > 0) & ((hours >= 7) & (hours <= 16)) & vg25 & sp_ok] = 1
        sig_s[comp_prev & (c < ll6) & (h1_dir < 0) & ((hours >= 7) & (hours <= 16)) & vg25 & sp_ok] = -1
        candidates.append((f"S_MicroSqz6_H1_SL{sl_a}_TP{tp_a}_H{mh}", sig_s, sl_a * atr14, tp_a * atr14, mh))

    results = []
    for sname, sig, sl_a, tp_a, mh in candidates:
        res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, sl_a, tp_a, mh, split_ts, trail_start_r=0.0, trail_dist_r=0.0, eod_utc_hour=-1)
        tr_list = res.pop("trades")
        results.append({"strategy": sname, **res, "_tr": tr_list})

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 35 and r["OOS"]["n"] >= 25]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"\n=== Round 12 New Hypotheses ({name}): tested={len(results)}, PASSED={len(passed)} ===")
    for r in passed[:20]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(f"  {r['strategy']:50s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},DD={oos_r['dd_r']:4.1f}R,L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})")

    if "4yr" in name and passed:
        print("  --- Year-by-Year (Top 8 on 4yr DG) ---")
        for r in passed[:8]:
            yrs = {}
            for t in r["_tr"]:
                y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
                yrs.setdefault(y, []).append(t[2])
            y_str = " | ".join([f"{y}:N={len(v)},E={np.mean(v):+.3f}R" for y, v in sorted(yrs.items())])
            print(f"    {r['strategy']:50s} -> {y_str}")
    for r in results:
        r.pop("_tr", None)
    return results


if __name__ == "__main__":
    audit_round11_winners()
    r_m5 = mine_round12_new_hypotheses("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", 12)
    r_m15 = mine_round12_new_hypotheses("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", 4)
    r_dg = mine_round12_new_hypotheses("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", 4)
    with open(os.path.join(OUT_DIR, "round12_results.json"), "w", encoding="utf-8") as f:
        json.dump({"M5": r_m5, "M15": r_m15, "DG_4YR_M15": r_dg}, f, indent=2)
