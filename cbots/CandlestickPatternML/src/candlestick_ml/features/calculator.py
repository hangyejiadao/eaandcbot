"""Causal numerical implementation of engulfing-feature-schema-v1."""

from __future__ import annotations

from dataclasses import dataclass
from math import cos, log1p, pi, sin, sqrt

from candlestick_ml.baseline.backtest import WilderAtr
from candlestick_ml.domain import Candle, PatternDirection


EVENT_FEATURE_NAMES = (
    "pattern_direction",
    "previous_body_ratio",
    "engulfing_body_ratio",
    "body_size_ratio",
    "previous_range_atr",
    "engulfing_range_atr",
    "two_bar_range_atr",
    "previous_upper_shadow_ratio",
    "previous_lower_shadow_ratio",
    "engulfing_upper_shadow_ratio",
    "engulfing_lower_shadow_ratio",
    "engulfing_close_location",
    "pattern_invalidation_distance_atr",
    "return_1",
    "return_3",
    "return_6",
    "return_12",
    "return_24",
    "ema20_distance_atr",
    "ema50_distance_atr",
    "ema20_ema50_spread_atr",
    "ema20_slope_5_atr",
    "rsi14_scaled",
    "atr14_close_ratio",
    "atr_percentile_100",
    "bollinger_width_20_close_ratio",
    "bollinger_width_percentile_100",
    "distance_to_high_20_atr",
    "distance_to_low_20_atr",
    "log_tick_volume_ratio_20",
    "utc_hour_sin",
    "utc_hour_cos",
    "weekday_sin",
    "weekday_cos",
)

SEQUENCE_FEATURE_NAMES = (
    "open_return_1",
    "high_return_1",
    "low_return_1",
    "close_return_1",
    "body_ratio",
    "upper_shadow_ratio",
    "lower_shadow_ratio",
    "close_location",
    "true_range_atr14",
    "atr14_close_ratio",
    "ema20_distance_atr",
    "ema50_distance_atr",
    "ema20_slope_5_atr",
    "rsi14_scaled",
    "bollinger_width_20_close_ratio",
    "log_tick_volume_ratio_20",
    "utc_hour_sin",
    "utc_hour_cos",
    "weekday_sin",
    "weekday_cos",
)


@dataclass(frozen=True, slots=True)
class CalculatedBarFeatures:
    """Causal indicators and optional sequence vector for one valid bar."""

    true_range: float
    atr14: float | None
    ema20: float | None
    ema50: float | None
    rsi14_scaled: float | None
    bollinger_width: float | None
    sequence_features: tuple[float, ...] | None


class EmaState:
    """SMA-seeded exponential moving average."""

    def __init__(self, period: int) -> None:
        """Initialize one EMA period."""

        self.period = period
        self._seed: list[float] = []
        self.value: float | None = None

    def update(self, value: float) -> float | None:
        """Append one close and return EMA after complete SMA seed."""

        if self.value is None:
            self._seed.append(value)
            if len(self._seed) < self.period:
                return None
            self.value = sum(self._seed) / self.period
            return self.value
        alpha = 2.0 / (self.period + 1.0)
        self.value = alpha * value + (1.0 - alpha) * self.value
        return self.value


class RsiState:
    """Wilder RSI with explicit flat-market handling."""

    def __init__(self, period: int = 14) -> None:
        """Initialize RSI state before the first close difference."""

        self.period = period
        self._previous_close: float | None = None
        self._gains: list[float] = []
        self._losses: list[float] = []
        self._average_gain: float | None = None
        self._average_loss: float | None = None

    def update(self, close: float) -> float | None:
        """Append one close and return RSI scaled to [0, 1]."""

        if self._previous_close is None:
            self._previous_close = close
            return None
        change = close - self._previous_close
        self._previous_close = close
        gain = max(change, 0.0)
        loss = max(-change, 0.0)
        if self._average_gain is None or self._average_loss is None:
            self._gains.append(gain)
            self._losses.append(loss)
            if len(self._gains) < self.period:
                return None
            self._average_gain = sum(self._gains) / self.period
            self._average_loss = sum(self._losses) / self.period
        else:
            self._average_gain = ((self.period - 1) * self._average_gain + gain) / self.period
            self._average_loss = ((self.period - 1) * self._average_loss + loss) / self.period
        if self._average_gain == 0 and self._average_loss == 0:
            return 0.5
        if self._average_loss == 0:
            return 1.0
        relative_strength = self._average_gain / self._average_loss
        return (100.0 - 100.0 / (1.0 + relative_strength)) / 100.0


