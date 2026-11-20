"""Deterministic signal and position lifecycle for engulfing-rules-v1."""

from __future__ import annotations

from dataclasses import dataclass
from enum import Enum
from math import isfinite

from candlestick_ml.domain import PatternDirection
from candlestick_ml.patterns.engulfing import EngulfingDetection


class SignalState(str, Enum):
    """Lifecycle state of one stable engulfing signal identity."""

    AWAITING_NEXT_BAR = "awaiting_next_bar"
    POSITION_OPEN = "position_open"
    CLOSED = "closed"
    EXPIRED = "expired"
    REJECTED = "rejected"


class RejectionReason(str, Enum):
    """Conservative reasons that prevent one signal from opening a position."""

    INVALID_ATR = "invalid_atr"
    POSITION_LIMIT = "position_limit"
    INVALID_LEVELS = "invalid_levels"
    COST_FILTER = "cost_filter"


class ExitReason(str, Enum):
    """Frozen position exit reason."""

    STOP_LOSS = "stop_loss"
    TAKE_PROFIT = "take_profit"
    TIME_EXIT = "time_exit"


@dataclass(frozen=True, slots=True)
class ExecutableBar:
    """One already selected executable Bid or Ask OHLC bar."""

    open: float
    high: float
    low: float
    close: float

    @property
    def is_valid(self) -> bool:
        """Validate finite positive executable OHLC invariants."""

        values = (self.open, self.high, self.low, self.close)
        return (
            all(isfinite(value) and value > 0 for value in values)
            and self.high >= max(self.open, self.close)
            and self.low <= min(self.open, self.close)
            and self.high >= self.low
        )


@dataclass(slots=True)
class TradeEvent:
    """Mutable lifecycle record for one unique signal without broker side effects."""

    detection: EngulfingDetection
    atr_at_signal: float
    state: SignalState
    rejection_reason: RejectionReason | None = None
    entry_price: float | None = None
    stop_price: float | None = None
    take_profit_price: float | None = None
    exit_price: float | None = None
    exit_reason: ExitReason | None = None
    bars_held: int = 0

    @property
    def signal_id(self) -> str:
        """Return the non-null identity guaranteed by registration."""

        if self.detection.signal_id is None:
            raise RuntimeError("Registered trade event is missing signal_id")
        return self.detection.signal_id


