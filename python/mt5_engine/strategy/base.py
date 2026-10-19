"""Unified strategy base class for backtest and live runtimes."""

from __future__ import annotations

from abc import ABC
from dataclasses import dataclass, field
from typing import Any


@dataclass(slots=True)
class StrategyContext:
    """Runtime services exposed to a strategy."""

    mode: str
    data: Any
    broker: Any
    account: Any
    clock: Any
    logger: Any
    state: dict[str, Any] = field(default_factory=dict)


class Strategy(ABC):
    """Base class required by every strategy.

    A strategy must implement at least ``on_bar`` or ``on_tick``. The same
    subclass is used by both the backtest and live runtimes.
    """

    name: str = "strategy"
    version: str = "1.0.0"

    def __init__(self, **params: Any) -> None:
        self.params = params
        self.ctx: StrategyContext | None = None

    def on_start(self, ctx: StrategyContext) -> None:
        self.ctx = ctx

    def on_bar(self, bar: Any) -> None:
        """Handle a completed bar. Override when using bar-based strategies."""

    def on_tick(self, tick: Any) -> None:
        """Handle a tick. Override when using tick-based strategies."""

    def on_order_update(self, order: Any) -> None:
        """Handle an order status update."""

    def on_trade(self, trade: Any) -> None:
        """Handle a filled trade."""

    def on_timer(self) -> None:
        """Handle a timer event."""

    def on_stop(self) -> None:
        """Release strategy resources."""

    def get_state(self) -> dict[str, Any]:
        """Return serializable strategy state for checkpoints."""
        return dict(self.ctx.state) if self.ctx else {}

    def set_state(self, state: dict[str, Any]) -> None:
        """Restore strategy state after restart or checkpoint loading."""
        if self.ctx is not None:
            self.ctx.state.clear()
            self.ctx.state.update(state)
