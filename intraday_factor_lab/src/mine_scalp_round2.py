# -*- coding: utf-8 -*-
"""
Round 2: 黄金短线/剥头皮深度挖掘 — 按时段/波动/趋势状态切分 IC，并系统性回测 6 大类剥头皮与短线事件策略。
严格零未来函数: 仅使用 t 及之前已收盘 K 线，t+1 开盘入场，同根 K 线先触发 SL 后触发 TP (最保守)。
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
    compute_atr, compute_rsi, compute_stoch, build_factors, spearman_ic
)


def get_hours_utc(ts_utc: np.ndarray) -> np.ndarray:
    return ((ts_utc // 3600) % 24).astype(np.int32)


def get_dates_utc(ts_utc: np.ndarray) -> np.ndarray:
    return (ts_utc // 86400).astype(np.int32)


def session_diagnostics(name: str, npz_path: str, split_iso: str, H: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    factors, atr14 = build_factors(ts, o, h, l, c, v, sp)

    fwd = np.full_like(c, np.nan)
    fwd[: len(c) - H] = (c[H:] - o[1 : len(c) - H + 1]) / o[1 : len(c) - H + 1] * 1e4

    is_m = ts < split_ts
    oos_m = ts >= split_ts

    sessions = {
        "ASIA(00-06)": (hours >= 0) & (hours <= 6),
        "LON(07-11)": (hours >= 7) & (hours <= 11),
        "NY(12-16)": (hours >= 12) & (hours <= 16),
        "LATE(17-20)": (hours >= 17) & (hours <= 20),
    }
    print(f"\n=== Session Factor IC Scan: {name} (H={H}) ===")
    for sname, sm in sessions.items():
        med_atr = np.nanmedian(atr14[sm])
        med_sp = np.nanmedian(sp[sm])
        hits = []
        for fname, fv in factors.items():
            ic_is = spearman_ic(fv[is_m & sm], fwd[is_m & sm])
            ic_oos = spearman_ic(fv[oos_m & sm], fwd[oos_m & sm])
            if np.isfinite(ic_is) and np.isfinite(ic_oos) and (ic_is * ic_oos > 0):
                min_abs = min(abs(ic_is), abs(ic_oos))
                if min_abs >= 0.020:
                    hits.append((min_abs, fname, ic_is, ic_oos))
        hits.sort(reverse=True)
        top_str = ", ".join([f"{fn}({iis:+.3f}/{ioos:+.3f})" for _, fn, iis, ioos in hits[:6]])
        print(f"  {sname:12s} | ATR=${med_atr:5.2f} | Sp=${med_sp:.2f} | Hits(>0.02)={len(hits):2d} | {top_str}")


def backtest_events(
    ts_utc, o, h, l, c, sp,
    signals,  # array of +1 (long), -1 (short), 0 (none) evaluated at bar t close
    atr14,
    sl_atr: float,
    tp_atr: float,
    max_hold: int,
    split_ts: int,
    extra_comm_usd: float = 0.25,  # cTrader ~$0.26/oz round-turn + slippage
    cooldown_bars: int = 1,
    trailing_be_atr: float = 0.0,  # move SL to BE when MFE >= trailing_be_atr
    trail_lock_atr: float = 0.0,
):
    """
    严格逐笔事件回测:
    - bar t 收盘触发信号 -> t+1 开盘入场 (无未来函数)
    - 持仓期间单笔隔离 (不加仓/不马丁)
    - 同根 K 线同时触及 SL 与 TP 时，保守假设先触及 SL
    - 扣减每笔真实点差 (max(sp[t+1], 0.12)) + extra_comm_usd
    - 返回 IS, OOS, ALL 统计 (以 R 倍数与净 bps/USD 计)
    """
    n = len(c)
    trades = []
    i = 50
    while i < n - 2:
        sig = int(signals[i])
        if sig == 0 or not np.isfinite(atr14[i]) or atr14[i] <= 0.05:
            i += 1
            continue

        entry_idx = i + 1
        entry_p = o[entry_idx]
        atr_val = atr14[i]
        sl_dist = sl_atr * atr_val
        tp_dist = tp_atr * atr_val
        cost_usd = max(float(sp[entry_idx]), 0.12) + extra_comm_usd

        if sig > 0:
            sl_p = entry_p - sl_dist
            tp_p = entry_p + tp_dist
        else:
            sl_p = entry_p + sl_dist
            tp_p = entry_p - tp_dist

        exit_idx = min(entry_idx + max_hold - 1, n - 1)
        gross_pnl_usd = 0.0
        exit_reason = "TIME"
        be_moved = False

        for j in range(entry_idx, min(entry_idx + max_hold, n)):
            if sig > 0:
                # Worst-case: check SL first on bar j
                if l[j] <= sl_p:
                    gross_pnl_usd = sl_p - entry_p
                    exit_idx = j
                    exit_reason = "SL" if not be_moved else "BE"
                    break
                if h[j] >= tp_p:
                    gross_pnl_usd = tp_p - entry_p
                    exit_idx = j
                    exit_reason = "TP"
                    break
                if trailing_be_atr > 0 and not be_moved and (h[j] - entry_p) >= trailing_be_atr * atr_val:
                    be_moved = True
                    sl_p = max(sl_p, entry_p + trail_lock_atr * atr_val)
            else:
                if h[j] >= sl_p:
                    gross_pnl_usd = entry_p - sl_p
                    exit_idx = j
                    exit_reason = "SL" if not be_moved else "BE"
                    break
                if l[j] <= tp_p:
                    gross_pnl_usd = entry_p - tp_p
                    exit_idx = j
                    exit_reason = "TP"
                    break
                if trailing_be_atr > 0 and not be_moved and (entry_p - l[j]) >= trailing_be_atr * atr_val:
                    be_moved = True
                    sl_p = min(sl_p, entry_p - trail_lock_atr * atr_val)
        else:
            # Time exit at close of exit_idx
            gross_pnl_usd = (c[exit_idx] - entry_p) * sig

        net_usd = gross_pnl_usd - cost_usd
        net_r = net_usd / sl_dist
        net_bps = net_usd / entry_p * 1e4
        trades.append((int(ts_utc[entry_idx]), sig, net_r, net_bps, net_usd, exit_reason))
        i = exit_idx + max(1, cooldown_bars)

    def summarize(sub):
        if len(sub) < 15:
            return {"n": len(sub), "pf": 0.0, "exp_r": -9.0, "net_bps": -99.0, "wr": 0.0, "sharpe": -9.0, "dd_r": 99.0, "long_r": 0.0, "short_r": 0.0}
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
        # Approx annualized Sharpe using trades/year
        span_days = max(1.0, (sub[-1][0] - sub[0][0]) / 86400.0)
        tpy = len(sub) * (252.0 / (span_days * 252.0 / 365.25))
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

    is_t = [x for x in trades if x[0] < split_ts]
    oos_t = [x for x in trades if x[0] >= split_ts]
    return {"ALL": summarize(trades), "IS": summarize(is_t), "OOS": summarize(oos_t)}


def run_strategy_battery(name: str, npz_path: str, split_iso: str, extra_comm_usd: float = 0.25):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)

    atr14 = compute_atr(h, l, c, 14)
    atr5 = compute_atr(h, l, c, 5)
    atr30 = compute_atr(h, l, c, 30)
    ema8 = ema(c, 8)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    ema200 = ema(c, 200)
    ma20 = sma(c, 20)
    std20 = rolling_std(c, 20)
    rsi2 = compute_rsi(c, 2)
    rsi5 = compute_rsi(c, 5)
    rsi14 = compute_rsi(c, 14)
    sk14, sd14 = compute_stoch(h, l, c, 14, 3, 3)
    sk5, sd5 = compute_stoch(h, l, c, 5, 3, 3)
    v_ma20 = np.maximum(sma(v, 20), 1.0)
    vol_r = v / v_ma20

    rng = np.maximum(h - l, 1e-9)
    body = c - o
    up_wick = h - np.maximum(o, c)
    lo_wick = np.minimum(o, c) - l
    clv = ((c - l) - (h - c)) / rng

    hh12 = rolling_max(h, 12); ll12 = rolling_min(l, 12)
    hh20 = rolling_max(h, 20); ll20 = rolling_min(l, 20)
    hh30 = rolling_max(h, 30); ll30 = rolling_min(l, 30)
    hh12_p = np.roll(hh12, 1); ll12_p = np.roll(ll12, 1)
    hh20_p = np.roll(hh20, 1); ll20_p = np.roll(ll20, 1)
    hh30_p = np.roll(hh30, 1); ll30_p = np.roll(ll30, 1)

    tp = (h + l + c) / 3.0
    vwap24 = sma(tp * np.maximum(v, 1.0), 24) / np.maximum(sma(np.maximum(v, 1.0), 24), 1.0)

    liq_hours = (hours >= 7) & (hours <= 17)
    lon_ny_hours = (hours >= 7) & (hours <= 16)
    asia_hours = (hours >= 0) & (hours <= 6)
    sp_ok = sp <= 0.60

    strategies = []

    # S1: Trend Pullback RSI2/RSI5 (EMA20>EMA50>EMA200 + RSI2<15 or >85)
    for r_thr in (10, 20):
        sig = np.zeros(len(c), dtype=np.int32)
        up_tr = (ema20 > ema50) & (c > ema200)
        dn_tr = (ema20 < ema50) & (c < ema200)
        sig[up_tr & (rsi2 < r_thr) & liq_hours & sp_ok] = 1
        sig[dn_tr & (rsi2 > 100 - r_thr) & liq_hours & sp_ok] = -1
        strategies.append((f"S1_TrendPullback_RSI2_{r_thr}", sig, 1.5, 2.5, 12, 0.0))

    # S2: Trend Pullback Stoch Cross in Trend (Stoch5/14)
    sig = np.zeros(len(c), dtype=np.int32)
    sk_prev = np.roll(sk14, 1); sd_prev = np.roll(sd14, 1)
    up_tr = (ema20 > ema50) & (ema50 > ema200)
    dn_tr = (ema20 < ema50) & (ema50 < ema200)
    sig[up_tr & (sk_prev <= sd_prev) & (sk14 > sd14) & (sk14 < 40) & liq_hours & sp_ok] = 1
    sig[dn_tr & (sk_prev >= sd_prev) & (sk14 < sd14) & (sk14 > 60) & liq_hours & sp_ok] = -1
    strategies.append(("S2_TrendStoch14Cross", sig, 1.5, 2.5, 16, 0.0))

    # S3: Bollinger + Stoch Reversion (Session-filtered, Range/Non-extreme ATR)
    sig = np.zeros(len(c), dtype=np.int32)
    bb_z = (c - ma20) / np.maximum(std20, 1e-9)
    sig[(bb_z < -1.8) & (sk14 < 25) & (clv > 0.1) & liq_hours & sp_ok] = 1
    sig[(bb_z > 1.8) & (sk14 > 75) & (clv < -0.1) & liq_hours & sp_ok] = -1
    strategies.append(("S3_BB_Stoch_Rev_CLV", sig, 1.5, 2.0, 12, 0.0))

    # S4: Liquidity Sweep Reversal (sweep 20-bar high/low, reject with wick, close back inside)
    sig = np.zeros(len(c), dtype=np.int32)
    sweep_lo = (l < ll20_p) & (c > ll20_p) & (lo_wick > 0.45 * rng) & (c > o)
    sweep_hi = (h > hh20_p) & (c < hh20_p) & (up_wick > 0.45 * rng) & (c < o)
    sig[sweep_lo & liq_hours & sp_ok] = 1
    sig[sweep_hi & liq_hours & sp_ok] = -1
    strategies.append(("S4_LiqSweep20_Wick", sig, 1.5, 2.5, 16, 0.0))

    # S5: Liquidity Sweep + Volume Climax
    sig = np.zeros(len(c), dtype=np.int32)
    sig[sweep_lo & (vol_r > 1.2) & liq_hours & sp_ok] = 1
    sig[sweep_hi & (vol_r > 1.2) & liq_hours & sp_ok] = -1
    strategies.append(("S5_LiqSweep20_Vol", sig, 1.5, 2.5, 16, 0.0))

    # S6: Squeeze + Donchian Breakout (BB compression -> close outside HH20/LL20)
    bb_w = (4.0 * std20) / np.maximum(ma20, 1e-9)
    bb_w_ma = sma(bb_w, 50)
    comp_prev = np.roll(bb_w < 0.90 * bb_w_ma, 1)
    sig = np.zeros(len(c), dtype=np.int32)
    sig[comp_prev & (c > hh20_p) & (clv > 0.2) & lon_ny_hours & sp_ok] = 1
    sig[comp_prev & (c < ll20_p) & (clv < -0.2) & lon_ny_hours & sp_ok] = -1
    strategies.append(("S6_Squeeze_Donch20_Brk", sig, 1.5, 2.5, 16, 0.0))

    # S7: Pure Donchian20 Breakout + EMA Trend + Volume
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(c > hh20_p) & (ema20 > ema50) & (vol_r > 1.1) & (clv > 0.1) & lon_ny_hours & sp_ok] = 1
    sig[(c < ll20_p) & (ema20 < ema50) & (vol_r > 1.1) & (clv < -0.1) & lon_ny_hours & sp_ok] = -1
    strategies.append(("S7_TrendDonch20_Vol", sig, 1.5, 2.5, 16, 0.0))

    # S8: VWAP Deviation Pullback in Trend
    sig = np.zeros(len(c), dtype=np.int32)
    vwap_dist = (c - vwap24) / np.maximum(atr14, 1e-9)
    sig[(ema20 > ema50) & (vwap_dist < -0.8) & (c > o) & liq_hours & sp_ok] = 1
    sig[(ema20 < ema50) & (vwap_dist > 0.8) & (c < o) & liq_hours & sp_ok] = -1
    strategies.append(("S8_VWAP_TrendPullback", sig, 1.5, 2.5, 12, 0.0))

    # S9: Asia Mean Reversion (00-06 UTC Bollinger/RSI5 extreme fade)
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(bb_z < -1.8) & (rsi5 < 25) & asia_hours & sp_ok] = 1
    sig[(bb_z > 1.8) & (rsi5 > 75) & asia_hours & sp_ok] = -1
    strategies.append(("S9_Asia_BB_RSI5_Fade", sig, 1.5, 2.0, 12, 0.0))

    # S10: Impulse Pullback Scalp (strong 3-bar impulse -> 1-bar micro-retrace candle -> resume)
    ret3 = np.zeros_like(c); ret3[3:] = (c[3:] - c[:-3]) / np.maximum(atr14[3:], 1e-9)
    ret3_p = np.roll(ret3, 1)
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(ret3_p > 1.2) & (c < o) & (np.abs(body) < 0.8 * atr14) & (ema20 > ema50) & lon_ny_hours & sp_ok] = 1
    sig[(ret3_p < -1.2) & (c > o) & (np.abs(body) < 0.8 * atr14) & (ema20 < ema50) & lon_ny_hours & sp_ok] = -1
    strategies.append(("S10_Impulse1BarRetrace", sig, 1.5, 2.2, 10, 0.0))

    # S11: London Open Breakout (07:00-11:00 UTC breakout of 04:00-06:55 UTC pre-London range)
    # Computed cleanly per UTC day
    dates = get_dates_utc(ts)
    sig = np.zeros(len(c), dtype=np.int32)
    cur_d = -1
    pre_h = -1e9; pre_l = 1e9; traded_today = False
    for idx in range(len(c)):
        if dates[idx] != cur_d:
            cur_d = dates[idx]
            pre_h = -1e9; pre_l = 1e9; traded_today = False
        hr = hours[idx]
        if 3 <= hr <= 6:
            pre_h = max(pre_h, h[idx])
            pre_l = min(pre_l, l[idx])
        elif 7 <= hr <= 11 and not traded_today and pre_h > pre_l and np.isfinite(atr14[idx]):
            rng_pre = pre_h - pre_l
            if 0.8 * atr14[idx] <= rng_pre <= 5.0 * atr14[idx] and sp[idx] <= 0.60:
                if c[idx] > pre_h and clv[idx] > 0.0:
                    sig[idx] = 1; traded_today = True
                elif c[idx] < pre_l and clv[idx] < 0.0:
                    sig[idx] = -1; traded_today = True
    strategies.append(("S11_LondonPreRangeBrk", sig, 1.5, 2.5, 16, 1.0))

    # S12: Double-Check Opposite of S1 (Fade RSI2 extreme WITHOUT trend filter, high liquidity)
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(rsi2 < 8) & (atr5 < 1.3 * atr30) & liq_hours & sp_ok] = 1
    sig[(rsi2 > 92) & (atr5 < 1.3 * atr30) & liq_hours & sp_ok] = -1
    strategies.append(("S12_Calm_RSI2_Fade", sig, 1.5, 2.0, 10, 0.0))

    # S13: Trend + Break of 12-bar High/Low + Pullback/CLV cap (avoid chasing huge bar)
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(c > hh12_p) & (ema8 > ema20) & (ema20 > ema50) & ((h - l) < 1.8 * atr14) & lon_ny_hours & sp_ok] = 1
    sig[(c < ll12_p) & (ema8 < ema20) & (ema20 < ema50) & ((h - l) < 1.8 * atr14) & lon_ny_hours & sp_ok] = -1
    strategies.append(("S13_CleanTrendBrk12", sig, 1.5, 2.5, 12, 0.0))

    # S14: Micro Engulfing in Trend at EMA20
    prev_b = np.roll(body, 1); prev_c = np.roll(c, 1); prev_o = np.roll(o, 1)
    near_ema = np.abs(l - ema20) <= 0.5 * atr14
    near_ema_hi = np.abs(h - ema20) <= 0.5 * atr14
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(ema20 > ema50) & near_ema & (prev_b < 0) & (body > 0) & (c > prev_o) & (body > 0.4 * atr14) & liq_hours & sp_ok] = 1
    sig[(ema20 < ema50) & near_ema_hi & (prev_b > 0) & (body < 0) & (c < prev_o) & (-body > 0.4 * atr14) & liq_hours & sp_ok] = -1
    strategies.append(("S14_EMA20_Engulf_Trend", sig, 1.5, 2.5, 12, 0.0))

    print(f"\n=== Strategy Battery: {name} (comm=${extra_comm_usd:.2f}/oz + real spread) ===")
    out = []
    for sname, sig, sl_a, tp_a, mh, tbe in strategies:
        res = backtest_events(ts, o, h, l, c, sp, sig, atr14, sl_a, tp_a, mh, split_ts, extra_comm_usd=extra_comm_usd, trailing_be_atr=tbe)
        out.append({"strategy": sname, **res})
        is_r, oos_r, all_r = res["IS"], res["OOS"], res["ALL"]
        flag = "PASS" if (is_r["exp_r"] > 0 and oos_r["exp_r"] > 0 and oos_r["n"] >= 30) else "    "
        print(
            f"  [{flag}] {sname:24s} | "
            f"IS(N={is_r['n']:4d},PF={is_r['pf']:5.2f},E={is_r['exp_r']:+.3f}R) | "
            f"OOS(N={oos_r['n']:4d},PF={oos_r['pf']:5.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})"
        )
    return out


if __name__ == "__main__":
    session_diagnostics("MT5 M5", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", H=6)
    session_diagnostics("MT5 M15", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", H=4)
    session_diagnostics("DG 4yr M15", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", H=4)

    r_m1 = run_strategy_battery("MT5 M1", os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz"), "2026-11-01T00:00:00")
    r_m5 = run_strategy_battery("MT5 M5", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00")
    r_m15 = run_strategy_battery("MT5 M15", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00")
    r_dg = run_strategy_battery("DG 4yr M15", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00")

    with open(os.path.join(OUT_DIR, "round2_battery.json"), "w", encoding="utf-8") as f:
        json.dump({"M1": r_m1, "M5": r_m5, "M15": r_m15, "DG_4YR_M15": r_dg}, f, indent=2)
