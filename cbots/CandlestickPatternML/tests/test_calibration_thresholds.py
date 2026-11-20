"""Tests for frozen probability calibration and threshold selection."""

from datetime import datetime, timedelta, timezone

import numpy as np
import pytest

from candlestick_ml.models.calibration import (
    ValidationTradeRecord,
    best_coverage_policy,
    best_trade_gate_policy,
    evaluate_quality_threshold_grid,
    evaluate_threshold_policy,
    select_temperature,
    temperature_scale,
)


def test_temperature_scale_preserves_probabilities_at_one() -> None:
    """Temperature one must be an identity transformation within numeric precision."""

    probabilities = np.asarray([[0.2, 0.3, 0.5], [0.7, 0.2, 0.1]])

    scaled = temperature_scale(probabilities, 1.0)

    assert scaled == pytest.approx(probabilities)
    assert scaled.sum(axis=1) == pytest.approx([1.0, 1.0])


def test_temperature_selection_can_reduce_overconfidence() -> None:
    """The frozen grid must select a softer temperature for wrong confident rows."""

    labels = np.asarray([0, 1, 2, 0, 1, 2])
    probabilities = np.asarray(
        [
            [0.95, 0.03, 0.02],
            [0.95, 0.03, 0.02],
            [0.02, 0.03, 0.95],
            [0.03, 0.95, 0.02],
            [0.02, 0.95, 0.03],
            [0.95, 0.03, 0.02],
        ]
    )

    result = select_temperature(labels, probabilities)

    assert result.temperature > 1.0
    assert result.probabilities.sum(axis=1) == pytest.approx(np.ones(6))


def test_threshold_policy_enforces_direction_and_conservative_overlap() -> None:
    """Only directional argmax rows may trade and label windows may not overlap."""

    start = datetime(2023, 1, 1, tzinfo=timezone.utc)
    records = tuple(
        ValidationTradeRecord(
            signal_id=f"signal-{index}",
            signal_time_utc=start + timedelta(hours=index * 3),
            label_end_time_utc=start + timedelta(hours=index * 3 + 5),
            label_value=index % 3,
            short_net_r=1.0,
            long_net_r=2.0,
        )
        for index in range(4)
    )
    probabilities = np.asarray(
        [
            [0.70, 0.20, 0.10],
            [0.75, 0.15, 0.10],
            [0.10, 0.80, 0.10],
            [0.10, 0.15, 0.75],
        ]
    )

    metrics = evaluate_threshold_policy(records, probabilities, 0.60, 0.20)

    assert metrics.trade_count == 2
    assert metrics.short_count == 1
    assert metrics.long_count == 1
    assert metrics.net_r == pytest.approx(3.0)
    assert not metrics.passes_trade_gate
    assert best_trade_gate_policy((metrics,)) is None


def test_best_coverage_fallback_reports_the_largest_failed_policy() -> None:
    """A missing count-qualified policy must not be represented by a zero-trade row."""

    start = datetime(2023, 1, 1, tzinfo=timezone.utc)
    records = tuple(
        ValidationTradeRecord(
            signal_id=f"signal-{index}",
            signal_time_utc=start + timedelta(days=index),
            label_end_time_utc=start + timedelta(days=index, hours=1),
            label_value=0,
            short_net_r=-1.0,
            long_net_r=-1.0,
        )
        for index in range(3)
    )
    active = evaluate_threshold_policy(records, np.asarray([[0.8, 0.1, 0.1]] * 3), 0.6, 0.1)
    empty = evaluate_threshold_policy(records, np.asarray([[0.4, 0.3, 0.3]] * 3), 0.6, 0.1)

    assert best_coverage_policy((empty, active)).trade_count == 3


def test_quality_threshold_grid_filters_low_expected_net_r() -> None:
    """The LSTM decision grid must apply the quality head before booking a trade."""

    start = datetime(2023, 1, 1, tzinfo=timezone.utc)
    records = tuple(
        ValidationTradeRecord(
            signal_id=f"signal-{index}",
            signal_time_utc=start + timedelta(days=index),
            label_end_time_utc=start + timedelta(days=index, hours=1),
            label_value=0,
            short_net_r=1.0,
            long_net_r=-1.0,
        )
        for index in range(2)
    )
    probabilities = np.asarray([[0.8, 0.1, 0.1], [0.8, 0.1, 0.1]])
    quality = np.asarray([0.1, 0.9])

    results = evaluate_quality_threshold_grid(records, probabilities, quality)
    strict = next(
        result
        for result in results
        if result.probability_threshold == 0.6
        and result.minimum_probability_edge == 0.1
        and result.minimum_expected_net_r == 0.75
    )

    assert strict.trade_count == 1
