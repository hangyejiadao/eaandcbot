# -*- coding: utf-8 -*-
"""
指标分析 —— 单品种 × 四周期(M30/H1/H4/D1)的 EA 指标矩阵完整版。

对齐老 .NET MarketAnalysis 的 EA 指标矩阵口径:8 个指标逐周期给方向
判定(bullish/bearish/neutral)与关键数值,再按周期做共振汇总
(多/空票数、净票、综合方向与强度)。与批次①的简化版
factors.indicator_cell(MA/MACD/RSI/ROC 四组投票)是两套东西,
本模块不复用也不改动它。

8 个指标:
  - MACD 零轴:DIF 在零轴上/下
  - MACD 关系:DIF 与 DEA 的上下关系
  - 均线关系:EMA12 与 EMA26 的上下关系(与 MACD 快慢线同口径)
  - 均线排列:EMA20/50/100 多头/空头排列或纠缠
  - RSI(14):数值 + 分区(超买/超卖按反转口径投票,中区按动量口径)
  - K 线形态:最近一根已收盘 K 线的吞没/锤子/射击之星/十字星/普通阳阴
  - Wilder ADX(14):ADX 数值 + 趋势强度,方向由 +DI/-DI 决定;
    ADX 与 DI 的平滑严格按 Wilder 口径(首值取和、其后递减平滑),
    不用简单均值冒充
  - 经典枢轴点:口径见 pivot_points 的注释

只用已收盘 K 线计算;网关不可用/数据不足时返回带 error 的响应,
不抛异常(同 gold_dashboard 的降级口径)。服务端 30 秒短缓存,
只缓存成功响应。
"""

from __future__ import annotations

import threading
import time

from ..domain import indicators as ind

TIMEFRAMES = ["M30", "H1", "H4", "D1"]
BARS_PER_TIMEFRAME = 300   # 够 EMA100 播种 + ADX 两段 Wilder 平滑预热
MIN_BARS = 60              # 少于此数该周期整格不出(前端显示 —)
CACHE_LIFETIME_SECONDS = 30

_cache: dict[str, tuple[float, dict]] = {}
_cache_lock = threading.Lock()


def clear_cache() -> None:
    with _cache_lock:
        _cache.clear()


# ---------------- Wilder ADX ----------------

def wilder_adx(bars: list[dict], period: int = 14):
    """Wilder ADX / +DI / -DI,返回三个等长列表,数据不足处为 None。

    Wilder 平滑口径(同 MT5 iADX):
      TR/+DM/-DM 先逐根算;平滑首值 = 前 period 根之和,之后
      S = S - S/period + 当根值;DI = 100 * 平滑DM / 平滑TR;
      DX = 100 * |+DI - -DI| / (+DI + -DI);
      ADX 首值 = 前 period 个 DX 的简单平均,之后
      ADX = (ADX*(period-1) + DX) / period 递推。
    """
    n = len(bars)
    adx_out: list[float | None] = [None] * n
    pdi_out: list[float | None] = [None] * n
    mdi_out: list[float | None] = [None] * n
    if period <= 0 or n <= period:
        return adx_out, pdi_out, mdi_out

    trs = [0.0] * n
    pdm = [0.0] * n
    mdm = [0.0] * n
    for i in range(1, n):
        h, l = bars[i]["high"], bars[i]["low"]
        ph, pl, pc = bars[i - 1]["high"], bars[i - 1]["low"], bars[i - 1]["close"]
        trs[i] = max(h - l, abs(h - pc), abs(l - pc))
        up = h - ph
        down = pl - l
        pdm[i] = up if (up > down and up > 0) else 0.0
        mdm[i] = down if (down > up and down > 0) else 0.0

    # 平滑首值在 i=period 处成立(用 i=1..period 共 period 根)
    s_tr = sum(trs[1:period + 1])
    s_pdm = sum(pdm[1:period + 1])
    s_mdm = sum(mdm[1:period + 1])

    dx: dict[int, float] = {}

    def _record(i: int) -> None:
        if s_tr == 0:
            p = m = 0.0
        else:
            p = 100.0 * s_pdm / s_tr
            m = 100.0 * s_mdm / s_tr
        pdi_out[i] = p
        mdi_out[i] = m
        dx[i] = 100.0 * abs(p - m) / (p + m) if (p + m) > 0 else 0.0

    _record(period)
    for i in range(period + 1, n):
        s_tr = s_tr - s_tr / period + trs[i]
        s_pdm = s_pdm - s_pdm / period + pdm[i]
        s_mdm = s_mdm - s_mdm / period + mdm[i]
        _record(i)

    # ADX 首值需要 period 个 DX(下标 period .. 2*period-1)
    first = 2 * period - 1
    if first < n:
        adx = sum(dx[i] for i in range(period, first + 1)) / period
        adx_out[first] = adx
        for i in range(first + 1, n):
            adx = (adx * (period - 1) + dx[i]) / period
            adx_out[i] = adx
    return adx_out, pdi_out, mdi_out


