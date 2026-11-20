"""Tests for the frozen engulfing signal and position lifecycle."""

from datetime import datetime, timedelta, timezone

import pytest

from candlestick_ml.baseline.state_machine import (
    EngulfingStateMachine,
    ExecutableBar,
    ExitReason,
    RejectionReason,
    SignalState,
)
from candlestick_ml.domain import Candle
from candlestick_ml.patterns.engulfing import EngulfingDetector


START = datetime(2024, 1, 2, 10, tzinfo=timezone.utc)


def detection(hour: int = 0, bullish: bool = True):
    """Create one valid deterministic detection."""

    if bullish:
        previous = Candle(START + timedelta(hours=hour), 100, 101, 97, 98, 100)
        current = Candle(START + timedelta(hours=hour + 1), 97.5, 102, 97, 101, 100)
    else:
        previous = Candle(START + timedelta(hours=hour), 98, 101, 97, 100, 100)
        current = Candle(START + timedelta(hours=hour + 1), 100.5, 101, 96, 97.5, 100)
    return EngulfingDetector.detect(previous, current)


def neutral_bar(price: float = 100.0) -> ExecutableBar:
    """Create one executable bar that does not reach distant levels."""

    return ExecutableBar(price, price + 0.2, price - 0.2, price + 0.1)


def test_registration_is_idempotent() -> None:
    """Replaying one SignalId must not create a second event."""

    machine = EngulfingStateMachine()
    first, first_created = machine.register(detection(), 2.0)
    second, second_created = machine.register(detection(), 2.0)

    assert first_created
    assert not second_created
    assert first is second
    assert len(machine.events) == 1


@pytest.mark.parametrize("atr", [0.0, -1.0, float("nan"), float("inf")])
def test_invalid_atr_rejects_signal(atr: float) -> None:
    """A pattern without a finite positive ATR cannot await entry."""

    event, _ = EngulfingStateMachine().register(detection(), atr)

    assert event.state is SignalState.REJECTED
    assert event.rejection_reason is RejectionReason.INVALID_ATR


def test_signal_expires_without_next_bar_quote() -> None:
    """A signal must not be carried beyond its next H1 bar."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)

    machine.expire(event.signal_id)

    assert event.state is SignalState.EXPIRED


def test_cost_gate_can_explicitly_reject_awaiting_signal() -> None:
    """A frozen external cost gate must produce a terminal logged rejection."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)

    machine.reject(event.signal_id, RejectionReason.COST_FILTER)

    assert event.state is SignalState.REJECTED
    assert event.rejection_reason is RejectionReason.COST_FILTER


def test_long_entry_freezes_two_r_target() -> None:
    """Long entry and stop must derive the exact frozen 2R target."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)

    machine.enter(event.signal_id, entry_price=101.0, stop_price=99.0)

    assert event.state is SignalState.POSITION_OPEN
    assert event.take_profit_price == 105.0
    assert machine.open_position is event


@pytest.mark.parametrize(
    ("entry", "stop"),
    [(0.0, 99.0), (101.0, 101.0), (101.0, 102.0), (float("nan"), 99.0)],
)
def test_invalid_long_levels_are_rejected(entry: float, stop: float) -> None:
    """Non-finite, non-positive, or wrong-side long stops must fail closed."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)

    machine.enter(event.signal_id, entry, stop)

    assert event.state is SignalState.REJECTED
    assert event.rejection_reason is RejectionReason.INVALID_LEVELS


def test_open_position_rejects_new_signal_but_keeps_event() -> None:
    """A second signal is logged and rejected while one position is open."""

    machine = EngulfingStateMachine()
    first, _ = machine.register(detection(), 2.0)
    machine.enter(first.signal_id, 101.0, 99.0)

    second, created = machine.register(detection(hour=2), 2.0)

    assert created
    assert second.state is SignalState.REJECTED
    assert second.rejection_reason is RejectionReason.POSITION_LIMIT
    assert len(machine.events) == 2


def test_same_bar_stop_target_conflict_uses_stop_first() -> None:
    """When one bar covers both levels the conservative stop wins."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)
    machine.enter(event.signal_id, 101.0, 99.0)

    machine.process_position_bar(event.signal_id, ExecutableBar(101.0, 106.0, 98.0, 104.0))

    assert event.state is SignalState.CLOSED
    assert event.exit_reason is ExitReason.STOP_LOSS
    assert event.exit_price == 99.0
    assert event.bars_held == 1


def test_long_gap_through_stop_uses_open_price() -> None:
    """A gap below the long stop realizes the first worse executable price."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)
    machine.enter(event.signal_id, 101.0, 99.0)

    machine.process_position_bar(event.signal_id, ExecutableBar(98.0, 99.0, 97.0, 98.5))

    assert event.exit_reason is ExitReason.STOP_LOSS
    assert event.exit_price == 98.0


def test_long_gap_beyond_target_uses_open_price() -> None:
    """A favorable gap exits at the first executable open rather than stale target."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)
    machine.enter(event.signal_id, 101.0, 99.0)

    machine.process_position_bar(event.signal_id, ExecutableBar(106.0, 107.0, 105.5, 106.5))

    assert event.exit_reason is ExitReason.TAKE_PROFIT
    assert event.exit_price == 106.0


def test_time_exit_occurs_on_twelfth_bar_close() -> None:
    """The entry bar counts as one and the twelfth close exits the trade."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)
    machine.enter(event.signal_id, 100.0, 90.0)

    for _ in range(11):
        machine.process_position_bar(event.signal_id, neutral_bar())
        assert event.state is SignalState.POSITION_OPEN
    machine.process_position_bar(event.signal_id, neutral_bar())

    assert event.state is SignalState.CLOSED
    assert event.exit_reason is ExitReason.TIME_EXIT
    assert event.exit_price == 100.1
    assert event.bars_held == 12


def test_short_stop_target_and_conflict_are_symmetric() -> None:
    """Short positions use Ask OHLC and the same stop-first conflict rule."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(bullish=False), 2.0)
    machine.enter(event.signal_id, entry_price=99.0, stop_price=101.0)

    assert event.take_profit_price == 95.0
    machine.process_position_bar(event.signal_id, ExecutableBar(99.0, 102.0, 94.0, 96.0))

    assert event.exit_reason is ExitReason.STOP_LOSS
    assert event.exit_price == 101.0


def test_closed_position_releases_single_position_slot() -> None:
    """A later signal may await entry only after the active position closes."""

    machine = EngulfingStateMachine()
    first, _ = machine.register(detection(), 2.0)
    machine.enter(first.signal_id, 101.0, 99.0)
    machine.process_position_bar(first.signal_id, ExecutableBar(101.0, 105.0, 100.0, 104.0))

    second, _ = machine.register(detection(hour=2), 2.0)

    assert first.exit_reason is ExitReason.TAKE_PROFIT
    assert machine.open_position is None
    assert second.state is SignalState.AWAITING_NEXT_BAR


def test_invalid_executable_bar_is_rejected_without_state_change() -> None:
    """Bad executable OHLC cannot silently close or advance a position."""

    machine = EngulfingStateMachine()
    event, _ = machine.register(detection(), 2.0)
    machine.enter(event.signal_id, 101.0, 99.0)

    with pytest.raises(ValueError):
        machine.process_position_bar(event.signal_id, ExecutableBar(101.0, 100.0, 99.0, 100.5))

    assert event.state is SignalState.POSITION_OPEN
    assert event.bars_held == 0
