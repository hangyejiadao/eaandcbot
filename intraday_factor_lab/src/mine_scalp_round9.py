# -*- coding: utf-8 -*-
"""
Round 9:
1) 深度检验备选短线通道追踪因子 (H_Donch_Trail) 与多周期趋势回调突破因子 (2x 成本 + Top-5 剔除 + M1 逐分钟复核)
2) 亚盘箱体突破 (AsiaBox) 在 DG 4年 M15 (2022-2026) 上对 H1 ATR 门控与参数高原的系统检验
3) 跨经纪商对齐验证: 使用真实 cTrader XAUUSD M15 行情复核信号一致性与净收益
"""
import os
import json
from datetime import datetime, timezone
import numpy as np

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
STEPS_BASE = r"C:\Users\liaohang\.gemini\antigravity\brain\464414aa-4b68-48c1-9f06-e468c9a8bc1b\.system_generated\steps"

from mine_scalp_round1 import ema, sma, rolling_max, rolling_min, compute_atr
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round4 import summarize_trades, build_h1_trend
from mine_scalp_round5 import backtest_trailing_or_wide
from mine_scalp_round7 import compute_h1_atr_bps
from mine_scalp_round8 import build_asiabox_signals, backtest_exact, backtest_with_m1_resolution, summarize_r, audit_strategy


def test_donch_trail_audit():
    d = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    ts, o, h, l, c, v, sp = d["ts_utc"], d["o"], d["h"], d["l"], d["c"], d["v"], d["sp"]
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    hours = get_hours_utc(ts)
    atr14 = compute_atr(h, l, c, 14)
    h1_dir = build_h1_trend(ts, c, 20, 50)
    h1_atr_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    sp_ok = sp <= np.maximum(0.65, 0.00025 * c)

    print("=== Donchian Trailing Breakout Plateau (MT5 M15 2026) ===")
    for look in (30, 40, 48):
        hh = np.roll(rolling_max(h, look), 1); ll = np.roll(rolling_min(l, look), 1)
        c_p = np.roll(c, 1)
        for min_h1_bps in (0.0, 20.0, 25.0):
            sig = np.zeros(len(c), dtype=np.int32)
            sig[(c > hh) & (c_p <= hh) & (h1_dir > 0) & (h1_atr_bps >= min_h1_bps) & ((hours >= 7) & (hours <= 16)) & sp_ok] = 1
            sig[(c < ll) & (c_p >= ll) & (h1_dir < 0) & (h1_atr_bps >= min_h1_bps) & ((hours >= 7) & (hours <= 16)) & sp_ok] = -1
            res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, 2.0 * atr14, 10.0 * atr14, 48, split_26, trail_start_r=1.5, trail_dist_r=1.2)
            tr = res.pop("trades")
            s_is, s_oos = res["IS"], res["OOS"]
            ok = "OK" if (s_is["exp_r"] > 0 and s_oos["exp_r"] > 0) else "  "
            print(f"  [{ok}] L={look} H1A>={int(min_h1_bps):2d} | IS(N={s_is['n']:3d},PF={s_is['pf']:.2f},E={s_is['exp_r']:+.3f}R,Sh={s_is['sharpe']:+.2f}) | OOS(N={s_oos['n']:3d},PF={s_oos['pf']:.2f},E={s_oos['exp_r']:+.3f}R,Sh={s_oos['sharpe']:+.2f},L={s_oos['long_r']:+.3f}/S={s_oos['short_r']:+.3f})")

    # Top-5 removal & 2x cost on L=40 H1A>=25
    hh = np.roll(rolling_max(h, 40), 1); ll = np.roll(rolling_min(l, 40), 1)
    c_p = np.roll(c, 1)
    sig = np.zeros(len(c), dtype=np.int32)
    sig[(c > hh) & (c_p <= hh) & (h1_dir > 0) & (h1_atr_bps >= 25.0) & ((hours >= 7) & (hours <= 16)) & sp_ok] = 1
    sig[(c < ll) & (c_p >= ll) & (h1_dir < 0) & (h1_atr_bps >= 25.0) & ((hours >= 7) & (hours <= 16)) & sp_ok] = -1
    for cm in (1.0, 2.0):
        res = backtest_trailing_or_wide(ts, o, h, l, c, sp, sig, 2.0 * atr14, 10.0 * atr14, 48, split_26, trail_start_r=1.5, trail_dist_r=1.2, cost_mult=cm)
        tr = res["trades"]
        oos_rs = sorted([t[2] for t in tr if t[0] >= split_26])
        is_rs = sorted([t[2] for t in tr if t[0] < split_26])
        print(f"  Donch40_H1A25 Cost {cm:.1f}x: IS={res['IS']['exp_r']:+.3f}R | OOS={res['OOS']['exp_r']:+.3f}R | Top5_Rem IS={np.mean(is_rs[:-5]):+.3f}R OOS={np.mean(oos_rs[:-5]):+.3f}R")


