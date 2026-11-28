# -*- coding: utf-8 -*-
"""
多因子面板 —— 给 AI 信号生成提供有依据的数字,而不是让模型对着裸 K 线猜。

因子取舍来自因子挖掘第一轮的结论(2026-11-18,真实 XAUUSD 数据):
  - ROC168 长周期动量:唯一候选(定性 beta+回撤控制,未证实 alpha)——主力
  - ROC24 短动量:与 ROC168 双确认(H2 假设)
  - 价格相对 MA200 偏离:趋势背景
  - ATR:只定波动/止损尺度,不定方向
  - RSI:第一轮已否决其定方向;这里只作背景读数提供给模型,并明确标注
  - MACD:状态读数(主线/信号线/零轴位置)
"""

from __future__ import annotations

from ..domain import indicators as ind


def _pct(a: float, b: float) -> float:
    return round((a / b - 1.0) * 100.0, 3) if b else 0.0


def factor_panel(bars: list[dict]) -> dict:
    """bars 为已收盘 K 线(正序)。返回因子面板字典(值不足时相应项为 None)。"""
    closes = [b["close"] for b in bars]
    last = closes[-1]
    panel: dict = {"last_close": last, "bars": len(bars)}

    def roc(n: int):
        if len(closes) > n:
            return _pct(last, closes[-1 - n])
        return None

    panel["roc24_pct"] = roc(24)
    panel["roc168_pct"] = roc(168)

    ma200 = ind.sma(closes, 200)[-1]
    panel["ma200"] = round(ma200, 2) if ma200 else None
    panel["dev_ma200_pct"] = _pct(last, ma200) if ma200 else None

    # ATR14(Wilder 口径的简单实现:TR 的 EMA 平滑)
    if len(bars) > 15:
        trs = []
        for i in range(1, len(bars)):
            h, l, pc = bars[i]["high"], bars[i]["low"], bars[i - 1]["close"]
            trs.append(max(h - l, abs(h - pc), abs(l - pc)))
        atr_series = ind.ema(trs, 14)
        atr = atr_series[-1]
        panel["atr14"] = round(atr, 2) if atr else None
        panel["atr14_pct"] = round(atr / last * 100.0, 3) if atr else None
    else:
        panel["atr14"] = None
        panel["atr14_pct"] = None

    rsi14 = ind.rsi(closes, 14)[-1]
    panel["rsi14"] = round(rsi14, 1) if rsi14 is not None else None

    main, sig = ind.macd(closes, 12, 26, 9)
    panel["macd_main"] = round(main[-1], 3) if main[-1] is not None else None
    panel["macd_signal"] = round(sig[-1], 3) if sig[-1] is not None else None
    panel["macd_above_zero"] = (main[-1] > 0) if main[-1] is not None else None

    window = bars[-50:]
    panel["swing_high_50"] = max(b["high"] for b in window)
    panel["swing_low_50"] = min(b["low"] for b in window)

    # 趋势背景判定(规则读数,不是信号):ROC168 与 MA200 偏离同号才算有趋势
    roc168, dev = panel["roc168_pct"], panel["dev_ma200_pct"]
    if roc168 is None or dev is None:
        panel["regime"] = "unknown"
    elif roc168 > 0 and dev > 0:
        panel["regime"] = "uptrend"
    elif roc168 < 0 and dev < 0:
        panel["regime"] = "downtrend"
    else:
        panel["regime"] = "mixed"
    return panel


def indicator_cell(bars: list[dict]) -> dict:
    """指标矩阵的一个单元格:单品种单周期的多指标方向读数。

    对应老 MarketAnalysis 的 EA 指标矩阵口径(多指标各投一票再汇总):
    这里用网关 K 线本地计算 MA 排列、MACD、RSI、ROC 四组读数,
    每组给出 -1/0/1 方向票,汇总 score 与 direction(多/空/中性)。
    bars 为已收盘 K 线(正序),不足时对应项为 None、票为 0。
    """
    closes = [b["close"] for b in bars]
    last = closes[-1] if closes else 0.0
    cell: dict = {"close": last, "bars": len(bars)}

    def _last(series):
        value = series[-1] if series else None
        return round(value, 4) if value is not None else None

    ema50 = ind.ema(closes, 50)
    ema200 = ind.ema(closes, 200)
    cell["ema50"] = _last(ema50)
    cell["ema200"] = _last(ema200)
    e50, e200 = ema50[-1] if ema50 else None, ema200[-1] if ema200 else None
    if e50 is None:
        ma_bias = 0
    elif e200 is not None and last > e50 > e200:
        ma_bias = 1
    elif e200 is not None and last < e50 < e200:
        ma_bias = -1
    else:
        ma_bias = 1 if last >= e50 else -1

    main, sig = ind.macd(closes, 12, 26, 9)
    cell["macd_main"] = _last(main)
    cell["macd_signal"] = _last(sig)
    m, s = (main[-1] if main else None), (sig[-1] if sig else None)
    if m is None or s is None:
        macd_bias = 0
    elif m > s and m > 0:
        macd_bias = 1
    elif m < s and m < 0:
        macd_bias = -1
    else:
        macd_bias = 1 if m >= s else -1

    rsi14 = ind.rsi(closes, 14)[-1] if closes else None
    cell["rsi14"] = round(rsi14, 1) if rsi14 is not None else None
    if rsi14 is None:
        rsi_bias = 0
    elif rsi14 >= 55:
        rsi_bias = 1
    elif rsi14 <= 45:
        rsi_bias = -1
    else:
        rsi_bias = 0

    roc24 = _pct(last, closes[-25]) if len(closes) > 24 else None
    cell["roc24_pct"] = roc24
    roc_bias = 0 if not roc24 else (1 if roc24 > 0 else -1)

    cell["biases"] = {"ma": ma_bias, "macd": macd_bias,
                      "rsi": rsi_bias, "roc": roc_bias}
    score = ma_bias + macd_bias + rsi_bias + roc_bias
    cell["score"] = score
    cell["direction"] = ("long" if score >= 2 else
                         "short" if score <= -2 else "neutral")
    return cell
