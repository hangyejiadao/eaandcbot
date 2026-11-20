"""Train and report the frozen Logistic Regression event-feature baseline."""

from __future__ import annotations

import argparse
import json
from dataclasses import asdict
from pathlib import Path

from candlestick_ml.models.logistic import save_logistic_artifacts, train_logistic_baseline


def main() -> None:
    """Fit, evaluate, persist, and print one deterministic baseline model."""

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dataset_jsonl", type=Path)
    parser.add_argument("output_directory", type=Path)
    arguments = parser.parse_args()
    result = train_logistic_baseline(arguments.dataset_jsonl)
    save_logistic_artifacts(result, arguments.output_directory)
    print(
        json.dumps(
            {
                "train_count": result.train_count,
                "validation_count": result.validation_count,
                "feature_count": result.feature_count,
                "validation_metrics": asdict(result.validation_metrics),
                "constant_baseline_metrics": asdict(result.constant_baseline_metrics),
            },
            indent=2,
            sort_keys=True,
        )
    )


if __name__ == "__main__":
    main()
