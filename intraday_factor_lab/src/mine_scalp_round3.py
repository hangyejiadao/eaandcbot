# -*- coding: utf-8 -*-
"""
Round 3: 分小时(UTC 0..23)因子热图 + 均值回归/流动性反转/趋势回调/突破策略出场几何与多因子融合挖掘。
严格测试 MT5 M5 (2026), MT5 M15 (2026), 与 DecodeGlobal 4yr M15 (2022-2026) 三套样本内外验证。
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
from mine_scalp_round2 import get_hours_utc, get_dates_utc, backtest_events


def hour_heatmap(name: str, npz_path: str, split_iso: str, H: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    factors, atr14 = build_factors(ts, o, h, l, c, v, sp)
    fwd = np.full_like(c, np.nan)
    fwd[: len(c) - H] = (c[H:] - o[1 : len(c) - H + 1]) / o[1 : len(c) - H + 1] * 1e4
    is_m = ts < split_ts
    oos_m = ts >= split_ts

    print(f"\n=== Hour-by-Hour Profile: {name} (H={H}) ===")
    key_f = ["fade_keltner20", "fade_bb10", "fade_rsi5", "fade_clv1", "donch_pos_12", "pullback_8_20", "signed_vol_12"]
    for hr in range(24):
        hm = hours == hr
        if np.sum(hm) < 100:
            continue
        # Unconditional H-bar return in bps
        uncond_is = np.nanmean(fwd[is_m & hm])
        uncond_oos = np.nanmean(fwd[oos_m & hm])
        best_f = None
        best_min = 0.0
        for fn in factors:
            iis = spearman_ic(factors[fn][is_m & hm], fwd[is_m & hm])
            ioos = spearman_ic(factors[fn][oos_m & hm], fwd[oos_m & hm])
            if np.isfinite(iis) and np.isfinite(ioos) and iis * ioos > 0:
                m = min(abs(iis), abs(ioos))
                if m > best_min:
                    best_min = m
                    best_f = (fn, iis, ioos)
        bf_str = f"{best_f[0]}({best_f[1]:+.3f}/{best_f[2]:+.3f})" if best_f else "-"
        print(f"  UTC {hr:02d} | ATR=${np.nanmedian(atr14[hm]):5.2f} | Sp=${np.nanmedian(sp[hm]):.2f} | Unc={uncond_is:+5.2f}/{uncond_oos:+5.2f}bp | Best={bf_str}")


def build_composite_alpha(o, h, l, c, v, atr14):
    """构建短线均值回归与微结构衰竭复合因子 (纯过去信息, 滚动z-score无未来函数)。"""
    eps = 1e-9
    atr_s = np.maximum(atr14, eps)
    ma10 = sma(c, 10); std10 = rolling_std(c, 10)
    ma20 = sma(c, 20); std20 = rolling_std(c, 20)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    rsi5 = compute_rsi(c, 5)
    rsi2 = compute_rsi(c, 2)
    sk14, sd14 = compute_stoch(h, l, c, 14, 3, 3)
    hh12 = rolling_max(h, 12); ll12 = rolling_min(l, 12)
    tp = (h + l + c) / 3.0
    vv = np.maximum(v, 1.0)
    vwap24 = sma(tp * vv, 24) / np.maximum(sma(vv, 24), 1.0)
    rng = np.maximum(h - l, eps)
    clv = ((c - l) - (h - c)) / rng

    # Components (all scaled cleanly to ~ [-3, +3], positive = expect UP)
    z_bb10 = np.clip((ma10 - c) / np.maximum(std10, eps), -4, 4)
    z_kelt20 = np.clip((ema20 - c) / atr_s, -4, 4)
    z_vwap24 = np.clip((vwap24 - c) / atr_s, -4, 4)
    z_rsi5 = (50.0 - rsi5) / 20.0
    z_donch12 = -2.0 * ((c - 0.5 * (hh12 + ll12)) / np.maximum(hh12 - ll12, eps))
    z_clv = -clv

    # Composite Mean-Reversion Alpha
    mr_score = 0.25 * z_bb10 + 0.25 * z_kelt20 + 0.20 * z_vwap24 + 0.15 * z_rsi5 + 0.15 * z_donch12
    return {
        "mr_score": mr_score,
        "z_bb10": z_bb10,
        "z_kelt20": z_kelt20,
        "z_vwap24": z_vwap24,
        "z_rsi5": z_rsi5,
        "z_rsi2": (50.0 - rsi2) / 25.0,
        "z_donch12": z_donch12,
        "z_clv": z_clv,
        "ema20": ema20,
        "ema50": ema50,
        "vwap24": vwap24,
        "ma10": ma10,
        "std10": std10,
        "ma20": ma20,
        "std20": std20,
        "rsi5": rsi5,
        "rsi2": rsi2,
        "sk14": sk14,
        "sd14": sd14,
        "clv": clv,
    }


def test_mr_and_new_alphas(name: str, npz_path: str, split_iso: str, extra_comm_usd: float = 0.25):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    atr5 = compute_atr(h, l, c, 5)
    atr30 = compute_atr(h, l, c, 30)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    mr = comp["mr_score"]
    mr_prev = np.roll(mr, 1); mr_prev[0] = np.nan

    sp_ok = sp <= 0.60
    h_lon_ny = (hours >= 7) & (hours <= 16)
    h_lon_late = (hours >= 7) & (hours <= 20)
    h_ny = (hours >= 12) & (hours <= 16)
    h_lon = (hours >= 7) & (hours <= 11)
    h_late = (hours >= 17) & (hours <= 20)
    h_ny_late = (hours >= 12) & (hours <= 20)

    candidates = []

    # Family 1: Composite MR Score threshold + Symmetric/Mean-Reversion TP/SL geometries
    for sname, smask in [("LON_NY(07-16)", h_lon_ny), ("LON_LATE(07-20)", h_lon_late), ("NY_LATE(12-20)", h_ny_late), ("NY(12-16)", h_ny)]:
        for thr in (1.0, 1.25, 1.5, 1.75):
            for sl_a, tp_a, mh in [(1.5, 1.0, 8), (1.8, 1.2, 10), (2.0, 1.5, 12), (2.0, 2.0, 12), (1.5, 1.5, 10)]:
                sig = np.zeros(len(c), dtype=np.int32)
                sig[(mr >= thr) & smask & sp_ok] = 1
                sig[(mr <= -thr) & smask & sp_ok] = -1
                candidates.append((f"MR_{sname}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig, sl_a, tp_a, mh, 0.0))

    # Family 2: Composite MR Turn-Back Confirmation (MR extreme on t-1 or t, and current bar shows turn/rejection!)
    # i.e., oversold (mr >= thr) AND (c > o or clv > 0) -> confirms rebound started!
    for sname, smask in [("LON_NY", h_lon_ny), ("LON_LATE", h_lon_late), ("NY_LATE", h_ny_late)]:
        for thr in (0.9, 1.1, 1.3):
            for sl_a, tp_a, mh in [(1.5, 1.2, 10), (1.8, 1.5, 12), (2.0, 2.0, 12), (1.5, 2.0, 12)]:
                sig = np.zeros(len(c), dtype=np.int32)
                sig[(mr_prev >= thr) & (c > o) & (comp["clv"] > 0.0) & smask & sp_ok] = 1
                sig[(mr_prev <= -thr) & (c < o) & (comp["clv"] < 0.0) & smask & sp_ok] = -1
                candidates.append((f"MRTurn_{sname}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig, sl_a, tp_a, mh, 0.0))

    # Family 3: Trend-Aligned Dip/Rally Fade (EMA20 vs EMA50 or H4-proxy EMA100) + MR Score
    ema100 = ema(c, 100)
    for sname, smask in [("LON_LATE", h_lon_late), ("ALL_LIQ(06-20)", (hours >= 6) & (hours <= 20))]:
        for thr in (0.8, 1.1, 1.4):
            for sl_a, tp_a, mh in [(1.5, 1.5, 12), (1.8, 1.5, 12), (1.5, 2.0, 16)]:
                sig = np.zeros(len(c), dtype=np.int32)
                sig[(comp["ema20"] > ema100) & (mr >= thr) & smask & sp_ok] = 1
                sig[(comp["ema20"] < ema100) & (mr <= -thr) & smask & sp_ok] = -1
                candidates.append((f"TrendMR_{sname}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig, sl_a, tp_a, mh, 0.0))

    # Family 4: Anti-Breakout / Failed-Breakout Scalp (price hits 12-bar High/Low + extreme RSI5/BB10 -> fade)
    hh12 = rolling_max(h, 12); ll12 = rolling_min(l, 12)
    hh12_p = np.roll(hh12, 1); ll12_p = np.roll(ll12, 1)
    for sname, smask in [("LON_LATE", h_lon_late), ("NY_LATE", h_ny_late)]:
        for sl_a, tp_a, mh in [(1.5, 1.2, 8), (1.8, 1.5, 12), (2.0, 1.5, 12)]:
            sig = np.zeros(len(c), dtype=np.int32)
            # Fade down-spike when extreme BB10 & RSI5 & low closes inside/near bottom
            sig[(l <= ll12_p) & (comp["z_bb10"] > 1.5) & (comp["rsi5"] < 25) & smask & sp_ok] = 1
            sig[(h >= hh12_p) & (comp["z_bb10"] < -1.5) & (comp["rsi5"] > 75) & smask & sp_ok] = -1
            candidates.append((f"ExtremeFade12_{sname}_SL{sl_a}_TP{tp_a}", sig, sl_a, tp_a, mh, 0.0))

    # Family 5: Quiet-Vol MR (atr5/atr30 < 1.35 -> avoid news spikes! Only fade normal/exhausted bars)
    calm_vol = (atr5 / np.maximum(atr30, 1e-9)) < 1.35
    for sname, smask in [("LON_LATE", h_lon_late), ("NY_LATE", h_ny_late), ("LON_NY", h_lon_ny)]:
        for thr in (1.0, 1.25, 1.5):
            for sl_a, tp_a, mh in [(1.5, 1.2, 10), (1.8, 1.4, 12), (2.0, 1.5, 12)]:
                sig = np.zeros(len(c), dtype=np.int32)
                sig[(mr >= thr) & calm_vol & smask & sp_ok] = 1
                sig[(mr <= -thr) & calm_vol & smask & sp_ok] = -1
                candidates.append((f"CalmMR_{sname}_T{thr}_SL{sl_a}_TP{tp_a}", sig, sl_a, tp_a, mh, 0.0))

    # Family 6: Asian Box Breakout (00-06 UTC box -> 07-15 UTC breakout, tested across M5 & M15 & 4yr!)
    dates = get_dates_utc(ts)
    for box_end_hr in (6,):
        for sl_box, tp_box in [(0.6, 1.0), (0.6, 1.2), (0.8, 1.2)]:
            # Custom box backtest converted via atr-proxy? Wait: test fixed ATR fallback or exact box in separate check,
            # here let's test pure ATR-scaled Asian Box Breakout too!
            sig = np.zeros(len(c), dtype=np.int32)
            cur_d = -1; ah = -1e9; al = 1e9; done = False
            for idx in range(len(c)):
                if dates[idx] != cur_d:
                    cur_d = dates[idx]; ah = -1e9; al = 1e9; done = False
                hr = hours[idx]
                if 0 <= hr <= box_end_hr:
                    ah = max(ah, h[idx]); al = min(al, l[idx])
                elif 7 <= hr <= 15 and not done and ah > al and np.isfinite(atr14[idx]):
                    ar = ah - al
                    if 1.0 * atr14[idx] <= ar <= 8.0 * atr14[idx] and sp[idx] <= 0.60:
                        if c[idx] > ah:
                            sig[idx] = 1; done = True
                        elif c[idx] < al:
                            sig[idx] = -1; done = True
            candidates.append((f"AsiaBoxBrk_SL{sl_box}_TP{tp_box}", sig, sl_box * 2.5, tp_box * 2.5, 24, 0.0))

    print(f"\n=== Round 3 Strategy Scan: {name} (comm=${extra_comm_usd:.2f}/oz + real spread) ===")
    results = []
    for sname, sig, sl_a, tp_a, mh, tbe in candidates:
        res = backtest_events(ts, o, h, l, c, sp, sig, atr14, sl_a, tp_a, mh, split_ts, extra_comm_usd=extra_comm_usd, trailing_be_atr=tbe)
        results.append({"strategy": sname, **res})

    # Filter positive IS and positive OOS, rank by min(IS_Sharpe, OOS_Sharpe) or OOS_total_r
    passed = [
        r for r in results
        if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 40 and r["OOS"]["n"] >= 30
    ]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"Total tested: {len(results)}, Passed BOTH IS>0 & OOS>0 (N_IS>=40, N_OOS>=30): {len(passed)}")
    for r in passed[:25]:
        is_r, oos_r, all_r = r["IS"], r["OOS"], r["ALL"]
        print(
            f"  {r['strategy']:38s} | "
            f"IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | "
            f"OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},DD={oos_r['dd_r']:4.1f}R,L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})"
        )
    if not passed:
        # Print top 10 by ALL total_r to see what's closest
        results.sort(key=lambda r: r["ALL"]["exp_r"], reverse=True)
        print("None passed both; Top 10 by ALL exp_r:")
        for r in results[:10]:
            is_r, oos_r = r["IS"], r["OOS"]
            print(f"  {r['strategy']:38s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R)")
    return results


if __name__ == "__main__":
    hour_heatmap("MT5 M5", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", H=6)
    hour_heatmap("MT5 M15", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", H=4)
    hour_heatmap("DG 4yr M15", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", H=4)

    res_m5 = test_mr_and_new_alphas("MT5 M5", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00")
    res_m15 = test_mr_and_new_alphas("MT5 M15", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00")
    res_dg = test_mr_and_new_alphas("DG 4yr M15", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00")

    with open(os.path.join(OUT_DIR, "round3_results.json"), "w", encoding="utf-8") as f:
        json.dump({"M5": res_m5, "M15": res_m15, "DG_4YR_M15": res_dg}, f, indent=2)
