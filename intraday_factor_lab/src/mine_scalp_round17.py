# -*- coding: utf-8 -*-
"""
Round 17 (Cycle 3):
1. 检验新机制家族 Z1..Z3 (M30 EMA20回踩延续 / M30 RSI7顺势 / 欧盘美盘动能脉冲K线)
2. 全面测试 V_AsiaMom (亚盘动量延续) 的参数高原、精准进场时刻 (07:00 vs 07:30 vs 08:00 UTC) 及 H1 过滤敏感性
3. 构建 Cycle 1 + Cycle 2 + Cycle 3 组合日收益矩阵与组合绩效 (TotalR, MaxDD, Sharpe, Calmar)
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"

from mine_scalp_round1 import ema, compute_atr, compute_rsi
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round4 import build_h1_trend
from mine_scalp_round5 import backtest_trailing_or_wide
from mine_scalp_round7 import compute_h1_atr_bps
from mine_scalp_round8 import build_asiabox_signals, backtest_exact, summarize_r
from mine_scalp_round14 import build_m5_rsi_scalp_signals
from mine_scalp_round15 import resample_to_m30
from mine_scalp_round16 import trades_to_daily_map, calc_daily_corr, m1_audit_bar


def build_asiamom_exact(ts, o, h, l, c, sp, entry_mode="0700", min_ret_bps=25.0, min_h1_bps=28.0,
                        sl_atr=2.0, tp_atr=2.5, max_sp=0.65, h1_align=False):
    """
    entry_mode:
      - '0700': 使用 00:00..06:59 涨幅 (在 06:30 M30 bar 收盘时计算, 立即在 07:00 UTC 开盘入场)
      - '0730': 使用 00:00..06:59 涨幅 (在 07:00 M30 bar 收盘时校验, 在 07:30 UTC 开盘入场 — Round 15/16原型)
      - '0800': 使用 00:00..07:59 涨幅 (在 07:30 M30 bar 收盘时计算, 在 08:00 UTC 开盘入场)
    """
    atr14 = compute_atr(h, l, c, 14)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sp_ok = sp <= np.maximum(max_sp, 0.00025 * c)
    vg = np.isfinite(h1_atr_bps) & (h1_atr_bps >= min_h1_bps)

    sig = np.zeros(len(c), dtype=np.int32)
    cur_d = -1; day_o = np.nan; asia_c = np.nan; traded = False
    n = len(c)
    for idx in range(n - 1):
        if dates[idx] != cur_d:
            cur_d = dates[idx]; day_o = o[idx]; asia_c = np.nan; traded = False
        hr = hours[idx]
        next_hr = hours[idx + 1]

        if entry_mode == "0700":
            if 0 <= hr <= 6:
                asia_c = c[idx]
            if hr == 6 and next_hr == 7 and not traded and np.isfinite(asia_c) and day_o > 0 and vg[idx] and sp_ok[idx]:
                ret_bps = (asia_c - day_o) / day_o * 1e4
                d_sig = 1 if ret_bps >= min_ret_bps else (-1 if ret_bps <= -min_ret_bps else 0)
                if d_sig != 0 and (not h1_align or h1_dir[idx] == d_sig):
                    sig[idx] = d_sig; traded = True
        elif entry_mode == "0730":
            if 0 <= hr <= 6:
                asia_c = c[idx]
            elif hr == 7 and not traded and np.isfinite(asia_c) and day_o > 0 and vg[idx] and sp_ok[idx]:
                ret_bps = (asia_c - day_o) / day_o * 1e4
                d_sig = 1 if ret_bps >= min_ret_bps else (-1 if ret_bps <= -min_ret_bps else 0)
                if d_sig != 0 and (not h1_align or h1_dir[idx] == d_sig):
                    sig[idx] = d_sig; traded = True
        elif entry_mode == "0800":
            if 0 <= hr <= 7:
                asia_c = c[idx]
            if hr == 7 and next_hr == 8 and not traded and np.isfinite(asia_c) and day_o > 0 and vg[idx] and sp_ok[idx]:
                ret_bps = (asia_c - day_o) / day_o * 1e4
                d_sig = 1 if ret_bps >= min_ret_bps else (-1 if ret_bps <= -min_ret_bps else 0)
                if d_sig != 0 and (not h1_align or h1_dir[idx] == d_sig):
                    sig[idx] = d_sig; traded = True
    return sig, sl_atr * atr14, tp_atr * atr14


def scan_z_families(name, ts, o, h, l, c, sp, split_ts, tr_c1, tr_c2):
    hours = get_hours_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    ema20 = ema(c, 20)
    rsi7 = compute_rsi(c, 7)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)
    vg25 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 25.0)
    vg28 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 28.0)

    cands = []
    # Z1: M30 EMA20 Reclaim in H1 Trend (London/NY 07-17)
    wm_ln = (hours >= 7) & (hours <= 17)
    prev_c = np.roll(c, 1); prev_e = np.roll(ema20, 1)
    for vg_n, vg in [("VG25", vg25), ("VG28", vg28)]:
        sig = np.zeros(len(c), dtype=np.int32)
        sig[(h1_dir > 0) & (prev_c < prev_e) & (c > ema20) & (c > o) & wm_ln & vg & sp_ok] = 1
        sig[(h1_dir < 0) & (prev_c > prev_e) & (c < ema20) & (c < o) & wm_ln & vg & sp_ok] = -1
        for sl_a, tp_a in [(1.5, 2.0), (2.0, 2.5)]:
            cands.append((f"Z1_EmaReclaim_{vg_n}_SL{sl_a}_TP{tp_a}", sig, sl_a * atr14, tp_a * atr14, 10, -1))

    # Z2: M30 H1-Aligned RSI(7) Pullback (PEAK 09-11 & 14-16 vs 08-18)
    for wn, wm in [("PEAK", ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))), ("LIQ", (hours >= 8) & (hours <= 17))]:
        for os_l in (22.0, 26.0, 30.0):
            sig = np.zeros(len(c), dtype=np.int32)
            sig[(h1_dir > 0) & (rsi7 <= os_l) & wm & vg25 & sp_ok] = 1
            sig[(h1_dir < 0) & (rsi7 >= 100.0 - os_l) & wm & vg25 & sp_ok] = -1
            cands.append((f"Z2_M30RSI7_{wn}_O{int(os_l)}", sig, 2.5 * atr14, 1.5 * atr14, 6, -1))

    # Z3: M30 Momentum Thrust Candle (Body > 1.0*ATR & close near extreme & H1 aligned, NY 12-18)
    body = np.abs(c - o)
    rng = np.maximum(h - l, 1e-9)
    wm_ny = (hours >= 12) & (hours <= 18)
    for b_mult in (0.9, 1.2):
        sig = np.zeros(len(c), dtype=np.int32)
        sig[(h1_dir > 0) & (c > o) & (body >= b_mult * atr14) & ((c - l) / rng >= 0.7) & wm_ny & vg25 & sp_ok] = 1
        sig[(h1_dir < 0) & (c < o) & (body >= b_mult * atr14) & ((h - c) / rng >= 0.7) & wm_ny & vg25 & sp_ok] = -1
        cands.append((f"Z3_NYThrust_B{b_mult}", sig, 1.8 * atr14, 2.0 * atr14, 8, 20))

    print(f"\n=== Z-Family Scan on {name} ===")
    passed = []
    for sname, sig, sl_a, tp_a, mh, eod in cands:
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a, tp_a, mh, eod_hr=eod)
        is_r = summarize_r([t for t in tr if t[0] < split_ts])
        oos_r = summarize_r([t for t in tr if t[0] >= split_ts])
        if is_r["exp_r"] > 0 and oos_r["exp_r"] > 0 and is_r["n"] >= 35 and oos_r["n"] >= 25:
            c1 = calc_daily_corr(tr, tr_c1) if tr_c1 else 0.0
            c2 = calc_daily_corr(tr, tr_c2) if tr_c2 else 0.0
            passed.append((min(is_r["sharpe"], oos_r["sharpe"]), sname, is_r, oos_r, c1, c2))
    passed.sort(reverse=True, key=lambda x: x[0])
    print(f"  PASSED = {len(passed)}")
    for _, sn, is_r, oos_r, c1, c2 in passed[:10]:
        print(f"  {sn:32s} | IS(N={is_r['n']:3d},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+.2f}) | OOS(N={oos_r['n']:3d},PF={oos_r['pf']:.2f},E={oos_r['exp_r']:+.3f}R,Sh={oos_r['sharpe']:+.2f}) | C1={c1:+.3f},C2={c2:+.3f}")


def eval_portfolio(label, tr1, tr2, tr3, split_ts):
    """Equal-risk (1R per trade per engine) daily return portfolio stats."""
    m1 = trades_to_daily_map(tr1) if tr1 else {}
    m2 = trades_to_daily_map(tr2) if tr2 else {}
    m3 = trades_to_daily_map(tr3) if tr3 else {}
    all_days = sorted(set(m1) | set(m2) | set(m3))
    split_day = split_ts // 86400

    print(f"\n=== 3-Engine Portfolio Metrics ({label}) ===")
    engines = [("C1_AsiaBox", m1), ("C2_M5RSI5", m2), ("C3_AsiaMom", m3)]
    for ename, emap in engines:
        if not emap: continue
        vals = [emap.get(d, 0.0) for d in all_days]
        oos_v = [emap.get(d, 0.0) for d in all_days if d >= split_day]
        eq = np.cumsum(vals); pk = np.maximum.accumulate(np.insert(eq, 0, 0.0))[1:]; dd = float(np.max(pk - eq))
        sh = float(np.mean(vals) / max(np.std(vals, ddof=1), 1e-9) * np.sqrt(252))
        sh_oos = float(np.mean(oos_v) / max(np.std(oos_v, ddof=1), 1e-9) * np.sqrt(252)) if len(oos_v) > 5 else 0.0
        print(f"  {ename:14s} | ALL Total={sum(vals):+6.2f}R, MaxDD={dd:5.2f}R, AnnSh={sh:+.2f}, Calmar={sum(vals)/max(dd,1e-9):5.2f} | OOS Total={sum(oos_v):+6.2f}R, AnnSh={sh_oos:+.2f}")

    # Combined 1+2 and 1+2+3 (equal 1R per trade)
    combos = [("C1+C2", [m1, m2]), ("C1+C2+C3", [m1, m2, m3])] if m2 else [("C1_Only", [m1]), ("C1+C3", [m1, m3])]
    for cname, maps in combos:
        vals = [sum(mp.get(d, 0.0) for mp in maps) for d in all_days]
        is_v = [sum(mp.get(d, 0.0) for mp in maps) for d in all_days if d < split_day]
        oos_v = [sum(mp.get(d, 0.0) for mp in maps) for d in all_days if d >= split_day]
        eq = np.cumsum(vals); pk = np.maximum.accumulate(np.insert(eq, 0, 0.0))[1:]; dd = float(np.max(pk - eq))
        sh = float(np.mean(vals) / max(np.std(vals, ddof=1), 1e-9) * np.sqrt(252))
        sh_oos = float(np.mean(oos_v) / max(np.std(oos_v, ddof=1), 1e-9) * np.sqrt(252))
        # Normalized risk-budget weight (equal daily vol scale / 1/N weight)
        n_eng = len([mp for mp in maps if mp])
        tot_w = sum(vals) / n_eng
        dd_w = dd / n_eng
        print(f"  {cname:14s} | Equal-1R Total={sum(vals):+6.2f}R, DD={dd:5.2f}R (Equal-Budget Total={tot_w:+6.2f}R, DD={dd_w:5.2f}R), AnnSh={sh:+.2f}, Calmar={sum(vals)/max(dd,1e-9):5.2f} | OOS Total={sum(oos_v):+6.2f}R, AnnSh={sh_oos:+.2f}")


if __name__ == "__main__":
    d5 = np.load(os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"))
    d15 = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    ddg = np.load(os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"))
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")

    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    split_dg = int(datetime(2025, 7, 1, tzinfo=timezone.utc).timestamp())

    sig_c1_26, sl_c1_26, tp_c1_26 = build_asiabox_signals(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], 5, 15, 18.0, 220.0, 28.0, 0.65, 1.2)
    tr_c1_26 = backtest_exact(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], sig_c1_26, sl_c1_26, tp_c1_26, 48, eod_hr=21)

    sig_c1_dg, sl_c1_dg, tp_c1_dg = build_asiabox_signals(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], 5, 15, 18.0, 220.0, 28.0, 0.65, 1.2)
    tr_c1_dg = backtest_exact(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], sig_c1_dg, sl_c1_dg, tp_c1_dg, 48, eod_hr=21)

    sig_c2_26, atr_c2_26 = build_m5_rsi_scalp_signals(d5["ts_utc"], d5["h"], d5["l"], d5["c"], d5["sp"], 5, 17.0, 83.0, 25.0, 0.65)
    tr_c2_26 = backtest_exact(d5["ts_utc"], d5["o"], d5["h"], d5["l"], d5["c"], d5["sp"], sig_c2_26, 2.5 * atr_c2_26, 1.5 * atr_c2_26, 6)

    ts30_26, o30_26, h30_26, l30_26, c30_26, v30_26, sp30_26 = resample_to_m30(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"])
    ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, v30_dg, sp30_dg = resample_to_m30(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"])

    # 1. Z-family scan
    scan_z_families("MT5 M30 2026", ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, split_26, tr_c1_26, tr_c2_26)
    scan_z_families("DG M30 4yr", ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, split_dg, tr_c1_dg, None)

    # 2. Entry timing comparison for V_AsiaMom (07:00 vs 07:30 vs 08:00 UTC) & H1 align
    print("\n=== V_AsiaMom M30 Entry Timing & H1 Alignment Comparison ===")
    for em in ["0700", "0730", "0800"]:
        for h1a in [False, True]:
            s26, sl26, tp26 = build_asiamom_exact(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, em, 25.0, 28.0, 2.0, 2.5, h1_align=h1a)
            tr26 = backtest_exact(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, s26, sl26, tp26, 24, eod_hr=16)
            sdg, sldg, tpdg = build_asiamom_exact(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, em, 25.0, 28.0, 2.0, 2.5, h1_align=h1a)
            trdg = backtest_exact(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, sdg, sldg, tpdg, 24, eod_hr=16)

            is26 = summarize_r([t for t in tr26 if t[0] < split_26]); oos26 = summarize_r([t for t in tr26 if t[0] >= split_26])
            isdg = summarize_r([t for t in trdg if t[0] < split_dg]); oosdg = summarize_r([t for t in trdg if t[0] >= split_dg])
            c1 = calc_daily_corr(tr26, tr_c1_26); c2 = calc_daily_corr(tr26, tr_c2_26)
            print(f"  Entry={em} H1={str(h1a):5s} | MT5_26 IS({is26['n']},{is26['exp_r']:+.3f}R,Sh={is26['sharpe']:+.2f}) OOS({oos26['n']},{oos26['exp_r']:+.3f}R,Sh={oos26['sharpe']:+.2f},PF={oos26['pf']:.2f}) Corr({c1:+.2f},{c2:+.2f}) | DG4yr IS({isdg['n']},{isdg['exp_r']:+.3f}R) OOS({oosdg['n']},{oosdg['exp_r']:+.3f}R,PF={oosdg['pf']:.2f},Tot={summarize_r(trdg)['total_r']:+.1f}R)")

    # 3. Parameter Plateau for V_AsiaMom M30 (mode=0700 vs 0730)
    plateau = []
    for em in ["0700", "0730"]:
        print(f"\n=== V_AsiaMom M30 Parameter Plateau (Entry={em}) ===")
        for min_r in (15.0, 20.0, 25.0, 30.0, 35.0):
            for vg_b in (22.0, 25.0, 28.0, 30.0):
                for sl_a, tp_a, eod in [(1.5, 2.0, 16), (2.0, 2.0, 15), (2.0, 2.5, 16), (2.0, 3.0, 16), (2.5, 2.5, 16)]:
                    s26, sl26, tp26 = build_asiamom_exact(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, em, min_r, vg_b, sl_a, tp_a)
                    tr26 = backtest_exact(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, s26, sl26, tp26, 24, eod_hr=eod)
                    is26 = summarize_r([t for t in tr26 if t[0] < split_26]); oos26 = summarize_r([t for t in tr26 if t[0] >= split_26])
                    sdg, sldg, tpdg = build_asiamom_exact(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, em, min_r, vg_b, sl_a, tp_a)
                    trdg = backtest_exact(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, sdg, sldg, tpdg, 24, eod_hr=eod)
                    isdg = summarize_r([t for t in trdg if t[0] < split_dg]); oosdg = summarize_r([t for t in trdg if t[0] >= split_dg])
                    ok = (is26["exp_r"] > 0 and oos26["exp_r"] > 0 and isdg["exp_r"] > 0 and oosdg["exp_r"] > 0)
                    plateau.append({"em": em, "min_r": min_r, "vg": vg_b, "sl": sl_a, "tp": tp_a, "eod": eod, "ok": ok,
                                    "mt5_is": is26["exp_r"], "mt5_oos": oos26["exp_r"], "mt5_tot": summarize_r(tr26)["total_r"],
                                    "dg_is": isdg["exp_r"], "dg_oos": oosdg["exp_r"], "dg_tot": summarize_r(trdg)["total_r"]})
        sub_p = [p for p in plateau if p["em"] == em]
        n_ok = sum(1 for p in sub_p if p["ok"])
        print(f"  Grid cells passed ALL FOUR quadrants (MT5_IS>0 & MT5_OOS>0 & DG_IS>0 & DG_OOS>0): {n_ok}/{len(sub_p)} ({100*n_ok/len(sub_p):.1f}%)")

    # 4. Portfolio Combination Analysis (best candidate on MT5 2026 & DG 4yr)
    for em in ["0700", "0730"]:
        s26, sl26, tp26 = build_asiamom_exact(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, em, 25.0, 28.0, 2.0, 2.5)
        tr_c3_26 = backtest_exact(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, s26, sl26, tp26, 24, eod_hr=16)
        eval_portfolio(f"MT5 2026 (C3 Entry={em})", tr_c1_26, tr_c2_26, tr_c3_26, split_26)

        sdg, sldg, tpdg = build_asiamom_exact(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, em, 25.0, 28.0, 2.0, 2.5)
        tr_c3_dg = backtest_exact(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, sdg, sldg, tpdg, 24, eod_hr=16)
        eval_portfolio(f"DG 4yr (C3 Entry={em})", tr_c1_dg, None, tr_c3_dg, split_dg)

    with open(os.path.join(OUT_DIR, "round17_plateau.json"), "w", encoding="utf-8") as f:
        json.dump(plateau, f, indent=2)
