"""Analyze frozen calibration and threshold grids for both simple models."""

from __future__ import annotations

import argparse
import hashlib
import json
from dataclasses import asdict
from pathlib import Path

from candlestick_ml.models.calibration import (
    best_coverage_policy,
    best_trade_gate_policy,
    evaluate_threshold_grid,
    load_validation_trade_records,
    select_temperature,
)
from candlestick_ml.models.logistic import load_event_dataset, train_logistic_baseline
from candlestick_ml.models.metrics import calculate_classification_metrics
from candlestick_ml.models.restricted_tree import train_restricted_tree


def main() -> None:
    """Train both simple models and persist deterministic validation selection evidence."""

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dataset_jsonl", type=Path)
    parser.add_argument("output_json", type=Path)
    arguments = parser.parse_args()

    _, _, validation_x, validation_y = load_event_dataset(arguments.dataset_jsonl)
    records = load_validation_trade_records(arguments.dataset_jsonl)
    if len(records) != len(validation_y):
        raise ValueError("Validation records and model arrays do not align")

    logistic = train_logistic_baseline(arguments.dataset_jsonl)
    logistic_probabilities = logistic.model.predict_proba(logistic.scaler.transform(validation_x))
    restricted_tree = train_restricted_tree(arguments.dataset_jsonl)
    tree_probabilities = restricted_tree.model.predict_proba(validation_x)

    payload = {
        "analysis_version": "engulfing-calibration-threshold-v1",
        "dataset_sha256": _sha256(arguments.dataset_jsonl),
        "selection_split": "validation-2023",
        "final_test_accessed": False,
        "models": {
            "logistic": _analyze_model(validation_y, records, logistic_probabilities),
            "restricted_tree": _analyze_model(validation_y, records, tree_probabilities),
        },
    }
    arguments.output_json.parent.mkdir(parents=True, exist_ok=True)
    arguments.output_json.write_text(
        json.dumps(payload, indent=2, sort_keys=True, allow_nan=False),
        encoding="utf-8",
    )
    print(json.dumps(payload, indent=2, sort_keys=True, allow_nan=False))


def _analyze_model(validation_y, records, probabilities) -> dict[str, object]:
    """Calibrate one model and evaluate the complete frozen threshold grid."""

    calibrated = select_temperature(validation_y, probabilities)
    results = evaluate_threshold_grid(records, calibrated.probabilities)
    selected = best_trade_gate_policy(results)
    diagnostic = best_coverage_policy(results)
    return {
        "raw_metrics": asdict(calculate_classification_metrics(validation_y, probabilities)),
        "temperature": calibrated.temperature,
        "calibrated_metrics": asdict(calibrated.metrics),
        "threshold_grid_count": len(results),
        "coverage_policy_count": sum(
            result.trade_count >= 120 and result.short_count >= 40 and result.long_count >= 40
            for result in results
        ),
        "passing_policy_count": sum(result.passes_trade_gate for result in results),
        "selected_policy": asdict(selected) if selected is not None else None,
        "best_coverage_policy": asdict(diagnostic),
    }


def _sha256(path: Path) -> str:
    """Hash the frozen dataset bytes used by the analysis."""

    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


if __name__ == "__main__":
    main()