def calculate_segment_bar_features(candles: list[Candle]) -> list[CalculatedBarFeatures]:
    """Calculate all causal bar indicators inside one uninterrupted segment."""

    atr_state = WilderAtr(14)
    ema20_state = EmaState(20)
    ema50_state = EmaState(50)
    rsi_state = RsiState(14)
    closes: list[float] = []
    log_volumes: list[float] = []
    ema20_values: list[float | None] = []
    results: list[CalculatedBarFeatures] = []
    previous_close: float | None = None
    for candle in candles:
        true_range = candle.range if previous_close is None else max(
            candle.range,
            abs(candle.high - previous_close),
            abs(candle.low - previous_close),
        )
        previous_close = candle.close
        closes.append(candle.close)
        log_volumes.append(log1p(candle.tick_volume))
        atr14 = atr_state.update(candle)
        ema20 = ema20_state.update(candle.close)
        ema50 = ema50_state.update(candle.close)
        ema20_values.append(ema20)
        rsi14 = rsi_state.update(candle.close)
        bollinger_width = _bollinger_width(closes)
        sequence = _sequence_vector(
            candles,
            len(results),
            true_range,
            atr14,
            ema20,
            ema50,
            ema20_values,
            rsi14,
            bollinger_width,
            log_volumes,
        )
        results.append(
            CalculatedBarFeatures(
                true_range=true_range,
                atr14=atr14,
                ema20=ema20,
                ema50=ema50,
                rsi14_scaled=rsi14,
                bollinger_width=bollinger_width,
                sequence_features=sequence,
            )
        )
    return results


def calculate_event_features(
    candles: list[Candle],
    calculated: list[CalculatedBarFeatures],
    index: int,
    direction: PatternDirection,
) -> tuple[float, ...] | None:
    """Calculate the 34 ordered candidate features at one signal close."""

    if index < 1 or direction is PatternDirection.NONE:
        return None
    current = candles[index]
    previous = candles[index - 1]
    bar = calculated[index]
    atr = bar.atr14
    if atr is None or atr <= 0 or index < 24:
        return None
    ema20 = bar.ema20
    ema50 = bar.ema50
    rsi = bar.rsi14_scaled
    width = bar.bollinger_width
    if ema20 is None or ema50 is None or rsi is None or width is None:
        return None
    ema20_past = calculated[index - 5].ema20
    if ema20_past is None:
        return None
    atr_window = [item.atr14 for item in calculated[index - 99 : index + 1]]
    width_window = [item.bollinger_width for item in calculated[index - 99 : index + 1]]
    if len(atr_window) != 100 or len(width_window) != 100 or any(value is None for value in atr_window + width_window):
        return None
    high20 = max(candle.high for candle in candles[index - 19 : index + 1])
    low20 = min(candle.low for candle in candles[index - 19 : index + 1])
    log_volume_window = [log1p(candle.tick_volume) for candle in candles[index - 19 : index + 1]]
    direction_value = 1.0 if direction is PatternDirection.BULLISH else -1.0
    invalidation = (
        current.close - (min(previous.low, current.low) - 0.10 * atr)
        if direction is PatternDirection.BULLISH
        else (max(previous.high, current.high) + 0.10 * atr) - current.close
    )
    values = (
        direction_value,
        previous.body_ratio,
        current.body_ratio,
        current.body / previous.body,
        previous.range / atr,
        current.range / atr,
        (max(previous.high, current.high) - min(previous.low, current.low)) / atr,
        _upper_shadow_ratio(previous),
        _lower_shadow_ratio(previous),
        _upper_shadow_ratio(current),
        _lower_shadow_ratio(current),
        (current.close - current.low) / current.range,
        invalidation / atr,
        current.close / candles[index - 1].close - 1.0,
        current.close / candles[index - 3].close - 1.0,
        current.close / candles[index - 6].close - 1.0,
        current.close / candles[index - 12].close - 1.0,
        current.close / candles[index - 24].close - 1.0,
        (current.close - ema20) / atr,
        (current.close - ema50) / atr,
        (ema20 - ema50) / atr,
        (ema20 - ema20_past) / atr,
        rsi,
        atr / current.close,
        _inclusive_percentile([float(value) for value in atr_window], atr),
        width,
        _inclusive_percentile([float(value) for value in width_window], width),
        (high20 - current.close) / atr,
        (current.close - low20) / atr,
        log1p(current.tick_volume) - sum(log_volume_window) / 20.0,
        sin(2.0 * pi * current.open_time_utc.hour / 24.0),
        cos(2.0 * pi * current.open_time_utc.hour / 24.0),
        sin(2.0 * pi * current.open_time_utc.weekday() / 7.0),
        cos(2.0 * pi * current.open_time_utc.weekday() / 7.0),
    )
    return values if len(values) == len(EVENT_FEATURE_NAMES) else None


