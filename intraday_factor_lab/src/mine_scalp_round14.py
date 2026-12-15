# -*- coding: utf-8 -*-
"""
Round 14 (Cycle 2): 对最终入选的第二套黄金剥头皮策略 (M5 H1趋势对齐RSI5回调剥头皮) 执行终极审计与 cTrader M5 跨经纪商对比。
信号定义 (直白透明无黑盒):
- 默认运行周期: M5 (5分钟)
- 趋势过滤: 已收盘 H1 EMA(20) > H1 EMA(50) 只做多; < 只做空
- 波动率门控: 已收盘 H1 ATR(14) / Close >= 25.0 bps (等价于 >= 25 bps)
- 时段过滤: 流动性高峰反抽时段 09:00-11:59 UTC 与 14:00-16:59 UTC
- 剥头皮触发: M5 已收盘 RSI(5) <= Oversold (16~18) 做多; >= Overbought (82~84) 做空
- 出场规则: SL = 2.5 * M5_ATR(14), TP = 1.5 * M5_ATR(14), MaxHold = 6 根 M5 (30分钟时间止损)
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"
STEPS_BASE = r"C:\Users\liaohang\.gemini\antigravity\brain\464414aa-4b68-48c1-9f06-e468c9a8bc1b\.system_generated\steps"

from mine_scalp_round1 import compute_atr, compute_rsi
from mine_scalp_round2 import get_hours_utc
from mine_scalp_round4 import build_h1_trend
from mine_scalp_round7 import compute_h1_atr_bps
from mine_scalp_round8 import backtest_exact, backtest_with_m1_resolution, summarize_r
from mine_scalp_round10 import monte_carlo_dd


def build_m5_rsi_scalp_signals(ts, h, l, c, sp, rsi_period=5, oversold=17.0, overbought=83.0, min_h1_bps=25.0, max_spread_usd=0.65):
    atr14 = compute_atr(h, l, c, 14)
    rsi = compute_rsi(c, rsi_period)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    hours = get_hours_utc(ts)

    wm = ((hours >= 9) & (hours <= 11)) | ((hours >= 14) & (hours <= 16))
    vg = np.isfinite(h1_atr_bps) & (h1_atr_bps >= min_h1_bps)
    sp_ok = sp <= max_spread_usd

    sig = np.zeros(len(c), dtype=np.int32)
    sig[(h1_dir > 0) & (rsi <= oversold) & wm & vg & sp_ok] = 1
    sig[(h1_dir < 0) & (rsi >= overbought) & wm & vg & sp_ok] = -1
    return sig, atr14


def audit_m5_scalper(oversold, overbought, sl_atr, tp_atr, max_hold):
    d = np.load(os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"))
    ts, o, h, l, c, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["sp"]
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())

    sig, atr14 = build_m5_rsi_scalp_signals(ts, h, l, c, sp, oversold=oversold, overbought=overbought)
    rec = {"oversold": oversold, "overbought": overbought, "sl_atr": sl_atr, "tp_atr": tp_atr, "max_hold": max_hold}

    for cm_lbl, cm in [("1.0x", 1.0), ("1.5x", 1.5), ("2.0x", 2.0)]:
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_atr * atr14, tp_atr * atr14, max_hold, cost_mult=cm)
        is_t = [t for t in tr if t[0] < split_26]
        oos_t = [t for t in tr if t[0] >= split_26]
        rec[f"cost_{cm_lbl}"] = {"IS": summarize_r(is_t), "OOS": summarize_r(oos_t), "ALL": summarize_r(tr)}
        if cm == 1.0:
            is_rs = sorted([t[3] for t in is_t])
            oos_rs = sorted([t[3] for t in oos_t])
            rec["top5_removed"] = {
                "IS_E_no_top5": round(float(np.mean(is_rs[:-5])), 4),
                "OOS_E_no_top5": round(float(np.mean(oos_rs[:-5])), 4),
            }
            rec["monte_carlo"] = monte_carlo_dd(np.array([t[3] for t in tr], dtype=np.float64))
            buckets = {}
            for t in tr:
                dt = datetime.fromtimestamp(t[0], tz=timezone.utc)
                k = f"{dt.year}-{(dt.month-1)//2*2+1:02d}"
                buckets.setdefault(k, []).append(t[3])
            rec["walk_forward"] = {k: {"n": len(v), "exp_r": round(float(np.mean(v)), 4), "total_r": round(float(np.sum(v)), 2)} for k, v in sorted(buckets.items())}
            paired = backtest_with_m1_resolution(m1_path, tr, max_hold * 300)
            rec["m1_audit"] = {
                "n": len(paired),
                "m5_exp_r": round(float(np.mean([p[0] for p in paired])), 4),
                "m1_exact_exp_r": round(float(np.mean([p[1] for p in paired])), 4),
                "reason_agree": f"{sum(1 for p in paired if p[2] == p[3])}/{len(paired)}",
            }
    return rec


def ctrader_m5_cross_broker(oversold=17.0, overbought=83.0, sl_atr=2.5, tp_atr=1.5, max_hold=6):
    seen = {}
    for sid in [54, 258, 259, 260]:
        p = os.path.join(STEPS_BASE, str(sid), "output.txt")
        if not os.path.exists(p):
            continue
        bars = json.loads(open(p, encoding="utf-8").read()).get("bars", [])
        for b in bars:
            seen[b["timestamp"]] = b
    items = [seen[k] for k in sorted(seen.keys())]
    ts = np.array([int(datetime.fromisoformat(b["timestamp"].replace("Z", "+00:00")).timestamp()) for b in items], dtype=np.int64)
    o = np.array([b["open"] for b in items], dtype=np.float64)
    h = np.array([b["high"] for b in items], dtype=np.float64)
    l = np.array([b["low"] for b in items], dtype=np.float64)
    c = np.array([b["close"] for b in items], dtype=np.float64)
    sp_ct = np.full_like(c, 0.14)

    sig_ct, atr_ct = build_m5_rsi_scalp_signals(ts, h, l, c, sp_ct, oversold=oversold, overbought=overbought)
    tr_ct = backtest_exact(ts, o, h, l, c, sp_ct, sig_ct, sl_atr * atr_ct, tp_atr * atr_ct, max_hold)
    s_ct = summarize_r(tr_ct)

    # Also match MT5 M5 on exact timestamp range
    d5 = np.load(os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"))
    mask = (d5["ts_utc"] >= ts[0] - 3600) & (d5["ts_utc"] <= ts[-1] + 3600)
    ts_m, o_m, h_m, l_m, c_m, sp_m = d5["ts_utc"][mask], d5["o"][mask], d5["h"][mask], d5["l"][mask], d5["c"][mask], d5["sp"][mask]
    sig_m, atr_m = build_m5_rsi_scalp_signals(ts_m, h_m, l_m, c_m, sp_m, oversold=oversold, overbought=overbought)
    tr_m = backtest_exact(ts_m, o_m, h_m, l_m, c_m, sp_m, sig_m, sl_atr * atr_m, tp_atr * atr_m, max_hold)
    # Only compare after H1 EMA50 warmup (>= ts[0] + 55 hours)
    warmup_ts = int(ts[0]) + 55 * 3600
    tr_ct_w = [t for t in tr_ct if t[0] >= warmup_ts]
    tr_m_w = [t for t in tr_m if t[0] >= warmup_ts]
    print(f"\n=== cTrader M5 Cross-Broker Parity ({items[0]['timestamp']} -> {items[-1]['timestamp']}, total_bars={len(items)}) ===")
    print(f"  cTrader M5 (post-warmup): {summarize_r(tr_ct_w)}")
    print(f"  MT5     M5 (post-warmup): {summarize_r(tr_m_w)}")


if __name__ == "__main__":
    # Compare RSI5 threshold neighbors (18/82, 17/83, 16/84)
    res_all = []
    for os_l, ob_l in [(18.0, 82.0), (17.0, 83.0), (16.0, 84.0)]:
        r = audit_m5_scalper(os_l, ob_l, 2.5, 1.5, 6)
        res_all.append(r)
        print(f"\n=== M5 RSI5 Scalp (OS={os_l}, OB={ob_l}, SL=2.5, TP=1.5, H=6) ===")
        print(json.dumps(r, indent=2))

    ctrader_m5_cross_broker(17.0, 83.0, 2.5, 1.5, 6)
    with open(os.path.join(OUT_DIR, "cycle2_m5_scalper_audit.json"), "w", encoding="utf-8") as f:
        json.dump(res_all, f, indent=2)
