"""Deterministic loader and structural auditor for Reference OHLC CSV data."""

from __future__ import annotations

import csv
from collections import Counter
from dataclasses import dataclass
from datetime import datetime, timedelta, timezone
from enum import Enum
from math import isfinite
from pathlib import Path

from candlestick_ml.domain import Candle


EXPECTED_FIELDS = (
    "open_time_utc",
    "open",
    "high",
    "low",
    "close",
    "tick_volume",
    "canonical_symbol",
    "broker_symbol",
    "timeframe",
    "source",
)


class GapKind(str, Enum):
    """Conservative classification of a gap between H1 open times."""

    SCHEDULED_SESSION_BREAK = "scheduled_session_break"
    WEEKEND_OR_EXTENDED_CLOSURE = "weekend_or_extended_closure"
    REQUIRES_CALENDAR_REVIEW = "requires_calendar_review"


@dataclass(frozen=True, slots=True)
class ReferenceHistoryRow:
    """One Reference OHLC row plus immutable source metadata."""

    candle: Candle
    canonical_symbol: str
    broker_symbol: str
    timeframe: str
    source: str


@dataclass(frozen=True, slots=True)
class HistoryGap:
    """One observed gap between adjacent normalized H1 rows."""

    previous_open_time_utc: datetime
    next_open_time_utc: datetime
    kind: GapKind

    @property
    def duration_hours(self) -> float:
        """Return the observed open-time distance in hours."""

        return (self.next_open_time_utc - self.previous_open_time_utc).total_seconds() / 3600.0


@dataclass(frozen=True, slots=True)
class HistoryAudit:
    """Complete non-mutating structural audit result."""

    row_count: int
    unique_row_count: int
    duplicate_count: int
    out_of_order_count: int
    non_finite_ohlc_count: int
    invalid_ohlc_count: int
    zero_range_times: tuple[datetime, ...]
    negative_tick_volume_count: int
    metadata_mismatch_count: int
    year_counts: dict[int, int]
    gaps: tuple[HistoryGap, ...]

    def gap_counts(self) -> dict[str, int]:
        """Return stable counts grouped by gap kind value."""

        counts = Counter(gap.kind.value for gap in self.gaps)
        return {kind.value: counts.get(kind.value, 0) for kind in GapKind}


def load_reference_history(path: Path) -> list[ReferenceHistoryRow]:
    """Load the frozen Reference OHLC CSV without sorting or repairing rows."""

    rows: list[ReferenceHistoryRow] = []
    with path.open("r", encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if tuple(reader.fieldnames or ()) != EXPECTED_FIELDS:
            raise ValueError(f"Unexpected CSV fields: {reader.fieldnames}")
        for line_number, values in enumerate(reader, start=2):
            try:
                timestamp = _parse_utc(values["open_time_utc"])
                candle = Candle(
                    timestamp,
                    float(values["open"]),
                    float(values["high"]),
                    float(values["low"]),
                    float(values["close"]),
                    int(values["tick_volume"]),
                )
            except (TypeError, ValueError) as error:
                raise ValueError(f"Invalid market data on line {line_number}") from error
            rows.append(
                ReferenceHistoryRow(
                    candle,
                    values["canonical_symbol"],
                    values["broker_symbol"],
                    values["timeframe"],
                    values["source"],
                )
            )
    if not rows:
        raise ValueError("Reference history is empty")
    return rows


def audit_reference_history(
    rows: list[ReferenceHistoryRow],
    canonical_symbol: str = "XAUUSD",
    broker_symbol: str = "GOLD",
    timeframe: str = "Hour",
    source: str = "cTrader Desktop MCP",
) -> HistoryAudit:
    """Audit order, uniqueness, OHLC, volume, metadata, years, and H1 gaps."""

    timestamps = [row.candle.open_time_utc for row in rows]
    unique_timestamps = set(timestamps)
    out_of_order_count = sum(
        current < previous for previous, current in zip(timestamps, timestamps[1:], strict=False)
    )
    non_finite_ohlc_count = sum(
        not all(isfinite(value) for value in (row.candle.open, row.candle.high, row.candle.low, row.candle.close))
        for row in rows
    )
    invalid_ohlc_count = sum(_is_invalid_ohlc(row.candle) for row in rows)
    zero_range_times = tuple(row.candle.open_time_utc for row in rows if row.candle.high == row.candle.low)
    negative_tick_volume_count = sum(row.candle.tick_volume < 0 for row in rows)
    metadata_mismatch_count = sum(
        row.canonical_symbol != canonical_symbol
        or row.broker_symbol != broker_symbol
        or row.timeframe != timeframe
        or row.source != source
        for row in rows
    )
    year_counts = dict(sorted(Counter(timestamp.year for timestamp in timestamps).items()))
    normalized_times = sorted(unique_timestamps)
    gaps = tuple(
        HistoryGap(previous, current, _classify_gap(previous, current))
        for previous, current in zip(normalized_times, normalized_times[1:], strict=False)
        if current - previous > timedelta(hours=1)
    )
    return HistoryAudit(
        row_count=len(rows),
        unique_row_count=len(unique_timestamps),
        duplicate_count=len(rows) - len(unique_timestamps),
        out_of_order_count=out_of_order_count,
        non_finite_ohlc_count=non_finite_ohlc_count,
        invalid_ohlc_count=invalid_ohlc_count,
        zero_range_times=zero_range_times,
        negative_tick_volume_count=negative_tick_volume_count,
        metadata_mismatch_count=metadata_mismatch_count,
        year_counts=year_counts,
        gaps=gaps,
    )


def _parse_utc(value: str) -> datetime:
    """Parse ISO 8601 with up to seven fractional digits and require UTC."""

    normalized = value
    if normalized.endswith("Z"):
        normalized = normalized[:-1] + "+00:00"
    timestamp = datetime.fromisoformat(normalized)
    if timestamp.tzinfo is None or timestamp.utcoffset() != timedelta(0):
        raise ValueError("Timestamp is not UTC")
    return timestamp.astimezone(timezone.utc)


def _is_invalid_ohlc(candle: Candle) -> bool:
    """Report positive finite OHLC invariant failures separately from zero range."""

    values = (candle.open, candle.high, candle.low, candle.close)
    if not all(isfinite(value) for value in values):
        return False
    return (
        any(value <= 0 for value in values)
        or candle.high < candle.low
        or candle.high < max(candle.open, candle.close)
        or candle.low > min(candle.open, candle.close)
    )


def _classify_gap(previous: datetime, current: datetime) -> GapKind:
    """Classify a gap using the frozen conservative H1 rules."""

    duration = current - previous
    if duration == timedelta(hours=2):
        return GapKind.SCHEDULED_SESSION_BREAK
    if duration >= timedelta(hours=48) or (
        previous.weekday() == 4 and current.weekday() in (6, 0)
    ):
        return GapKind.WEEKEND_OR_EXTENDED_CLOSURE
    return GapKind.REQUIRES_CALENDAR_REVIEW
