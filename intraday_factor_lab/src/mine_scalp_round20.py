# -*- coding: utf-8 -*-
"""Round 20: 只审计 Round 19 在单边数据集上活下来的 AA 震荡回归族，检查能否跨 2026 MT5 与 4 年 DG。"""
import os, sys, json
from datetime import datetime, timezone
import numpy as np

SRC = os.path.dirname(os.path.abspath(__file__))
if SRC not in sys.path:
    sys.path.insert(0, SRC)

from mine_scalp_round8 import backtest_exact, summarize_r, build_asiabox_signals
from mine_scalp_round14 import build_m5_rsi_scalp_signals
from mine_scalp_round15 import resample_to_m30
from mine_scalp_round16 import calc_daily_corr, build_v_asiamom
from mine_scalp_round19 import family_aa, family_ao, build_h1_sep_atr
from mine_scalp_round2 import get_hours_utc

DATA = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining\round20_aa_plateau.json"


def pack(tr, split):
    is_t = [t for t in tr if t[0] < split]
    oos_t = [t for t in tr if t[0] >= split]
    return summarize_r(is_t), summarize_r(oos_t), summarize_r(tr), tr


def yearly(tr):
    b = {}
    for t in tr:
        y = str(datetime.fromtimestamp(t[0], tz=timezone.utc).year)
        b.setdefault(y, []).append(t[3])
    return {y: {"n": len(v), "e": round(float(np.mean(v)), 4), "tot": round(float(np.sum(v)), 2)} for y, v in sorted(b.items())}


def run_aa(ts, o, h, l, c, sp, split, flat, z, sl, tp, h0, h1, mode, tf):
    sig, sl_a, tp_a = family_aa(ts, o, h, l, c, sp, flat, z, sl, tp, h0, h1, mode)
    hold = 8 if tf == "M15" else 4
    tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a, tp_a, hold, eod_hr=20)
    is_r, oos_r, all_r, tr = pack(tr, split)
    return is_r, oos_r, all_r, tr


