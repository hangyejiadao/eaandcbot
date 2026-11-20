"""Deterministic rule-baseline state management."""

from candlestick_ml.baseline.backtest import (
    BaselineMetrics,
    BaselineResult,
    BaselineTrade,
    CostScenario,
    EngulfingBaselineBacktester,
    WilderAtr,
    calculate_metrics,
)
from candlestick_ml.baseline.state_machine import (
    EngulfingStateMachine,
    ExecutableBar,
    ExitReason,
    RejectionReason,
    SignalState,
    TradeEvent,
)

__all__ = [
    "BaselineMetrics",
    "BaselineResult",
    "BaselineTrade",
    "CostScenario",
    "EngulfingBaselineBacktester",
    "EngulfingStateMachine",
    "ExecutableBar",
    "ExitReason",
    "RejectionReason",
    "SignalState",
    "TradeEvent",
    "WilderAtr",
    "calculate_metrics",
]
