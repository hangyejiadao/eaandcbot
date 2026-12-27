# -*- coding: utf-8 -*-
"""
Round 19 (Cycle 4): 挖掘与 Cycle1 亚盘箱体突破 / Cycle2 M5 RSI 顺势回调 / Cycle3 M30 亚盘动量
机理不同的第四套黄金短线因子。

门槛与前几轮一致:
- 2026 MT5 与 DecodeGlobal 2022-2026 必须同时 IS>0 且 OOS>0
- IS N>=35, OOS N>=25
- 成本已含真实点差 + 0.70bps 佣金 + 0.25bps 滑点
- 再看与 C1/C2/C3 的日收益相关、1.5x/2.0x 成本、Top-5 剔除、分年稳定性
"""
import os
import sys
import json
from datetime import datetime, timezone
import numpy as np

SRC = os.path.dirname(os.path.abspath(__file__))
if SRC not in sys.path:
    sys.path.insert(0, SRC)

DATA_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\data\xauusd_mt5_2026"
OUT_DIR = r"d:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab\output\scalp_mining"

from mine_scalp_round1 import sma, rolling_std, compute_atr, compute_rsi, ema
from mine_scalp_round2 import get_hours_utc, get_dates_utc
from mine_scalp_round7 import compute_h1_atr_bps
from mine_scalp_round8 import build_asiabox_signals, backtest_exact, summarize_r
from mine_scalp_round10 import monte_carlo_dd
from mine_scalp_round14 import build_m5_rsi_scalp_signals
from mine_scalp_round15 import resample_to_m30
from mine_scalp_round16 import calc_daily_corr, build_v_asiamom, m1_audit_bar
from mine_scalp_round17 import eval_portfolio


def build_h1_sep_atr(ts, h, l, c):
    """上一根已收盘 H1 的 |EMA20-EMA50| / ATR14。无未来函数。"""
    hb = ts // 3600
    h1_h, h1_l, h1_c, h1_b = [], [], [], []
    cur = hb[0]
    bh, bl, bc = h[0], l[0], c[0]
    for i in range(1, len(c)):
        if hb[i] != cur:
            h1_b.append(cur)
            h1_h.append(bh)
            h1_l.append(bl)
            h1_c.append(bc)
            cur = hb[i]
            bh, bl, bc = h[i], l[i], c[i]
        else:
            bh = max(bh, h[i])
            bl = min(bl, l[i])
            bc = c[i]
    h1_c = np.array(h1_c, dtype=np.float64)
    h1_h = np.array(h1_h, dtype=np.float64)
    h1_l = np.array(h1_l, dtype=np.float64)
    ef = ema(h1_c, 20)
    es = ema(h1_c, 50)
    atr = compute_atr(h1_h, h1_l, h1_c, 14)
    sep_map = {}
    for b, a, f, s in zip(h1_b, atr, ef, es):
        if np.isfinite(a) and a > 1e-9 and np.isfinite(f) and np.isfinite(s):
            sep_map[int(b)] = float(abs(f - s) / a)
    out = np.full(len(c), np.nan)
    last = np.nan
    prev = hb[0]
    for i in range(len(c)):
        b = int(hb[i])
        if b != prev:
            if int(prev) in sep_map:
                last = sep_map[int(prev)]
            prev = b
        out[i] = last
    return out


def prior_day_hl(ts, h, l):
    dates = get_dates_utc(ts)
    n = len(h)
    pdh = np.full(n, np.nan)
    pdl = np.full(n, np.nan)
    cur = dates[0]
    dh, dl = h[0], l[0]
    last_h = last_l = np.nan
    for i in range(n):
        if dates[i] != cur:
            last_h, last_l = dh, dl
            cur = dates[i]
            dh, dl = h[i], l[i]
        else:
            if h[i] > dh:
                dh = h[i]
            if l[i] < dl:
                dl = l[i]
        pdh[i] = last_h
        pdl[i] = last_l
    return pdh, pdl


def spread_ok(sp, c):
    return sp <= np.maximum(0.65, 0.00025 * c)


def empty_sig(n):
    return np.zeros(n, dtype=np.int32), np.full(n, np.nan), np.full(n, np.nan)


def family_aa(ts, o, h, l, c, sp, flat_max, z_thr, sl_m, tp_m, h0, h1, mode="bb"):
    """H1 震荡区（EMA 间距小）里的 M15/M30 极值回归。与 Cycle2 的顺 H1 趋势相反。"""
    atr = compute_atr(h, l, c, 14)
    sep = build_h1_sep_atr(ts, h, l, c)
    hours = get_hours_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    flat = np.isfinite(sep) & (sep <= flat_max)
    wm = (hours >= h0) & (hours <= h1)
    if mode == "bb":
        ma = sma(c, 20)
        sd = rolling_std(c, 20)
        z = (c - ma) / np.maximum(sd, 1e-9)
        long_m = z <= -z_thr
        short_m = z >= z_thr
    else:
        rsi = compute_rsi(c, 7)
        long_m = rsi <= z_thr
        short_m = rsi >= (100.0 - z_thr)
    sig[(flat & wm & sp_ok & long_m & (c > o))] = 1
    sig[(flat & wm & sp_ok & short_m & (c < o))] = -1
    sl[:] = sl_m * atr
    tp[:] = tp_m * atr
    return sig, sl, tp


