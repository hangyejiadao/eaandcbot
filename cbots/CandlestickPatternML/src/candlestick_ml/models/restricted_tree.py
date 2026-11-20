"""Complexity-restricted Random Forest comparison model."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path

import joblib
from sklearn.ensemble import RandomForestClassifier

from candlestick_ml.features import EVENT_FEATURE_NAMES
from candlestick_ml.models.logistic import load_event_dataset
from candlestick_ml.models.metrics import (
    ClassificationMetrics,
    calculate_classification_metrics,
    constant_probability_baseline,
)


@dataclass(frozen=True, slots=True)
class RestrictedTreeTrainingResult:
    """Fitted restricted forest and validation evidence."""

    model: RandomForestClassifier
    validation_metrics: ClassificationMetrics
    constant_baseline_metrics: ClassificationMetrics
    train_count: int
    validation_count: int
    feature_count: int


def train_restricted_tree(dataset_path: Path, seed: int = 42) -> RestrictedTreeTrainingResult:
    """Fit one fixed-complexity forest and evaluate the untouched validation split."""

    train_x, train_y, validation_x, validation_y = load_event_dataset(dataset_path)
    model = RandomForestClassifier(
        n_estimators=300,
        max_depth=4,
        min_samples_leaf=20,
        max_features="sqrt",
        class_weight="balanced_subsample",
        random_state=seed,
        n_jobs=1,
    )
    model.fit(train_x, train_y)
    probabilities = model.predict_proba(validation_x)
    baseline_probabilities = constant_probability_baseline(train_y, len(validation_y))
    return RestrictedTreeTrainingResult(
        model=model,
        validation_metrics=calculate_classification_metrics(validation_y, probabilities),
        constant_baseline_metrics=calculate_classification_metrics(validation_y, baseline_probabilities),
        train_count=len(train_y),
        validation_count=len(validation_y),
        feature_count=train_x.shape[1],
    )


def save_restricted_tree_artifacts(result: RestrictedTreeTrainingResult, output_directory: Path) -> None:
    """Save the research model and deterministic structure metadata."""

    output_directory.mkdir(parents=True, exist_ok=True)
    joblib.dump(result.model, output_directory / "model.joblib")
    metadata = {
        "model_version": "engulfing-restricted-forest-v1",
        "feature_schema_version": "engulfing-feature-schema-v1",
        "label_schema_version": "engulfing-label-schema-v1",
        "class_order": ["short", "flat", "long"],
        "train_count": result.train_count,
        "validation_count": result.validation_count,
        "feature_count": result.feature_count,
        "parameters": {
            "n_estimators": result.model.n_estimators,
            "max_depth": result.model.max_depth,
            "min_samples_leaf": result.model.min_samples_leaf,
            "max_features": result.model.max_features,
            "class_weight": result.model.class_weight,
            "random_state": result.model.random_state,
            "n_jobs": result.model.n_jobs,
        },
        "feature_importances": {
            name: float(importance)
            for name, importance in zip(EVENT_FEATURE_NAMES, result.model.feature_importances_, strict=True)
        },
        "tree_depths": [estimator.tree_.max_depth for estimator in result.model.estimators_],
        "tree_node_counts": [estimator.tree_.node_count for estimator in result.model.estimators_],
    }
    (output_directory / "metadata.json").write_text(json.dumps(metadata, indent=2), encoding="utf-8")
