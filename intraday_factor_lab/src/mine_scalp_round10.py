# -*- coding: utf-8 -*-
"""
Round 10: 最终入选因子 (H1波动率门控亚盘箱体突破: AsiaVolGateBreakout) 在 MT5 M15 / MT5 M5 / DG 4年 M15 上的全面深度审计:
- 1x / 1.5x / 2x 成本压力测试
- Top-5 极值单剔除检验
- 逐年与双月滚动 Walk-Forward
- Monte Carlo 1000 次交易打乱回撤分布 (95th / 99th pct MaxDD)
- M1 逐分钟路径精确一致性审计
- 生成最终汇总 JSON 供文档与 C# 单元测试对账使用
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"

from mine_scalp_round4 import summarize_trades
from mine_scalp_round8 import build_asiabox_signals, backtest_exact, backtest_with_m1_resolution, summarize_r


def monte_carlo_dd(rs: np.ndarray, n_sim: int = 2000, seed: int = 42):
    rng = np.random.default_rng(seed)
    dds = np.empty(n_sim, dtype=np.float64)
    for k in range(n_sim):
        perm = rng.permutation(rs)
        eq = np.cumsum(perm)
        peak = np.maximum.accumulate(np.insert(eq, 0, 0.0))[1:]
        dds[k] = float(np.max(peak - eq))
    return {
        "mc_dd_median": round(float(np.median(dds)), 2),
        "mc_dd_p95": round(float(np.percentile(dds, 95)), 2),
        "mc_dd_p99": round(float(np.percentile(dds, 99)), 2),
    }


def full_report_audit(tag: str, npz_path: str, split_iso: str, min_h1_atr: float, sl_box: float, tp_box: float, m1_npz=None, bar_sec=900):
    d = np.load(npz_path)
    ts, o, h, l, c, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["sp"]
    split_ts = int(datetime.fromisoformat(split_iso).replace(tzinfo=timezone.utc).timestamp())
    sig, sl_a, tp_a = build_asiabox_signals(
        ts, o, h, l, c, sp,
        box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0,
        min_h1_atr_bps=min_h1_atr, sl_box=sl_box, tp_box=tp_box
    )
    max_hold = 56 if bar_sec == 900 else 168

    rec = {"tag": tag, "min_h1_atr_bps": min_h1_atr, "sl_box": sl_box, "tp_box": tp_box}
    for cm_lbl, cm in [("1.0x", 1.0), ("1.5x", 1.5), ("2.0x", 2.0)]:
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a, tp_a, max_hold, eod_hr=16, cost_mult=cm)
        is_t = [t for t in tr if t[0] < split_ts]
        oos_t = [t for t in tr if t[0] >= split_ts]
        s_is, s_oos, s_all = summarize_r(is_t), summarize_r(oos_t), summarize_r(tr)
        rec[f"cost_{cm_lbl}"] = {"IS": s_is, "OOS": s_oos, "ALL": s_all}
        if cm == 1.0:
            is_rs = sorted([t[3] for t in is_t])
            oos_rs = sorted([t[3] for t in oos_t])
            all_rs = np.array([t[3] for t in tr], dtype=np.float64)
            rec["top5_removed"] = {
                "IS_E_no_top5": round(float(np.mean(is_rs[:-5])), 4),
                "OOS_E_no_top5": round(float(np.mean(oos_rs[:-5])), 4),
            }
            rec["monte_carlo"] = monte_carlo_dd(all_rs)
            # Yearly / Bimonthly
            buckets = {}
            for t in tr:
                dt = datetime.fromtimestamp(t[0], tz=timezone.utc)
                k = f"{dt.year}" if (ts[-1] - ts[0]) > 500 * 86400 else f"{dt.year}-{(dt.month-1)//2*2+1:02d}"
                buckets.setdefault(k, []).append(t[3])
            rec["walk_forward"] = {k: {"n": len(v), "exp_r": round(float(np.mean(v)), 4), "total_r": round(float(np.sum(v)), 2)} for k, v in sorted(buckets.items())}

            if m1_npz is not None:
                paired = backtest_with_m1_resolution(m1_npz, tr, max_hold * bar_sec, eod_hr=16)
                r15 = [p[0] for p in paired]
                r1 = [p[1] for p in paired]
                agree = sum(1 for p in paired if p[2] == p[3])
                rec["m1_audit"] = {
                    "n": len(paired),
                    "bar_exp_r": round(float(np.mean(r15)), 4),
                    "m1_exact_exp_r": round(float(np.mean(r1)), 4),
                    "reason_agree": f"{agree}/{len(paired)}",
                }
    print(f"\n=== {tag} (H1A>={min_h1_atr}, SL={sl_box}, TP={tp_box}) ===")
    print(json.dumps(rec, indent=2))
    return rec


if __name__ == "__main__":
    m15_path = os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz")
    m5_path = os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz")
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")
    dg_path = os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz")

    out = []
    out.append(full_report_audit("MT5_M15_2026_H1A26", m15_path, "2026-08-01T00:00:00", 26.0, 0.7, 1.2, m1_npz=m1_path, bar_sec=900))
    out.append(full_report_audit("MT5_M5_2026_H1A26", m5_path, "2026-08-01T00:00:00", 26.0, 0.7, 1.2, m1_npz=m1_path, bar_sec=300))
    out.append(full_report_audit("DG_4YR_M15_H1A26", dg_path, "2025-07-01T00:00:00", 26.0, 0.7, 1.2))
    out.append(full_report_audit("DG_4YR_M15_H1A28", dg_path, "2025-07-01T00:00:00", 28.0, 0.65, 1.15))
    out.append(full_report_audit("MT5_M15_2026_H1A28", m15_path, "2026-08-01T00:00:00", 28.0, 0.65, 1.15, m1_npz=m1_path, bar_sec=900))

    with open(os.path.join(OUT_DIR, "final_candidate_audit.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, indent=2)
