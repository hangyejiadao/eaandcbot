# -*- coding: utf-8 -*-
"""
Round 4: 六大短线/剥头皮假设深度迭代回测 (使用真实按名义价值比例佣金 + 实盘点差):
- Alpha A: 时段条件化均值回归 + 均线均值平仓 / 反转确认
- Alpha B: H1 趋势过滤 + M5/M15 超卖/超买回调剥头皮
- Alpha C: 亚盘箱体突破 (M5 / M15 / 4yr M15 精确箱体止盈止损 + 过滤器增强)
- Alpha D: 波动率压缩突破 + 移动止损 (修正前瞻窗口)
- Alpha E: 流动性时段反转 + 衰竭影线 (Sweep / Exhaustion Scalp)
- Alpha F: 样本内正则化线性多因子评分 (strict IS fit -> OOS test)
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


def summarize_trades(sub):
    if len(sub) < 20:
        return {"n": len(sub), "pf": 0.0, "exp_r": -9.0, "total_r": 0.0, "wr": 0.0, "sharpe": -9.0, "dd_r": 99.0, "long_r": 0.0, "short_r": 0.0, "net_bps": -99.0}
    rs = np.array([x[2] for x in sub], dtype=np.float64)
    bps = np.array([x[3] for x in sub], dtype=np.float64)
    dirs = np.array([x[1] for x in sub], dtype=np.int32)
    wins = rs[rs > 0]
    losses = rs[rs < 0]
    pf = float(np.sum(wins) / max(1e-9, -np.sum(losses)))
    wr = float(np.mean(rs > 0))
    eq = np.cumsum(rs)
    peak = np.maximum.accumulate(np.insert(eq, 0, 0.0))[1:]
    dd_r = float(np.max(peak - eq))
    span_days = max(1.0, (sub[-1][0] - sub[0][0]) / 86400.0)
    tpy = len(sub) * (365.25 / span_days)
    sharpe = float((np.mean(rs) / max(1e-9, np.std(rs, ddof=1))) * np.sqrt(tpy))
    l_r = float(np.mean(rs[dirs > 0])) if np.any(dirs > 0) else 0.0
    s_r = float(np.mean(rs[dirs < 0])) if np.any(dirs < 0) else 0.0
    return {
        "n": len(sub),
        "pf": round(pf, 3),
        "exp_r": round(float(np.mean(rs)), 4),
        "net_bps": round(float(np.mean(bps)), 2),
        "total_r": round(float(np.sum(rs)), 2),
        "wr": round(wr * 100, 1),
        "sharpe": round(sharpe, 2),
        "dd_r": round(dd_r, 2),
        "long_r": round(l_r, 4),
        "short_r": round(s_r, 4),
    }


def backtest_flexible(
    ts_utc, o, h, l, c, sp,
    signals,
    sl_dist_arr,
    tp_dist_arr,
    max_hold: int,
    split_ts: int,
    comm_bps_rt: float = 0.70,   # cTrader $35/M one-side = 0.70 bps round-turn
    slip_bps_rt: float = 0.25,   # conservative slippage
    mean_exit_series=None,       # optional series (e.g. EMA10/VWAP) to exit when touched favorably
    be_trigger_r: float = 0.0,   # move SL to BE+0.05R when MFE >= be_trigger_r * sl_dist
    trail_r: float = 0.0,        # if >0, trailing stop distance in R once MFE >= be_trigger_r
    eod_utc_hour: int = -1,      # if >=0, force exit at close of bar with hour >= eod_utc_hour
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
        if sig == 0 or not np.isfinite(sl_dist) or sl_dist <= 0.10 or not np.isfinite(tp_dist):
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
        be_armed = False
        exit_idx = min(entry_idx + max_hold - 1, n - 1)
        gross_usd = 0.0
        reason = "TIME"

        for j in range(entry_idx, min(entry_idx + max_hold, n)):
            if sig > 0:
                if l[j] <= sl_p:
                    gross_usd = sl_p - entry_p
                    exit_idx = j
                    reason = "SL"
                    break
                if h[j] >= tp_p:
                    gross_usd = tp_p - entry_p
                    exit_idx = j
                    reason = "TP"
                    break
                if mean_exit_series is not None and j > entry_idx and np.isfinite(mean_exit_series[j - 1]):
                    # Exit at close if bar closed across target mean in profit
                    if c[j] >= mean_exit_series[j] and c[j] > entry_p:
                        gross_usd = c[j] - entry_p
                        exit_idx = j
                        reason = "MEAN"
                        break
                best_p = max(best_p, h[j])
                if be_trigger_r > 0 and (best_p - entry_p) >= be_trigger_r * sl_dist:
                    be_armed = True
                    sl_p = max(sl_p, entry_p + 0.05 * sl_dist)
                if be_armed and trail_r > 0:
                    sl_p = max(sl_p, best_p - trail_r * sl_dist)
            else:
                if h[j] >= sl_p:
                    gross_usd = entry_p - sl_p
                    exit_idx = j
                    reason = "SL"
                    break
                if l[j] <= tp_p:
                    gross_usd = entry_p - tp_p
                    exit_idx = j
                    reason = "TP"
                    break
                if mean_exit_series is not None and j > entry_idx and np.isfinite(mean_exit_series[j - 1]):
                    if c[j] <= mean_exit_series[j] and c[j] < entry_p:
                        gross_usd = entry_p - c[j]
                        exit_idx = j
                        reason = "MEAN"
                        break
                best_p = min(best_p, l[j])
                if be_trigger_r > 0 and (entry_p - best_p) >= be_trigger_r * sl_dist:
                    be_armed = True
                    sl_p = min(sl_p, entry_p - 0.05 * sl_dist)
                if be_armed and trail_r > 0:
                    sl_p = min(sl_p, best_p + trail_r * sl_dist)

            if eod_utc_hour >= 0 and hours[j] >= eod_utc_hour:
                gross_usd = (c[j] - entry_p) * sig
                exit_idx = j
                reason = "EOD"
                break
        else:
            gross_usd = (c[exit_idx] - entry_p) * sig

        net_usd = gross_usd - cost_usd
        net_r = net_usd / sl_dist
        net_bps = net_usd / entry_p * 1e4
        trades.append((int(ts_utc[entry_idx]), sig, net_r, net_bps, net_usd, reason))
        i = exit_idx + max(1, cooldown_bars)

    is_t = [x for x in trades if x[0] < split_ts]
    oos_t = [x for x in trades if x[0] >= split_ts]
    return {"ALL": summarize_trades(trades), "IS": summarize_trades(is_t), "OOS": summarize_trades(oos_t)}


def build_h1_trend(ts_utc, c, fast=20, slow=50):
    """从当前周期聚合到 H1 已收盘 EMA 趋势方向 (零未来函数: 仅使用已完成的上一根整点 H1 K线)。"""
    h_bucket = ts_utc // 3600
    n = len(c)
    # Build H1 close array
    h1_closes = []
    h1_buckets = []
    cur_b = h_bucket[0]
    last_c = c[0]
    for i in range(1, n):
        if h_bucket[i] != cur_b:
            h1_buckets.append(cur_b)
            h1_closes.append(last_c)
            cur_b = h_bucket[i]
        last_c = c[i]
    h1_c = np.array(h1_closes, dtype=np.float64)
    h1_ef = ema(h1_c, fast)
    h1_es = ema(h1_c, slow)
    h1_dir_map = {}
    for b, ef, es in zip(h1_buckets, h1_ef, h1_es):
        h1_dir_map[int(b)] = 1 if ef > es else (-1 if ef < es else 0)

    # For bar i in bucket B, the latest CLOSED H1 bar is <= B - 1!
    out = np.zeros(n, dtype=np.int32)
    last_dir = 0
    prev_b = h_bucket[0]
    for i in range(n):
        b = int(h_bucket[i])
        if b != prev_b:
            # Bucket prev_b just closed (or earlier)
            if prev_b in h1_dir_map:
                last_dir = h1_dir_map[prev_b]
            prev_b = b
        out[i] = last_dir
    return out


def run_round4(name: str, npz_path: str, split_iso: str, bars_per_hour: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)

    atr14 = compute_atr(h, l, c, 14)
    atr5 = compute_atr(h, l, c, 5)
    atr30 = compute_atr(h, l, c, 30)
    ema10 = ema(c, 10)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    ma10 = sma(c, 10); std10 = rolling_std(c, 10)
    ma20 = sma(c, 20); std20 = rolling_std(c, 20)
    rsi5 = compute_rsi(c, 5)
    rsi3 = compute_rsi(c, 3)
    sk14, sd14 = compute_stoch(h, l, c, 14, 3, 3)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    mr = comp["mr_score"]
    mr_prev = np.roll(mr, 1); mr_prev[0] = np.nan

    rng = np.maximum(h - l, 1e-9)
    body = c - o
    up_wick = h - np.maximum(o, c)
    lo_wick = np.minimum(o, c) - l
    clv = comp["clv"]
    v_ma20 = np.maximum(sma(v, 20), 1.0)
    vol_r = v / v_ma20
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)  # proportional spread cap (~$0.65-$0.95 at $3700)

    candidates = []

    # --- Alpha A: Session-Window MR + Dynamic Mean Exit or Tight MR TP ---
    # Test specific windows that showed strong IC in ALL datasets:
    # W1: London Morning (08-11), W2: London+NY Fade (08-16), W3: Lon+NY+Late (08-20), W4: NY+Late (13-20), W5: Peak Fade (09-11 & 15-20)
    win_masks = {
        "LON(08-11)": (hours >= 8) & (hours <= 11),
        "LON_NY(08-16)": (hours >= 8) & (hours <= 16),
        "LIQ(08-20)": (hours >= 8) & (hours <= 20),
        "NY_LATE(13-20)": (hours >= 13) & (hours <= 20),
        "PEAK(09-11,15-20)": ((hours >= 9) & (hours <= 11)) | ((hours >= 15) & (hours <= 20)),
    }
    for wname, wm in win_masks.items():
        for thr in (1.1, 1.35, 1.6):
            sig = np.zeros(len(c), dtype=np.int32)
            sig[(mr >= thr) & wm & sp_ok] = 1
            sig[(mr <= -thr) & wm & sp_ok] = -1
            for sl_a, tp_a, mh, use_mean in [
                (1.5, 1.2, 8, False),
                (1.8, 1.2, 10, True),
                (2.0, 1.5, 12, False),
                (2.0, 1.5, 12, True),
                (1.5, 1.5, 10, False),
            ]:
                candidates.append((
                    f"A_MR_{wname}_T{thr}_SL{sl_a}_TP{tp_a}{'_Mean' if use_mean else ''}",
                    sig, sl_a * atr14, tp_a * atr14, mh,
                    ema20 if use_mean else None, 0.0, 0.0, -1
                ))

            # Turn-back confirmation (avoid falling knife)
            sig_turn = np.zeros(len(c), dtype=np.int32)
            sig_turn[(mr_prev >= thr * 0.85) & (c > o) & (clv > 0.05) & wm & sp_ok] = 1
            sig_turn[(mr_prev <= -thr * 0.85) & (c < o) & (clv < -0.05) & wm & sp_ok] = -1
            candidates.append((
                f"A_MRTurn_{wname}_T{thr}_SL1.6_TP1.4",
                sig_turn, 1.6 * atr14, 1.4 * atr14, 10, None, 0.0, 0.0, -1
            ))

    # --- Alpha B: H1-Trend Aligned M5/M15 Sharp Pullback Scalp ---
    liq = (hours >= 6) & (hours <= 20)
    for thr in (0.7, 1.0, 1.3):
        sig = np.zeros(len(c), dtype=np.int32)
        sig[(h1_dir > 0) & (mr >= thr) & liq & sp_ok] = 1
        sig[(h1_dir < 0) & (mr <= -thr) & liq & sp_ok] = -1
        for sl_a, tp_a, be_r, tr_r in [(1.5, 2.0, 0.0, 0.0), (1.5, 2.5, 1.0, 0.8), (1.2, 1.8, 0.8, 0.0)]:
            candidates.append((
                f"B_H1TrendMR_T{thr}_SL{sl_a}_TP{tp_a}_BE{be_r}",
                sig, sl_a * atr14, tp_a * atr14, 16, None, be_r, tr_r, -1
            ))

    # --- Alpha B2: H1-Trend + RSI3 extreme + Reversal candle ---
    sig_b2 = np.zeros(len(c), dtype=np.int32)
    rsi3_p = np.roll(rsi3, 1); rsi3_p[0] = 50.0
    sig_b2[(h1_dir > 0) & (rsi3_p < 20) & (c > o) & (clv > 0.1) & liq & sp_ok] = 1
    sig_b2[(h1_dir < 0) & (rsi3_p > 80) & (c < o) & (clv < -0.1) & liq & sp_ok] = -1
    candidates.append(("B2_H1Trend_RSI3Turn_SL1.5_TP2.2", sig_b2, 1.5 * atr14, 2.2 * atr14, 16, None, 1.0, 0.0, -1))

    # --- Alpha C: Exact Box-Scaled Asian Range Breakout (00-06 UTC Box -> 07-15 UTC Entry, 16:00/17:00 EOD) ---
    for box_end in (6,):
        for entry_end in (15,):
            for eod_hr in (16, 18):
                for sl_b, tp_b in [(0.5, 0.9), (0.6, 1.0), (0.6, 1.2), (0.8, 1.2), (0.8, 1.5)]:
                    for use_h1 in (False, True):
                        sig_box = np.zeros(len(c), dtype=np.int32)
                        sl_box = np.full(len(c), np.nan)
                        tp_box = np.full(len(c), np.nan)
                        cur_d = -1; ah = -1e9; al = 1e9; traded = False
                        for idx in range(len(c)):
                            if dates[idx] != cur_d:
                                cur_d = dates[idx]; ah = -1e9; al = 1e9; traded = False
                            hr = hours[idx]
                            if 0 <= hr <= box_end:
                                ah = max(ah, h[idx]); al = min(al, l[idx])
                            elif 7 <= hr <= entry_end and not traded and ah > al and np.isfinite(atr14[idx]):
                                ar = ah - al
                                ar_bps = ar / c[idx] * 1e4
                                if 15.0 <= ar_bps <= 250.0 and sp_ok[idx]:
                                    if c[idx] > ah and (not use_h1 or h1_dir[idx] >= 0):
                                        sig_box[idx] = 1
                                        sl_box[idx] = sl_b * ar
                                        tp_box[idx] = tp_b * ar
                                        traded = True
                                    elif c[idx] < al and (not use_h1 or h1_dir[idx] <= 0):
                                        sig_box[idx] = -1
                                        sl_box[idx] = sl_b * ar
                                        tp_box[idx] = tp_b * ar
                                        traded = True
                        candidates.append((
                            f"C_AsiaBox_SL{sl_b}_TP{tp_b}_EOD{eod_hr}{'_H1' if use_h1 else ''}",
                            sig_box, sl_box, tp_box, 12 * bars_per_hour, None, 0.0, 0.0, eod_hr
                        ))

    # --- Alpha D: Volatility Compression -> Expansion Breakout (fixed lookback!) ---
    bb_w = (4.0 * std20) / np.maximum(ma20, 1e-9)
    bb_w_ma = sma(bb_w, 50)
    was_squeezed = (rolling_min(bb_w / np.maximum(bb_w_ma, 1e-9), 4) < 0.78)
    was_squeezed_p = np.roll(was_squeezed, 1); was_squeezed_p[0] = False
    hh12 = rolling_max(h, 12); ll12 = rolling_min(l, 12)
    hh12_p = np.roll(hh12, 1); ll12_p = np.roll(ll12, 1)
    for use_h1 in (False, True):
        sig_sq = np.zeros(len(c), dtype=np.int32)
        sig_sq[was_squeezed_p & (c > hh12_p) & (clv > 0.1) & (not use_h1 or (h1_dir > 0)) & ((hours >= 7) & (hours <= 16)) & sp_ok] = 1
        sig_sq[was_squeezed_p & (c < ll12_p) & (clv < -0.1) & (not use_h1 or (h1_dir < 0)) & ((hours >= 7) & (hours <= 16)) & sp_ok] = -1
        candidates.append((f"D_SqueezeBrk12{'_H1' if use_h1 else ''}_SL1.5_TP2.5", sig_sq, 1.5 * atr14, 2.5 * atr14, 16, None, 1.0, 0.8, -1))

    # --- Alpha E: Liquidity Sweep / Rejection Wick in High-Liquidity Hours (with MR extreme confirmation) ---
    hh16 = rolling_max(h, 16); ll16 = rolling_min(l, 16)
    hh16_p = np.roll(hh16, 1); ll16_p = np.roll(ll16, 1)
    sig_sw = np.zeros(len(c), dtype=np.int32)
    sig_sw[(l < ll16_p) & (c > ll16_p) & (lo_wick > 0.40 * rng) & (mr > 0.5) & ((hours >= 8) & (hours <= 20)) & sp_ok] = 1
    sig_sw[(h > hh16_p) & (c < hh16_p) & (up_wick > 0.40 * rng) & (mr < -0.5) & ((hours >= 8) & (hours <= 20)) & sp_ok] = -1
    candidates.append(("E_Sweep16_MR_SL1.5_TP1.5", sig_sw, 1.5 * atr14, 1.5 * atr14, 12, None, 0.0, 0.0, -1))
    candidates.append(("E_Sweep16_MR_SL1.8_TP1.4", sig_sw, 1.8 * atr14, 1.4 * atr14, 12, None, 0.0, 0.0, -1))

    # --- Alpha F: IS-Trained Ridge Linear Multi-Factor Score (Zero-Lookahead!) ---
    # Features: z_bb10, z_kelt20, z_vwap24, z_rsi5, z_donch12, z_clv, h1_dir_f, tod_fade
    tod_bias = np.zeros_like(c)
    tod_bias[(hours == 6) | (hours == 10) | (hours == 20) | (hours == 21)] = 1.0
    tod_bias[(hours == 14) | (hours == 15)] = -1.0
    X = np.column_stack([
        np.nan_to_num(comp["z_bb10"], 0.0),
        np.nan_to_num(comp["z_kelt20"], 0.0),
        np.nan_to_num(comp["z_vwap24"], 0.0),
        np.nan_to_num(comp["z_rsi5"], 0.0),
        np.nan_to_num(comp["z_donch12"], 0.0),
        np.nan_to_num(comp["z_clv"], 0.0),
        h1_dir.astype(np.float64),
        tod_bias,
    ])
    # Fit Ridge on IS only predicting 4-bar normalized return
    H_fit = 4 if bars_per_hour <= 4 else 6
    y_fit = np.zeros_like(c)
    y_fit[:-H_fit] = (c[H_fit:] - o[1 : len(c) - H_fit + 1]) / np.maximum(atr14[:-H_fit], 1e-9)
    fit_m = (ts < split_ts) & np.isfinite(atr14) & ((hours >= 7) & (hours <= 20))
    fit_m[-H_fit:] = False
    Xf = X[fit_m]; yf = y_fit[fit_m]
    # Ridge regression w = (X^T X + lam I)^-1 X^T y
    lam = 500.0
    w = np.linalg.solve(Xf.T @ Xf + lam * np.eye(Xf.shape[1]), Xf.T @ yf)
    score_f = X @ w
    # Normalize score by IS std
    s_std = np.std(score_f[fit_m]) + 1e-9
    score_z = score_f / s_std
    print(f"\n[{name}] Ridge IS Weights (normalized): {[round(float(x), 4) for x in w]}")
    for z_thr in (1.25, 1.5, 1.75, 2.0):
        sig_r = np.zeros(len(c), dtype=np.int32)
        sig_r[(score_z >= z_thr) & ((hours >= 7) & (hours <= 20)) & sp_ok] = 1
        sig_r[(score_z <= -z_thr) & ((hours >= 7) & (hours <= 20)) & sp_ok] = -1
        candidates.append((f"F_Ridge_Z{z_thr}_SL1.6_TP1.4", sig_r, 1.6 * atr14, 1.4 * atr14, 10, None, 0.0, 0.0, -1))
        candidates.append((f"F_Ridge_Z{z_thr}_SL1.8_TP1.8", sig_r, 1.8 * atr14, 1.8 * atr14, 12, None, 0.0, 0.0, -1))

    # Evaluate all candidates
    results = []
    for sname, sig, sl_arr, tp_arr, mh, mean_s, be_r, tr_r, eod_hr in candidates:
        res = backtest_flexible(
            ts, o, h, l, c, sp, sig, sl_arr, tp_arr, mh, split_ts,
            mean_exit_series=mean_s, be_trigger_r=be_r, trail_r=tr_r, eod_utc_hour=eod_hr
        )
        results.append({"strategy": sname, **res})

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 40 and r["OOS"]["n"] >= 30]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"=== Round 4 Results ({name}): tested={len(results)}, PASSED(IS>0 & OOS>0 & N>=40/30)={len(passed)} ===")
    for r in passed[:20]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(
            f"  {r['strategy']:40s} | "
            f"IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | "
            f"OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},DD={oos_r['dd_r']:4.1f}R,L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})"
        )
    if not passed:
        results.sort(key=lambda r: r["ALL"]["exp_r"], reverse=True)
        print("  None passed all gates; Top 8 by ALL exp_r:")
        for r in results[:8]:
            is_r, oos_r = r["IS"], r["OOS"]
            print(f"  {r['strategy']:40s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R)")
    return results


if __name__ == "__main__":
    r_m5 = run_round4("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", bars_per_hour=12)
    r_m15 = run_round4("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", bars_per_hour=4)
    r_dg = run_round4("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", bars_per_hour=4)

    with open(os.path.join(OUT_DIR, "round4_results.json"), "w", encoding="utf-8") as f:
        json.dump({"M5": r_m5, "M15": r_m15, "DG_4YR_M15": r_dg}, f, indent=2)