def family_ab(ts, o, h, l, c, sp, sl_m, tp_m, h0, h1):
    """前一交易日高低点拒绝。参考是已完成 UTC 日，不是滚动 16/24 根假突破。"""
    atr = compute_atr(h, l, c, 14)
    pdh, pdl = prior_day_hl(ts, h, l)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    cur = -1
    used_l = used_s = False
    for i in range(len(c)):
        if dates[i] != cur:
            cur = dates[i]
            used_l = used_s = False
        if used_l and used_s:
            continue
        hr = int(hours[i])
        if hr < h0 or hr > h1 or not sp_ok[i] or not np.isfinite(atr[i]) or atr[i] <= 0.1:
            continue
        if not np.isfinite(pdh[i]):
            continue
        buf = 0.12 * atr[i]
        if (not used_s) and h[i] >= pdh[i] - buf and c[i] < pdh[i] - 0.05 * atr[i] and c[i] < o[i]:
            sig[i] = -1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
            used_s = True
        elif (not used_l) and l[i] <= pdl[i] + buf and c[i] > pdl[i] + 0.05 * atr[i] and c[i] > o[i]:
            sig[i] = 1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
            used_l = True
    return sig, sl, tp


def family_ac(ts, o, h, l, c, sp, ib_end, ext_frac, entry_end, structural):
    """伦敦初段平衡区延伸失败后回到区间内。与亚盘箱体突破方向相反、参考时段不同。"""
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    cur = -1
    ib_h = ib_l = np.nan
    ext_h = ext_l = np.nan
    traded = False
    for i in range(len(c)):
        if dates[i] != cur:
            cur = int(dates[i])
            ib_h, ib_l = -1e18, 1e18
            ext_h, ext_l = -1e18, 1e18
            traded = False
        hr = int(hours[i])
        if 7 <= hr <= ib_end:
            ib_h = max(ib_h, h[i])
            ib_l = min(ib_l, l[i])
            continue
        if traded or hr <= ib_end or hr > entry_end or not sp_ok[i]:
            continue
        if not np.isfinite(atr[i]) or atr[i] <= 0.1 or ib_h < 0 or ib_h <= ib_l:
            continue
        ib_rng = ib_h - ib_l
        if ib_rng / c[i] * 1e4 < 12.0:
            continue
        ext_h = max(ext_h, h[i])
        ext_l = min(ext_l, l[i])
        mid = 0.5 * (ib_h + ib_l)
        if ext_h >= ib_h + ext_frac * ib_rng and c[i] < ib_h and c[i] < o[i]:
            sig[i] = -1
            if structural:
                sl[i] = min(2.8 * atr[i], max(0.9 * atr[i], ext_h - c[i] + 0.15 * atr[i]))
                tp[i] = min(3.0 * atr[i], max(0.8 * atr[i], c[i] - mid))
            else:
                sl[i] = 1.6 * atr[i]
                tp[i] = 1.5 * atr[i]
            traded = True
        elif ext_l <= ib_l - ext_frac * ib_rng and c[i] > ib_l and c[i] > o[i]:
            sig[i] = 1
            if structural:
                sl[i] = min(2.8 * atr[i], max(0.9 * atr[i], c[i] - ext_l + 0.15 * atr[i]))
                tp[i] = min(3.0 * atr[i], max(0.8 * atr[i], mid - c[i]))
            else:
                sl[i] = 1.6 * atr[i]
                tp[i] = 1.5 * atr[i]
            traded = True
    return sig, sl, tp


def family_ad(ts, o, h, l, c, v, sp, k_atr, wick, sl_m, tp_m, use_vol):
    """单根高潮长影线反转。不看 RSI，不看时段动量。"""
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    rng = np.maximum(h - l, 1e-9)
    upper = h - np.maximum(c, o)
    lower = np.minimum(c, o) - l
    vol_ok = np.ones(len(c), dtype=bool)
    if use_vol:
        vol_ma = sma(np.maximum(v, 0.0), 20)
        vol_ok = v >= 1.8 * np.maximum(vol_ma, 1e-9)
    wm = (hours >= 8) & (hours <= 17)
    climax = (rng >= k_atr * atr) & vol_ok & wm & sp_ok & np.isfinite(atr)
    sig[climax & (upper / rng >= wick) & (c < o)] = -1
    sig[climax & (lower / rng >= wick) & (c > o)] = 1
    sl[:] = sl_m * atr
    tp[:] = tp_m * atr
    return sig, sl, tp


