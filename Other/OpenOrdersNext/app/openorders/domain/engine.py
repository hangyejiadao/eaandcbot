# -*- coding: utf-8 -*-
"""
策略引擎 —— 在已收盘 K 线上判定旧 SuperEa 的四类条件,产出开仓信号。

判定口径(v1,按旧 WinForm 的字段语义实现,写明在此):
  - 条件按指标分三组:MACD 组(金叉/死叉 + 零轴穿越)、RSI 组(突破)、
    均线组(交叉 + 排列)。
  - 组内是"或":组里任一启用的条件满足,该组即通过。
  - 组间是"与":凡是有启用条件的组都必须通过,策略才触发;
    一个启用条件都没有的策略不触发。
  - 方向由策略的 OrderType 决定:Buy 策略只看多头形态
    (金叉、MACD 上穿零轴、RSI 上穿 BreakBuyValue、均线金叉、多头排列),
    Sell 策略镜像看空头形态(RSI 看下穿 BreakSellValue)。
  - 每个条件用自己周期(Time)的 K 线判定;调用方按周期提供已收盘 K 线。

仓位与止损止盈:
  - 固定手数:直接用 FixedPositionValue。
  - 百分比:按"止损被打掉时亏损 = 余额 × PercentageValue%"反推手数,
    lots = 风险金额 / (止损距离价格 × 合约规模),向下取到 0.01 手。
  - 止损/止盈价格 = 入场价 ∓ 点数 × 品种 point(XAUUSD point=0.01)。
"""

from __future__ import annotations

from dataclasses import dataclass

from . import indicators as ind
from .models import (
    ORDER_BUY, PositionSet, Strategy, StrategySummary,
)


@dataclass
class Signal:
    strategy_id: int
    strategy_name: str
    direction: int          # +1 多 / -1 空
    reasons: list[str]      # 命中的条件说明(进日志,便于事后核对)


def _crossed_up(prev_a, prev_b, now_a, now_b) -> bool:
    return None not in (prev_a, prev_b, now_a, now_b) and prev_a <= prev_b and now_a > now_b


def _crossed_down(prev_a, prev_b, now_a, now_b) -> bool:
    return None not in (prev_a, prev_b, now_a, now_b) and prev_a >= prev_b and now_a < now_b


def _at(series: list, idx_from_end: int, shift: int = 0):
    i = len(series) - 1 - idx_from_end - shift
    return series[i] if 0 <= i < len(series) else None


