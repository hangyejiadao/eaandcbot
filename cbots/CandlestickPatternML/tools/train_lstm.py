"""Train and report the frozen offline engulfing LSTM research model."""

from __future__ import annotations

import argparse
import json
from dataclasses import asdict
from pathlib import Path

from candlestick_ml.models.lstm import save_lstm_artifacts, train_lstm_model


def main() -> None:
    """Train, restore, evaluate, threshold, persist, and summarize the LSTM."""

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dataset_jsonl", type=Path)
    parser.add_argument("output_directory", type=Path)
    arguments = parser.parse_args()
    result = train_lstm_model(arguments.dataset_jsonl)
    save_lstm_artifacts(result, arguments.output_directory)
    print(
        json.dumps(
            {
                "best_epoch": result.best_epoch,
                "epochs_run": len(result.history),
                "state_sha256": result.state_sha256,
                "raw_metrics": asdict(result.raw_metrics),
                "calibrated_temperature": result.calibrated_temperature,
                "calibrated_metrics": asdict(result.calibrated_metrics),
                "validation_quality_mae": result.validation_quality_mae,
                "validation_quality_correlation": result.validation_quality_correlation,
                "threshold_grid_count": result.threshold_grid_count,
                "coverage_policy_count": result.coverage_policy_count,
                "passing_policy_count": result.passing_policy_count,
                "selected_policy": asdict(result.selected_policy) if result.selected_policy else None,
                "best_coverage_policy": asdict(result.best_coverage_policy),
            },
            indent=2,
            sort_keys=True,
            allow_nan=False,
        )
    )


if __name__ == "__main__":
    main()