def family_ae(ts, o, h, l, c, sp, sl_m, tp_m):
    """内包线假突破收回母棒。"""
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    n = len(c)
    for i in range(2, n):
        hr = int(hours[i])
        if hr < 8 or hr > 17 or not sp_ok[i] or not np.isfinite(atr[i]):
            continue
        mh, ml = h[i - 2], l[i - 2]
        if h[i - 1] > mh or l[i - 1] < ml:
            continue
        if h[i] > mh and c[i] < mh and c[i] < o[i]:
            sig[i] = -1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
        elif l[i] < ml and c[i] > ml and c[i] > o[i]:
            sig[i] = 1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
    return sig, sl, tp


def family_af(ts, o, h, l, c, sp, eff_min, move_atr, sl_m, tp_m):
    """高路径效率单边走势后的反向实体，趋势衰竭，而不是振荡器极值。"""
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    diff = np.abs(np.diff(c, prepend=c[0]))
    path = np.convolve(diff, np.ones(6), mode="full")[: len(c)]
    net = c - np.roll(c, 6)
    net[:6] = np.nan
    path[:6] = np.nan
    eff = np.abs(net) / np.maximum(path, 1e-9)
    wm = (hours >= 8) & (hours <= 17)
    ok = wm & sp_ok & np.isfinite(atr) & (atr > 0.1) & np.isfinite(eff)
    sig[ok & (eff >= eff_min) & (net >= move_atr * atr) & (c < o) & ((o - c) >= 0.30 * atr)] = -1
    sig[ok & (eff >= eff_min) & (net <= -move_atr * atr) & (c > o) & ((c - o) >= 0.30 * atr)] = 1
    sl[:] = sl_m * atr
    tp[:] = tp_m * atr
    return sig, sl, tp


def family_ag(ts, o, h, l, c, sp, step, sl_m, tp_m):
    """整数关口拒绝。$10 / $25。"""
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    cur = -1
    used_l = used_s = False
    for i in range(len(c)):
        if dates[i] != cur:
            cur = dates[i]
            used_l = used_s = False
        hr = int(hours[i])
        if hr < 8 or hr > 17 or not sp_ok[i] or not np.isfinite(atr[i]) or atr[i] <= 0.1:
            continue
        buf = max(0.8, 0.10 * atr[i])
        lvl_up = np.ceil((o[i] + 1e-9) / step) * step
        lvl_dn = np.floor((o[i] - 1e-9) / step) * step
        if (not used_s) and h[i] >= lvl_up and o[i] < lvl_up and c[i] <= lvl_up - buf and c[i] < o[i]:
            sig[i] = -1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
            used_s = True
        elif (not used_l) and l[i] <= lvl_dn and o[i] > lvl_dn and c[i] >= lvl_dn + buf and c[i] > o[i]:
            sig[i] = 1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
            used_l = True
    return sig, sl, tp


def family_ah(ts, o, h, l, c, sp, ext_frac, entry_end, structural):
    """欧盘早段(07-11)区间在美盘被刺穿后收回，做失败延伸。"""
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    cur = -1
    lon_h = lon_l = np.nan
    ext_h = ext_l = np.nan
    traded = False
    for i in range(len(c)):
        if dates[i] != cur:
            cur = int(dates[i])
            lon_h, lon_l = -1e18, 1e18
            ext_h, ext_l = -1e18, 1e18
            traded = False
        hr = int(hours[i])
        if 7 <= hr <= 11:
            lon_h = max(lon_h, h[i])
            lon_l = min(lon_l, l[i])
            continue
        if traded or hr < 13 or hr > entry_end or not sp_ok[i]:
            continue
        if not np.isfinite(atr[i]) or atr[i] <= 0.1 or lon_h < 0 or lon_h <= lon_l:
            continue
        rng = lon_h - lon_l
        if rng / c[i] * 1e4 < 18.0:
            continue
        ext_h = max(ext_h, h[i])
        ext_l = min(ext_l, l[i])
        mid = 0.5 * (lon_h + lon_l)
        if ext_h >= lon_h + ext_frac * rng and c[i] < lon_h and c[i] < o[i]:
            sig[i] = -1
            if structural:
                sl[i] = min(2.8 * atr[i], max(0.9 * atr[i], ext_h - c[i] + 0.15 * atr[i]))
                tp[i] = min(3.0 * atr[i], max(0.8 * atr[i], c[i] - mid))
            else:
                sl[i] = 1.7 * atr[i]
                tp[i] = 1.6 * atr[i]
            traded = True
        elif ext_l <= lon_l - ext_frac * rng and c[i] > lon_l and c[i] > o[i]:
            sig[i] = 1
            if structural:
                sl[i] = min(2.8 * atr[i], max(0.9 * atr[i], c[i] - ext_l + 0.15 * atr[i]))
                tp[i] = min(3.0 * atr[i], max(0.8 * atr[i], mid - c[i]))
            else:
                sl[i] = 1.7 * atr[i]
                tp[i] = 1.6 * atr[i]
            traded = True
    return sig, sl, tp


