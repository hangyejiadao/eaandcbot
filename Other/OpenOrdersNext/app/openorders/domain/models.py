# -*- coding: utf-8 -*-
"""
配置模型 —— 与旧 SuperEa 的 StrategySummary JSON 结构一一对应。

目的:OpenOrders 里"导出 JSON"导出的 {Symbol}Config.json 可以直接被本项目
读取,不需要转换。字段名保持 Newtonsoft 的 PascalCase 原样。

与旧系统的差异(去掉 EA 后):
  - LineEntity 字段仍可解析(导入不报错),但引擎不再使用 —— 画线读取是
    MQL5 图表对象的能力,Python 的 MetaTrader5 库没有对应 API。
  - 枚举用 MT5 的原始数值:OrderType Buy=1 / Sell=2;周期 PERIOD_H1=16385 等;
    Applied_Price PRICE_CLOSE=1;MaMethod MODE_SMA=0 / MODE_EMA=1。
"""

from __future__ import annotations

import json
from dataclasses import dataclass, field, asdict
from typing import Any

# MT5 周期枚举值
TIMEFRAMES = {
    1: "M1", 2: "M2", 3: "M3", 4: "M4", 5: "M5", 6: "M6", 10: "M10",
    12: "M12", 15: "M15", 20: "M20", 30: "M30",
    16385: "H1", 16386: "H2", 16387: "H3", 16388: "H4", 16390: "H6",
    16392: "H8", 16396: "H12", 16408: "D1", 32769: "W1", 49153: "MN1",
}

ORDER_BUY = 1
ORDER_SELL = 2


def _get(d: dict, key: str, default: Any) -> Any:
    v = d.get(key, default)
    return default if v is None else v


@dataclass
class PositionSet:
    """仓位设置:固定手数 或 按余额风险百分比(二选一,同旧 WinForm)。"""

    is_fixed: bool = True             # IsFixedPosition
    is_percentage: bool = False       # IsPercentage
    fixed_value: float = 0.1          # FixedPositionValue(手数)
    percentage_value: int = 10        # PercentageValue(风险占余额 %,<=10)

    @classmethod
    def from_dict(cls, d: dict | None) -> "PositionSet":
        d = d or {}
        return cls(
            is_fixed=bool(_get(d, "IsFixedPosition", True)),
            is_percentage=bool(_get(d, "IsPercentage", False)),
            fixed_value=float(_get(d, "FixedPositionValue", 0.1)),
            percentage_value=int(_get(d, "PercentageValue", 10)),
        )

    def to_dict(self) -> dict:
        return {
            "IsFixedPosition": self.is_fixed,
            "IsPercentage": self.is_percentage,
            "FixedPositionValue": self.fixed_value,
            "PercentageValue": self.percentage_value,
        }


@dataclass
class AddPositionAgainstTrend:
    """逆势加仓:价格逆向走过 StartPoint 后启动,每隔 Interval 点加一次。"""

    interval: int = 600               # AddPositionInterval(点)
    max_count: int = 1                # MaxAddPositionCount
    start_point: int = 800            # StartPoint(点)
    is_active: bool = False           # IsActive

    @classmethod
    def from_dict(cls, d: dict | None) -> "AddPositionAgainstTrend":
        d = d or {}
        return cls(
            interval=int(_get(d, "AddPositionInterval", 600)),
            max_count=int(_get(d, "MaxAddPositionCount", 1)),
            start_point=int(_get(d, "StartPoint", 800)),
            is_active=bool(_get(d, "IsActive", False)),
        )

    def to_dict(self) -> dict:
        return {
            "AddPositionInterval": self.interval,
            "MaxAddPositionCount": self.max_count,
            "StartPoint": self.start_point,
            "IsActive": self.is_active,
        }


@dataclass
class MacdCondition:
    """MACD 条件(cross=金叉/死叉,zero=上穿/下穿零轴),字段同 MacdBaseEntity。"""

    kind: str = "cross"               # cross / zero(由所在列表决定)
    is_active: bool = False
    fast: int = 12                    # Fast_EMA_PERIOD
    slow: int = 26                    # SLOW_EMA_PERIOD
    signal: int = 9                   # MACD_SMA
    applied_price: int = 1            # Applied_Price
    timeframe: int = 16385            # Time

    @classmethod
    def from_dict(cls, d: dict | None, kind: str) -> "MacdCondition":
        d = d or {}
        return cls(
            kind=kind,
            is_active=bool(_get(d, "IsActive", False)),
            fast=int(_get(d, "Fast_EMA_PERIOD", 12)),
            slow=int(_get(d, "SLOW_EMA_PERIOD", 26)),
            signal=int(_get(d, "MACD_SMA", 9)),
            applied_price=int(_get(d, "Applied_Price", 1)),
            timeframe=int(_get(d, "Time", 16385)),
        )

    def to_dict(self) -> dict:
        return {
            "IsActive": self.is_active,
            "Fast_EMA_PERIOD": self.fast,
            "SLOW_EMA_PERIOD": self.slow,
            "MACD_SMA": self.signal,
            "Applied_Price": self.applied_price,
            "Time": self.timeframe,
        }


