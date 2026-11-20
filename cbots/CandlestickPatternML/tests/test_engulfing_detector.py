"""Boundary tests for engulfing-rules-v1."""

from datetime import datetime, timedelta, timezone

import pytest

from candlestick_ml.domain import Candle, PatternDirection
from candlestick_ml.patterns.engulfing import EngulfingDetector


START = datetime(2024, 1, 2, 10, tzinfo=timezone.utc)


def candle(
    hour: int,
    open_price: float,
    high: float,
    low: float,
    close: float,
    tick_volume: int = 100,
) -> Candle:
    """Create one UTC H1 test candle."""

    return Candle(START + timedelta(hours=hour), open_price, high, low, close, tick_volume)


def test_detects_bullish_engulfing_and_stable_signal_id() -> None:
    """The frozen bullish example must produce one stable identity."""

    previous = candle(0, 100, 101, 97, 98)
    current = candle(1, 97.5, 102, 97, 101)

    first = EngulfingDetector.detect(previous, current)
    second = EngulfingDetector.detect(previous, current)

    assert first.direction is PatternDirection.BULLISH
    assert first.signal_id == "ENGULFING-V1|XAUUSD|Hour|2024-01-02T11:00:00.0000000Z|bullish"
    assert second == first


def test_detects_bearish_engulfing() -> None:
    """The frozen bearish example must remain directionally exclusive."""

    result = EngulfingDetector.detect(
        candle(0, 98, 101, 97, 100),
        candle(1, 100.5, 101, 96, 97.5),
    )

    assert result.direction is PatternDirection.BEARISH
    assert result.is_pattern


@pytest.mark.parametrize(
    ("previous", "current"),
    [
        (candle(0, 99, 101, 97, 99), candle(1, 98, 102, 97, 101)),
        (candle(0, 100, 101, 97, 98), candle(1, 99, 102, 97, 99)),
    ],
)
def test_rejects_doji_on_either_side(previous: Candle, current: Candle) -> None:
    """A doji cannot be the previous or engulfing body."""

    assert EngulfingDetector.detect(previous, current).direction is PatternDirection.NONE


def test_rejects_identical_body_boundaries() -> None:
    """Equal boundaries on both sides do not satisfy strict extension."""

    result = EngulfingDetector.detect(
        candle(0, 100, 101, 97, 98),
        candle(1, 98, 101, 97, 100),
    )

    assert result.direction is PatternDirection.NONE


def test_accepts_one_equal_boundary_and_one_strict_extension() -> None:
    """One inclusive edge is allowed when the other edge extends strictly."""

    result = EngulfingDetector.detect(
        candle(0, 100, 101, 97, 98),
        candle(1, 98, 102, 97, 101),
    )

    assert result.direction is PatternDirection.BULLISH


def test_rejects_shadow_only_engulfing() -> None:
    """High-low engulfing without body engulfing is not a valid event."""

    result = EngulfingDetector.detect(
        candle(0, 100, 101, 97, 98),
        candle(1, 98.5, 102, 96, 99.5),
    )

    assert result.direction is PatternDirection.NONE


def test_accepts_exact_body_ratio_boundaries() -> None:
    """The 0.20 and 0.50 body-ratio equalities are inclusive."""

    previous = candle(0, 100, 105, 95, 98)
    current = candle(1, 98, 106, 94, 104)

    result = EngulfingDetector.detect(previous, current)

    assert previous.body_ratio == pytest.approx(0.20)
    assert current.body_ratio == pytest.approx(0.50)
    assert result.direction is PatternDirection.BULLISH


def test_rejects_body_ratio_below_boundary() -> None:
    """Either body-ratio minimum failing must reject the pattern."""

    previous_too_small = candle(0, 100, 105, 95, 98.1)
    current = candle(1, 98, 106, 94, 104)
    current_too_small = candle(1, 97.5, 107, 93, 103.5)

    assert EngulfingDetector.detect(previous_too_small, current).direction is PatternDirection.NONE
    assert EngulfingDetector.detect(candle(0, 100, 105, 95, 98), current_too_small).direction is PatternDirection.NONE


@pytest.mark.parametrize(
    "invalid",
    [
        candle(0, 100, 100, 100, 100),
        candle(0, 100, 99, 97, 98),
        candle(0, 100, 101, 99, float("nan")),
        candle(0, 100, float("inf"), 99, 100),
        candle(0, -1, 1, -2, 0.5),
        candle(0, 100, 101, 99, 100, tick_volume=-1),
    ],
)
def test_rejects_invalid_market_data(invalid: Candle) -> None:
    """Invalid OHLC, finite values, prices, and volume are rejected explicitly."""

    result = EngulfingDetector.detect(invalid, candle(1, 97.5, 102, 97, 101))

    assert not result.is_valid_data
    assert result.rejection_reason == "invalid_ohlc"


def test_rejects_non_increasing_time() -> None:
    """The previous candle must open before the engulfing candle."""

    current = candle(0, 97.5, 102, 97, 101)
    result = EngulfingDetector.detect(candle(0, 100, 101, 97, 98), current)

    assert not result.is_valid_data
    assert result.rejection_reason == "invalid_time_order"


def test_rejects_non_utc_time() -> None:
    """Naive timestamps cannot enter the deterministic signal identity."""

    previous = Candle(datetime(2024, 1, 2, 10), 100, 101, 97, 98, 100)
    result = EngulfingDetector.detect(previous, candle(1, 97.5, 102, 97, 101))

    assert not result.is_valid_data
    assert result.rejection_reason == "invalid_ohlc"
