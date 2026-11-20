"""Print a JSON structural audit for one materialized Reference OHLC CSV."""

from __future__ import annotations

import argparse
import json
from pathlib import Path

from candlestick_ml.data.history import audit_reference_history, load_reference_history


def main() -> None:
    """Load one CSV, run the frozen audit, and print JSON evidence."""

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input_csv", type=Path)
    arguments = parser.parse_args()
    audit = audit_reference_history(load_reference_history(arguments.input_csv))
    payload = {
        "row_count": audit.row_count,
        "unique_row_count": audit.unique_row_count,
        "duplicate_count": audit.duplicate_count,
        "out_of_order_count": audit.out_of_order_count,
        "non_finite_ohlc_count": audit.non_finite_ohlc_count,
        "invalid_ohlc_count": audit.invalid_ohlc_count,
        "zero_range_times": [value.isoformat().replace("+00:00", "Z") for value in audit.zero_range_times],
        "negative_tick_volume_count": audit.negative_tick_volume_count,
        "metadata_mismatch_count": audit.metadata_mismatch_count,
        "year_counts": audit.year_counts,
        "gap_counts": audit.gap_counts(),
        "calendar_review_gaps": [
            {
                "previous": gap.previous_open_time_utc.isoformat().replace("+00:00", "Z"),
                "next": gap.next_open_time_utc.isoformat().replace("+00:00", "Z"),
                "duration_hours": gap.duration_hours,
            }
            for gap in audit.gaps
            if gap.kind.value == "requires_calendar_review"
        ],
    }
    print(json.dumps(payload, ensure_ascii=True, indent=2, sort_keys=True))


if __name__ == "__main__":
    main()