@dataclass
class RsiBreakCondition:
    """RSI 突破条件:多头策略看上穿 BreakBuyValue,空头策略看下穿 BreakSellValue。"""

    is_active: bool = False
    period: int = 14
    break_buy_value: int = 0
    break_sell_value: int = 0
    timeframe: int = 16385
    applied_price: int = 1

    @classmethod
    def from_dict(cls, d: dict | None) -> "RsiBreakCondition":
        d = d or {}
        return cls(
            is_active=bool(_get(d, "IsActive", False)),
            period=int(_get(d, "Period", 14)),
            break_buy_value=int(_get(d, "BreakBuyValue", 0)),
            break_sell_value=int(_get(d, "BreakSellValue", 0)),
            timeframe=int(_get(d, "Time", 16385)),
            applied_price=int(_get(d, "Applied_Price", 1)),
        )

    def to_dict(self) -> dict:
        return {
            "IsActive": self.is_active,
            "Period": self.period,
            "BreakBuyValue": self.break_buy_value,
            "BreakSellValue": self.break_sell_value,
            "Time": self.timeframe,
            "Applied_Price": self.applied_price,
        }


@dataclass
class MaCrossCondition:
    """均线交叉:短线穿长线。"""

    is_active: bool = False
    short_period: int = 0
    long_period: int = 0
    ma_shift: int = 0
    timeframe: int = 16385
    ma_method: int = 0                # 0=SMA 1=EMA
    applied_price: int = 1

    @classmethod
    def from_dict(cls, d: dict | None) -> "MaCrossCondition":
        d = d or {}
        return cls(
            is_active=bool(_get(d, "IsActive", False)),
            short_period=int(_get(d, "ShortMaPeriod", 0)),
            long_period=int(_get(d, "LongMaPeriod", 0)),
            ma_shift=int(_get(d, "MaShift", 0)),
            timeframe=int(_get(d, "Time", 16385)),
            ma_method=int(_get(d, "MaMethod", 0)),
            applied_price=int(_get(d, "AppliedPrice", 1)),
        )

    def to_dict(self) -> dict:
        return {
            "IsActive": self.is_active,
            "ShortMaPeriod": self.short_period,
            "LongMaPeriod": self.long_period,
            "MaShift": self.ma_shift,
            "Time": self.timeframe,
            "MaMethod": self.ma_method,
            "AppliedPrice": self.applied_price,
        }


@dataclass
class MaArrangeCondition:
    """均线排列:多头排列 短>中>长 / 空头排列 短<中<长。"""

    is_active: bool = False
    short_period: int = 0
    middle_period: int = 0
    long_period: int = 0
    ma_shift: int = 0
    timeframe: int = 16385
    ma_method: int = 0
    applied_price: int = 1

    @classmethod
    def from_dict(cls, d: dict | None) -> "MaArrangeCondition":
        d = d or {}
        return cls(
            is_active=bool(_get(d, "IsActive", False)),
            short_period=int(_get(d, "ShortMaPeriod", 0)),
            middle_period=int(_get(d, "MiddleMaPeriod", 0)),
            long_period=int(_get(d, "LongMaPeriod", 0)),
            ma_shift=int(_get(d, "MaShift", 0)),
            timeframe=int(_get(d, "Time", 16385)),
            ma_method=int(_get(d, "MaMethod", 0)),
            applied_price=int(_get(d, "AppliedPrice", 1)),
        )

    def to_dict(self) -> dict:
        return {
            "IsActive": self.is_active,
            "ShortMaPeriod": self.short_period,
            "MiddleMaPeriod": self.middle_period,
            "LongMaPeriod": self.long_period,
            "MaShift": self.ma_shift,
            "Time": self.timeframe,
            "MaMethod": self.ma_method,
            "AppliedPrice": self.applied_price,
        }


