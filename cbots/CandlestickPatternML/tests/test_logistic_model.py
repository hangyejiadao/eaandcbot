"""Tests for train-only scaling and deterministic Logistic Regression artifacts."""

import json
from pathlib import Path

from candlestick_ml.models.logistic import save_logistic_artifacts, train_logistic_baseline


def test_logistic_training_uses_complete_train_and_validation_rows(tmp_path: Path) -> None:
    """The baseline must ignore excluded records and preserve 34 event features."""

    dataset = tmp_path / "dataset.jsonl"
    rows = []
    for index in range(30):
        split = "train" if index < 24 else "validation"
        label = index % 3
        features = [float(label * 3 + feature + index / 100.0) for feature in range(34)]
        rows.append(
            {
                "status": "complete",
                "split": split,
                "event_features": features,
                "label": {"direction_label_value": label},
            }
        )
    rows.append({"status": "excluded", "reason": "test"})
    dataset.write_text("".join(json.dumps(row) + "\n" for row in rows), encoding="utf-8")

    result = train_logistic_baseline(dataset)
    save_logistic_artifacts(result, tmp_path / "artifacts")

    assert result.train_count == 24
    assert result.validation_count == 6
    assert result.feature_count == 34
    assert (tmp_path / "artifacts" / "model.joblib").exists()
    metadata = json.loads((tmp_path / "artifacts" / "metadata.json").read_text(encoding="utf-8"))
    assert metadata["feature_count"] == 34
    assert len(metadata["scaler_mean"]) == 34