def family_ai(ts, o, h, l, c, sp, buf_atr, sl_m, tp_m):
    """07:00 起的会话 TWAP 穿越失败。用时间加权，避免经纪商 tick volume 不可比。"""
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    cur = -1
    acc = 0.0
    cnt = 0
    prev_c = np.nan
    prev_twap = np.nan
    for i in range(len(c)):
        if dates[i] != cur:
            cur = int(dates[i])
            acc = 0.0
            cnt = 0
            prev_c = np.nan
            prev_twap = np.nan
        hr = int(hours[i])
        typ = (h[i] + l[i] + c[i]) / 3.0
        if hr >= 7:
            acc += typ
            cnt += 1
        twap = acc / cnt if cnt else np.nan
        if cnt >= 4 and hr >= 9 and hr <= 16 and sp_ok[i] and np.isfinite(atr[i]) and np.isfinite(prev_twap):
            buf = buf_atr * atr[i]
            if prev_c < prev_twap and h[i] > twap and c[i] < twap - buf and c[i] < o[i]:
                sig[i] = -1
                sl[i] = sl_m * atr[i]
                tp[i] = tp_m * atr[i]
            elif prev_c > prev_twap and l[i] < twap and c[i] > twap + buf and c[i] > o[i]:
                sig[i] = 1
                sl[i] = sl_m * atr[i]
                tp[i] = tp_m * atr[i]
        prev_c = c[i]
        prev_twap = twap
    return sig, sl, tp


def family_ao(ts, o, h, l, c, sp, lo_bps, hi_bps, sl_m, tp_m, eod_unused=12):
    """
    亚盘方向很弱（不够 Cycle3 的 25bps 延续门槛）时，在 07:xx 收盘反向做回归日开。
    与 Cycle3 互斥：|AsiaRet| 落在 [lo, hi] 且 hi < 25。
    """
    atr = compute_atr(h, l, c, 14)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    cur = -1
    day_o = np.nan
    asia_c = np.nan
    traded = False
    for i in range(len(c)):
        if dates[i] != cur:
            cur = int(dates[i])
            day_o = o[i]
            asia_c = np.nan
            traded = False
        hr = int(hours[i])
        if 0 <= hr <= 6:
            asia_c = c[i]
            continue
        if traded or hr != 7 or not sp_ok[i] or not np.isfinite(asia_c) or not (day_o > 0) or not np.isfinite(atr[i]):
            continue
        ret_bps = (asia_c - day_o) / day_o * 1e4
        if lo_bps <= ret_bps <= hi_bps:
            sig[i] = -1
            sl[i] = sl_m * atr[i]
            dist = c[i] - day_o
            tp[i] = min(2.2 * atr[i], max(0.7 * atr[i], dist if dist > 0 else tp_m * atr[i]))
            traded = True
        elif -hi_bps <= ret_bps <= -lo_bps:
            sig[i] = 1
            sl[i] = sl_m * atr[i]
            dist = day_o - c[i]
            tp[i] = min(2.2 * atr[i], max(0.7 * atr[i], dist if dist > 0 else tp_m * atr[i]))
            traded = True
    return sig, sl, tp


def family_an(ts, o, h, l, c, sp, comp_max_atr, sl_m, tp_m):
    """欧盘早段压缩，美盘 13-15 突破该早段区间则顺突破。只留少量对照，避免和已失败的 Y4 混在一起。"""
    atr = compute_atr(h, l, c, 14)
    h1_bps = compute_h1_atr_bps(ts, h, l, c, 14)
    hours = get_hours_utc(ts)
    dates = get_dates_utc(ts)
    sig, sl, tp = empty_sig(len(c))
    sp_ok = spread_ok(sp, c)
    cur = -1
    lon_h = lon_l = np.nan
    traded = False
    for i in range(len(c)):
        if dates[i] != cur:
            cur = int(dates[i])
            lon_h, lon_l = -1e18, 1e18
            traded = False
        hr = int(hours[i])
        if 7 <= hr <= 11:
            lon_h = max(lon_h, h[i])
            lon_l = min(lon_l, l[i])
            continue
        if traded or hr < 13 or hr > 15 or not sp_ok[i] or not np.isfinite(atr[i]) or not np.isfinite(h1_bps[i]):
            continue
        if h1_bps[i] < 22.0 or lon_h < 0 or lon_h <= lon_l:
            continue
        rng = lon_h - lon_l
        if rng > comp_max_atr * atr[i] or rng / c[i] * 1e4 < 8.0:
            continue
        if c[i] > lon_h and c[i] > o[i]:
            sig[i] = 1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
            traded = True
        elif c[i] < lon_l and c[i] < o[i]:
            sig[i] = -1
            sl[i] = sl_m * atr[i]
            tp[i] = tp_m * atr[i]
            traded = True
    return sig, sl, tp


