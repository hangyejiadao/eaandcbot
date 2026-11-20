"""Run the cost-complete engulfing rule baseline and write JSON evidence."""

from __future__ import annotations

import argparse
import json
from dataclasses import asdict
from pathlib import Path

from candlestick_ml.baseline.backtest import CostScenario, EngulfingBaselineBacktester
from candlestick_ml.data.history import load_reference_history


def main() -> None:
    """Run one frozen cost scenario against materialized Reference OHLC."""

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input_csv", type=Path)
    parser.add_argument("output_json", type=Path)
    parser.add_argument("--scenario", choices=("base", "medium", "heavy"), default="base")
    arguments = parser.parse_args()
    cost = {
        "base": CostScenario(),
        "medium": CostScenario(
            name="medium",
            spread_pips=40.0,
            entry_slippage_pips=10.0,
            exit_slippage_pips=10.0,
            commission_usd_per_million_per_side=43.75,
            rollover_usd_per_100_oz=15.0,
        ),
        "heavy": CostScenario(
            name="heavy",
            spread_pips=60.0,
            entry_slippage_pips=20.0,
            exit_slippage_pips=20.0,
            commission_usd_per_million_per_side=52.5,
            rollover_usd_per_100_oz=20.0,
        ),
    }[arguments.scenario]
    result = EngulfingBaselineBacktester(cost).run(load_reference_history(arguments.input_csv))
    payload = {
        "cost": asdict(cost),
        "signal_count": result.signal_count,
        "bullish_signal_count": result.bullish_signal_count,
        "bearish_signal_count": result.bearish_signal_count,
        "rejected_invalid_atr": result.rejected_invalid_atr,
        "rejected_position_limit": result.rejected_position_limit,
        "rejected_invalid_levels": result.rejected_invalid_levels,
        "rejected_cost_filter": result.rejected_cost_filter,
        "expired_signal_count": result.expired_signal_count,
        "incomplete_position_count": result.incomplete_position_count,
        "signals_by_year": result.signals_by_year,
        "signals_by_month": result.signals_by_month,
        "metrics": asdict(result.metrics),
        "metrics_by_entry_year": {str(year): asdict(metrics) for year, metrics in result.metrics_by_entry_year.items()},
        "trades": [
            {
                **asdict(trade),
                "signal_time_utc": trade.signal_time_utc.isoformat().replace("+00:00", "Z"),
                "entry_time_utc": trade.entry_time_utc.isoformat().replace("+00:00", "Z"),
                "exit_time_utc": trade.exit_time_utc.isoformat().replace("+00:00", "Z"),
            }
            for trade in result.trades
        ],
    }
    arguments.output_json.parent.mkdir(parents=True, exist_ok=True)
    arguments.output_json.write_text(json.dumps(payload, indent=2, sort_keys=True), encoding="utf-8")
    print(json.dumps({key: payload[key] for key in payload if key != "trades"}, indent=2, sort_keys=True))


if __name__ == "__main__":
    main()