# ---------------- K 线形态 ----------------

def candle_pattern(bars: list[dict]) -> tuple[str, str]:
    """最近一根已收盘 K 线的简单形态,返回 (形态名, direction)。

    判定顺序:吞没(需前一根) → 锤子/射击之星(影线压倒性优势时)
    → 十字星 → 普通阳/阴线。
    """
    b = bars[-1]
    o, h, l, c = b["open"], b["high"], b["low"], b["close"]
    rng = h - l
    if rng <= 0:
        return "十字星", "neutral"
    body = abs(c - o)
    upper = h - max(o, c)
    lower = min(o, c) - l

    if len(bars) >= 2:
        p = bars[-2]
        po, pc = p["open"], p["close"]
        p_body = abs(pc - po)
        if pc < po and c > o and c >= po and o <= pc and body > p_body:
            return "看涨吞没", "bullish"
        if pc > po and c < o and c <= po and o >= pc and body > p_body:
            return "看跌吞没", "bearish"

    # 锤子/射击之星先于十字星判定:要求长影线对另一侧影线有压倒性
    # 优势(>=3 倍),对称的长影十字星不会被误判;下影压倒性的
    # 蜻蜓十字星按锤子读、上影压倒性的墓碑十字星按射击之星读。
    if lower >= 2.0 * body and lower >= 3.0 * upper and upper <= body:
        return "锤子线", "bullish"
    if upper >= 2.0 * body and upper >= 3.0 * lower and lower <= body:
        return "射击之星", "bearish"
    if body <= 0.1 * rng:
        return "十字星", "neutral"
    if c > o:
        return "阳线", "bullish"
    if c < o:
        return "阴线", "bearish"
    return "十字星", "neutral"


# ---------------- 经典枢轴点 ----------------

def pivot_points(prev_high: float, prev_low: float, prev_close: float) -> dict:
    """经典枢轴点(Floor Pivot),返回 PP/R1/R2/S1/S2。

    口径:取数周期与所在周期相同——用该周期上一根已收盘 K 线
    (即当前未收盘 K 线的前一根,网关 closed_bars 的最后一根)的
    高/低/收计算,所得价位用于当前未收盘周期内的支撑/阻力参考。
    四个周期同一口径,不另拉日线。
    """
    pp = (prev_high + prev_low + prev_close) / 3.0
    rng = prev_high - prev_low
    return {
        "pp": pp,
        "r1": 2.0 * pp - prev_low,
        "r2": pp + rng,
        "s1": 2.0 * pp - prev_high,
        "s2": pp - rng,
    }


# ---------------- 单周期分析 ----------------

def _r(value, digits: int = 3):
    return round(value, digits) if value is not None else None


def _entry(key: str, name: str, direction: str, detail: str,
           values: dict | None = None) -> dict:
    vote = {"bullish": 1, "bearish": -1}.get(direction, 0)
    return {"key": key, "name": name, "direction": direction,
            "vote": vote, "detail": detail, "values": values or {}}


def _insufficient(key: str, name: str) -> dict:
    return _entry(key, name, "neutral", "数据不足")


