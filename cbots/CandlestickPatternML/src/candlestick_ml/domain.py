"""Immutable domain values shared by deterministic pattern research."""

from __future__ import annotations

from dataclasses import dataclass
from datetime import datetime, timezone
from enum import Enum
from math import isfinite


class PatternDirection(str, Enum):
    """Direction of a mutually exclusive candlestick pattern."""

    NONE = "none"
    BULLISH = "bullish"
    BEARISH = "bearish"


@dataclass(frozen=True, slots=True)
class Candle:
    """One unrounded UTC OHLC bar used by deterministic pattern rules."""

    open_time_utc: datetime
    open: float
    high: float
    low: float
    close: float
    tick_volume: int = 0

    @property
    def body(self) -> float:
        """Return the absolute candle body size."""

        return abs(self.close - self.open)

    @property
    def range(self) -> float:
        """Return the full high-low range."""

        return self.high - self.low

    @property
    def body_ratio(self) -> float:
        """Return body divided by range, or NaN when the range is invalid."""

        return self.body / self.range if self.range > 0 else float("nan")

    @property
    def is_bullish(self) -> bool:
        """Return whether close is strictly above open."""

        return self.close > self.open

    @property
    def is_bearish(self) -> bool:
        """Return whether close is strictly below open."""

        return self.close < self.open

    @property
    def is_valid(self) -> bool:
        """Validate UTC, finite positive OHLC, range, and tick volume invariants."""

        values = (self.open, self.high, self.low, self.close)
        return (
            self.open_time_utc.tzinfo is not None
            and self.open_time_utc.utcoffset() == timezone.utc.utcoffset(self.open_time_utc)
            and all(isfinite(value) and value > 0 for value in values)
            and self.high > self.low
            and self.high >= max(self.open, self.close)
            and self.low <= min(self.open, self.close)
            and self.tick_volume >= 0
        )

    def utc_round_trip(self) -> str:
        """Format UTC with seven fractional digits for future C# parity."""

        if self.open_time_utc.tzinfo is None:
            raise ValueError("open_time_utc must include a UTC offset")
        utc = self.open_time_utc.astimezone(timezone.utc)
        return utc.strftime("%Y-%m-%dT%H:%M:%S.") + f"{utc.microsecond:06d}0Z"
