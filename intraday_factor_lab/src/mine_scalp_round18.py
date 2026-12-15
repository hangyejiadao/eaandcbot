# -*- coding: utf-8 -*-
"""
Round 18 (Cycle 3): 对 M30 亚盘动量延续策略 (GoldAsiaMomentumBot) 平台中心参数组合进行终极定版审计，并导出 cycle3_m30_asiamom_audit.json。
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"
STEPS_BASE = r"C:\Users\liaohang\.gemini\antigravity\brain\464414aa-4b68-48c1-9f06-e468c9a8bc1b\.system_generated\steps"

from mine_scalp_round8 import build_asiabox_signals, backtest_exact, summarize_r
from mine_scalp_round14 import build_m5_rsi_scalp_signals
from mine_scalp_round15 import resample_to_m30
from mine_scalp_round16 import deep_audit
from mine_scalp_round17 import build_asiamom_exact, eval_portfolio


def ctrader_exact_parity(min_ret, min_h1, sl_atr, tp_atr, eod):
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

    sig, sl_a, tp_a = build_asiamom_exact(ts30, o30, h30, l30, c30, sp30, "0730", min_ret, min_h1, sl_atr, tp_atr)
    tr_ct = backtest_exact(ts30, o30, h30, l30, c30, sp30, sig, sl_a, tp_a, 24, eod_hr=eod)

    # Match exact timestamps present in cTrader M30 chunks
    d15 = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    ts_set = set(int(x) for x in ts)
    mask = np.array([int(x) in ts_set for x in d15["ts_utc"]], dtype=bool)
    tsm, om, hm, lm, cm, vm, spm = resample_to_m30(d15["ts_utc"][mask], d15["o"][mask], d15["h"][mask], d15["l"][mask], d15["c"][mask], d15["v"][mask], d15["sp"][mask])
    sig_m, sl_m, tp_m = build_asiamom_exact(tsm, om, hm, lm, cm, spm, "0730", min_ret, min_h1, sl_atr, tp_atr)
    tr_mt = backtest_exact(tsm, om, hm, lm, cm, spm, sig_m, sl_m, tp_m, 24, eod_hr=eod)
    warm = int(ts[0]) + 48 * 3600
    s_ct = summarize_r([t for t in tr_ct if t[0] >= warm])
    s_mt = summarize_r([t for t in tr_mt if t[0] >= warm])
    print(f"  Matched cTrader M30 vs MT5 M30 (R={min_ret}, TP={tp_atr}):")
    print(f"    cTrader: {s_ct}")
    print(f"    MT5    : {s_mt}")
    return {"cTrader": s_ct, "MT5_matched": s_mt}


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

    final_out = {}
    for min_ret, min_h1, sl_a, tp_a, eod in [(20.0, 28.0, 2.0, 2.5, 16), (20.0, 28.0, 2.0, 3.0, 16), (25.0, 28.0, 2.0, 2.5, 16)]:
        key = f"R{int(min_ret)}_VG{int(min_h1)}_SL{sl_a}_TP{tp_a}_E{eod}"
        s26, sl26, tp26 = build_asiamom_exact(ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, "0730", min_ret, min_h1, sl_a, tp_a)
        a_mt5 = deep_audit(key + " [MT5 M30 2026]", ts30_26, o30_26, h30_26, l30_26, c30_26, sp30_26, s26, sl26, tp26, 24, eod, split_26, tr_c1_26, tr_c2_26, m1_path, 30)

        sdg, sldg, tpdg = build_asiamom_exact(ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, "0730", min_ret, min_h1, sl_a, tp_a)
        a_dg = deep_audit(key + " [DG M30 4yr]", ts30_dg, o30_dg, h30_dg, l30_dg, c30_dg, sp30_dg, sdg, sldg, tpdg, 24, eod, split_dg, tr_c1_dg, None, None, 30)
        cb = ctrader_exact_parity(min_ret, min_h1, sl_a, tp_a, eod)
        final_out[key] = {"MT5_M30_2026": a_mt5, "DG_M30_4yr": a_dg, "CrossBroker_cTrader": cb}

    with open(os.path.join(OUT_DIR, "cycle3_m30_asiamom_audit.json"), "w", encoding="utf-8") as f:
        json.dump(final_out, f, indent=2)
