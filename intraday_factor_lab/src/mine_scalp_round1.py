# -*- coding: utf-8 -*-
"""
Round 1: 黄金短线/剥头皮多周期全因子池 IC 与分组收益扫描 (M1 / M5 / M15 / 4yr-M15)。
全部严格使用 t 时刻及之前已收盘数据，预测 t+1 开盘入场的未来 H 根收益。
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"
os.makedirs(OUT_DIR, exist_ok=True)


def ema(x: np.ndarray, n: int) -> np.ndarray:
    out = np.empty_like(x, dtype=np.float64)
    alpha = 2.0 / (n + 1.0)
    out[0] = x[0]
    for i in range(1, len(x)):
        out[i] = alpha * x[i] + (1.0 - alpha) * out[i - 1]
    return out


def sma(x: np.ndarray, n: int) -> np.ndarray:
    c = np.cumsum(np.insert(x, 0, 0.0))
    out = np.full_like(x, np.nan, dtype=np.float64)
    out[n - 1 :] = (c[n:] - c[:-n]) / n
    return out


def rolling_std(x: np.ndarray, n: int) -> np.ndarray:
    c1 = np.cumsum(np.insert(x, 0, 0.0))
    c2 = np.cumsum(np.insert(x * x, 0, 0.0))
    out = np.full_like(x, np.nan, dtype=np.float64)
    mean = (c1[n:] - c1[:-n]) / n
    var = np.maximum(0.0, (c2[n:] - c2[:-n]) / n - mean * mean)
    out[n - 1 :] = np.sqrt(var)
    return out


def rolling_max(x: np.ndarray, n: int) -> np.ndarray:
    out = np.full_like(x, np.nan, dtype=np.float64)
    for i in range(n - 1, len(x)):
        out[i] = np.max(x[i - n + 1 : i + 1])
    return out


def rolling_min(x: np.ndarray, n: int) -> np.ndarray:
    out = np.full_like(x, np.nan, dtype=np.float64)
    for i in range(n - 1, len(x)):
        out[i] = np.min(x[i - n + 1 : i + 1])
    return out


def compute_atr(h: np.ndarray, l: np.ndarray, c: np.ndarray, n: int = 14) -> np.ndarray:
    tr = np.empty_like(c, dtype=np.float64)
    tr[0] = h[0] - l[0]
    tr[1:] = np.maximum(h[1:] - l[1:], np.maximum(np.abs(h[1:] - c[:-1]), np.abs(l[1:] - c[:-1])))
    out = np.full_like(c, np.nan, dtype=np.float64)
    out[n - 1] = np.mean(tr[:n])
    for i in range(n, len(c)):
        out[i] = (out[i - 1] * (n - 1) + tr[i]) / n
    return out


def compute_rsi(c: np.ndarray, n: int = 14) -> np.ndarray:
    d = np.diff(c, prepend=c[0])
    gain = np.maximum(d, 0.0)
    loss = np.maximum(-d, 0.0)
    ag = np.zeros_like(c)
    al = np.zeros_like(c)
    ag[n] = np.mean(gain[1 : n + 1])
    al[n] = np.mean(loss[1 : n + 1])
    for i in range(n + 1, len(c)):
        ag[i] = (ag[i - 1] * (n - 1) + gain[i]) / n
        al[i] = (al[i - 1] * (n - 1) + loss[i]) / n
    out = np.full_like(c, np.nan, dtype=np.float64)
    rs = ag[n:] / np.maximum(al[n:], 1e-12)
    out[n:] = 100.0 - 100.0 / (1.0 + rs)
    return out


def compute_stoch(h: np.ndarray, l: np.ndarray, c: np.ndarray, k_len: int = 14, smooth: int = 3, d_len: int = 3):
    hh = rolling_max(h, k_len)
    ll = rolling_min(l, k_len)
    raw_k = 100.0 * (c - ll) / np.maximum(hh - ll, 1e-12)
    raw_k = np.nan_to_num(raw_k, nan=50.0)
    k = sma(raw_k, smooth)
    k = np.nan_to_num(k, nan=50.0)
    d = sma(k, d_len)
    return k, d


def build_factors(ts_utc, o, h, l, c, v, sp):
    eps = 1e-9
    atr14 = compute_atr(h, l, c, 14)
    atr5 = compute_atr(h, l, c, 5)
    atr30 = compute_atr(h, l, c, 30)
    atr_safe = np.maximum(atr14, eps)
    rng = np.maximum(h - l, eps)

    ema8 = ema(c, 8)
    ema20 = ema(c, 20)
    ema50 = ema(c, 50)
    ema12 = ema(c, 12)
    ema26 = ema(c, 26)
    macd_line = ema12 - ema26
    macd_sig = ema(macd_line, 9)
    macd_hist = macd_line - macd_sig

    ma20 = sma(c, 20)
    std20 = rolling_std(c, 20)
    ma10 = sma(c, 10)
    std10 = rolling_std(c, 10)

    v_ma20 = np.maximum(sma(v, 20), 1.0)
    vol_ratio = v / v_ma20

    # VWAP rolling 24 and 48
    tp = (h + l + c) / 3.0
    tpv = tp * np.maximum(v, 1.0)
    vv = np.maximum(v, 1.0)
    vwap24 = sma(tpv, 24) / np.maximum(sma(vv, 24), 1.0)
    vwap48 = sma(tpv, 48) / np.maximum(sma(vv, 48), 1.0)

    # Efficiency ratio
    abs_dc = np.abs(np.diff(c, prepend=c[0]))
    sum_dc10 = sma(abs_dc, 10) * 10.0
    sum_dc20 = sma(abs_dc, 20) * 20.0

    # High / Low channels
    hh12 = rolling_max(h, 12)
    ll12 = rolling_min(l, 12)
    hh24 = rolling_max(h, 24)
    ll24 = rolling_min(l, 24)
    hh48 = rolling_max(h, 48)
    ll48 = rolling_min(l, 48)

    # RSI / Stoch
    rsi2 = compute_rsi(c, 2)
    rsi5 = compute_rsi(c, 5)
    rsi7 = compute_rsi(c, 7)
    rsi14 = compute_rsi(c, 14)
    sk14, sd14 = compute_stoch(h, l, c, 14, 3, 3)
    sk5, sd5 = compute_stoch(h, l, c, 5, 3, 3)

    # Wicks & body
    body = c - o
    up_wick = h - np.maximum(o, c)
    lo_wick = np.minimum(o, c) - l
    clv = ((c - l) - (h - c)) / rng  # [-1, +1]

    # Signed volume
    bar_sign = np.sign(c - o)
    sv5 = sma(bar_sign * v, 5) / np.maximum(sma(v, 5), 1.0)
    sv12 = sma(bar_sign * v, 12) / np.maximum(sma(v, 12), 1.0)
    obv = np.cumsum(bar_sign * v)
    obv_slope10 = (obv - np.roll(obv, 10)) / np.maximum(sma(v, 20) * 10.0, 1.0)
    obv_slope10[:10] = np.nan

    # Consecutive bars
    consec = np.zeros_like(c)
    for i in range(1, len(c)):
        if c[i] > o[i]:
            consec[i] = consec[i - 1] + 1 if consec[i - 1] > 0 else 1
        elif c[i] < o[i]:
            consec[i] = consec[i - 1] - 1 if consec[i - 1] < 0 else -1

    # Ret shifts
    def lag_diff(arr, k):
        out = np.full_like(arr, np.nan)
        out[k:] = arr[k:] - arr[:-k]
        return out

    f = {}
    # 1. Momentum / Pullback
    for k in (1, 3, 6, 12, 24):
        f[f"mom_ret_{k}"] = lag_diff(c, k) / atr_safe
    f["ema_slope_8"] = lag_diff(ema8, 3) / atr_safe
    f["ema_slope_20"] = lag_diff(ema20, 4) / atr_safe
    trend_dir_8_20 = np.sign(ema8 - ema20)
    trend_dir_20_50 = np.sign(ema20 - ema50)
    f["pullback_8_20"] = trend_dir_8_20 * (-(c - ema8) / atr_safe)
    f["pullback_20_50"] = trend_dir_20_50 * (-(c - ema20) / atr_safe)
    f["trend_gap_20_50"] = (ema20 - ema50) / atr_safe
    f["macd_hist_z"] = macd_hist / atr_safe
    f["macd_hist_diff"] = lag_diff(macd_hist, 1) / atr_safe
    f["er_signed_10"] = lag_diff(c, 10) / np.maximum(sum_dc10, eps)
    f["er_signed_20"] = lag_diff(c, 20) / np.maximum(sum_dc20, eps)

    # 2. Mean Reversion (positive = long/fade down)
    f["fade_rsi2"] = 50.0 - rsi2
    f["fade_rsi5"] = 50.0 - rsi5
    f["fade_rsi7"] = 50.0 - rsi7
    f["fade_rsi14"] = 50.0 - rsi14
    f["fade_stoch14"] = 50.0 - sk14
    f["stoch14_kd_diff"] = sk14 - sd14
    f["fade_stoch5"] = 50.0 - sk5
    f["fade_bb20"] = (ma20 - c) / np.maximum(std20, eps)
    f["fade_bb10"] = (ma10 - c) / np.maximum(std10, eps)
    f["fade_keltner20"] = (ema20 - c) / atr_safe
    f["fade_vwap24"] = (vwap24 - c) / atr_safe
    f["fade_vwap48"] = (vwap48 - c) / atr_safe
    f["fade_clv1"] = -clv
    f["fade_clv3"] = -sma(clv, 3)
    f["fade_consec"] = -consec

    # 3. Breakout / Volatility
    f["donch_pos_12"] = (c - 0.5 * (hh12 + ll12)) / np.maximum(hh12 - ll12, eps)
    f["donch_pos_24"] = (c - 0.5 * (hh24 + ll24)) / np.maximum(hh24 - ll24, eps)
    f["donch_pos_48"] = (c - 0.5 * (hh48 + ll48)) / np.maximum(hh48 - ll48, eps)
    # Breakout vs previous N-bar range
    hh12_prev = np.roll(hh12, 1); hh12_prev[0] = np.nan
    ll12_prev = np.roll(ll12, 1); ll12_prev[0] = np.nan
    hh24_prev = np.roll(hh24, 1); hh24_prev[0] = np.nan
    ll24_prev = np.roll(ll24, 1); ll24_prev[0] = np.nan
    f["brk_dist_12"] = np.where(c > hh12_prev, (c - hh12_prev) / atr_safe, np.where(c < ll12_prev, (c - ll12_prev) / atr_safe, 0.0))
    f["brk_dist_24"] = np.where(c > hh24_prev, (c - hh24_prev) / atr_safe, np.where(c < ll24_prev, (c - ll24_prev) / atr_safe, 0.0))
    bb_width = (4.0 * std20) / np.maximum(ma20, eps)
    bb_width_ma = sma(bb_width, 50)
    squeeze_ratio = bb_width / np.maximum(bb_width_ma, eps)
    f["squeeze_brk"] = np.where(squeeze_ratio < 0.85, (c - ma20) / np.maximum(std20, eps), 0.0)
    f["atr_ratio_5_30"] = atr5 / np.maximum(atr30, eps)
    f["vol_exp_dir"] = (atr5 / np.maximum(atr30, eps)) * np.sign(c - o)

    # 4. Candlestick & Price Action
    f["body_ratio"] = body / rng
    f["wick_imb"] = (lo_wick - up_wick) / rng
    f["pinbar_score"] = np.where(np.abs(body) < 0.35 * rng, (lo_wick - up_wick) / rng, 0.0)
    prev_body = np.roll(body, 1); prev_body[0] = 0.0
    f["engulf_dir"] = np.where((body * prev_body < 0) & (np.abs(body) > np.abs(prev_body)), body / atr_safe, 0.0)

    # 5. Volume & VSA
    f["signed_vol_5"] = sv5
    f["signed_vol_12"] = sv12
    f["obv_slope_10"] = obv_slope10
    f["effort_res"] = (body / atr_safe) / (vol_ratio + 0.2)
    f["climax_fade"] = np.where(vol_ratio > 1.8, -body / atr_safe, 0.0)
    f["vol_brk_12"] = f["brk_dist_12"] * np.minimum(vol_ratio, 3.0)

    # 6. Round number proximity fade (nearest $25)
    dist25 = ((c % 25.0) - 12.5)
    # Near round 0/25: signed distance to nearest $25 multiple
    nearest25 = np.round(c / 25.0) * 25.0
    f["round25_fade"] = (nearest25 - c) / atr_safe

    return f, atr14


def spearman_ic(x: np.ndarray, y: np.ndarray) -> float:
    m = np.isfinite(x) & np.isfinite(y)
    if np.sum(m) < 200:
        return np.nan
    xv = x[m]
    yv = y[m]
    # Fast rank correlation via argsort
    rx = np.argsort(np.argsort(xv)).astype(np.float64)
    ry = np.argsort(np.argsort(yv)).astype(np.float64)
    rx -= rx.mean()
    ry -= ry.mean()
    denom = np.sqrt(np.sum(rx * rx) * np.sum(ry * ry))
    return float(np.sum(rx * ry) / denom) if denom > 1e-12 else 0.0


def eval_dataset(name: str, npz_path: str, split_iso: str, horizons=(3, 6, 12)):
    d = np.load(npz_path)
    ts = d["ts_utc"]
    o, h, l, c, v, sp = d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())

    factors, atr14 = build_factors(ts, o, h, l, c, v, sp)
    is_mask = ts < split_ts
    oos_mask = ts >= split_ts

    print(f"\n=== {name} (bars={len(c)}, IS={np.sum(is_mask)}, OOS={np.sum(oos_mask)}, med_spread=${np.median(sp):.2f}) ===")
    results = []
    for H in horizons:
        # Entry at t+1 open, exit at t+H close -> gross bps
        fwd = np.full_like(c, np.nan)
        if len(c) > H + 1:
            entry_p = o[1 : len(c) - H + 1]
            exit_p = c[H:]
            # Wait: at bar t, entry is o[t+1], exit after H bars is c[t+H]
            # Check: for t in [0 .. len-H-1], entry is o[t+1], exit is c[t+H]
            fwd[: len(c) - H] = (c[H:] - o[1 : len(c) - H + 1]) / o[1 : len(c) - H + 1] * 1e4

        for fname, fval in factors.items():
            ic_is = spearman_ic(fval[is_mask], fwd[is_mask])
            ic_oos = spearman_ic(fval[oos_mask], fwd[oos_mask])
            if not (np.isfinite(ic_is) and np.isfinite(ic_oos)):
                continue
            # Check top/bottom 10% decile spread in OOS after cost
            m_oos = oos_mask & np.isfinite(fval) & np.isfinite(fwd)
            if np.sum(m_oos) < 300:
                continue
            fv = fval[m_oos]
            yv = fwd[m_oos]
            sp_bps = (np.maximum(sp[m_oos], 0.15) + 0.15) / c[m_oos] * 1e4  # spread + $0.15 comm/slip
            q90 = np.nanpercentile(fv, 90)
            q10 = np.nanpercentile(fv, 10)
            if q90 <= q10:
                continue
            sign = 1.0 if ic_is >= 0 else -1.0
            long_mask = fv >= q90 if sign > 0 else fv <= q10
            short_mask = fv <= q10 if sign > 0 else fv >= q90
            long_net = np.mean(yv[long_mask] - sp_bps[long_mask]) if np.any(long_mask) else np.nan
            short_net = np.mean(-yv[short_mask] - sp_bps[short_mask]) if np.any(short_mask) else np.nan
            comb_net = 0.5 * (long_net + short_net)
            same_sign = (ic_is * ic_oos) > 0
            results.append({
                "horizon": H,
                "factor": fname,
                "ic_is": round(ic_is, 5),
                "ic_oos": round(ic_oos, 5),
                "same_sign": bool(same_sign),
                "oos_q_net_bps": round(float(comb_net), 2),
                "oos_long_bps": round(float(long_net), 2),
                "oos_short_bps": round(float(short_net), 2),
            })

    # Print top candidates where same_sign and abs(ic_oos) >= 0.015 sorted by oos_q_net_bps
    good = [r for r in results if r["same_sign"]]
    good.sort(key=lambda r: r["oos_q_net_bps"], reverse=True)
    print("Top 18 consistent-sign factors (by OOS top/bot 10% net bps):")
    for r in good[:18]:
        print(f"  H={r['horizon']:2d} | {r['factor']:16s} | IC_IS={r['ic_is']:+.4f} | IC_OOS={r['ic_oos']:+.4f} | OOS_Net={r['oos_q_net_bps']:+6.2f}bp (L={r['oos_long_bps']:+6.2f}, S={r['oos_short_bps']:+6.2f})")
    return results


if __name__ == "__main__":
    all_res = {}
    all_res["MT5_M1"] = eval_dataset("MT5 XAUUSD M1", os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz"), "2026-11-01T00:00:00", horizons=(5, 10, 15))
    all_res["MT5_M5"] = eval_dataset("MT5 XAUUSD M5", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", horizons=(3, 6, 12))
    all_res["MT5_M15"] = eval_dataset("MT5 XAUUSD M15", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", horizons=(2, 4, 8))
    all_res["DG_4YR_M15"] = eval_dataset("DecodeGlobal 4yr M15", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", horizons=(2, 4, 8))
    with open(os.path.join(OUT_DIR, "round1_scan.json"), "w", encoding="utf-8") as f:
        json.dump(all_res, f, indent=2)
