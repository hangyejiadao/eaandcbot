"""Training-only standardized multinomial Logistic Regression baseline."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path

import joblib
import numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.preprocessing import StandardScaler

from candlestick_ml.models.metrics import (
    ClassificationMetrics,
    calculate_classification_metrics,
    constant_probability_baseline,
)


@dataclass(frozen=True, slots=True)
class LogisticTrainingResult:
    """Fitted preprocessing/model objects and validation evidence."""

    scaler: StandardScaler
    model: LogisticRegression
    validation_metrics: ClassificationMetrics
    constant_baseline_metrics: ClassificationMetrics
    train_count: int
    validation_count: int
    feature_count: int


def load_event_dataset(path: Path) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """Load complete event features and labels for frozen train/validation splits."""

    train_features: list[list[float]] = []
    train_labels: list[int] = []
    validation_features: list[list[float]] = []
    validation_labels: list[int] = []
    with path.open("r", encoding="utf-8") as stream:
        for line in stream:
            record = json.loads(line)
            if record.get("status") != "complete":
                continue
            target_features = train_features if record["split"] == "train" else validation_features
            target_labels = train_labels if record["split"] == "train" else validation_labels
            target_features.append(record["event_features"])
            target_labels.append(int(record["label"]["direction_label_value"]))
    return (
        np.asarray(train_features, dtype=np.float64),
        np.asarray(train_labels, dtype=np.int64),
        np.asarray(validation_features, dtype=np.float64),
        np.asarray(validation_labels, dtype=np.int64),
    )


def train_logistic_baseline(dataset_path: Path, seed: int = 42) -> LogisticTrainingResult:
    """Fit scaling on train only, train Logistic Regression, and evaluate validation."""

    train_x, train_y, validation_x, validation_y = load_event_dataset(dataset_path)
    if train_x.ndim != 2 or validation_x.ndim != 2 or train_x.shape[1] != validation_x.shape[1]:
        raise ValueError("Dataset feature matrices are inconsistent")
    scaler = StandardScaler()
    scaled_train = scaler.fit_transform(train_x)
    scaled_validation = scaler.transform(validation_x)
    model = LogisticRegression(
        C=1.0,
        class_weight="balanced",
        max_iter=2000,
        random_state=seed,
        solver="lbfgs",
    )
    model.fit(scaled_train, train_y)
    probabilities = model.predict_proba(scaled_validation)
    baseline_probabilities = constant_probability_baseline(train_y, len(validation_y))
    return LogisticTrainingResult(
        scaler=scaler,
        model=model,
        validation_metrics=calculate_classification_metrics(validation_y, probabilities),
        constant_baseline_metrics=calculate_classification_metrics(validation_y, baseline_probabilities),
        train_count=len(train_y),
        validation_count=len(validation_y),
        feature_count=train_x.shape[1],
    )


def save_logistic_artifacts(result: LogisticTrainingResult, output_directory: Path) -> None:
    """Save the research model, scaler, and deterministic coefficient metadata."""

    output_directory.mkdir(parents=True, exist_ok=True)
    joblib.dump(result.scaler, output_directory / "scaler.joblib")
    joblib.dump(result.model, output_directory / "model.joblib")
    metadata = {
        "model_version": "engulfing-logistic-v1",
        "feature_schema_version": "engulfing-feature-schema-v1",
        "label_schema_version": "engulfing-label-schema-v1",
        "class_order": ["short", "flat", "long"],
        "train_count": result.train_count,
        "validation_count": result.validation_count,
        "feature_count": result.feature_count,
        "scaler_mean": result.scaler.mean_.tolist(),
        "scaler_scale": result.scaler.scale_.tolist(),
        "coefficients": result.model.coef_.tolist(),
        "intercepts": result.model.intercept_.tolist(),
    }
    (output_directory / "metadata.json").write_text(json.dumps(metadata, indent=2), encoding="utf-8")