def test_asiabox_4yr_grid():
    ddg = np.load(os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"))
    tsg, og, hg, lg, cg, vg, spg = ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"]
    split_dg = int(datetime(2025, 7, 1, tzinfo=timezone.utc).timestamp())

    print("\n=== AsiaBox 4-Year (2022-2026) DG M15 H1_ATR_VolGate Plateau ===")
    for box_end in (5, 6):
        for min_h1 in (20.0, 24.0, 26.0, 28.0):
            for sl_b, tp_b in [(0.6, 1.1), (0.7, 1.2), (0.8, 1.3)]:
                sig, sl_a, tp_a = build_asiabox_signals(tsg, og, hg, lg, cg, spg, box_end=box_end, min_rng_bps=18.0, min_h1_atr_bps=min_h1, sl_box=sl_b, tp_box=tp_b)
                tr = backtest_exact(tsg, og, hg, lg, cg, spg, sig, sl_a, tp_a, 56, eod_hr=16)
                s_is = summarize_r([t for t in tr if t[0] < split_dg])
                s_oos = summarize_r([t for t in tr if t[0] >= split_dg])
                s_all = summarize_r(tr)
                ok = "OK" if (s_is["exp_r"] > 0 and s_oos["exp_r"] > 0) else "  "
                yrs = {}
                for t in tr:
                    y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
                    yrs.setdefault(y, []).append(t[3])
                pos_yrs = sum(1 for v in yrs.values() if np.mean(v) > 0)
                print(f"  [{ok}] B{box_end} H1A>={int(min_h1)} SL={sl_b} TP={tp_b} | IS(N={s_is['n']:3d},E={s_is['exp_r']:+.3f}R) | OOS(N={s_oos['n']:3d},PF={s_oos['pf']:.2f},E={s_oos['exp_r']:+.3f}R,Sh={s_oos['sharpe']:+.2f}) | ALL={s_all['total_r']:+.1f}R | PosYrs={pos_yrs}/{len(yrs)}")


def test_ctrader_cross_broker():
    """在 cTrader XAUUSD 真实历史 K 线上运行相同的 AsiaBox 信号，验证跨经纪商一致性。"""
    seen = {}
    for sid in [75, 90, 96]:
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
    sp = np.full_like(c, 0.14)  # cTrader live XAUUSD spread ~$0.12-$0.16

    # Also load MT5 M15 on exact same timestamps to compare!
    d_mt5 = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    sig_ct, sl_ct, tp_ct = build_asiabox_signals(ts, o, h, l, c, sp, box_end=5, min_rng_bps=18.0, min_h1_atr_bps=20.0, sl_box=0.7, tp_box=1.2)
    tr_ct = backtest_exact(ts, o, h, l, c, sp, sig_ct, sl_ct, tp_ct, 56, eod_hr=16)

    sig_m, sl_m, tp_m = build_asiabox_signals(d_mt5["ts_utc"], d_mt5["o"], d_mt5["h"], d_mt5["l"], d_mt5["c"], d_mt5["sp"], box_end=5, min_rng_bps=18.0, min_h1_atr_bps=20.0, sl_box=0.7, tp_box=1.2)
    tr_m = backtest_exact(d_mt5["ts_utc"], d_mt5["o"], d_mt5["h"], d_mt5["l"], d_mt5["c"], d_mt5["sp"], sig_m, sl_m, tp_m, 56, eod_hr=16)

    # Match trades by entry date
    ct_by_day = {datetime.fromtimestamp(t[0], tz=timezone.utc).date(): t for t in tr_ct}
    m_by_day = {datetime.fromtimestamp(t[0], tz=timezone.utc).date(): t for t in tr_m}
    common_days = sorted(set(ct_by_day.keys()) & set(m_by_day.keys()))
    dir_agree = sum(1 for d_k in common_days if ct_by_day[d_k][2] == m_by_day[d_k][2])
    ct_sub = [ct_by_day[d_k] for d_k in common_days]
    m_sub = [m_by_day[d_k] for d_k in common_days]
    print(f"\n=== Cross-Broker Verification (cTrader XAUUSD vs MT5 XAUUSD, M15) ===")
    print(f"  cTrader bars={len(ts)}, common_trade_days={len(common_days)}, direction_agreement={dir_agree}/{len(common_days)}")
    if common_days:
        print(f"  cTrader on common days: N={len(ct_sub)}, E={np.mean([t[3] for t in ct_sub]):+.3f}R, WR={np.mean([t[3]>0 for t in ct_sub])*100:.1f}%")
        print(f"  MT5     on common days: N={len(m_sub)}, E={np.mean([t[3] for t in m_sub]):+.3f}R, WR={np.mean([t[3]>0 for t in m_sub])*100:.1f}%")


if __name__ == "__main__":
    test_donch_trail_audit()
    test_asiabox_4yr_grid()
    test_ctrader_cross_broker()