def sequence_window(
    calculated: list[CalculatedBarFeatures],
    end_index: int,
    length: int = 60,
) -> tuple[tuple[float, ...], ...] | None:
    """Return one complete causal LSTM sequence ending at the signal bar."""

    start = end_index - length + 1
    if start < 0:
        return None
    vectors = [item.sequence_features for item in calculated[start : end_index + 1]]
    if len(vectors) != length or any(vector is None for vector in vectors):
        return None
    return tuple(vector for vector in vectors if vector is not None)


def _sequence_vector(
    candles: list[Candle],
    index: int,
    true_range: float,
    atr: float | None,
    ema20: float | None,
    ema50: float | None,
    ema20_values: list[float | None],
    rsi: float | None,
    width: float | None,
    log_volumes: list[float],
) -> tuple[float, ...] | None:
    """Calculate one ordered 20-value LSTM time-step vector."""

    if index < 49 or atr is None or atr <= 0 or ema20 is None or ema50 is None or rsi is None or width is None:
        return None
    ema20_past = ema20_values[index - 5]
    if ema20_past is None or index < 19:
        return None
    candle = candles[index]
    previous_close = candles[index - 1].close
    log_volume_mean = sum(log_volumes[index - 19 : index + 1]) / 20.0
    values = (
        candle.open / previous_close - 1.0,
        candle.high / previous_close - 1.0,
        candle.low / previous_close - 1.0,
        candle.close / previous_close - 1.0,
        candle.body_ratio,
        _upper_shadow_ratio(candle),
        _lower_shadow_ratio(candle),
        (candle.close - candle.low) / candle.range,
        true_range / atr,
        atr / candle.close,
        (candle.close - ema20) / atr,
        (candle.close - ema50) / atr,
        (ema20 - ema20_past) / atr,
        rsi,
        width,
        log1p(candle.tick_volume) - log_volume_mean,
        sin(2.0 * pi * candle.open_time_utc.hour / 24.0),
        cos(2.0 * pi * candle.open_time_utc.hour / 24.0),
        sin(2.0 * pi * candle.open_time_utc.weekday() / 7.0),
        cos(2.0 * pi * candle.open_time_utc.weekday() / 7.0),
    )
    return values if len(values) == len(SEQUENCE_FEATURE_NAMES) else None


def _bollinger_width(closes: list[float]) -> float | None:
    """Return four population standard deviations divided by current close."""

    if len(closes) < 20:
        return None
    window = closes[-20:]
    mean = sum(window) / 20.0
    variance = sum((value - mean) ** 2 for value in window) / 20.0
    return 4.0 * sqrt(variance) / closes[-1]


def _inclusive_percentile(values: list[float], current: float) -> float:
    """Return inclusive empirical rank inside a complete fixed window."""

    return sum(value <= current for value in values) / len(values)


def _upper_shadow_ratio(candle: Candle) -> float:
    """Return upper shadow divided by the positive candle range."""

    return (candle.high - max(candle.open, candle.close)) / candle.range


def _lower_shadow_ratio(candle: Candle) -> float:
    """Return lower shadow divided by the positive candle range."""

    return (min(candle.open, candle.close) - candle.low) / candle.range