@dataclass
class Strategy:
    """单个策略,字段同旧 Strategy 类(LineEntity 除外,不再使用)。"""

    id: int = 0
    name: str = ""
    is_active: bool = False
    order_type: int = ORDER_BUY       # 1=Buy 2=Sell
    close_reverse_order: bool = True
    is_close_buy: bool = True
    is_close_sell: bool = True
    trade_frequency: int = 0          # TradeFrequencyEnum 原始值;引擎按"持仓互斥"处理
    position_set: PositionSet = field(default_factory=PositionSet)
    position_against_trend: AddPositionAgainstTrend = field(
        default_factory=AddPositionAgainstTrend)
    macd_cross: list[MacdCondition] = field(default_factory=list)
    macd_zero: list[MacdCondition] = field(default_factory=list)
    rsi_break: list[RsiBreakCondition] = field(default_factory=list)
    ma_cross: list[MaCrossCondition] = field(default_factory=list)
    ma_arrange: list[MaArrangeCondition] = field(default_factory=list)

    @classmethod
    def from_dict(cls, d: dict | None) -> "Strategy":
        d = d or {}
        return cls(
            id=int(_get(d, "Id", 0)),
            name=str(_get(d, "StrategyName", "")),
            is_active=bool(_get(d, "IsActive", False)),
            order_type=int(_get(d, "OrderType", ORDER_BUY)),
            close_reverse_order=bool(_get(d, "CloseReverseOrder", True)),
            is_close_buy=bool(_get(d, "IsCloseBuy", True)),
            is_close_sell=bool(_get(d, "IsCloseSell", True)),
            trade_frequency=int(_get(d, "TradeFrequency", 0)),
            position_set=PositionSet.from_dict(d.get("PositionSet")),
            position_against_trend=AddPositionAgainstTrend.from_dict(
                d.get("PositionAgainstTrend")),
            macd_cross=[MacdCondition.from_dict(x, "cross")
                        for x in (d.get("MacdCrossEntities") or [])],
            macd_zero=[MacdCondition.from_dict(x, "zero")
                       for x in (d.get("MacdZeroEntities") or [])],
            rsi_break=[RsiBreakCondition.from_dict(x)
                       for x in (d.get("RsiBreakEntity") or [])],
            ma_cross=[MaCrossCondition.from_dict(x)
                      for x in (d.get("MaCrossEntity") or [])],
            ma_arrange=[MaArrangeCondition.from_dict(x)
                        for x in (d.get("MaArrangeEntity") or [])],
        )

    def to_dict(self) -> dict:
        return {
            "Id": self.id,
            "StrategyName": self.name,
            "IsActive": self.is_active,
            "OrderType": self.order_type,
            "CloseReverseOrder": self.close_reverse_order,
            "IsCloseBuy": self.is_close_buy,
            "IsCloseSell": self.is_close_sell,
            "TradeFrequency": self.trade_frequency,
            "PositionSet": self.position_set.to_dict(),
            "PositionAgainstTrend": self.position_against_trend.to_dict(),
            "MacdCrossEntities": [c.to_dict() for c in self.macd_cross],
            "MacdZeroEntities": [c.to_dict() for c in self.macd_zero],
            "RsiBreakEntity": [c.to_dict() for c in self.rsi_break],
            "MaCrossEntity": [c.to_dict() for c in self.ma_cross],
            "MaArrangeEntity": [c.to_dict() for c in self.ma_arrange],
        }


@dataclass
class StrategySummary:
    """一个品种的全部配置,对应旧 {Symbol}Config.json 的根对象。"""

    strategies: list[Strategy] = field(default_factory=list)
    position_set: PositionSet = field(default_factory=PositionSet)
    stop_loss_point: int = 1200
    profit_point: int = 3500
    add_position_against_trend: AddPositionAgainstTrend = field(
        default_factory=AddPositionAgainstTrend)

    @classmethod
    def from_dict(cls, d: dict | None) -> "StrategySummary":
        d = d or {}
        return cls(
            strategies=[Strategy.from_dict(x) for x in (d.get("Strategies") or [])],
            position_set=PositionSet.from_dict(d.get("PositionSet")),
            stop_loss_point=int(_get(d, "StopLossPoint", 1200)),
            profit_point=int(_get(d, "ProfitPoint", 3500)),
            add_position_against_trend=AddPositionAgainstTrend.from_dict(
                d.get("AddPositionAgainstTrend")),
        )

    def to_dict(self) -> dict:
        return {
            "Strategies": [s.to_dict() for s in self.strategies],
            "PositionSet": self.position_set.to_dict(),
            "StopLossPoint": self.stop_loss_point,
            "ProfitPoint": self.profit_point,
            "AddPositionAgainstTrend": self.add_position_against_trend.to_dict(),
        }

    @classmethod
    def load(cls, path: str) -> "StrategySummary":
        with open(path, "r", encoding="utf-8-sig") as f:
            return cls.from_dict(json.load(f))

    def save(self, path: str) -> None:
        with open(path, "w", encoding="utf-8") as f:
            json.dump(self.to_dict(), f, ensure_ascii=False, indent=2)
