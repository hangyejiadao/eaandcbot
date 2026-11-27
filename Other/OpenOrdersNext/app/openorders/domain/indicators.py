# -*- coding: utf-8 -*-
"""
指标计算(纯标准库实现,与 MT5 内置指标口径对齐):
  - EMA:MT5 的 EMA 用 k=2/(n+1),首值取 SMA 播种
  - MACD:主线 = EMA(fast) - EMA(slow);信号线 = 主线的 SMA(MACD_SMA)
    (MT5 iMACD 的信号线默认就是 SMA 口径,与旧 DLL 读取的缓冲区一致)
  - RSI:Wilder 平滑法(同 MT5 iRSI)
  - 均线:SMA / EMA 两种 MaMethod

所有序列按时间正序传入(最旧在前),返回等长列表,数据不足处为 None。
只用已收盘 K 线计算,调用方负责切片。
"""

from __future__ import annotations

# ENUM_APPLIED_PRICE
PRICE_CLOSE = 1
PRICE_OPEN = 2
PRICE_HIGH = 3
PRICE_LOW = 4
PRICE_MEDIAN = 5
PRICE_TYPICAL = 6
PRICE_WEIGHTED = 7

# ENUM_MA_METHOD
MODE_SMA = 0
MODE_EMA = 1


def applied_series(bars: list[dict], applied_price: int) -> list[float]:
    """从 K 线序列取出指定应用价格序列。"""
    out: list[float] = []
    for b in bars:
        o, h, l, c = b["open"], b["high"], b["low"], b["close"]
        if applied_price == PRICE_OPEN:
            out.append(o)
        elif applied_price == PRICE_HIGH:
            out.append(h)
        elif applied_price == PRICE_LOW:
            out.append(l)
        elif applied_price == PRICE_MEDIAN:
            out.append((h + l) / 2.0)
        elif applied_price == PRICE_TYPICAL:
            out.append((h + l + c) / 3.0)
        elif applied_price == PRICE_WEIGHTED:
            out.append((h + l + 2.0 * c) / 4.0)
        else:  # PRICE_CLOSE
            out.append(c)
    return out


def sma(values: list[float], period: int) -> list[float | None]:
    if period <= 0:
        return [None] * len(values)
    out: list[float | None] = [None] * len(values)
    window_sum = 0.0
    for i, v in enumerate(values):
        window_sum += v
        if i >= period:
            window_sum -= values[i - period]
        if i >= period - 1:
            out[i] = window_sum / period
    return out


def ema(values: list[float], period: int) -> list[float | None]:
    if period <= 0 or len(values) < period:
        return [None] * len(values)
    out: list[float | None] = [None] * len(values)
    k = 2.0 / (period + 1)
    seed = sum(values[:period]) / period
    out[period - 1] = seed
    prev = seed
    for i in range(period, len(values)):
        prev = (values[i] - prev) * k + prev
        out[i] = prev
    return out


def ma(values: list[float], period: int, method: int) -> list[float | None]:
    return ema(values, period) if method == MODE_EMA else sma(values, period)


def macd(values: list[float], fast: int, slow: int, signal: int):
    """返回 (主线, 信号线),等长列表,不足处 None。"""
    n = len(values)
    ema_fast = ema(values, fast)
    ema_slow = ema(values, slow)
    main: list[float | None] = [None] * n
    for i in range(n):
        if ema_fast[i] is not None and ema_slow[i] is not None:
            main[i] = ema_fast[i] - ema_slow[i]
    # 信号线 = 主线有效段的 SMA
    sig: list[float | None] = [None] * n
    first = next((i for i, v in enumerate(main) if v is not None), None)
    if first is not None and signal > 0:
        segment = [v for v in main[first:] if v is not None]
        seg_sma = sma(segment, signal)  # type: ignore[arg-type]
        for j, v in enumerate(seg_sma):
            sig[first + j] = v
    return main, sig


def rsi(values: list[float], period: int) -> list[float | None]:
    """Wilder RSI,同 MT5 iRSI 口径。"""
    n = len(values)
    out: list[float | None] = [None] * n
    if period <= 0 or n <= period:
        return out
    gains = 0.0
    losses = 0.0
    for i in range(1, period + 1):
        diff = values[i] - values[i - 1]
        if diff > 0:
            gains += diff
        else:
            losses -= diff
    avg_gain = gains / period
    avg_loss = losses / period
    out[period] = 100.0 if avg_loss == 0 else 100.0 - 100.0 / (1.0 + avg_gain / avg_loss)
    for i in range(period + 1, n):
        diff = values[i] - values[i - 1]
        gain = diff if diff > 0 else 0.0
        loss = -diff if diff < 0 else 0.0
        avg_gain = (avg_gain * (period - 1) + gain) / period
        avg_loss = (avg_loss * (period - 1) + loss) / period
        out[i] = 100.0 if avg_loss == 0 else 100.0 - 100.0 / (1.0 + avg_gain / avg_loss)
    return out
