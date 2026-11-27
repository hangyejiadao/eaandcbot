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