class Engine:
    def __init__(self, summary: StrategySummary):
        self.summary = summary

    # ---------------- 单个条件判定 ----------------

    def _macd_ok(self, cond, bars: list[dict], direction: int) -> bool:
        prices = ind.applied_series(bars, cond.applied_price)
        main, sig = ind.macd(prices, cond.fast, cond.slow, cond.signal)
        if cond.kind == "cross":
            if direction > 0:
                return _crossed_up(_at(main, 1), _at(sig, 1), _at(main, 0), _at(sig, 0))
            return _crossed_down(_at(main, 1), _at(sig, 1), _at(main, 0), _at(sig, 0))
        # zero:主线穿零轴
        prev, now = _at(main, 1), _at(main, 0)
        if prev is None or now is None:
            return False
        return (prev <= 0 < now) if direction > 0 else (prev >= 0 > now)

    def _rsi_ok(self, cond, bars: list[dict], direction: int) -> bool:
        prices = ind.applied_series(bars, cond.applied_price)
        series = ind.rsi(prices, cond.period)
        prev, now = _at(series, 1), _at(series, 0)
        if prev is None or now is None:
            return False
        if direction > 0:
            return cond.break_buy_value > 0 and prev < cond.break_buy_value <= now
        return cond.break_sell_value > 0 and prev > cond.break_sell_value >= now

    def _ma_cross_ok(self, cond, bars: list[dict], direction: int) -> bool:
        prices = ind.applied_series(bars, cond.applied_price)
        short = ind.ma(prices, cond.short_period, cond.ma_method)
        long_ = ind.ma(prices, cond.long_period, cond.ma_method)
        s = cond.ma_shift
        if direction > 0:
            return _crossed_up(_at(short, 1, s), _at(long_, 1, s),
                               _at(short, 0, s), _at(long_, 0, s))
        return _crossed_down(_at(short, 1, s), _at(long_, 1, s),
                             _at(short, 0, s), _at(long_, 0, s))

    def _ma_arrange_ok(self, cond, bars: list[dict], direction: int) -> bool:
        prices = ind.applied_series(bars, cond.applied_price)
        short = ind.ma(prices, cond.short_period, cond.ma_method)
        middle = ind.ma(prices, cond.middle_period, cond.ma_method)
        long_ = ind.ma(prices, cond.long_period, cond.ma_method)
        s = cond.ma_shift
        a, b, c = _at(short, 0, s), _at(middle, 0, s), _at(long_, 0, s)
        if None in (a, b, c):
            return False
        return (a > b > c) if direction > 0 else (a < b < c)

    # ---------------- 策略级判定 ----------------

    def evaluate_strategy(self, strategy: Strategy,
                          bars_by_tf: dict[int, list[dict]]) -> Signal | None:
        if not strategy.is_active:
            return None
        direction = +1 if strategy.order_type == ORDER_BUY else -1

        groups: list[tuple[str, list[tuple[str, bool]]]] = []

        macd_results: list[tuple[str, bool]] = []
        for c in strategy.macd_cross:
            if c.is_active:
                bars = bars_by_tf.get(c.timeframe) or []
                macd_results.append((f"MACD金叉/死叉({c.fast},{c.slow},{c.signal})",
                                     self._macd_ok(c, bars, direction) if bars else False))
        for c in strategy.macd_zero:
            if c.is_active:
                bars = bars_by_tf.get(c.timeframe) or []
                macd_results.append((f"MACD零轴({c.fast},{c.slow},{c.signal})",
                                     self._macd_ok(c, bars, direction) if bars else False))
        if macd_results:
            groups.append(("MACD", macd_results))

        rsi_results: list[tuple[str, bool]] = []
        for c in strategy.rsi_break:
            if c.is_active:
                bars = bars_by_tf.get(c.timeframe) or []
                rsi_results.append((f"RSI突破({c.period})",
                                    self._rsi_ok(c, bars, direction) if bars else False))
        if rsi_results:
            groups.append(("RSI", rsi_results))

        ma_results: list[tuple[str, bool]] = []
        for c in strategy.ma_cross:
            if c.is_active:
                bars = bars_by_tf.get(c.timeframe) or []
                ma_results.append((f"均线交叉({c.short_period},{c.long_period})",
                                   self._ma_cross_ok(c, bars, direction) if bars else False))
        for c in strategy.ma_arrange:
            if c.is_active:
                bars = bars_by_tf.get(c.timeframe) or []
                ma_results.append((f"均线排列({c.short_period},{c.middle_period},{c.long_period})",
                                   self._ma_arrange_ok(c, bars, direction) if bars else False))
        if ma_results:
            groups.append(("均线", ma_results))

        if not groups:
            return None
        reasons: list[str] = []
        for group_name, results in groups:
            hit = [name for name, ok in results if ok]
            if not hit:
                return None
            reasons.extend(hit)
        return Signal(strategy_id=strategy.id, strategy_name=strategy.name,
                      direction=direction, reasons=reasons)

    def evaluate(self, bars_by_tf: dict[int, list[dict]]) -> list[Signal]:
        out: list[Signal] = []
        for strategy in self.summary.strategies:
            sig = self.evaluate_strategy(strategy, bars_by_tf)
            if sig is not None:
                out.append(sig)
        return out


# ---------------- 仓位与价格 ----------------

def compute_lots(position_set: PositionSet, balance: float,
                 stop_distance_price: float, contract_size: float) -> float:
    """
    固定手数直接返回;百分比按风险反推。结果向下取到 0.01,下限 0.01。
    stop_distance_price<=0 时百分比模式退化为 0.01 手。
    """
    if position_set.is_fixed or not position_set.is_percentage:
        lots = position_set.fixed_value
    else:
        if stop_distance_price <= 0 or contract_size <= 0:
            return 0.01
        risk_money = balance * (position_set.percentage_value / 100.0)
        lots = risk_money / (stop_distance_price * contract_size)
    lots = int(lots * 100) / 100.0
    return max(0.01, lots)


def sl_tp_prices(direction: int, entry: float, stop_loss_point: int,
                 profit_point: int, point_size: float) -> tuple[float, float]:
    """按点数算止损/止盈价。点数为 0 表示不设该侧。"""
    sl = entry - direction * stop_loss_point * point_size if stop_loss_point > 0 else 0.0
    tp = entry + direction * profit_point * point_size if profit_point > 0 else 0.0
    return round(sl, 10), round(tp, 10)