def specs():
    out = []
    for flat in (0.35, 0.55, 0.80):
        for z in (1.6, 2.0):
            for sl, tp in ((1.8, 1.1), (2.2, 1.3)):
                for h0, h1, w in ((8, 16, "0816"), (9, 15, "0915")):
                    out.append((f"AA_FlatBB_F{flat}_Z{z}_SL{sl}_TP{tp}_W{w}", "aa", dict(flat_max=flat, z_thr=z, sl_m=sl, tp_m=tp, h0=h0, h1=h1, mode="bb"), 8, 20))
    for flat in (0.45, 0.70):
        for rsi_os in (28.0, 34.0):
            for sl, tp in ((2.0, 1.2), (2.4, 1.4)):
                out.append((f"AA_FlatRSI_F{flat}_O{int(rsi_os)}_SL{sl}_TP{tp}", "aa", dict(flat_max=flat, z_thr=rsi_os, sl_m=sl, tp_m=tp, h0=8, h1=16, mode="rsi"), 8, 20))
    for sl, tp in ((1.4, 1.6), (1.8, 2.2), (1.6, 1.2)):
        for h0, h1, w in ((8, 16, "0816"), (9, 17, "0917")):
            out.append((f"AB_PDHL_SL{sl}_TP{tp}_W{w}", "ab", dict(sl_m=sl, tp_m=tp, h0=h0, h1=h1), 10, 20))
    for ib_end in (7, 8):
        for ext in (0.25, 0.50):
            for entry_end in (12, 14):
                for structural in (False, True):
                    tag = "STR" if structural else "ATR"
                    out.append((f"AC_IBFail_E{ib_end}_X{ext}_U{entry_end}_{tag}", "ac", dict(ib_end=ib_end, ext_frac=ext, entry_end=entry_end, structural=structural), 12, 16))
    for k in (1.7, 2.2):
        for wick in (0.40, 0.50):
            for sl, tp in ((1.5, 1.2), (1.8, 1.5)):
                out.append((f"AD_Climax_K{k}_W{wick}_SL{sl}_TP{tp}", "ad", dict(k_atr=k, wick=wick, sl_m=sl, tp_m=tp, use_vol=False), 6, -1))
                out.append((f"AD_ClimaxVol_K{k}_W{wick}_SL{sl}_TP{tp}", "ad", dict(k_atr=k, wick=wick, sl_m=sl, tp_m=tp, use_vol=True), 6, -1))
    for sl, tp in ((1.4, 1.3), (1.8, 1.6)):
        out.append((f"AE_InsideFail_SL{sl}_TP{tp}", "ae", dict(sl_m=sl, tp_m=tp), 6, -1))
    for eff in (0.68, 0.78):
        for move in (1.4, 1.8):
            for sl, tp in ((1.5, 1.2), (1.8, 1.5)):
                out.append((f"AF_PathExh_E{eff}_M{move}_SL{sl}_TP{tp}", "af", dict(eff_min=eff, move_atr=move, sl_m=sl, tp_m=tp), 6, 20))
    for step in (10.0, 25.0):
        for sl, tp in ((1.4, 1.4), (1.8, 1.8)):
            out.append((f"AG_Round{int(step)}_SL{sl}_TP{tp}", "ag", dict(step=step, sl_m=sl, tp_m=tp), 8, 20))
    for ext in (0.20, 0.40):
        for entry_end in (15, 16):
            for structural in (False, True):
                tag = "STR" if structural else "ATR"
                out.append((f"AH_LonNYFail_X{ext}_U{entry_end}_{tag}", "ah", dict(ext_frac=ext, entry_end=entry_end, structural=structural), 8, 18))
    for buf in (0.05, 0.15):
        for sl, tp in ((1.5, 1.2), (1.8, 1.5)):
            out.append((f"AI_TwapFail_B{buf}_SL{sl}_TP{tp}", "ai", dict(buf_atr=buf, sl_m=sl, tp_m=tp), 6, 18))
    for lo, hi in ((6.0, 16.0), (8.0, 18.0), (10.0, 22.0)):
        for sl, tp in ((1.4, 1.2), (1.8, 1.6), (2.0, 1.4)):
            out.append((f"AO_WeakAsiaFade_{int(lo)}_{int(hi)}_SL{sl}_TP{tp}", "ao", dict(lo_bps=lo, hi_bps=hi, sl_m=sl, tp_m=tp), 10, 12))
    for comp in (0.80, 1.10):
        for sl, tp in ((1.5, 2.0), (1.8, 2.2)):
            out.append((f"AN_QuietLonNY_C{comp}_SL{sl}_TP{tp}", "an", dict(comp_max_atr=comp, sl_m=sl, tp_m=tp), 8, 17))
    return out


