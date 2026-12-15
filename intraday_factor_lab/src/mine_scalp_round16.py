# -*- coding: utf-8 -*-
"""
Round 16 (Cycle 3):
1. 对 Round 15 高分候选策略 (V_AsiaMom, W_H1Dir_z_bb10, U_BrkRetest20) 进行终极审计:
   - 1.0x / 1.5x / 2.0x 成本压力测试 (2026 MT5 与 2022-2026 四年 DG)
   - Top-5 最佳交易剔除测试
   - 2026 双月 Walk-Forward 与 2022-2026 逐年表现
   - 2026-09~12 M1 逐分钟路径精确复核
   - 与 Cycle 1 (GoldAsianBreakoutBot, M15) 及 Cycle 2 (GoldTrendRsiScalperBot, M5) 的日收益相关性
   - cTrader M15/M30 跨经纪商验证
2. 同时扫描 4 类与 Cycle 1/Cycle 2 机制正交的新因子家族 (Y1..Y4):
   - Y1: 波动率压缩突破 (ATR5/ATR30 压缩后突破)
   - Y2: 错峰均值回归 (亚盘静默 01-05 UTC / 美盘尾盘 17-20 UTC)
   - Y3: 流动性扫损反转 (假突破刺穿前N根高低点后收回)
   - Y4: 欧盘上午箱体 (07-11 UTC) 于美盘 (12-17 UTC) 突破
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"
STEPS_BASE = r"C:\Users\liaohang\.gemini\antigravity\brain\464414aa-4b68-48c1-9f06-e468c9a8bc1b\.system_generated\steps"

from mine_scalp_round1 import ema, sma, rolling_std, rolling_max, rolling_min, compute_atr, compute_rsi
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round3 import build_composite_alpha
from mine_scalp_round4 import build_h1_trend
from mine_scalp_round5 import backtest_trailing_or_wide
from mine_scalp_round7 import compute_h1_atr_bps
from mine_scalp_round8 import build_asiabox_signals, backtest_exact, summarize_r
from mine_scalp_round10 import monte_carlo_dd
from mine_scalp_round14 import build_m5_rsi_scalp_signals
from mine_scalp_round15 import resample_to_m30


def trades_to_daily_map(tr_list):
    """按交易平仓/开仓日(UTC day integer)聚合日总R。统一按开仓UTC日期聚合。"""
    m = {}
    for t in tr_list:
        d = int(t[0]) // 86400
        m[d] = m.get(d, 0.0) + float(t[3])
    return m


def calc_daily_corr(tr_a, tr_b):
    ma = trades_to_daily_map(tr_a)
    mb = trades_to_daily_map(tr_b)
    days = sorted(set(ma.keys()) | set(mb.keys()))
    if len(days) < 15:
        return 0.0
    xa = np.array([ma.get(d, 0.0) for d in days], dtype=np.float64)
    xb = np.array([mb.get(d, 0.0) for d in days], dtype=np.float64)
    if np.std(xa) < 1e-12 or np.std(xb) < 1e-12:
        return 0.0
    return float(np.corrcoef(xa, xb)[0, 1])


def m1_audit_bar(m1_npz, trades, max_hold_sec, eod_hr=-1, bar_min=30, comm_bps_rt=0.70, slip_bps_rt=0.25):
    m1 = np.load(m1_npz)
    m_ts, m_o, m_h, m_l, m_c, m_sp = m1["ts_utc"], m1["o"], m1["h"], m1["l"], m1["c"], m1["sp"]
    m_hrs = get_hours_utc(m_ts)
    m1_start, m1_end = int(m_ts[0]), int(m_ts[-1])

    paired = []
    for t in trades:
        e_ts, _, s, r_bar, _, ep_bar, sl_p, tp_p, reason_bar = t
        if e_ts < m1_start or e_ts + max_hold_sec > m1_end:
            continue
        idx0 = int(np.searchsorted(m_ts, e_ts, side="left"))
        if idx0 >= len(m_ts) or abs(int(m_ts[idx0]) - e_ts) > 120:
            continue
        ep = float(m_o[idx0])
        sl_dist = abs(ep_bar - sl_p)
        tp_dist = abs(tp_p - ep_bar)
        sl_m1 = ep - s * sl_dist
        tp_m1 = ep + s * tp_dist
        cost_usd = max(float(m_sp[idx0]), 0.12) + ep * (comm_bps_rt + slip_bps_rt) / 1e4

        gross = None
        reason_m1 = "TIME"
        j = idx0
        end_ts = e_ts + max_hold_sec
        while j < len(m_ts) and int(m_ts[j]) < end_ts:
            if s > 0:
                if m_l[j] <= sl_m1: gross = sl_m1 - ep; reason_m1 = "SL"; break
                if m_h[j] >= tp_m1: gross = tp_m1 - ep; reason_m1 = "TP"; break
            else:
                if m_h[j] >= sl_m1: gross = ep - sl_m1; reason_m1 = "SL"; break
                if m_l[j] <= tp_m1: gross = ep - tp_m1; reason_m1 = "TP"; break
            if eod_hr >= 0 and m_hrs[j] >= eod_hr and (int(m_ts[j]) // 60) % bar_min == (bar_min - 1):
                gross = (m_c[j] - ep) * s; reason_m1 = "EOD"; break
            j += 1
        if gross is None:
            last_j = min(j, len(m_ts) - 1)
            gross = (m_c[last_j] - ep) * s
        r_m1 = (gross - cost_usd) / sl_dist
        paired.append((r_bar, r_m1, reason_bar, reason_m1))
    return paired


def build_v_asiamom(ts, o, h, l, c, sp, min_ret_bps=25.0, min_h1_bps=28.0, sl_atr=2.0, tp_atr=2.5, max_sp=0.65):
    atr14 = compute_atr(h, l, c, 14)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sp_ok = sp <= np.maximum(max_sp, 0.00025 * c)
    vg = np.isfinite(h1_atr_bps) & (h1_atr_bps >= min_h1_bps)

    sig = np.zeros(len(c), dtype=np.int32)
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
                sig[idx] = 1; traded = True
            elif ret_bps <= -min_ret_bps:
                sig[idx] = -1; traded = True
    return sig, sl_atr * atr14, tp_atr * atr14


def build_w_h1dir_bb10(ts, o, h, l, c, v, sp, thr=1.7, min_h1_bps=28.0, sl_atr=2.5, tp_atr=1.5):
    atr14 = compute_atr(h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    hours = get_hours_utc(ts)
    wm = ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))
    vg = np.isfinite(h1_atr_bps) & (h1_atr_bps >= min_h1_bps)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(h1_dir > 0) & (comp["z_bb10"] >= thr) & wm & vg & sp_ok] = 1
    sig[(h1_dir < 0) & (comp["z_bb10"] <= -thr) & wm & vg & sp_ok] = -1
    return sig, sl_atr * atr14, tp_atr * atr14


def deep_audit(label, ts, o, h, l, c, sp, sig, sl_arr, tp_arr, max_hold, eod_hr, split_ts,
               tr_c1, tr_c2, m1_path=None, bar_min=30):
    print(f"\n================ DEEP AUDIT: {label} ================")
    out = {"label": label}
    for cm in (1.0, 1.5, 2.0):
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_arr, tp_arr, max_hold, eod_hr=eod_hr, cost_mult=cm)
        is_t = [t for t in tr if t[0] < split_ts]
        oos_t = [t for t in tr if t[0] >= split_ts]
        s_is, s_oos, s_all = summarize_r(is_t), summarize_r(oos_t), summarize_r(tr)
        print(f"  Cost {cm:.1f}x | IS(N={s_is['n']},PF={s_is['pf']},E={s_is['exp_r']:+.4f}R,Sh={s_is['sharpe']:+.2f}) | OOS(N={s_oos['n']},PF={s_oos['pf']},E={s_oos['exp_r']:+.4f}R,WR={s_oos['wr']}%,Sh={s_oos['sharpe']:+.2f},DD={s_oos['dd_r']}R,L={s_oos['long_r']:+.3f}/S={s_oos['short_r']:+.3f}) | ALL(Tot={s_all['total_r']:+.2f}R,PF={s_all['pf']},DD={s_all['dd_r']}R)")
        out[f"cost_{cm:.1f}x"] = {"IS": s_is, "OOS": s_oos, "ALL": s_all}
        if cm == 1.0:
            c_vs_1 = calc_daily_corr(tr, tr_c1) if tr_c1 else None
            c_vs_2 = calc_daily_corr(tr, tr_c2) if tr_c2 else None
            out["corr_c1"] = round(c_vs_1, 4) if c_vs_1 is not None else None
            out["corr_c2"] = round(c_vs_2, 4) if c_vs_2 is not None else None
            print(f"    Daily Corr -> vs Cycle1(AsiaBox)={out['corr_c1']} | vs Cycle2(M5 RSI5)={out['corr_c2']}")

            is_rs = sorted([t[3] for t in is_t])
            oos_rs = sorted([t[3] for t in oos_t])
            if len(is_rs) > 10 and len(oos_rs) > 10:
                t5_is = round(float(np.mean(is_rs[:-5])), 4)
                t5_oos = round(float(np.mean(oos_rs[:-5])), 4)
                out["top5_removed"] = {"IS": t5_is, "OOS": t5_oos}
                print(f"    Top-5 Removed: IS={t5_is:+.4f}R | OOS={t5_oos:+.4f}R")

            if len(tr) >= 15:
                mc = monte_carlo_dd(np.array([t[3] for t in tr], dtype=np.float64))
                out["monte_carlo"] = mc
                print(f"    MonteCarlo DD(N={len(tr)}): median={mc['mc_dd_median']}, p95={mc['mc_dd_p95']}, p99={mc['mc_dd_p99']}")

            buckets = {}
            is_multiyear = (int(ts[-1]) - int(ts[0])) > 500 * 86400
            for t in tr:
                dt = datetime.fromtimestamp(t[0], tz=timezone.utc)
                k = f"{dt.year}" if is_multiyear else f"{dt.year}-{(dt.month-1)//2*2+1:02d}"
                buckets.setdefault(k, []).append(t[3])
            wf = {k: {"n": len(v), "e": round(float(np.mean(v)), 4), "tot": round(float(np.sum(v)), 2)} for k, v in sorted(buckets.items())}
            out["walk_forward"] = wf
            print("    WF: " + " | ".join([f"{k}:N={w['n']},E={w['e']:+.3f}R,Tot={w['tot']:+.1f}R" for k, w in wf.items()]))

            if m1_path is not None:
                paired = m1_audit_bar(m1_path, tr, max_hold * bar_min * 60, eod_hr=eod_hr, bar_min=bar_min)
                if paired:
                    m_bar = float(np.mean([p[0] for p in paired]))
                    m_m1 = float(np.mean([p[1] for p in paired]))
                    ag = sum(1 for p in paired if p[2] == p[3])
                    out["m1_audit"] = {"n": len(paired), "bar_e": round(m_bar, 4), "m1_e": round(m_m1, 4), "agree": f"{ag}/{len(paired)}"}
                    print(f"    M1 Intra-Bar Audit (Sep-Dec 2026, N={len(paired)}): Bar_E={m_bar:+.4f}R vs M1_E={m_m1:+.4f}R (Agree={ag}/{len(paired)})")
    return out


def scan_orthogonal_y(name, ts, o, h, l, c, v, sp, split_ts, bars_per_hour, tr_c1, tr_c2):
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    atr5 = compute_atr(h, l, c, 5)
    atr30 = compute_atr(h, l, c, 30)
    rsi5 = compute_rsi(c, 5)
    ma10 = sma(c, 10); std10 = rolling_std(c, 10)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)
    vg25 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 25.0)
    vg28 = np.isfinite(h1_atr_bps) & (h1_atr_bps >= 28.0)

    cands = []
    # Y1: Volatility Compression Squeeze Breakout (ATR5 / ATR30 < 0.72 -> break 12-bar HH/LL + H1 trend)
    hh12 = np.roll(rolling_max(h, 12), 1)
    ll12 = np.roll(rolling_min(l, 12), 1)
    comp_prev = np.roll(atr5 / np.maximum(atr30, 1e-9), 1) < 0.72
    for vg_n, vg in [("VG25", vg25), ("VG28", vg28)]:
        sig = np.zeros(len(c), dtype=np.int32)
        wm = (hours >= 8) & (hours <= 18)
        sig[comp_prev & (c > hh12) & (h1_dir > 0) & wm & vg & sp_ok] = 1
        sig[comp_prev & (c < ll12) & (h1_dir < 0) & wm & vg & sp_ok] = -1
        for sl_a, tp_a, mh in [(1.5, 2.0, 8 * bars_per_hour), (2.0, 2.5, 10 * bars_per_hour)]:
            cands.append((f"Y1_SqueezeBrk_{vg_n}_SL{sl_a}_TP{tp_a}", sig, sl_a * atr14, tp_a * atr14, mh, -1))

    # Y2: Off-Peak Mean Reversion (Asian Calm 01-05 UTC OR Late NY 17-20 UTC)
    z_bb10 = np.clip((ma10 - c) / np.maximum(std10, 1e-9), -4.0, 4.0)
    for sess, wm in [("Asia0105", (hours >= 1) & (hours <= 5)), ("LateNY1720", (hours >= 17) & (hours <= 20))]:
        for use_h1 in (False, True):
            for thr in (1.7, 2.0):
                sig = np.zeros(len(c), dtype=np.int32)
                if use_h1:
                    sig[(h1_dir > 0) & (z_bb10 >= thr) & wm & vg25 & sp_ok] = 1
                    sig[(h1_dir < 0) & (z_bb10 <= -thr) & wm & vg25 & sp_ok] = -1
                else:
                    sig[(z_bb10 >= thr) & wm & vg25 & sp_ok] = 1
                    sig[(z_bb10 <= -thr) & wm & vg25 & sp_ok] = -1
                cands.append((f"Y2_{sess}_H1{int(use_h1)}_T{thr}", sig, 2.5 * atr14, 1.5 * atr14, 4 * bars_per_hour, -1))

    # Y3: Liquidity Sweep Failure / Stop-Hunt Reversal
    for lb in (16, 24):
        hhn = np.roll(rolling_max(h, lb), 1)
        lln = np.roll(rolling_min(l, lb), 1)
        for use_h1 in (False, True):
            sig = np.zeros(len(c), dtype=np.int32)
            wm = (hours >= 7) & (hours <= 18)
            long_sweep = (l < lln - 0.15 * atr14) & (c > lln) & (c > o) & wm & vg25 & sp_ok
            short_sweep = (h > hhn + 0.15 * atr14) & (c < hhn) & (c < o) & wm & vg25 & sp_ok
            if use_h1:
                long_sweep &= (h1_dir > 0)
                short_sweep &= (h1_dir < 0)
            sig[long_sweep] = 1
            sig[short_sweep] = -1
            for sl_a, tp_a in [(1.5, 2.0), (2.0, 2.0), (2.0, 1.5)]:
                cands.append((f"Y3_LiqSweep{lb}_H1{int(use_h1)}_SL{sl_a}_TP{tp_a}", sig, sl_a * atr14, tp_a * atr14, 6 * bars_per_hour, -1))

    # Y4: London-Morning Box (07-11 UTC) Breakout at NY Session (12-17 UTC, EOD 21 UTC)
    for use_h1 in (False, True):
        for sl_b, tp_b in [(0.65, 1.2), (0.8, 1.4)]:
            sig = np.zeros(len(c), dtype=np.int32)
            sl_a = np.full(len(c), np.nan)
            tp_a = np.full(len(c), np.nan)
            cur_d = -1; bh = -1e9; bl = 1e9; done = False
            for idx in range(len(c)):
                if dates[idx] != cur_d:
                    cur_d = dates[idx]; bh = -1e9; bl = 1e9; done = False
                hr = hours[idx]
                if 7 <= hr <= 11:
                    bh = max(bh, h[idx]); bl = min(bl, l[idx])
                elif 12 <= hr <= 17 and not done and bh > bl and vg25[idx] and sp_ok[idx]:
                    ar = bh - bl
                    ar_bps = ar / c[idx] * 1e4
                    if 20.0 <= ar_bps <= 220.0:
                        if c[idx] > bh and (not use_h1 or h1_dir[idx] > 0):
                            sig[idx] = 1; sl_a[idx] = sl_b * ar; tp_a[idx] = tp_b * ar; done = True
                        elif c[idx] < bl and (not use_h1 or h1_dir[idx] < 0):
                            sig[idx] = -1; sl_a[idx] = sl_b * ar; tp_a[idx] = tp_b * ar; done = True
            cands.append((f"Y4_LonBoxNY_H1{int(use_h1)}_SL{sl_b}_TP{tp_b}", sig, sl_a, tp_a, 10 * bars_per_hour, 21))

    print(f"\n=== Orthogonal Scan Y1..Y4 on {name} (cands={len(cands)}) ===")
    passed = []
    for sname, sig, sl_a, tp_a, mh, eod_hr in cands:
        res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, sl_a, tp_a, mh, split_ts, 0.0, 0.0, eod_hr)
        tr_all = res["trades"]
        is_r, oos_r = res["IS"], res["OOS"]
        if is_r["exp_r"] > 0 and oos_r["exp_r"] > 0 and is_r["n"] >= 35 and oos_r["n"] >= 25:
            tr_std = [(t[0], t[0], t[1], t[2], t[3], 0.0, 0.0, 0.0, "X") for t in tr_all]
            c1 = calc_daily_corr(tr_std, tr_c1) if tr_c1 else 0.0
            c2 = calc_daily_corr(tr_std, tr_c2) if tr_c2 else 0.0
            passed.append((min(is_r["sharpe"], oos_r["sharpe"]), sname, is_r, oos_r, c1, c2))
    passed.sort(reverse=True, key=lambda x: x[0])
    print(f"  PASSED(IS>0 & OOS>0) = {len(passed)}")
    for _, sname, is_r, oos_r, c1, c2 in passed[:12]:
        print(f"  {sname:36s} | IS(N={is_r['n']:3d},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+.2f}) | OOS(N={oos_r['n']:3d},PF={oos_r['pf']:.2f},E={oos_r['exp_r']:+.3f}R,Sh={oos_r['sharpe']:+.2f},L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f}) | CorrC1={c1:+.3f},C2={c2:+.3f}")
    return passed


def check_ctrader_m15_v_asiamom():
    seen = {}
    for sid in [75, 90, 96]:
        p = os.path.join(STEPS_BASE, str(sid), "output.txt")
        if os.path.exists(p):
            for b in json.loads(open(p, encoding="utf-8").read()).get("bars", []):
                seen[b["timestamp"]] = b
    items = [seen[k] for k in sorted(seen.keys())]
    ts = np.array([int(datetime.fromisoformat(b["timestamp"].replace("Z", "+00:00")).timestamp()) for b in items], dtype=np.int64)
    o = np.array([b["open"] for b in items], dtype=np.float64)
    h = np.array([b["high"] for b in items], dtype=np.float64)
    l = np.array([b["low"] for b in items], dtype=np.float64)
    c = np.array([b["close"] for b in items], dtype=np.float64)
    v = np.array([b.get("tickVolume", 1.0) for b in items], dtype=np.float64)
    sp = np.full_like(c, 0.14)
    ts30, o30, h30, l30, c30, v30, sp30 = resample_to_m30(ts, o, h, l, c, v, sp)

    sig, sl_a, tp_a = build_v_asiamom(ts30, o30, h30, l30, c30, sp30, 25.0, 28.0, 2.0, 2.5)
    tr_ct = backtest_exact(ts30, o30, h30, l30, c30, sp30, sig, sl_a, tp_a, 24, eod_hr=16)

    d15 = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    mask = (d15["ts_utc"] >= ts[0] - 3600) & (d15["ts_utc"] <= ts[-1] + 3600)
    tsm, om, hm, lm, cm, vm, spm = resample_to_m30(d15["ts_utc"][mask], d15["o"][mask], d15["h"][mask], d15["l"][mask], d15["c"][mask], d15["v"][mask], d15["sp"][mask])
    sig_m, sl_m, tp_m = build_v_asiamom(tsm, om, hm, lm, cm, spm, 25.0, 28.0, 2.0, 2.5)
    tr_mt = backtest_exact(tsm, om, hm, lm, cm, spm, sig_m, sl_m, tp_m, 24, eod_hr=16)
    warm = int(ts[0]) + 48 * 3600
    print(f"\n=== cTrader M30 (Resampled from M15) Parity for V_AsiaMom_VG28_R25_SL2.0_TP2.5_E16 ===")
    print(f"  Window: {items[0]['timestamp']} -> {items[-1]['timestamp']}")
    print("  cTrader M30:", summarize_r([t for t in tr_ct if t[0] >= warm]))
    print("  MT5     M30:", summarize_r([t for t in tr_mt if t[0] >= warm]))


if __name__ == "__main__":
    d5 = np.load(os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"))
    d15 = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    ddg = np.load(os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"))
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")

    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    split_dg = int(datetime(2025, 7, 1, tzinfo=timezone.utc).timestamp())

    # Reference Cycle 1 (GoldAsianBreakoutBot M15) & Cycle 2 (GoldTrendRsiScalperBot M5)
    sig_c1_26, sl_c1_26, tp_c1_26 = build_asiabox_signals(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.2)
    tr_c1_26 = backtest_exact(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], sig_c1_26, sl_c1_26, tp_c1_26, 48, eod_hr=21)

    sig_c1_dg, sl_c1_dg, tp_c1_dg = build_asiabox_signals(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.2)
    tr_c1_dg = backtest_exact(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], sig_c1_dg, sl_c1_dg, tp_c1_dg, 48, eod_hr=21)

    sig_c2_26, atr_c2_26 = build_m5_rsi_scalp_signals(d5["ts_utc"], d5["h"], d5["l"], d5["c"], d5["sp"], rsi_period=5, oversold=17.0, overbought=83.0, min_h1_bps=25.0, max_spread_usd=0.65)
    tr_c2_26 = backtest_exact(d5["ts_utc"], d5["o"], d5["h"], d5["l"], d5["c"], d5["sp"], sig_c2_26, 2.5 * atr_c2_26, 1.5 * atr_c2_26, 6)

    # M30 resampled sets
    ts30_26, o30_26, h30_26, l30_26, c30_26, v30_26, sp30_26 = resample_to_m30(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"])
    ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, v30_dg, sp30_dg = resample_to_m30(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"])

    audit_results = {}

    # 1. Deep audit V_AsiaMom variants on MT5 M30 & DG 4yr M30
    for min_ret, sl_a, tp_a, eod in [(25.0, 2.0, 2.5, 16), (15.0, 2.0, 2.5, 16), (25.0, 2.0, 2.0, 15)]:
        lbl = f"V_AsiaMom_M30_R{int(min_ret)}_SL{sl_a}_TP{tp_a}_E{eod}"
        s26, sl26, tp26 = build_v_asiamom(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, min_ret, 28.0, sl_a, tp_a)
        audit_results[lbl + "_MT5"] = deep_audit(lbl + " [MT5 M30 2026]", ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, s26, sl26, tp26, 24, eod, split_26, tr_c1_26, tr_c2_26, m1_path, 30)

        sdg, sldg, tpdg = build_v_asiamom(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, min_ret, 28.0, sl_a, tp_a)
        audit_results[lbl + "_DG"] = deep_audit(lbl + " [DG M30 4yr]", ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, sdg, sldg, tpdg, 24, eod, split_dg, tr_c1_dg, None, None, 30)

    # 2. Deep audit W_H1Dir_z_bb10_PEAK on MT5 M15 & M30 + DG M15
    s_w15, sl_w15, tp_w15 = build_w_h1dir_bb10(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"], 1.7, 28.0, 2.5, 1.5)
    audit_results["W_M15_MT5"] = deep_audit("W_H1Dir_z_bb10_PEAK_T1.7 [MT5 M15 2026]", d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], s_w15, sl_w15, tp_w15, 6, -1, split_26, tr_c1_26, tr_c2_26, m1_path, 15)

    s_wdg, sl_wdg, tp_wdg = build_w_h1dir_bb10(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"], 1.7, 28.0, 2.5, 1.5)
    audit_results["W_M15_DG"] = deep_audit("W_H1Dir_z_bb10_PEAK_T1.7 [DG M15 4yr]", ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], s_wdg, sl_wdg, tp_wdg, 6, -1, split_dg, tr_c1_dg, None, None, 15)

    check_ctrader_m15_v_asiamom()

    # 3. Scan Orthogonal Families Y1..Y4 on MT5 M15, MT5 M30, DG M15, DG M30
    scan_orthogonal_y("MT5 M15 2026", d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"], split_26, 4, tr_c1_26, tr_c2_26)
    scan_orthogonal_y("MT5 M30 2026", ts30_26, o30_26, h30_26, l30_26, c30_26, v30_26, sp30_26, split_26, 2, tr_c1_26, tr_c2_26)
    scan_orthogonal_y("DG M15 4yr", ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"], split_dg, 4, tr_c1_dg, None)
    scan_orthogonal_y("DG M30 4yr", ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, v30_dg, sp30_dg, split_dg, 2, tr_c1_dg, None)

    with open(os.path.join(OUT_DIR, "round16_audit.json"), "w", encoding="utf-8") as f:
        json.dump(audit_results, f, indent=2)