def main():
    d15 = np.load(os.path.join(DATA, "XAUUSD_M15_UTC.npz"))
    ddg = np.load(os.path.join(DATA, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"))
    d5 = np.load(os.path.join(DATA, "XAUUSD_M5_UTC.npz"))
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    split_dg = int(datetime(2025, 7, 1, tzinfo=timezone.utc).timestamp())
    ts30, o30, h30, l30, c30, v30, sp30 = resample_to_m30(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"])
    td, od, hd, ld, cd, vd, spd = resample_to_m30(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"])

    # regime frequency
    for name, ts, h, l, c in (
        ("MT5_M15", d15["ts_utc"], d15["h"], d15["l"], d15["c"]),
        ("DG_M15", ddg["ts_utc"], ddg["h"], ddg["l"], ddg["c"]),
        ("MT5_M30", ts30, h30, l30, c30),
        ("DG_M30", td, hd, ld, cd),
    ):
        sep = build_h1_sep_atr(ts, h, l, c)
        hours = get_hours_utc(ts)
        liq = (hours >= 8) & (hours <= 16) & np.isfinite(sep)
        print(f"{name} liquid bars={int(liq.sum())} flat<=0.45 {float(np.mean(sep[liq] <= 0.45)):.3f} <=0.70 {float(np.mean(sep[liq] <= 0.70)):.3f} <=1.00 {float(np.mean(sep[liq] <= 1.00)):.3f} med={float(np.median(sep[liq])):.3f}", flush=True)

    books = {
        "MT5_M15": (d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], split_26, "M15"),
        "DG_M15": (ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], split_dg, "M15"),
        "MT5_M30": (ts30, o30, h30, l30, c30, sp30, split_26, "M30"),
        "DG_M30": (td, od, hd, ld, cd, spd, split_dg, "M30"),
    }

    print("\n=== Exact Round19 DG winners on both books ===", flush=True)
    exact = [
        ("rsi", "M15", 0.45, 34.0, 2.4, 1.4, 8, 16),
        ("rsi", "M15", 0.45, 28.0, 2.4, 1.4, 8, 16),
        ("rsi", "M15", 0.45, 28.0, 2.0, 1.2, 8, 16),
        ("bb", "M30", 0.55, 2.0, 2.2, 1.3, 8, 16),
        ("bb", "M30", 0.55, 2.0, 1.8, 1.1, 8, 16),
        ("bb", "M30", 0.35, 2.0, 2.2, 1.3, 8, 16),
    ]
    exact_out = []
    for mode, tf, flat, z, sl, tp, h0, h1 in exact:
        row = {"name": f"AA_{mode}_F{flat}_Z{z}_SL{sl}_TP{tp}_{tf}"}
        for book, tfb in (("MT5_" + tf, tf), ("DG_" + tf, tf)):
            ts, o, h, l, c, sp, split, _ = books[book]
            is_r, oos_r, all_r, tr = run_aa(ts, o, h, l, c, sp, split, flat, z, sl, tp, h0, h1, mode, tf)
            row[book] = {"IS": is_r, "OOS": oos_r, "ALL": all_r, "yearly": yearly(tr)}
            print(f"  {row['name']:42s} {book:8s} IS(N={is_r['n']:4d},E={is_r['exp_r']:+.3f},Sh={is_r['sharpe']:+.2f},L={is_r['long_r']:+.3f}/S={is_r['short_r']:+.3f}) OOS(N={oos_r['n']:4d},E={oos_r['exp_r']:+.3f},PF={oos_r['pf']:.2f},Sh={oos_r['sharpe']:+.2f}) ALL={all_r['total_r']:+.1f}", flush=True)
        exact_out.append(row)

    print("\n=== Plateau: both books must be exp>0 with N gates ===", flush=True)
    survivors = []
    grids = []
    for flat in (0.35, 0.45, 0.55, 0.70, 0.90, 1.10):
        for z in (26.0, 30.0, 34.0, 38.0):
            for sl, tp in ((2.0, 1.2), (2.2, 1.3), (2.4, 1.4), (2.6, 1.5)):
                grids.append(("rsi", "M15", flat, z, sl, tp, 8, 16))
    for flat in (0.35, 0.45, 0.55, 0.70, 0.90):
        for z in (1.6, 1.8, 2.0, 2.2):
            for sl, tp in ((1.8, 1.1), (2.0, 1.2), (2.2, 1.3), (2.4, 1.5)):
                for tf in ("M15", "M30"):
                    grids.append(("bb", tf, flat, z, sl, tp, 8, 16))
    print(f"grid={len(grids)}", flush=True)
    both = []
    mt5_only = []
    for i, (mode, tf, flat, z, sl, tp, h0, h1) in enumerate(grids, 1):
        name = f"AA_{mode}_F{flat}_Z{z}_SL{sl}_TP{tp}_{tf}"
        stats = {}
        trades = {}
        ok = True
        for book in ("MT5_" + tf, "DG_" + tf):
            ts, o, h, l, c, sp, split, _ = books[book]
            is_r, oos_r, all_r, tr = run_aa(ts, o, h, l, c, sp, split, flat, z, sl, tp, h0, h1, mode, tf)
            stats[book] = {"IS": is_r, "OOS": oos_r, "ALL": all_r}
            trades[book] = tr
            if not (is_r["exp_r"] > 0 and oos_r["exp_r"] > 0 and is_r["n"] >= 35 and oos_r["n"] >= 25):
                ok = False
        if ok:
            score = min(stats["MT5_" + tf]["IS"]["sharpe"], stats["MT5_" + tf]["OOS"]["sharpe"], stats["DG_" + tf]["IS"]["sharpe"], stats["DG_" + tf]["OOS"]["sharpe"])
            both.append((score, name, stats, trades, mode, tf, flat, z, sl, tp))
        if i % 80 == 0:
            print(f"  ... {i}/{len(grids)} both={len(both)}", flush=True)
    both.sort(key=lambda x: x[0], reverse=True)
    print(f"\nDUAL PASS {len(both)}", flush=True)
    for score, name, stats, trades, mode, tf, flat, z, sl, tp in both[:15]:
        m = stats["MT5_" + tf]
        g = stats["DG_" + tf]
        print(f"  {name:46s} score={score:+.2f} MT5 IS={m['IS']['exp_r']:+.3f}/OOS={m['OOS']['exp_r']:+.3f} DG IS={g['IS']['exp_r']:+.3f}/OOS={g['OOS']['exp_r']:+.3f}", flush=True)

    # references for top dual-pass or, if none, print why DG winners fail 2026 by cost
    sig_c1, sl_c1, tp_c1 = build_asiabox_signals(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.2)
    tr_c1 = backtest_exact(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], sig_c1, sl_c1, tp_c1, 48, eod_hr=21)
    sig_c2, atr_c2 = build_m5_rsi_scalp_signals(d5["ts_utc"], d5["h"], d5["l"], d5["c"], d5["sp"])
    tr_c2 = backtest_exact(d5["ts_utc"], d5["o"], d5["h"], d5["l"], d5["c"], d5["sp"], sig_c2, 2.5 * atr_c2, 1.5 * atr_c2, 6)
    s3, sl3, tp3 = build_v_asiamom(ts30, o30, h30, l30, c30, sp30, 25.0, 28.0, 2.0, 2.5)
    tr_c3 = backtest_exact(ts30, o30, h30, l30, c30, sp30, s3, sl3, tp3, 24, eod_hr=16)
    sig_c1d, sl_c1d, tp_c1d = build_asiabox_signals(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.2)
    tr_c1d = backtest_exact(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], sig_c1d, sl_c1d, tp_c1d, 48, eod_hr=21)
    s3d, sl3d, tp3d = build_v_asiamom(td, od, hd, ld, cd, spd, 25.0, 28.0, 2.0, 2.5)
    tr_c3d = backtest_exact(td, od, hd, ld, cd, spd, s3d, sl3d, tp3d, 24, eod_hr=16)

    audits = []
    targets = both[:5]
    if not targets:
        print("\nNo dual-pass. Cost-stress the DG-only winners on DG, and show MT5 sign.", flush=True)
    for score, name, stats, trades, mode, tf, flat, z, sl, tp in targets:
        print(f"\n==== AUDIT {name} score={score:+.2f} ====", flush=True)
        rec = {"name": name, "score": score}
        for book, split, refs in (
            ("MT5_" + tf, split_26, {"C1": tr_c1, "C2": tr_c2, "C3": tr_c3}),
            ("DG_" + tf, split_dg, {"C1": tr_c1d, "C3": tr_c3d}),
        ):
            ts, o, h, l, c, sp, split_b, _ = books[book]
            sig, sl_a, tp_a = family_aa(ts, o, h, l, c, sp, flat, z, sl, tp, 8, 16, mode)
            hold = 8 if tf == "M15" else 4
            rec[book] = {}
            for cm in (1.0, 1.5, 2.0):
                tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a, tp_a, hold, eod_hr=20, cost_mult=cm)
                is_r, oos_r, all_r, tr = pack(tr, split_b)
                print(f"  {book} {cm:.1f}x IS(N={is_r['n']},E={is_r['exp_r']:+.3f},Sh={is_r['sharpe']:+.2f}) OOS(N={oos_r['n']},E={oos_r['exp_r']:+.3f},PF={oos_r['pf']:.2f},Sh={oos_r['sharpe']:+.2f},L={oos_r['long_r']:+.3f}/S={oos_r['short_r']:+.3f}) ALL={all_r['total_r']:+.1f} DD={all_r['dd_r']}", flush=True)
                rec[book][f"c{cm}"] = {"IS": is_r, "OOS": oos_r, "ALL": all_r}
                if cm == 1.0:
                    rec[book]["corr"] = {k: round(calc_daily_corr(tr, rv), 4) for k, rv in refs.items()}
                    rec[book]["yearly"] = yearly(tr)
                    print("   corr", rec[book]["corr"], "year", rec[book]["yearly"], flush=True)
        audits.append(rec)

    # AO weak-asia quick cross check, small grid, both TF
    print("\n=== AO weak-asia fade cross ===", flush=True)
    ao_both = []
    for tf in ("M15", "M30"):
        for lo, hi in ((6, 16), (8, 18), (10, 22), (12, 24)):
            for sl, tp in ((1.4, 1.2), (1.8, 1.6), (2.0, 1.4)):
                name = f"AO_{lo}_{hi}_SL{sl}_TP{tp}_{tf}"
                stats = {}
                ok = True
                for book in ("MT5_" + tf, "DG_" + tf):
                    ts, o, h, l, c, sp, split, _ = books[book]
                    sig, sl_a, tp_a = family_ao(ts, o, h, l, c, sp, float(lo), float(hi), sl, tp)
                    hold = 10 if tf == "M15" else 5
                    tr = backtest_exact(ts, o, h, l, c, sp, sig, sl_a, tp_a, hold, eod_hr=12)
                    is_r, oos_r, all_r, tr = pack(tr, split)
                    stats[book] = {"IS": is_r, "OOS": oos_r, "ALL": all_r}
                    if not (is_r["exp_r"] > 0 and oos_r["exp_r"] > 0 and is_r["n"] >= 30 and oos_r["n"] >= 20):
                        ok = False
                if ok:
                    ao_both.append((name, stats))
                    m = stats["MT5_" + tf]
                    g = stats["DG_" + tf]
                    print(f"  PASS {name} MT5 {m['IS']['exp_r']:+.3f}/{m['OOS']['exp_r']:+.3f} DG {g['IS']['exp_r']:+.3f}/{g['OOS']['exp_r']:+.3f}", flush=True)
    print(f"AO dual {len(ao_both)}", flush=True)

    payload = {"exact": exact_out, "dual_pass_n": len(both), "dual_top": [
        {"name": n, "score": s, "stats": {k: v for k, v in st.items()}} for s, n, st, *_ in both[:12]
    ], "audits": audits, "ao_dual": [{"name": n, "stats": st} for n, st in ao_both]}
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, default=str)
    print("WROTE", OUT, flush=True)


if __name__ == "__main__":
    main()