def realize(kind, kw, ts, o, h, l, c, v, sp):
    if kind == "aa":
        return family_aa(ts, o, h, l, c, sp, **kw)
    if kind == "ab":
        return family_ab(ts, o, h, l, c, sp, **kw)
    if kind == "ac":
        return family_ac(ts, o, h, l, c, sp, **kw)
    if kind == "ad":
        return family_ad(ts, o, h, l, c, v, sp, **kw)
    if kind == "ae":
        return family_ae(ts, o, h, l, c, sp, **kw)
    if kind == "af":
        return family_af(ts, o, h, l, c, sp, **kw)
    if kind == "ag":
        return family_ag(ts, o, h, l, c, sp, **kw)
    if kind == "ah":
        return family_ah(ts, o, h, l, c, sp, **kw)
    if kind == "ai":
        return family_ai(ts, o, h, l, c, sp, **kw)
    if kind == "ao":
        return family_ao(ts, o, h, l, c, sp, **kw)
    if kind == "an":
        return family_an(ts, o, h, l, c, sp, **kw)
    raise KeyError(kind)


def hold_for(tf, mh):
    return mh if tf == "M15" else max(3, mh // 2)


def scan_one(name, tf, ts, o, h, l, c, v, sp, split_ts, catalog):
    print(f"\n=== Scan {name} {tf} bars={len(c)} specs={len(catalog)} ===", flush=True)
    passed = {}
    near = []
    for i, (sname, kind, kw, mh, eod) in enumerate(catalog, 1):
        sig, sl, tp = realize(kind, kw, ts, o, h, l, c, v, sp)
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl, tp, hold_for(tf, mh), eod_hr=eod)
        is_t = [t for t in tr if t[0] < split_ts]
        oos_t = [t for t in tr if t[0] >= split_ts]
        is_r = summarize_r(is_t)
        oos_r = summarize_r(oos_t)
        key = f"{sname}_{tf}"
        rec = {"strategy": key, "IS": is_r, "OOS": oos_r, "n_all": len(tr)}
        ok = is_r["exp_r"] > 0 and oos_r["exp_r"] > 0 and is_r["n"] >= 35 and oos_r["n"] >= 25
        if ok:
            passed[key] = rec
        elif is_r["n"] >= 25 and oos_r["n"] >= 15 and (is_r["exp_r"] > 0 or oos_r["exp_r"] > 0):
            near.append(rec)
        if i % 40 == 0:
            print(f"  ... {i}/{len(catalog)} passed={len(passed)}", flush=True)
    print(f"  PASSED {len(passed)} / {len(catalog)}", flush=True)
    for key, r in sorted(passed.items(), key=lambda kv: min(kv[1]["IS"]["sharpe"], kv[1]["OOS"]["sharpe"]), reverse=True)[:12]:
        a, b = r["IS"], r["OOS"]
        print(f"  {key:58s} IS(N={a['n']:4d},E={a['exp_r']:+.3f},Sh={a['sharpe']:+5.2f},L={a['long_r']:+.3f}/S={a['short_r']:+.3f}) OOS(N={b['n']:4d},E={b['exp_r']:+.3f},PF={b['pf']:.2f},Sh={b['sharpe']:+5.2f})", flush=True)
    return passed, near


def yearly(tr):
    buckets = {}
    for t in tr:
        y = datetime.fromtimestamp(t[0], tz=timezone.utc).year
        buckets.setdefault(y, []).append(t[3])
    return {str(y): {"n": len(v), "e": round(float(np.mean(v)), 4), "tot": round(float(np.sum(v)), 2)} for y, v in sorted(buckets.items())}


