"""Deterministic implementation of engulfing-rules-v1."""

from __future__ import annotations

from dataclasses import dataclass

from candlestick_ml.domain import Candle, PatternDirection


@dataclass(frozen=True, slots=True)
class EngulfingDetection:
    """Result of evaluating two closed candles without future data."""

    direction: PatternDirection
    is_valid_data: bool
    signal_id: str | None
    rejection_reason: str | None

    @property
    def is_pattern(self) -> bool:
        """Return whether one unique engulfing direction was detected."""

        return self.direction is not PatternDirection.NONE


class EngulfingDetector:
    """Detect bullish or bearish body engulfing patterns using frozen v1 rules."""

    RULE_VERSION = "ENGULFING-V1"
    PREVIOUS_MIN_BODY_RATIO = 0.20
    ENGULFING_MIN_BODY_RATIO = 0.50

    @classmethod
    def detect(
        cls,
        previous: Candle,
        engulfing: Candle,
        canonical_symbol: str = "XAUUSD",
        timeframe: str = "Hour",
    ) -> EngulfingDetection:
        """Evaluate one pair and return a mutually exclusive deterministic result."""

        if not previous.is_valid or not engulfing.is_valid:
            return EngulfingDetection(PatternDirection.NONE, False, None, "invalid_ohlc")
        if not canonical_symbol or not timeframe:
            return EngulfingDetection(PatternDirection.NONE, False, None, "invalid_metadata")
        if previous.open_time_utc >= engulfing.open_time_utc:
            return EngulfingDetection(PatternDirection.NONE, False, None, "invalid_time_order")

        bullish = cls._is_bullish(previous, engulfing)
        bearish = cls._is_bearish(previous, engulfing)
        if bullish and bearish:
            return EngulfingDetection(PatternDirection.NONE, False, None, "ambiguous_direction")
        if not bullish and not bearish:
            return EngulfingDetection(PatternDirection.NONE, True, None, "no_pattern")

        direction = PatternDirection.BULLISH if bullish else PatternDirection.BEARISH
        signal_id = "|".join(
            (
                cls.RULE_VERSION,
                canonical_symbol,
                timeframe,
                engulfing.utc_round_trip(),
                direction.value,
            )
        )
        return EngulfingDetection(direction, True, signal_id, None)

    @classmethod
    def _is_bullish(cls, previous: Candle, engulfing: Candle) -> bool:
        """Apply the frozen bullish body-engulfing inequalities."""

        return (
            previous.is_bearish
            and engulfing.is_bullish
            and previous.body_ratio >= cls.PREVIOUS_MIN_BODY_RATIO
            and engulfing.body_ratio >= cls.ENGULFING_MIN_BODY_RATIO
            and engulfing.open <= previous.close
            and engulfing.close >= previous.open
            and engulfing.body >= previous.body
            and (engulfing.open < previous.close or engulfing.close > previous.open)
        )

    @classmethod
    def _is_bearish(cls, previous: Candle, engulfing: Candle) -> bool:
        """Apply the frozen bearish body-engulfing inequalities."""

        return (
            previous.is_bullish
            and engulfing.is_bearish
            and previous.body_ratio >= cls.PREVIOUS_MIN_BODY_RATIO
            and engulfing.body_ratio >= cls.ENGULFING_MIN_BODY_RATIO
            and engulfing.open >= previous.close
            and engulfing.close <= previous.open
            and engulfing.body >= previous.body
            and (engulfing.open > previous.close or engulfing.close < previous.open)
        )