class EngulfingStateMachine:
    """Manage idempotent signals and one deterministic baseline position."""

    TAKE_PROFIT_R = 2.0
    MAX_HOLDING_BARS = 12

    def __init__(self) -> None:
        """Initialize an empty signal registry with no open position."""

        self._events: dict[str, TradeEvent] = {}
        self._open_signal_id: str | None = None

    @property
    def open_position(self) -> TradeEvent | None:
        """Return the current position event, if one exists."""

        return self._events.get(self._open_signal_id) if self._open_signal_id else None

    @property
    def events(self) -> tuple[TradeEvent, ...]:
        """Return all signal events in insertion order for unbiased logging."""

        return tuple(self._events.values())

    def register(self, detection: EngulfingDetection, atr_at_signal: float) -> tuple[TradeEvent, bool]:
        """Register one detected pattern and return the event plus creation flag."""

        if not detection.is_pattern or detection.signal_id is None:
            raise ValueError("Only a detected engulfing pattern can be registered")
        existing = self._events.get(detection.signal_id)
        if existing is not None:
            return existing, False

        if not isfinite(atr_at_signal) or atr_at_signal <= 0:
            event = TradeEvent(
                detection,
                atr_at_signal,
                SignalState.REJECTED,
                rejection_reason=RejectionReason.INVALID_ATR,
            )
        elif self._open_signal_id is not None:
            event = TradeEvent(
                detection,
                atr_at_signal,
                SignalState.REJECTED,
                rejection_reason=RejectionReason.POSITION_LIMIT,
            )
        else:
            event = TradeEvent(detection, atr_at_signal, SignalState.AWAITING_NEXT_BAR)
        self._events[detection.signal_id] = event
        return event, True

    def expire(self, signal_id: str) -> TradeEvent:
        """Expire a signal that received no valid quote in its next bar."""

        event = self._require_state(signal_id, SignalState.AWAITING_NEXT_BAR)
        event.state = SignalState.EXPIRED
        return event

    def reject(self, signal_id: str, reason: RejectionReason) -> TradeEvent:
        """Reject an awaiting signal through one explicit deterministic gate."""

        event = self._require_state(signal_id, SignalState.AWAITING_NEXT_BAR)
        event.state = SignalState.REJECTED
        event.rejection_reason = reason
        return event

    def enter(self, signal_id: str, entry_price: float, stop_price: float) -> TradeEvent:
        """Open one baseline position using externally calculated executable levels."""

        event = self._require_state(signal_id, SignalState.AWAITING_NEXT_BAR)
        if self._open_signal_id is not None:
            event.state = SignalState.REJECTED
            event.rejection_reason = RejectionReason.POSITION_LIMIT
            return event
        if not self._valid_levels(event.detection.direction, entry_price, stop_price):
            event.state = SignalState.REJECTED
            event.rejection_reason = RejectionReason.INVALID_LEVELS
            return event

        risk = abs(entry_price - stop_price)
        event.entry_price = entry_price
        event.stop_price = stop_price
        event.take_profit_price = (
            entry_price + self.TAKE_PROFIT_R * risk
            if event.detection.direction is PatternDirection.BULLISH
            else entry_price - self.TAKE_PROFIT_R * risk
        )
        event.state = SignalState.POSITION_OPEN
        self._open_signal_id = signal_id
        return event

    def process_position_bar(self, signal_id: str, bar: ExecutableBar) -> TradeEvent:
        """Apply gap, stop, target, conflict, and time-exit rules to one bar."""

        event = self._require_state(signal_id, SignalState.POSITION_OPEN)
        if self._open_signal_id != signal_id:
            raise RuntimeError("Signal is not the active position")
        if not bar.is_valid:
            raise ValueError("Executable bar is invalid")
        if event.stop_price is None or event.take_profit_price is None:
            raise RuntimeError("Open position is missing frozen levels")

        event.bars_held += 1
        if event.detection.direction is PatternDirection.BULLISH:
            exit_result = self._long_exit(event, bar)
        else:
            exit_result = self._short_exit(event, bar)
        if exit_result is not None:
            reason, price = exit_result
            return self._close(event, reason, price)

        if event.bars_held >= self.MAX_HOLDING_BARS:
            return self._close(event, ExitReason.TIME_EXIT, bar.close)
        return event

    @staticmethod
    def _valid_levels(direction: PatternDirection, entry_price: float, stop_price: float) -> bool:
        """Validate finite positive directional entry and stop levels."""

        if not all(isfinite(value) and value > 0 for value in (entry_price, stop_price)):
            return False
        if direction is PatternDirection.BULLISH:
            return stop_price < entry_price
        if direction is PatternDirection.BEARISH:
            return stop_price > entry_price
        return False

    @staticmethod
    def _long_exit(event: TradeEvent, bar: ExecutableBar) -> tuple[ExitReason, float] | None:
        """Evaluate a long position on executable Bid OHLC."""

        assert event.stop_price is not None and event.take_profit_price is not None
        if bar.open <= event.stop_price:
            return ExitReason.STOP_LOSS, bar.open
        if bar.open >= event.take_profit_price:
            return ExitReason.TAKE_PROFIT, bar.open
        hit_stop = bar.low <= event.stop_price
        hit_target = bar.high >= event.take_profit_price
        if hit_stop:
            return ExitReason.STOP_LOSS, event.stop_price
        if hit_target:
            return ExitReason.TAKE_PROFIT, event.take_profit_price
        return None

    @staticmethod
    def _short_exit(event: TradeEvent, bar: ExecutableBar) -> tuple[ExitReason, float] | None:
        """Evaluate a short position on executable Ask OHLC."""

        assert event.stop_price is not None and event.take_profit_price is not None
        if bar.open >= event.stop_price:
            return ExitReason.STOP_LOSS, bar.open
        if bar.open <= event.take_profit_price:
            return ExitReason.TAKE_PROFIT, bar.open
        hit_stop = bar.high >= event.stop_price
        hit_target = bar.low <= event.take_profit_price
        if hit_stop:
            return ExitReason.STOP_LOSS, event.stop_price
        if hit_target:
            return ExitReason.TAKE_PROFIT, event.take_profit_price
        return None

    def _close(self, event: TradeEvent, reason: ExitReason, price: float) -> TradeEvent:
        """Close the active position once and release the single-position slot."""

        event.state = SignalState.CLOSED
        event.exit_reason = reason
        event.exit_price = price
        self._open_signal_id = None
        return event

    def _require_state(self, signal_id: str, expected: SignalState) -> TradeEvent:
        """Return a registered event only when it is in the requested state."""

        event = self._events.get(signal_id)
        if event is None:
            raise KeyError(f"Unknown signal_id: {signal_id}")
        if event.state is not expected:
            raise RuntimeError(f"Signal state is {event.state.value}, expected {expected.value}")
        return event
