"""Tests for independent cost-complete long and short candidate labels."""

from datetime import datetime, timedelta, timezone

from candlestick_ml.domain import Candle
from candlestick_ml.labels.generator import CandidateLabelGenerator
from candlestick_ml.patterns.engulfing import EngulfingDetector


START = datetime(2022, 1, 1, tzinfo=timezone.utc)


def test_clear_long_path_produces_long_label() -> None:
    """A long target and short stop with sufficient edge must label Long."""

    previous = Candle(START, 100, 101, 97, 98, 100)
    current = Candle(START + timedelta(hours=1), 97.5, 102, 97, 101, 100)
    detection = EngulfingDetector.detect(previous, current)
    future = [Candle(START + timedelta(hours=2), 101, 112, 100, 110, 100)]
    future.extend(
        Candle(START + timedelta(hours=2 + index), 110, 111, 109, 110, 100)
        for index in range(1, 12)
    )

    label = CandidateLabelGenerator().generate(detection, previous, current, 2.0, future)

    assert label is not None
    assert label.direction_label == "long"
    assert label.direction_label_value == 2
    assert label.long_outcome.net_r > 1.0
    assert label.short_outcome.net_r < 0
    assert label.best_net_r == label.long_outcome.net_r


def test_incomplete_future_window_has_no_label() -> None:
    """Fewer than 12 future bars cannot produce a main dataset label."""

    previous = Candle(START, 100, 101, 97, 98, 100)
    current = Candle(START + timedelta(hours=1), 97.5, 102, 97, 101, 100)
    detection = EngulfingDetector.detect(previous, current)
    future = [Candle(START + timedelta(hours=2), 101, 102, 100, 101, 100)] * 11

    assert CandidateLabelGenerator().generate(detection, previous, current, 2.0, future) is None
