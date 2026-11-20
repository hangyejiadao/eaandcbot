"""Tests for Reference OHLC loading and structural auditing."""

from datetime import datetime, timedelta, timezone

from candlestick_ml.data.history import (
    GapKind,
    ReferenceHistoryRow,
    audit_reference_history,
    load_reference_history,
)
from candlestick_ml.domain import Candle


def row(hour: int, *, high: float = 101.0, low: float = 99.0, metadata: str = "XAUUSD") -> ReferenceHistoryRow:
    """Create one valid reference row for audit tests."""

    timestamp = datetime(2024, 1, 5, 20, tzinfo=timezone.utc) + timedelta(hours=hour)
    return ReferenceHistoryRow(
        Candle(timestamp, 100.0, high, low, 100.5, 10),
        metadata,
        "GOLD",
        "Hour",
        "cTrader Desktop MCP",
    )


def test_audit_counts_duplicates_order_values_metadata_and_years() -> None:
    """The auditor must report problems without changing input order."""

    first = row(0)
    duplicate = row(0, metadata="OTHER")
    zero_range = ReferenceHistoryRow(
        Candle(datetime(2024, 1, 5, 22, tzinfo=timezone.utc), 100.0, 100.0, 100.0, 100.0, 3),
        "XAUUSD",
        "GOLD",
        "Hour",
        "cTrader Desktop MCP",
    )
    rows = [zero_range, first, duplicate]

    audit = audit_reference_history(rows)

    assert audit.row_count == 3
    assert audit.unique_row_count == 2
    assert audit.duplicate_count == 1
    assert audit.out_of_order_count == 1
    assert audit.non_finite_ohlc_count == 0
    assert audit.invalid_ohlc_count == 0
    assert audit.zero_range_times == (zero_range.candle.open_time_utc,)
    assert audit.metadata_mismatch_count == 1
    assert audit.year_counts == {2024: 3}


def test_gap_classification_matches_frozen_rules() -> None:
    """Scheduled, weekend, and review gaps must remain distinct."""

    friday = row(0)
    sunday = row(50)
    scheduled = row(52)
    review = row(58)

    audit = audit_reference_history([friday, sunday, scheduled, review])

    assert [gap.kind for gap in audit.gaps] == [
        GapKind.WEEKEND_OR_EXTENDED_CLOSURE,
        GapKind.SCHEDULED_SESSION_BREAK,
        GapKind.REQUIRES_CALENDAR_REVIEW,
    ]
    assert audit.gaps[-1].duration_hours == 6.0


def test_loader_requires_exact_schema_and_preserves_zero_range(tmp_path) -> None:
    """The CSV loader must preserve raw zero-range rows for later isolation."""

    path = tmp_path / "history.csv"
    path.write_text(
        "open_time_utc,open,high,low,close,tick_volume,canonical_symbol,broker_symbol,timeframe,source\n"
        "2024-01-02T10:00:00.0000000Z,100,100,100,100,3,XAUUSD,GOLD,Hour,cTrader Desktop MCP\n",
        encoding="utf-8",
    )

    rows = load_reference_history(path)

    assert len(rows) == 1
    assert rows[0].candle.high == rows[0].candle.low