def analyze_timeframe(bars: list[dict], timeframe: str) -> dict:
    """单周期完整分析:8 指标方向判定 + 共振汇总。bars 为已收盘正序。"""
    closes = [b["close"] for b in bars]
    last = closes[-1]
    entries: list[dict] = []

    main, sig = ind.macd(closes, 12, 26, 9)
    dif = main[-1] if main else None
    dea = sig[-1] if sig else None

    # MACD 零轴
    if dif is None:
        entries.append(_insufficient("macd_zero", "MACD 零轴"))
    else:
        direction = ("bullish" if dif > 0 else
                     "bearish" if dif < 0 else "neutral")
        side = "零轴上方" if dif > 0 else "零轴下方" if dif < 0 else "零轴上"
        entries.append(_entry(
            "macd_zero", "MACD 零轴", direction,
            f"DIF {dif:+.3f}，{side}",
            {"dif": _r(dif), "dea": _r(dea)}))

    # MACD 关系(DIF vs DEA)
    if dif is None or dea is None:
        entries.append(_insufficient("macd_rel", "MACD 关系"))
    else:
        direction = ("bullish" if dif > dea else
                     "bearish" if dif < dea else "neutral")
        rel = "高于" if dif > dea else "低于" if dif < dea else "等于"
        entries.append(_entry(
            "macd_rel", "MACD 关系", direction,
            f"DIF {dif:.3f} {rel} DEA {dea:.3f}",
            {"dif": _r(dif), "dea": _r(dea)}))

    ema12 = ind.ema(closes, 12)
    ema26 = ind.ema(closes, 26)
    e12 = ema12[-1] if ema12 else None
    e26 = ema26[-1] if ema26 else None

    # 均线关系(EMA12 vs EMA26,与 MACD 快慢线同口径)
    if e12 is None or e26 is None:
        entries.append(_insufficient("ema_rel", "均线关系"))
    else:
        direction = ("bullish" if e12 > e26 else
                     "bearish" if e12 < e26 else "neutral")
        rel = "上方" if e12 > e26 else "下方" if e12 < e26 else "重合"
        entries.append(_entry(
            "ema_rel", "均线关系", direction,
            f"EMA12 {e12:.2f} 在 EMA26 {e26:.2f} {rel}",
            {"ema_fast": _r(e12, 2), "ema_slow": _r(e26, 2)}))

    e20 = ind.ema(closes, 20)[-1]
    e50 = ind.ema(closes, 50)[-1]
    e100_series = ind.ema(closes, 100)
    e100 = e100_series[-1] if e100_series else None

    # 均线排列(EMA20/50/100)
    if e20 is None or e50 is None or e100 is None:
        entries.append(_insufficient("ema_align", "均线排列"))
    else:
        if e20 > e50 > e100:
            direction, label = "bullish", "多头排列"
        elif e20 < e50 < e100:
            direction, label = "bearish", "空头排列"
        else:
            direction, label = "neutral", "纠缠"
        entries.append(_entry(
            "ema_align", "均线排列", direction,
            f"EMA20/50/100 {e20:.2f}/{e50:.2f}/{e100:.2f}，{label}",
            {"ema20": _r(e20, 2), "ema50": _r(e50, 2),
             "ema100": _r(e100, 2)}))

    # RSI(14):超买/超卖按反转口径,中区按动量口径(55/45 同 factors)
    rsi14 = ind.rsi(closes, 14)[-1] if closes else None
    if rsi14 is None:
        entries.append(_insufficient("rsi", "RSI"))
    else:
        if rsi14 >= 70:
            direction, zone = "bearish", "超买区"
        elif rsi14 <= 30:
            direction, zone = "bullish", "超卖区"
        elif rsi14 >= 55:
            direction, zone = "bullish", "中性偏多"
        elif rsi14 <= 45:
            direction, zone = "bearish", "中性偏空"
        else:
            direction, zone = "neutral", "中性区"
        entries.append(_entry(
            "rsi", "RSI", direction,
            f"RSI {rsi14:.1f}，{zone}", {"rsi": _r(rsi14, 1)}))

    # K 线形态(最近一根已收盘)
    pattern, p_dir = candle_pattern(bars)
    entries.append(_entry(
        "candle", "K 线形态", p_dir,
        f"{pattern}（收 {last:.2f}）", {"pattern": pattern}))

    # Wilder ADX(14):ADX < 20 视为无趋势不投票,方向由 +DI/-DI 定
    adx_series, pdi_series, mdi_series = wilder_adx(bars, 14)
    adx_v = adx_series[-1] if adx_series else None
    pdi_v = pdi_series[-1] if pdi_series else None
    mdi_v = mdi_series[-1] if mdi_series else None
    if adx_v is None or pdi_v is None or mdi_v is None:
        entries.append(_insufficient("adx", "ADX 趋势"))
    else:
        if adx_v >= 25:
            strength = "强趋势"
        elif adx_v >= 20:
            strength = "中等趋势"
        else:
            strength = "弱/无趋势"
        if adx_v < 20 or pdi_v == mdi_v:
            direction = "neutral"
        elif pdi_v > mdi_v:
            direction = "bullish"
        else:
            direction = "bearish"
        entries.append(_entry(
            "adx", "ADX 趋势", direction,
            f"ADX {adx_v:.1f}（{strength}），+DI {pdi_v:.1f} / -DI {mdi_v:.1f}",
            {"adx": _r(adx_v, 1), "plus_di": _r(pdi_v, 1),
             "minus_di": _r(mdi_v, 1), "strength": strength}))

    # 经典枢轴点(口径见 pivot_points docstring:上一根已收盘 K 线)
    prev = bars[-1]
    piv = pivot_points(prev["high"], prev["low"], prev["close"])
    if last > piv["pp"]:
        direction, pos = "bullish", "上方"
    elif last < piv["pp"]:
        direction, pos = "bearish", "下方"
    else:
        direction, pos = "neutral", "重合"
    entries.append(_entry(
        "pivot", "枢轴点", direction,
        f"收盘 {last:.2f} 在 PP {piv['pp']:.2f} {pos}",
        {"pp": _r(piv["pp"], 2), "r1": _r(piv["r1"], 2),
         "r2": _r(piv["r2"], 2), "s1": _r(piv["s1"], 2),
         "s2": _r(piv["s2"], 2),
         "basis": "上一根已收盘 K 线的高/低/收（同周期）"}))

    bullish = sum(1 for e in entries if e["vote"] > 0)
    bearish = sum(1 for e in entries if e["vote"] < 0)
    neutral = len(entries) - bullish - bearish
    score = bullish - bearish
    direction = ("bullish" if score >= 2 else
                 "bearish" if score <= -2 else "neutral")
    strength_value = round(abs(score) / len(entries), 2) if entries else 0.0
    strength_label = ("强" if strength_value >= 0.5 else
                      "中" if strength_value >= 0.25 else "弱")
    return {
        "timeframe": timeframe,
        "bars": len(bars),
        "close": _r(last, 2),
        "indicators": entries,
        "resonance": {
            "bullish": bullish, "bearish": bearish, "neutral": neutral,
            "score": score, "direction": direction,
            "strength": strength_value, "strength_label": strength_label,
        },
    }


