"""Tests for the fixed-complexity Random Forest comparison model."""

import json
from pathlib import Path

from candlestick_ml.models.restricted_tree import (
    save_restricted_tree_artifacts,
    train_restricted_tree,
)


def test_restricted_tree_preserves_complexity_limits_and_artifacts(tmp_path: Path) -> None:
    """Training must keep all frozen depth, leaf, seed, and thread limits."""

    dataset = tmp_path / "dataset.jsonl"
    rows = []
    for index in range(90):
        split = "train" if index < 72 else "validation"
        label = index % 3
        features = [float(label * 2 + (index % 5) * 0.1 + feature * 0.01) for feature in range(34)]
        rows.append(
            {
                "status": "complete",
                "split": split,
                "event_features": features,
                "label": {"direction_label_value": label},
            }
        )
    dataset.write_text("".join(json.dumps(row) + "\n" for row in rows), encoding="utf-8")

    result = train_restricted_tree(dataset)
    save_restricted_tree_artifacts(result, tmp_path / "artifacts")

    assert result.model.n_estimators == 300
    assert result.model.max_depth == 4
    assert result.model.min_samples_leaf == 20
    assert result.model.n_jobs == 1
    assert all(estimator.tree_.max_depth <= 4 for estimator in result.model.estimators_)
    metadata = json.loads((tmp_path / "artifacts" / "metadata.json").read_text(encoding="utf-8"))
    assert len(metadata["feature_importances"]) == 34
    assert "pattern_direction" in metadata["feature_importances"]
    assert "weekday_cos" in metadata["feature_importances"]
    assert max(metadata["tree_depths"]) <= 4
