# -*- coding: utf-8 -*-
"""
Round 7:
1) 深挖高阈值时段均值回归剥头皮因子 (MR_Scalp: UTC 14-16 / 09-11 / 08-20, 拆解单因子贡献与 H=2..4 持仓)
2) 对比 Timeframe-Independent VolGate (基于 H1 ATR% 或 Box Range bps) 的亚盘突破 B5 vs B6
3) 精确 M1 逐分钟路径校验 (检查 M5/M15 回测是否受 K 线内先止损后止盈近似偏差影响)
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
    compute_atr, compute_rsi
)
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round3 import build_composite_alpha
from mine_scalp_round4 import summarize_trades, build_h1_trend
from mine_scalp_round5 import backtest_trailing_or_wide


def compute_h1_atr_bps(ts_utc, h, l, c, n_h1=14):
    """严格用已收盘 H1 K 线计算 H1 ATR% (bps), 对齐到当前周期每根 K 线 (无未来函数)。"""
    hb = ts_utc // 3600
    h1_h, h1_l, h1_c, h1_b = [], [], [], []
    cur_b = hb[0]; bh = h[0]; bl = l[0]; bc = c[0]
    for i in range(1, len(c)):
        if hb[i] != cur_b:
            h1_b.append(cur_b); h1_h.append(bh); h1_l.append(bl); h1_c.append(bc)
            cur_b = hb[i]; bh = h[i]; bl = l[i]; bc = c[i]
        else:
            bh = max(bh, h[i]); bl = min(bl, l[i]); bc = c[i]
    h1_h = np.array(h1_h); h1_l = np.array(h1_l); h1_c = np.array(h1_c)
    h1_atr = compute_atr(h1_h, h1_l, h1_c, n_h1)
    h1_bps_map = {}
    for b, a, cl in zip(h1_b, h1_atr, h1_c):
        if np.isfinite(a) and cl > 0:
            h1_bps_map[int(b)] = float(a / cl * 1e4)

    out = np.full(len(c), np.nan)
    last_val = np.nan
    prev_b = hb[0]
    for i in range(len(c)):
        b = int(hb[i])
        if b != prev_b:
            if prev_b in h1_bps_map:
                last_val = h1_bps_map[prev_b]
            prev_b = b
        out[i] = last_val
    return out


def test_mr_scalp_deep(name: str, npz_path: str, split_iso: str):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    comp = build_composite_alpha(o, h, l, c, v, atr14)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)

    candidates = []
    # Test composite AND individual MR sub-factors in specific high-IC sessions
    sub_factors = {
        "mr_score": comp["mr_score"],
        "z_bb10": comp["z_bb10"],
        "z_kelt20": comp["z_kelt20"],
        "z_vwap24": comp["z_vwap24"],
        "z_rsi5": comp["z_rsi5"],
        "z_donch12": comp["z_donch12"],
    }
    windows = {
        "NY14_16": (hours >= 14) & (hours <= 16),
        "NY13_16": (hours >= 13) & (hours <= 16),
        "LON09_11": (hours >= 9) & (hours <= 11),
        "LIQ08_20": (hours >= 8) & (hours <= 20),
        "PEAK0911_1416": ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16)),
    }

    for fname, fv in sub_factors.items():
        for wname, wm in windows.items():
            for thr in (1.6, 2.0, 2.3):
                sig = np.zeros(len(c), dtype=np.int32)
                sig[(fv >= thr) & wm & sp_ok] = 1
                sig[(fv <= -thr) & wm & sp_ok] = -1
                for sl_a, tp_a, mh in [(2.5, 1.5, 3), (3.0, 2.0, 4), (3.0, 1.2, 6), (2.0, 1.0, 4)]:
                    candidates.append((f"{fname}_{wname}_T{thr}_SL{sl_a}_TP{tp_a}_H{mh}", sig, sl_a * atr14, tp_a * atr14, mh))

    results = []
    for sname, sig, sl_arr, tp_arr, mh in candidates:
        res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, sl_arr, tp_arr, mh, split_ts, trail_start_r=0.0, trail_dist_r=0.0, eod_utc_hour=-1)
        res.pop("trades")
        results.append({"strategy": sname, **res})

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 35 and r["OOS"]["n"] >= 25]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"\n=== Round 7 MR Scalp Deep Scan ({name}): tested={len(results)}, PASSED={len(passed)} ===")
    for r in passed[:15]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(f"  {r['strategy']:42s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f})")
    return results


def test_asiabox_volgate(name: str, npz_path: str, split_iso: str, bars_per_hour: int):
    d = np.load(npz_path)
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    clv = ((c - l) - (h - c)) / np.maximum(h - l, 1e-9)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)

    candidates = []
    for box_end in (5, 6):
        for min_h1_bps in (0.0, 15.0, 20.0, 25.0):
            for min_rng_bps in (15.0, 22.0):
                for sl_b, tp_b in [(0.6, 1.0), (0.6, 1.2), (0.7, 1.2), (0.8, 1.2)]:
                    for eod_hr in (16, 17):
                        sig = np.zeros(len(c), dtype=np.int32)
                        sl_arr = np.full(len(c), np.nan)
                        tp_arr = np.full(len(c), np.nan)
                        cur_d = -1; bh = -1e9; bl = 1e9; done = False
                        t_start = box_end + 1
                        for idx in range(len(c)):
                            if dates[idx] != cur_d:
                                cur_d = dates[idx]; bh = -1e9; bl = 1e9; done = False
                            hr = hours[idx]
                            if 0 <= hr <= box_end:
                                bh = max(bh, h[idx]); bl = min(bl, l[idx])
                            elif t_start <= hr <= 15 and not done and bh > bl and np.isfinite(h1_atr_bps[idx]):
                                ar = bh - bl
                                ar_bps = ar / c[idx] * 1e4
                                if min_rng_bps <= ar_bps <= 250.0 and h1_atr_bps[idx] >= min_h1_bps and sp_ok[idx]:
                                    if c[idx] > bh:
                                        sig[idx] = 1; sl_arr[idx] = sl_b * ar; tp_arr[idx] = tp_b * ar; done = True
                                    elif c[idx] < bl:
                                        sig[idx] = -1; sl_arr[idx] = sl_b * ar; tp_arr[idx] = tp_b * ar; done = True
                        candidates.append((
                            f"B{box_end}_H1A{int(min_h1_bps)}_R{int(min_rng_bps)}_SL{sl_b}_TP{tp_b}_E{eod_hr}",
                            sig, sl_arr, tp_arr, 14 * bars_per_hour, eod_hr
                        ))

    results = []
    for sname, sig, sl_arr, tp_arr, mh, eod_hr in candidates:
        res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, sl_arr, tp_arr, mh, split_ts, trail_start_r=0.0, trail_dist_r=0.0, eod_utc_hour=eod_hr)
        tr_list = res.pop("trades")
        results.append({"strategy": sname, **res, "_tr": tr_list})

    passed = [r for r in results if r["IS"]["exp_r"] > 0 and r["OOS"]["exp_r"] > 0 and r["IS"]["n"] >= 40 and r["OOS"]["n"] >= 30]
    passed.sort(key=lambda r: min(r["IS"]["sharpe"], r["OOS"]["sharpe"]), reverse=True)
    print(f"\n=== Round 7 AsiaBox + H1_ATR_VolGate ({name}): tested={len(results)}, PASSED={len(passed)} ===")
    for r in passed[:15]:
        is_r, oos_r = r["IS"], r["OOS"]
        print(f"  {r['strategy']:38s} | IS(N={is_r['n']:4d},PF={is_r['pf']:4.2f},E={is_r['exp_r']:+.3f}R,Sh={is_r['sharpe']:+5.2f}) | OOS(N={oos_r['n']:4d},PF={oos_r['pf']:4.2f},E={oos_r['exp_r']:+.3f}R,WR={oos_r['wr']:4.1f}%,Sh={oos_r['sharpe']:+5.2f},DD={oos_r['dd_r']:4.1f}R,L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f})")

    if "4yr" in name:
        print(f"  --- Year-by-Year (Top 5) ---")
        for r in passed[:5]:
            yrs = {}
            for t in r["_tr"]:
                y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
                yrs.setdefault(y, []).append(t[2])
            y_str = " | ".join([f"{y}:N={len(v)},E={np.mean(v):+.3f}R" for y, v in sorted(yrs.items())])
            print(f"    {r['strategy']:38s} -> {y_str}")
    for r in results:
        r.pop("_tr", None)
    return results


if __name__ == "__main__":
    mr_m5 = test_mr_scalp_deep("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00")
    mr_m15 = test_mr_scalp_deep("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00")
    mr_dg = test_mr_scalp_deep("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00")

    ab_m5 = test_asiabox_volgate("MT5 M5 (2026)", os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"), "2026-08-01T00:00:00", 12)
    ab_m15 = test_asiabox_volgate("MT5 M15 (2026)", os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"), "2026-08-01T00:00:00", 4)
    ab_dg = test_asiabox_volgate("DG 4yr M15 (2022-2026)", os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"), "2025-07-01T00:00:00", 4)

    with open(os.path.join(OUT_DIR, "round7_results.json"), "w", encoding="utf-8") as f:
        json.dump({"MR_M5": mr_m5, "MR_M15": mr_m15, "MR_DG": mr_dg, "AB_M5": ab_m5, "AB_M15": ab_m15, "AB_DG": ab_dg}, f, indent=2)