# ---------------- 服务入口(缓存 + 取数编排) ----------------

def _error_payload(symbol: str, error: str) -> dict:
    return {
        "symbol": symbol, "timeframes": TIMEFRAMES,
        "price": None, "updated_at": None,
        "periods": {tf: None for tf in TIMEFRAMES},
        "error": error,
    }


def get_analysis(symbol: str, load_bars) -> dict:
    """带 30 秒缓存的指标分析入口。

    load_bars:回调,入参为周期名(M30/H1/H4/D1),返回该周期已收盘
    K 线列表(正序);抛异常视为该周期取数失败。全部周期都拿不到
    足够数据时返回带 error 的响应(不缓存错误响应,同 gold 口径)。
    """
    key = symbol.upper()
    now = time.time()
    with _cache_lock:
        cached = _cache.get(key)
        if cached and now - cached[0] < CACHE_LIFETIME_SECONDS:
            return cached[1]

    periods: dict[str, dict | None] = {}
    price = None
    last_error: str | None = None
    for tf in TIMEFRAMES:
        try:
            bars = load_bars(tf)
        except Exception as e:  # 网关不可用:该周期降级为空格
            last_error = getattr(e, "detail", None) or str(e)
            periods[tf] = None
            continue
        if not bars or len(bars) < MIN_BARS:
            periods[tf] = None
            continue
        periods[tf] = analyze_timeframe(bars, tf)
        if price is None:
            price = _r(bars[-1]["close"], 2)

    if all(v is None for v in periods.values()):
        reason = f"（{last_error}）" if last_error else ""
        return _error_payload(
            symbol, f"MT5 K 线拉取失败或数据不足，指标分析暂时不可用{reason}")

    payload = {
        "symbol": symbol,
        "timeframes": TIMEFRAMES,
        "price": price,
        "updated_at": time.strftime("%Y-%m-%d %H:%M:%S", time.localtime()),
        "periods": periods,
        "error": None,
    }
    with _cache_lock:
        _cache[key] = (now, payload)
    return payload