def deep(label, ts, o, h, l, c, v, sp, kind, kw, mh, eod, tf, split_ts, refs, m1_path=None):
    sig, sl, tp = realize(kind, kw, ts, o, h, l, c, v, sp)
    hold = hold_for(tf, mh)
    out = {"label": label}
    trades_1x = None
    for cm in (1.0, 1.5, 2.0):
        tr = backtest_exact(ts, o, h, l, c, sp, sig, sl, tp, hold, eod_hr=eod, cost_mult=cm)
        is_t = [t for t in tr if t[0] < split_ts]
        oos_t = [t for t in tr if t[0] >= split_ts]
        s_is, s_oos, s_all = summarize_r(is_t), summarize_r(oos_t), summarize_r(tr)
        print(f"  Cost {cm:.1f}x | IS(N={s_is['n']},PF={s_is['pf']},E={s_is['exp_r']:+.4f},Sh={s_is['sharpe']:+.2f},L={s_is['long_r']:+.3f}/S={s_is['short_r']:+.3f}) | OOS(N={s_oos['n']},PF={s_oos['pf']},E={s_oos['exp_r']:+.4f},WR={s_oos['wr']}%,Sh={s_oos['sharpe']:+.2f},DD={s_oos['dd_r']},L={s_oos['long_r']:+.3f}/S={s_oos['short_r']:+.3f}) | ALL(Tot={s_all['total_r']:+.2f},PF={s_all['pf']},DD={s_all['dd_r']})", flush=True)
        out[f"cost_{cm:.1f}x"] = {"IS": s_is, "OOS": s_oos, "ALL": s_all}
        if cm == 1.0:
            trades_1x = tr
            out["corr"] = {k: round(calc_daily_corr(tr, rv), 4) for k, rv in refs.items() if rv}
            print("    Corr " + " | ".join(f"{k}={v:+.3f}" for k, v in out["corr"].items()), flush=True)
            if len(is_t) > 10 and len(oos_t) > 10:
                out["top5_removed"] = {
                    "IS": round(float(np.mean(sorted(t[3] for t in is_t)[:-5])), 4),
                    "OOS": round(float(np.mean(sorted(t[3] for t in oos_t)[:-5])), 4),
                }
                print(f"    Top5 removed IS={out['top5_removed']['IS']:+.4f} OOS={out['top5_removed']['OOS']:+.4f}", flush=True)
            out["yearly"] = yearly(tr)
            print("    Year " + " | ".join(f"{y}:N={w['n']},E={w['e']:+.3f},Tot={w['tot']:+.1f}" for y, w in out["yearly"].items()), flush=True)
            if len(tr) >= 20:
                mc = monte_carlo_dd(np.array([t[3] for t in tr], dtype=np.float64))
                out["monte_carlo"] = mc
                print(f"    MC DD median={mc['mc_dd_median']} p95={mc['mc_dd_p95']} p99={mc['mc_dd_p99']}", flush=True)
            if m1_path and os.path.exists(m1_path):
                bar_min = 15 if tf == "M15" else 30
                paired = m1_audit_bar(m1_path, tr, hold * bar_min * 60, eod_hr=eod, bar_min=bar_min)
                if paired:
                    out["m1"] = {
                        "n": len(paired),
                        "bar_e": round(float(np.mean([p[0] for p in paired])), 4),
                        "m1_e": round(float(np.mean([p[1] for p in paired])), 4),
                        "agree": sum(1 for p in paired if p[2] == p[3]),
                    }
                    print(f"    M1 n={out['m1']['n']} barE={out['m1']['bar_e']:+.4f} m1E={out['m1']['m1_e']:+.4f} agree={out['m1']['agree']}/{out['m1']['n']}", flush=True)
    return out, trades_1x


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    catalog = specs()
    print(f"catalog={len(catalog)}", flush=True)
    d15 = np.load(os.path.join(DATA_DIR, "XAUUSD_M15_UTC.npz"))
    ddg = np.load(os.path.join(DATA_DIR, "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.npz"))
    d5 = np.load(os.path.join(DATA_DIR, "XAUUSD_M5_UTC.npz"))
    split_26 = int(datetime(2026, 8, 1, tzinfo=timezone.utc).timestamp())
    split_dg = int(datetime(2025, 7, 1, tzinfo=timezone.utc).timestamp())

    print("building reference engines...", flush=True)
    sig_c1, sl_c1, tp_c1 = build_asiabox_signals(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.2)
    tr_c1_26 = backtest_exact(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["sp"], sig_c1, sl_c1, tp_c1, 48, eod_hr=21)
    sig_c1d, sl_c1d, tp_c1d = build_asiabox_signals(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], box_end=5, entry_end=15, min_rng_bps=18.0, max_rng_bps=220.0, min_h1_atr_bps=28.0, sl_box=0.65, tp_box=1.2)
    tr_c1_dg = backtest_exact(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["sp"], sig_c1d, sl_c1d, tp_c1d, 48, eod_hr=21)
    sig_c2, atr_c2 = build_m5_rsi_scalp_signals(d5["ts_utc"], d5["h"], d5["l"], d5["c"], d5["sp"])
    tr_c2_26 = backtest_exact(d5["ts_utc"], d5["o"], d5["h"], d5["l"], d5["c"], d5["sp"], sig_c2, 2.5 * atr_c2, 1.5 * atr_c2, 6)

    ts30, o30, h30, l30, c30, v30, sp30 = resample_to_m30(d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"])
    td, od, hd, ld, cd, vd, spd = resample_to_m30(ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"])
    s3, sl3, tp3 = build_v_asiamom(ts30, o30, h30, l30, c30, sp30, 25.0, 28.0, 2.0, 2.5)
    tr_c3_26 = backtest_exact(ts30, o30, h30, l30, c30, sp30, s3, sl3, tp3, 24, eod_hr=16)
    s3d, sl3d, tp3d = build_v_asiamom(td, od, hd, ld, cd, spd, 25.0, 28.0, 2.0, 2.5)
    tr_c3_dg = backtest_exact(td, od, hd, ld, cd, spd, s3d, sl3d, tp3d, 24, eod_hr=16)
    print(f"refs C1_26={len(tr_c1_26)} C1_DG={len(tr_c1_dg)} C2_26={len(tr_c2_26)} C3_26={len(tr_c3_26)} C3_DG={len(tr_c3_dg)}", flush=True)
    print(f"M30 bars MT5={len(c30)} DG={len(cd)}", flush=True)

    datasets = {
        "MT5_M15": (d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"], split_26, "M15"),
        "MT5_M30": (ts30, o30, h30, l30, c30, v30, sp30, split_26, "M30"),
        "DG_M15": (ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"], split_dg, "M15"),
        "DG_M30": (td, od, hd, ld, cd, vd, spd, split_dg, "M30"),
    }
    passed = {}
    near = {}
    for label, pack in datasets.items():
        ts, o, h, l, c, v, sp, split_ts, tf = pack
        passed[label], near[label] = scan_one(label, tf, ts, o, h, l, c, v, sp, split_ts, catalog)

    inter = {}
    for tf in ("M15", "M30"):
        a = set(passed[f"MT5_{tf}"])
        b = set(passed[f"DG_{tf}"])
        both = sorted(a & b)
        print(f"\nINTERSECTION {tf}: {len(both)}", flush=True)
        for key in both:
            mt = passed[f"MT5_{tf}"][key]
            dg = passed[f"DG_{tf}"][key]
            score = min(mt["IS"]["sharpe"], mt["OOS"]["sharpe"], dg["IS"]["sharpe"], dg["OOS"]["sharpe"])
            inter[key] = {"score": score, "MT5": mt, "DG": dg}
            print(f"  {key:58s} score={score:+.2f} MT5_OOS={mt['OOS']['exp_r']:+.3f} DG_OOS={dg['OOS']['exp_r']:+.3f}", flush=True)

    ranked = sorted(inter.items(), key=lambda kv: kv[1]["score"], reverse=True)
    lookup = {s[0] + "_M15": s for s in catalog}
    lookup.update({s[0] + "_M30": s for s in catalog})
    audits = {}
    portfolio = {}
    m1_path = os.path.join(DATA_DIR, "XAUUSD_M1_UTC.npz")
    for key, info in ranked[:8]:
        sname, kind, kw, mh, eod = lookup[key]
        tf = "M30" if key.endswith("_M30") else "M15"
        print(f"\n================ DEEP {key} ================", flush=True)
        if tf == "M15":
            audits[key + "_MT5"], tr_mt = deep(key + " MT5", d15["ts_utc"], d15["o"], d15["h"], d15["l"], d15["c"], d15["v"], d15["sp"], kind, kw, mh, eod, tf, split_26, {"C1": tr_c1_26, "C2": tr_c2_26, "C3": tr_c3_26}, m1_path)
            audits[key + "_DG"], tr_dg = deep(key + " DG", ddg["ts_utc"], ddg["o"], ddg["h"], ddg["l"], ddg["c"], ddg["v"], ddg["sp"], kind, kw, mh, eod, tf, split_dg, {"C1": tr_c1_dg, "C3": tr_c3_dg}, None)
        else:
            audits[key + "_MT5"], tr_mt = deep(key + " MT5", ts30, o30, h30, l30, c30, v30, sp30, kind, kw, mh, eod, tf, split_26, {"C1": tr_c1_26, "C2": tr_c2_26, "C3": tr_c3_26}, m1_path)
            audits[key + "_DG"], tr_dg = deep(key + " DG", td, od, hd, ld, cd, vd, spd, kind, kw, mh, eod, tf, split_dg, {"C1": tr_c1_dg, "C3": tr_c3_dg}, None)
        portfolio[key] = {
            "mt5_c123": eval_portfolio("c123", tr_c1_26, tr_c2_26, tr_c3_26, split_26),
            "mt5_c1234": eval_portfolio("c1234", tr_c1_26, tr_c2_26, tr_c3_26 + tr_mt, split_26),
            "dg_c13": eval_portfolio("c13", tr_c1_dg, tr_c3_dg, [], split_dg),
            "dg_c134": eval_portfolio("c134", tr_c1_dg, tr_c3_dg, tr_dg, split_dg),
        }

    # near-miss families: pass one book, positive but short on the other
    family_near = {}
    for label, rows in near.items():
        family_near[label] = sorted(rows, key=lambda r: r["OOS"]["exp_r"], reverse=True)[:8]

    compact_passed = {}
    for label, rows in passed.items():
        compact_passed[label] = []
        for key, r in sorted(rows.items(), key=lambda kv: min(kv[1]['IS']['sharpe'], kv[1]['OOS']['sharpe']), reverse=True):
            compact_passed[label].append({'strategy': key, 'IS': r['IS'], 'OOS': r['OOS'], 'n_all': r['n_all']})
    payload = {
        "catalog": len(catalog),
        "passed_counts": {k: len(v) for k, v in passed.items()},
        "passed": compact_passed,
        "intersection": {k: {"score": v["score"], "MT5": v["MT5"], "DG": v["DG"]} for k, v in ranked},
        "audits": audits,
        "portfolio": portfolio,
        "near_top": family_near,
    }
    out_path = os.path.join(OUT_DIR, "round19_cycle4.json")
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, default=str)
    print(f"\nWROTE {out_path}", flush=True)
    print(f"INTERSECTION_N={len(ranked)}", flush=True)


if __name__ == "__main__":
    main()
