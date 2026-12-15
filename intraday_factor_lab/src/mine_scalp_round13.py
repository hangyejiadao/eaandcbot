# -*- coding: utf-8 -*-
"""
Round 13 (Cycle 2): 对 Cycle 2 最强候选高频剥头皮因子执行全维度苛刻审计:
1) M5 周期: Q_H1Dir_z_rsi5_PEAK0911_1416 (6根M5=30分钟短线剥头皮) 参数高原 + 1x/1.5x/2x成本 + Top-5剔除 + M1逐分钟路径 + 双月WF + cTrader对比 + 与AsiaBox日收益相关性
2) M15 周期: Q_H1Dir_z_bb10_PEAK0911_1416 & M15_zBB10_NY1416 参数高原 + 1x/1.5x/2x成本 + Top-5剔除 + M1逐分钟路径 + 4年DG跨期 + cTrader对比 + 与AsiaBox相关性
3) 检验双策略组合 (Cycle 1 AsiaBox M15 + Cycle 2 Scalp M5/M15) 组合夏普与回撤改善
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"
STEPS_BASE = r"C:\Users\liaohang\.gemini\antigravity\brain\464414aa-4b68-48c1-9f06-e468c9a8bc1b\.system_generated\steps"

from mine_scalp_round1 import ema, sma, rolling_std, compute_atr, compute_rsi
from mine_scalp_round2 import get_hours_utc
from mine_scalp_round3 import build_composite_alpha
from mine_scalp_round4 import build_h1_trend
from mine_scalp_round7 import compute_h1_atr_bps
from mine_scalp_round8 import build_asiabox_signals, backtest_exact, backtest_with_m1_resolution, summarize_r, audit_strategy
from mine_scalp_round10 import monte_carlo_dd


def build_h1_trend_scalp_signals(ts, o, h, l, c, v, sp, mode="z_rsi5", thr=1.7, min_h1_bps=25.0, peak_only=True, h1_aligned=True):
    atr14 = compute_atr(h, l, c, 14)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    hours = get_hours_utc(ts)

    if mode == "z_rsi5":
        fv = comp["z_rsi5"]
    elif mode == "z_bb10":
        fv = comp["z_bb10"]
    elif mode == "z_vwap24":
        fv = comp["z_vwap24"]
    elif mode == "mix_rb":
        fv = 0.5 * comp["z_rsi5"] + 0.5 * comp["z_bb10"]
    else:
        raise ValueError(mode)

    if peak_only:
        wm = ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))
    else:
        wm = (hours >= 8) & (hours <= 17)

    vg = np.isfinite(h1_atr_bps) & (h1_atr_bps >= min_h1_bps)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)

    sig = np.zeros(len(c), dtype=np.int32)
    if h1_aligned:
        sig[(h1_dir > 0) & (fv >= thr) & wm & vg & sp_ok] = 1
        sig[(h1_dir < 0) & (fv <= -thr) & wm & vg & sp_ok] = -1
    else:
        sig[(fv >= thr) & wm & vg & sp_ok] = 1
        sig[(fv <= -thr) & wm & vg & sp_ok] = -1
    return sig, atr14


def check_plateau(label, d, split_ts, mode, thr_list, sl_list, tp_list, h_val, min_h1_bps=25.0, peak_only=True, h1_aligned=True):
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    print(f"\n=== Plateau: {label} ===")
    ok_cnt = 0
    tot_cnt = 0
    for thr in thr_list:
        for sl_a in sl_list:
            for tp_a in tp_list:
                tot_cnt += 1
                sig, atr14 = build_h1_trend_scalp_signals(ts, o, h, l, c, v, sp, mode=mode, thr=thr, min_h1_bps=min_h1_bps, peak_only=peak_only, h1_aligned=h1_aligned)
                tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a * atr14, tp_a * atr14, h_val)
                s_is = summarize_r([t for t in tr if t[0] < split_ts])
                s_oos = summarize_r([t for t in tr if t[0] >= split_ts])
                ok = s_is["exp_r"] > 0 and s_oos["exp_r"] > 0
                if ok: ok_cnt += 1
                print(f"  [{'OK' if ok else '  '}] T={thr:.1f} SL={sl_a:.1f} TP={tp_a:.1f} | IS(N={s_is['n']:3d},PF={s_is['pf']:.2f},E={s_is['exp_r']:+.3f}R,Sh={s_is['sharpe']:+.2f}) | OOS(N={s_oos['n']:3d},PF={s_oos['pf']:.2f},E={s_oos['exp_r']:+.3f}R,WR={s_oos['wr']:.1f}%,Sh={s_oos['sharpe']:+.2f})")
    print(f"  Plateau pass rate: {ok_cnt}/{tot_cnt}")


def check_corr_with_asiabox(label, ts_m15, tr_cand, tr_ab):
    d1, d2 = {}, {}
    for t in tr_ab: d1[t[0] // 86400] = d1.get(t[0] // 86400, 0.0) + t[3]
    for t in tr_cand: d2[t[0] // 86400] = d2.get(t[0] // 86400, 0.0) + t[3]
    days = sorted(set(d1.keys()) | set(d2.keys()))
    corr = float(np.corrcoef([d1.get(k, 0.0) for k in days], [d2.get(k, 0.0) for k in days])[0, 1])
    comb = sorted(tr_ab + tr_cand, key=lambda x: x[0])
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    sc_is = summarize_r([t for t in comb if t[0] < split_26])
    sc_oos = summarize_r([t for t in comb if t[0] >= split_26])
    print(f"  [{label}] Daily Corr vs AsiaBox: {corr:+.4f} | Combined IS(N={sc_is['n']},PF={sc_is['pf']:.2f},Sh={sc_is['sharpe']:+.2f},DD={sc_is['dd_r']}R) | OOS(N={sc_oos['n']},PF={sc_oos['pf']:.2f},Sh={sc_oos['sharpe']:+.2f},DD={sc_oos['dd_r']}R)")


def check_ctrader_m5():
    """Verify M5 Q_H1Dir_z_rsi5 on real cTrader XAUUSD M5 bars (step 54)."""
    p = os.path.join(STEPS_BASE, "54", "output.txt")
    if not os.path.exists(p):
        return
    bars = json.loads(open(p, encoding="utf-8").read()).get("bars", [])
    ts = np.array([int(datetime.fromisoformat(b["timestamp"].replace("Z", "+00:00")).timestamp()) for b in bars], dtype=np.int64)
    o = np.array([b["open"] for b in bars], dtype=np.float64)
    h = np.array([b["high"] for b in bars], dtype=np.float64)
    l = np.array([b["low"] for b in bars], dtype=np.float64)
    c = np.array([b["close"] for b in bars], dtype=np.float64)
    v = np.array([b["volume"] for b in bars], dtype=np.float64)
    sp = np.full_like(c, 0.14)
    print(f"\n=== cTrader M5 Overlap Spot Check (bars={len(c)}, {bars[0]['timestamp']} -> {bars[-1]['timestamp']}) ===")
    sig, atr14 = build_h1_trend_scalp_signals(ts, o, h, l, c, v, sp, mode="z_rsi5", thr=1.7, min_h1_bps=25.0, peak_only=True, h1_aligned=True)
    tr = backtest_exact(ts, o, h, l, c, sp, sig, 2.5 * atr14, 1.5 * atr14, 6)
    s = summarize_r(tr)
    print(f"  cTrader M5 Trades={s['n']}, PF={s['pf']:.2f}, E={s['exp_r']:+.3f}R, WR={s['wr']}%")


if __name__ == "__main__":
    m5_d = np.load(os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"))
    m15_d = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    dg_d = np.load(os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"))
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    split_dg = int(datetime(2025, 7, 1, tzinfo=timezone.utc).timestamp())

    # 1. Check M5 Plateau for H1-Aligned RSI5 Peak Scalp
    check_plateau("M5 Q_H1Dir_z_rsi5_PEAK (VG25, H=6)", m5_d, split_26, "z_rsi5", [1.5, 1.7, 1.9], [2.0, 2.5, 3.0], [1.2, 1.5, 1.8], 6, min_h1_bps=25.0)
    # 2. Check M15 Plateau for H1-Aligned BB10 Peak Scalp
    check_plateau("M15 Q_H1Dir_z_bb10_PEAK (VG28, H=6)", m15_d, split_26, "z_bb10", [1.4, 1.6, 1.8], [2.0, 2.5, 3.0], [1.2, 1.5, 1.8], 6, min_h1_bps=28.0)

    # 3. Full Audit on M5 Q_H1Dir_z_rsi5_PEAK (T=1.7, SL=2.5, TP=1.5, H=6)
    ts5, o5, h5, l5, c5, v5, sp5 = m5_d["ts_utc"], m5_d["o"], m5_d["h"], m5_d["l"], m5_d["c"], m5_d["v"], m5_d["sp"]
    sig5, atr5 = build_h1_trend_scalp_signals(ts5, o5, h5, l5, c5, v5, sp5, mode="z_rsi5", thr=1.7, min_h1_bps=25.0, peak_only=True, h1_aligned=True)
    audit_strategy("M5_Q_H1Dir_zRSI5_PEAK_T1.7_SL2.5_TP1.5_H6", ts5, o5, h5, l5, c5, sp5, sig5, 2.5 * atr5, 1.5 * atr5, 6, -1, split_26, m1_npz=m1_path, bar_sec=300)

    # Also test M5 with slightly tighter T=1.6, SL=2.5, TP=1.5, H=6
    sig5b, _ = build_h1_trend_scalp_signals(ts5, o5, h5, l5, c5, v5, sp5, mode="z_rsi5", thr=1.6, min_h1_bps=25.0, peak_only=True, h1_aligned=True)
    audit_strategy("M5_Q_H1Dir_zRSI5_PEAK_T1.6_SL2.5_TP1.5_H6", ts5, o5, h5, l5, c5, sp5, sig5b, 2.5 * atr5, 1.5 * atr5, 6, -1, split_26, m1_npz=m1_path, bar_sec=300)

    # 4. Full Audit on M15 Q_H1Dir_z_bb10_PEAK (T=1.7, SL=2.5, TP=1.5, H=6) on MT5 AND 4yr DG!
    ts15, o15, h15, l15, c15, v15, sp15 = m15_d["ts_utc"], m15_d["o"], m15_d["h"], m15_d["l"], m15_d["c"], m15_d["v"], m15_d["sp"]
    sig15, atr15 = build_h1_trend_scalp_signals(ts15, o15, h15, l15, c15, v15, sp15, mode="z_bb10", thr=1.7, min_h1_bps=28.0, peak_only=True, h1_aligned=True)
    audit_strategy("M15_Q_H1Dir_zBB10_PEAK_T1.7_SL2.5_TP1.5_H6", ts15, o15, h15, l15, c15, sp15, sig15, 2.5 * atr15, 1.5 * atr15, 6, -1, split_26, m1_npz=m1_path, bar_sec=900)

    tsg, og, hg, lg, cg, vg, spg = dg_d["ts_utc"], dg_d["o"], dg_d["h"], dg_d["l"], dg_d["c"], dg_d["v"], dg_d["sp"]
    sig_g_bb, atr_g = build_h1_trend_scalp_signals(tsg, og, hg, lg, cg, vg, spg, mode="z_bb10", thr=1.7, min_h1_bps=28.0, peak_only=True, h1_aligned=True)
    audit_strategy("DG4yr_Q_H1Dir_zBB10_PEAK_T1.7_SL2.5_TP1.5_H6", tsg, og, hg, lg, cg, spg, sig_g_bb, 2.5 * atr_g, 1.5 * atr_g, 6, -1, split_dg)

    sig_g_rsi, _ = build_h1_trend_scalp_signals(tsg, og, hg, lg, cg, vg, spg, mode="z_rsi5", thr=1.7, min_h1_bps=25.0, peak_only=True, h1_aligned=True)
    audit_strategy("DG4yr_Q_H1Dir_zRSI5_PEAK_T1.7_SL2.5_TP1.5_H6", tsg, og, hg, lg, cg, spg, sig_g_rsi, 2.5 * atr_g, 1.5 * atr_g, 6, -1, split_dg)

    # 5. Correlation & Portfolio Synergy with Cycle 1 GoldAsianBreakoutBot!
    sig_ab, sl_ab, tp_ab = build_asiabox_signals(ts15, o15, h15, l15, c15, sp15, box_end=5, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.15)
    tr_ab = backtest_exact(ts15, o15, h15, l15, c15, sp15, sig_ab, sl_ab, tp_ab, 56, eod_hr=16)
    tr_m5 = backtest_exact(ts5, o5, h5, l5, c5, sp5, sig5, 2.5 * atr5, 1.5 * atr5, 6)
    tr_m15 = backtest_exact(ts15, o15, h15, l15, c15, sp15, sig15, 2.5 * atr15, 1.5 * atr15, 6)
    print("\n=== Portfolio Synergy vs Cycle 1 GoldAsianBreakoutBot (2026) ===")
    check_corr_with_asiabox("M5_zRSI5_Scalp", ts15, tr_m5, tr_ab)
    check_corr_with_asiabox("M15_zBB10_Scalp", ts15, tr_m15, tr_ab)
    check_ctrader_m5()
