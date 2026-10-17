"""Small moving-average crossover strategy for the Qt demo."""
from __future__ import annotations

from mt5_engine.enums import OrderType, Side
from mt5_engine.models import OrderRequest
from mt5_engine.strategy import Strategy


class SimpleSmaStrategy(Strategy):
    """Buy when fast SMA crosses above slow SMA and sell on the reverse cross."""

    name = "Simple SMA Cross"

    def __init__(self, fast: int = 5, slow: int = 20, volume: float = 0.01):
        super().__init__(fast=fast, slow=slow, volume=volume)
        if fast >= slow or fast < 2:
            raise ValueError("fast 必须小于 slow，且至少为 2")
        self.fast, self.slow, self.volume = fast, slow, volume
        self.closes: list[float] = []
        self.previous_signal: Side | None = None

    def on_start(self, ctx):
        super().on_start(ctx)
        self.closes.clear()
        self.previous_signal = None

    def on_bar(self, bar):
        self.closes.append(float(bar.close))
        if len(self.closes) < self.slow:
            return
        fast_sma = sum(self.closes[-self.fast:]) / self.fast
        slow_sma = sum(self.closes[-self.slow:]) / self.slow
        signal = Side.BUY if fast_sma > slow_sma else Side.SELL
        if signal == self.previous_signal:
            return
        positions = self.ctx.broker.positions(bar.symbol)
        if positions and positions[0].side == signal:
            self.previous_signal = signal
            return
        self.ctx.broker.send_order(OrderRequest(bar.symbol, signal, OrderType.MARKET, self.volume, comment=self.name))
        self.previous_signal = signal
