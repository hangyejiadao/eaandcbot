"""Numerical tests for causal feature-schema-v1 calculations."""

from datetime import datetime, timedelta, timezone
from math import sin

import pytest

from candlestick_ml.domain import Candle, PatternDirection
from candlestick_ml.features.calculator import (
    EVENT_FEATURE_NAMES,
    SEQUENCE_FEATURE_NAMES,
    calculate_event_features,
    calculate_segment_bar_features,
    sequence_window,
)


START = datetime(2022, 1, 1, tzinfo=timezone.utc)


def candles(count: int = 150) -> list[Candle]:
    """Create one uninterrupted causal feature segment with a final engulfing event."""

    values: list[Candle] = []
    for index in range(count):
        close = 100.0 + 0.1 * index + 0.2 * sin(index / 5.0)
        open_price = close - 0.05
        values.append(
            Candle(
                START + timedelta(hours=index),
                open_price,
                close + 0.5,
                open_price - 0.5,
                close,
                100 + index,
            )
        )
    values[119] = Candle(START + timedelta(hours=119), 102.0, 102.5, 99.5, 100.0, 219)
    values[120] = Candle(START + timedelta(hours=120), 99.5, 103.5, 99.0, 103.0, 220)
    return values


def test_event_and_sequence_features_match_frozen_dimensions() -> None:
    """One warmed candidate must produce exactly 34 and 60x20 values."""

    market = candles()
    calculated = calculate_segment_bar_features(market)
    event = calculate_event_features(market, calculated, 120, PatternDirection.BULLISH)
    sequence = sequence_window(calculated, 120)

    assert event is not None and len(event) == len(EVENT_FEATURE_NAMES) == 34
    assert sequence is not None and len(sequence) == 60
    assert all(len(step) == len(SEQUENCE_FEATURE_NAMES) == 20 for step in sequence)
    assert event[0] == 1.0


def test_future_changes_do_not_change_signal_features() -> None:
    """Bars after the signal index cannot alter its event or sequence inputs."""

    original = candles()
    changed = candles()
    for index in range(121, len(changed)):
        candle = changed[index]
        changed[index] = Candle(candle.open_time_utc, 200, 205, 195, 202, candle.tick_volume)

    original_calculated = calculate_segment_bar_features(original)
    changed_calculated = calculate_segment_bar_features(changed)

    assert calculate_event_features(original, original_calculated, 120, PatternDirection.BULLISH) == pytest.approx(
        calculate_event_features(changed, changed_calculated, 120, PatternDirection.BULLISH)
    )
    original_sequence = sequence_window(original_calculated, 120)
    changed_sequence = sequence_window(changed_calculated, 120)
    assert original_sequence is not None and changed_sequence is not None
    for original_step, changed_step in zip(original_sequence, changed_sequence, strict=True):
        assert original_step == pytest.approx(changed_step)
