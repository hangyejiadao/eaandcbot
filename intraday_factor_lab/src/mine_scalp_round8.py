# -*- coding: utf-8 -*-
"""
Round 8: 候选因子融合、M1 逐分钟路径精确复核、成本压力测试(1x/1.5x/2x)、Top-5 剔除、滚动 Walk-Forward 与参数高原验证。
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"
os.makedirs(OUT_DIR, exist_ok=True)

from mine_scalp_round1 import ema, sma, rolling_std, compute_atr, compute_rsi
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round4 import summarize_trades
from mine_scalp_round7 import compute_h1_atr_bps


def build_mr_scalp_signals(ts_utc, o, h, l, c, v, sp, z_thr=1.9, use_peak_only=True, spread_cap_mult=0.00025):
    """
    轻量级无未来函数均值回归剥头皮因子:
    mr3 = (z_vwap24 + z_bb10 + z_rsi5) / 3
    只在流动性高且均值回归统计最强的窗口 (09-11 & 14-16 UTC, 或 08-20 UTC) 触发。
    """
    eps = 1e-9
    atr14 = compute_atr(h, l, c, 14)
    atr_s = np.maximum(atr14, eps)
    ma10 = sma(c, 10); std10 = rolling_std(c, 10)
    rsi5 = compute_rsi(c, 5)
    tp = (h + l + c) / 3.0
    vv = np.maximum(v, 1.0)
    vwap24 = sma(tp * vv, 24) / np.maximum(sma(vv, 24), 1.0)

    z_bb10 = np.clip((ma10 - c) / np.maximum(std10, eps), -4.0, 4.0)
    z_vwap24 = np.clip((vwap24 - c) / atr_s, -4.0, 4.0)
    z_rsi5 = (50.0 - rsi5) / 20.0
    mr3 = (z_bb10 + z_vwap24 + z_rsi5) / 3.0

    hours = get_hours_utc(ts_utc)
    if use_peak_only:
        wm = ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))
    else:
        wm = (hours >= 8) & (hours <= 20)
    sp_ok = sp <= np.maximum(0.65, spread_cap_mult * c)

    sig = np.zeros(len(c), dtype=np.int32)
    sig[(mr3 >= z_thr) & wm & sp_ok] = 1
    sig[(mr3 <= -z_thr) & wm & sp_ok] = -1
    return sig, atr14, mr3


def build_asiabox_signals(ts_utc, o, h, l, c, sp, box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0, min_h1_atr_bps=20.0, sl_box=0.65, tp_box=1.2):
    hours = get_hours_utc(ts_utc)
    dates = get_dates_utc(ts_utc)
    h1_atr_bps = compute_h1_atr_bps(ts_utc, h, l, c, 14)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)

    sig = np.zeros(len(c), dtype=np.int32)
    sl_arr = np.full(len(c), np.nan)
    tp_arr = np.full(len(c), np.nan)

    cur_d = -1; bh = -1e9; bl = 1e9; done = False
    t_start = box_end + 1
    for i in range(len(c)):
        if dates[i] != cur_d:
            cur_d = dates[i]; bh = -1e9; bl = 1e9; done = False
        hr = hours[i]
        if 0 <= hr <= box_end:
            bh = max(bh, h[i]); bl = min(bl, l[i])
        elif t_start <= hr <= entry_end and not done and bh > bl and np.isfinite(h1_atr_bps[i]):
            ar = bh - bl
            ar_bps = ar / c[i] * 1e4
            if min_rng_bps <= ar_bps <= max_rng_bps and h1_atr_bps[i] >= min_h1_atr_bps and sp_ok[i]:
                if c[i] > bh:
                    sig[i] = 1; sl_arr[i] = sl_box * ar; tp_arr[i] = tp_box * ar; done = True
                elif c[i] < bl:
                    sig[i] = -1; sl_arr[i] = sl_box * ar; tp_arr[i] = tp_box * ar; done = True
    return sig, sl_arr, tp_arr


def backtest_exact(ts_utc, o, h, l, c, sp, sig, sl_arr, tp_arr, max_hold, eod_hr=-1, comm_bps_rt=0.70, slip_bps_rt=0.25, cost_mult=1.0, cooldown=1):
    n = len(c)
    hours = get_hours_utc(ts_utc)
    trades = []
    i = 50
    while i < n - 2:
        s = int(sig[i])
        sl_d = float(sl_arr[i])
        tp_d = float(tp_arr[i])
        if s == 0 or not np.isfinite(sl_d) or sl_d <= 0.10:
            i += 1
            continue
        e_idx = i + 1
        ep = float(o[e_idx])
        cost_usd = (max(float(sp[e_idx]), 0.12) + ep * (comm_bps_rt + slip_bps_rt) / 1e4) * cost_mult
        sl_p = ep - s * sl_d
        tp_p = ep + s * tp_d
        exit_idx = min(e_idx + max_hold - 1, n - 1)
        gross = 0.0
        reason = "TIME"
        for j in range(e_idx, min(e_idx + max_hold, n)):
            if s > 0:
                if l[j] <= sl_p: gross = sl_p - ep; exit_idx = j; reason = "SL"; break
                if h[j] >= tp_p: gross = tp_p - ep; exit_idx = j; reason = "TP"; break
            else:
                if h[j] >= sl_p: gross = ep - sl_p; exit_idx = j; reason = "SL"; break
                if l[j] <= tp_p: gross = ep - tp_p; exit_idx = j; reason = "TP"; break
            if eod_hr >= 0 and hours[j] >= eod_hr:
                gross = (c[j] - ep) * s; exit_idx = j; reason = "EOD"; break
        else:
            gross = (c[exit_idx] - ep) * s
        net_usd = gross - cost_usd
        trades.append((int(ts_utc[e_idx]), int(ts_utc[exit_idx]), s, net_usd / sl_d, net_usd / ep * 1e4, ep, sl_p, tp_p, reason))
        i = exit_idx + cooldown
    return trades


def backtest_with_m1_resolution(m1_npz, trades_m15, max_hold_sec, eod_hr=-1, comm_bps_rt=0.70, slip_bps_rt=0.25):
    """用真实 M1 分钟线对 M15 交易逐分钟重演，检查是否存在 K 线内先 SL/TP 顺序失真。"""
    m1 = np.load(m1_npz)
    m_ts, m_o, m_h, m_l, m_c, m_sp = m1["ts_utc"], m1["o"], m1["h"], m1["l"], m1["c"], m1["sp"]
    m_hrs = get_hours_utc(m_ts)
    m1_start = int(m_ts[0])
    m1_end = int(m_ts[-1])

    paired = []
    for t in trades_m15:
        e_ts, _, s, r_m15, _, ep_m15, sl_p, tp_p, reason_m15 = t
        if e_ts < m1_start or e_ts + max_hold_sec > m1_end:
            continue
        idx0 = int(np.searchsorted(m_ts, e_ts, side="left"))
        if idx0 >= len(m_ts) or abs(int(m_ts[idx0]) - e_ts) > 120:
            continue
        ep = float(m_o[idx0])
        sl_dist = abs(ep_m15 - sl_p)
        tp_dist = abs(tp_p - ep_m15)
        sl_p_m1 = ep - s * sl_dist
        tp_p_m1 = ep + s * tp_dist
        cost_usd = max(float(m_sp[idx0]), 0.12) + ep * (comm_bps_rt + slip_bps_rt) / 1e4

        gross = None
        reason_m1 = "TIME"
        j = idx0
        end_ts = e_ts + max_hold_sec
        while j < len(m_ts) and int(m_ts[j]) < end_ts:
            if s > 0:
                if m_l[j] <= sl_p_m1: gross = sl_p_m1 - ep; reason_m1 = "SL"; break
                if m_h[j] >= tp_p_m1: gross = tp_p_m1 - ep; reason_m1 = "TP"; break
            else:
                if m_h[j] >= sl_p_m1: gross = ep - sl_p_m1; reason_m1 = "SL"; break
                if m_l[j] <= tp_p_m1: gross = ep - tp_p_m1; reason_m1 = "TP"; break
            if eod_hr >= 0 and m_hrs[j] >= eod_hr and (int(m_ts[j]) // 60) % 15 == 14:
                gross = (m_c[j] - ep) * s; reason_m1 = "EOD"; break
            j += 1
        if gross is None:
            last_j = min(j, len(m_ts) - 1)
            gross = (m_c[last_j] - ep) * s
        r_m1 = (gross - cost_usd) / sl_dist
        paired.append((r_m15, r_m1, reason_m15, reason_m1))
    return paired


def summarize_r(tr_list):
    # compatible with (e_ts, x_ts, s, r, bps, ...)
    sub = [(t[0], t[2], t[3], t[4], 0.0, t[8]) for t in tr_list]
    return summarize_trades(sub)


def audit_strategy(label, ts, o, h, l, c, sp, sig, sl_arr, tp_arr, max_hold, eod_hr, split_ts, m1_npz=None, bar_sec=900):
    print(f"\n================ AUDIT: {label} ================")
    for cm in (1.0, 1.5, 2.0):
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_arr, tp_arr, max_hold, eod_hr=eod_hr, cost_mult=cm)
        is_t = [t for t in tr if t[0] < split_ts]
        oos_t = [t for t in tr if t[0] >= split_ts]
        s_is, s_oos, s_all = summarize_r(is_t), summarize_r(oos_t), summarize_r(tr)
        print(f"  Cost {cm:.1f}x | IS(N={s_is['n']},PF={s_is['pf']},E={s_is['exp_r']:+.3f}R,Sh={s_is['sharpe']:+.2f}) | OOS(N={s_oos['n']},PF={s_oos['pf']},E={s_oos['exp_r']:+.3f}R,WR={s_oos['wr']}%,Sh={s_oos['sharpe']:+.2f},DD={s_oos['dd_r']}R) | ALL(Total={s_all['total_r']:+.1f}R)")

        if cm == 1.0:
            # Top-5 trade removal test
            oos_rs = sorted([t[3] for t in oos_t])
            is_rs = sorted([t[3] for t in is_t])
            if len(oos_rs) > 10 and len(is_rs) > 10:
                print(f"    Top-5 Removed: IS_E={np.mean(is_rs[:-5]):+.3f}R | OOS_E={np.mean(oos_rs[:-5]):+.3f}R")
            # Walk-Forward by 2-month blocks on 2026 or by year on 4yr
            buckets = {}
            for t in tr:
                dt = datetime.fromtimestamp(t[0], tz=timezone.utc)
                key = f"{dt.year}" if (ts[-1] - ts[0]) > 500 * 86400 else f"{dt.year}-{(dt.month-1)//2*2+1:02d}"
                buckets.setdefault(key, []).append(t[3])
            wf_str = " | ".join([f"{k}:N={len(v)},E={np.mean(v):+.3f}R" for k, v in sorted(buckets.items())])
            print(f"    Walk-Forward: {wf_str}")

            # M1 Resolution Check
            if m1_npz is not None:
                paired = backtest_with_m1_resolution(m1_npz, tr, max_hold * bar_sec, eod_hr=eod_hr)
                if paired:
                    r15 = [p[0] for p in paired]
                    r1 = [p[1] for p in paired]
                    agree = sum(1 for p in paired if p[2] == p[3])
                    print(f"    M1 Intra-Bar Audit (Sep-Dec 2026, N={len(paired)}): M15_E={np.mean(r15):+.3f}R vs M1_Exact_E={np.mean(r1):+.3f}R (ReasonAgree={agree}/{len(paired)})")


if __name__ == "__main__":
    m15_path = os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz")
    m5_path = os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz")
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")
    dg_path = os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz")

    # 1. Parameter Plateau for MR3 Scalp on MT5 M15
    d = np.load(m15_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())

    print("=== MR3 Scalp Parameter Plateau (MT5 M15 2026) ===")
    for thr in (1.4, 1.6, 1.8, 2.0):
        for sl_a, tp_a, mh in [(2.5, 1.2, 4), (2.5, 1.5, 4), (3.0, 1.5, 4), (3.0, 1.8, 4), (3.0, 1.2, 6)]:
            sig, atr14, _ = build_mr_scalp_signals(ts, o, h, l, c, v, sp, z_thr=thr, use_peak_only=True)
            tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a * atr14, tp_a * atr14, mh)
            s_is = summarize_r([t for t in tr if t[0] < split_26])
            s_oos = summarize_r([t for t in tr if t[0] >= split_26])
            ok = "OK" if (s_is["exp_r"] > 0 and s_oos["exp_r"] > 0) else "  "
            print(f"  [{ok}] T={thr:.1f} SL={sl_a:.1f} TP={tp_a:.1f} H={mh} | IS(N={s_is['n']:3d},PF={s_is['pf']:.2f},E={s_is['exp_r']:+.3f}R,Sh={s_is['sharpe']:+.2f}) | OOS(N={s_oos['n']:3d},PF={s_oos['pf']:.2f},E={s_oos['exp_r']:+.3f}R,WR={s_oos['wr']:.1f}%,Sh={s_oos['sharpe']:+.2f})")

    # 2. Parameter Plateau for AsiaBox on MT5 M15
    print("\n=== AsiaBox Parameter Plateau (MT5 M15 2026, box_end=5, min_h1=20bp) ===")
    for sl_b in (0.5, 0.6, 0.7, 0.8):
        for tp_b in (1.0, 1.2, 1.4, 1.6):
            sig_a, sl_a, tp_a = build_asiabox_signals(ts, o, h, l, c, sp, box_end=5, min_h1_atr_bps=20.0, sl_box=sl_b, tp_box=tp_b)
            tr = backtest_exact(ts, o, h, l, c, sp, sig_a, sl_a, tp_a, 56, eod_hr=16)
            s_is = summarize_r([t for t in tr if t[0] < split_26])
            s_oos = summarize_r([t for t in tr if t[0] >= split_26])
            ok = "OK" if (s_is["exp_r"] > 0 and s_oos["exp_r"] > 0) else "  "
            print(f"  [{ok}] SL={sl_b:.1f} TP={tp_b:.1f} | IS(N={s_is['n']:3d},PF={s_is['pf']:.2f},E={s_is['exp_r']:+.3f}R,Sh={s_is['sharpe']:+.2f}) | OOS(N={s_oos['n']:3d},PF={s_oos['pf']:.2f},E={s_oos['exp_r']:+.3f}R,WR={s_oos['wr']:.1f}%,Sh={s_oos['sharpe']:+.2f})")

    # 3. Deep Audit of Selected Defaults on MT5 M15, MT5 M5, and DG 4yr M15!
    sig_mr, atr_m15, _ = build_mr_scalp_signals(ts, o, h, l, c, v, sp, z_thr=1.6, use_peak_only=True)
    audit_strategy("Engine2_MR3_Scalp (MT5 M15)", ts, o, h, l, c, sp, sig_mr, 3.0 * atr_m15, 1.5 * atr_m15, 4, -1, split_26, m1_npz=m1_path, bar_sec=900)

    sig_ab, sl_ab, tp_ab = build_asiabox_signals(ts, o, h, l, c, sp, box_end=5, min_h1_atr_bps=20.0, sl_box=0.7, tp_box=1.2)
    audit_strategy("Engine1_AsiaBox_B5 (MT5 M15)", ts, o, h, l, c, sp, sig_ab, sl_ab, tp_ab, 56, 16, split_26, m1_npz=m1_path, bar_sec=900)

    sig_ab6, sl_ab6, tp_ab6 = build_asiabox_signals(ts, o, h, l, c, sp, box_end=6, min_h1_atr_bps=20.0, sl_box=0.6, tp_box=1.1)
    audit_strategy("Engine1_AsiaBox_B6 (MT5 M15)", ts, o, h, l, c, sp, sig_ab6, sl_ab6, tp_ab6, 56, 16, split_26, m1_npz=m1_path, bar_sec=900)

    # Portfolio Correlation & Combined Risk-Adjusted Performance (M15 2026)
    tr_e1 = backtest_exact(ts, o, h, l, c, sp, sig_ab, sl_ab, tp_ab, 56, eod_hr=16)
    tr_e2 = backtest_exact(ts, o, h, l, c, sp, sig_mr, 3.0 * atr_m15, 1.5 * atr_m15, 4, eod_hr=-1)
    # Daily R aggregation
    d1, d2 = {}, {}
    for t in tr_e1: d1[t[0] // 86400] = d1.get(t[0] // 86400, 0.0) + t[3]
    for t in tr_e2: d2[t[0] // 86400] = d2.get(t[0] // 86400, 0.0) + t[3]
    all_days = sorted(set(d1.keys()) | set(d2.keys()))
    a1 = np.array([d1.get(k, 0.0) for k in all_days])
    a2 = np.array([d2.get(k, 0.0) for k in all_days])
    corr = float(np.corrcoef(a1, a2)[0, 1])
    comb_tr = sorted(tr_e1 + tr_e2, key=lambda x: x[0])
    s_c_is = summarize_r([t for t in comb_tr if t[0] < split_26])
    s_c_oos = summarize_r([t for t in comb_tr if t[0] >= split_26])
    print(f"\n=== Combined Dual-Engine Portfolio (MT5 M15 2026) ===")
    print(f"  Daily Return Correlation(Engine1, Engine2): {corr:+.4f}")
    print(f"  Combined IS : N={s_c_is['n']}, PF={s_c_is['pf']}, E={s_c_is['exp_r']:+.3f}R, Total={s_c_is['total_r']:+.1f}R, Sh={s_c_is['sharpe']:+.2f}, DD={s_c_is['dd_r']}R")
    print(f"  Combined OOS: N={s_c_oos['n']}, PF={s_c_oos['pf']}, E={s_c_oos['exp_r']:+.3f}R, WR={s_c_oos['wr']}%, Total={s_c_oos['total_r']:+.1f}R, Sh={s_c_oos['sharpe']:+.2f}, DD={s_c_oos['dd_r']}R")

    # Also test Engine 1 & Engine 2 on MT5 M5 (2026) and DG 4yr M15 (2022-2026)
    d5 = np.load(m5_path)
    ts5, o5, h5, l5, c5, v5, sp5 = d5["ts_utc"], d5["o"], d5["h"], d5["l"], d5["c"], d5["v"], d5["sp"]
    sig_ab5, sl_ab5, tp_ab5 = build_asiabox_signals(ts5, o5, h5, l5, c5, sp5, box_end=5, min_h1_atr_bps=20.0, sl_box=0.7, tp_box=1.2)
    audit_strategy("Engine1_AsiaBox_B5 (MT5 M5)", ts5, o5, h5, l5, c5, sp5, sig_ab5, sl_ab5, tp_ab5, 168, 16, split_26, m1_npz=m1_path, bar_sec=300)

    ddg = np.load(dg_path)
    tsg, og, hg, lg, cg, vg, spg = ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"]
    split_dg = int(datetime(2025, 7, 1, tzinfo=timezone.utc).timestamp())
    sig_abg, sl_abg, tp_abg = build_asiabox_signals(tsg, og, hg, lg, cg, spg, box_end=5, min_h1_atr_bps=22.0, sl_box=0.7, tp_box=1.2)
    audit_strategy("Engine1_AsiaBox_B5 (DG 4yr M15)", tsg, og, hg, lg, cg, spg, sig_abg, sl_abg, tp_abg, 56, 16, split_dg)

    sig_mrg, atr_mrg, _ = build_mr_scalp_signals(tsg, og, hg, lg, cg, vg, spg, z_thr=1.8, use_peak_only=True)
    audit_strategy("Engine2_MR3_Scalp (DG 4yr M15)", tsg, og, hg, lg, cg, spg, sig_mrg, 3.0 * atr_mrg, 1.5 * atr_mrg, 4, -1, split_dg)
