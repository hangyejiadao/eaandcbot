"""Deterministic multiclass probability and calibration metrics."""

from __future__ import annotations

from dataclasses import dataclass

import numpy as np
from sklearn.metrics import (
    accuracy_score,
    average_precision_score,
    classification_report,
    confusion_matrix,
    f1_score,
    log_loss,
)
from sklearn.preprocessing import label_binarize


@dataclass(frozen=True, slots=True)
class ClassificationMetrics:
    """Frozen multiclass sorting, classification, and calibration metrics."""

    accuracy: float
    macro_f1: float
    macro_pr_auc: float
    pr_auc_by_class: tuple[float, ...]
    multiclass_brier: float
    log_loss: float
    ece_10_equal_frequency: float
    confusion_matrix: tuple[tuple[int, ...], ...]
    classification_report: dict[str, object]


def calculate_classification_metrics(
    labels: np.ndarray,
    probabilities: np.ndarray,
    class_names: tuple[str, ...] = ("short", "flat", "long"),
) -> ClassificationMetrics:
    """Calculate frozen validation metrics from class probabilities."""

    if probabilities.ndim != 2 or probabilities.shape[1] != len(class_names):
        raise ValueError("Probability matrix shape does not match class names")
    if len(labels) != len(probabilities) or len(labels) == 0:
        raise ValueError("Labels and probabilities must have equal non-zero rows")
    if not np.isfinite(probabilities).all() or np.any(probabilities < 0):
        raise ValueError("Probabilities must be finite and non-negative")
    if not np.allclose(probabilities.sum(axis=1), 1.0, rtol=1e-6, atol=1e-7):
        raise ValueError("Each probability row must sum to one")
    predictions = probabilities.argmax(axis=1)
    binary = label_binarize(labels, classes=np.arange(len(class_names)))
    pr_auc = average_precision_score(binary, probabilities, average=None)
    one_hot = np.eye(len(class_names), dtype=np.float64)[labels]
    return ClassificationMetrics(
        accuracy=float(accuracy_score(labels, predictions)),
        macro_f1=float(f1_score(labels, predictions, average="macro", zero_division=0)),
        macro_pr_auc=float(np.mean(pr_auc)),
        pr_auc_by_class=tuple(float(value) for value in pr_auc),
        multiclass_brier=float(np.mean(np.sum((probabilities - one_hot) ** 2, axis=1))),
        log_loss=float(log_loss(labels, probabilities, labels=np.arange(len(class_names)))),
        ece_10_equal_frequency=_equal_frequency_ece(labels, probabilities, 10),
        confusion_matrix=tuple(
            tuple(int(value) for value in row)
            for row in confusion_matrix(labels, predictions, labels=np.arange(len(class_names)))
        ),
        classification_report=classification_report(
            labels,
            predictions,
            labels=np.arange(len(class_names)),
            target_names=class_names,
            output_dict=True,
            zero_division=0,
        ),
    )


def constant_probability_baseline(train_labels: np.ndarray, row_count: int) -> np.ndarray:
    """Return training-frequency probabilities for each requested row."""

    counts = np.bincount(train_labels, minlength=3).astype(np.float64)
    probabilities = counts / counts.sum()
    return np.repeat(probabilities.reshape(1, -1), row_count, axis=0)


def _equal_frequency_ece(labels: np.ndarray, probabilities: np.ndarray, bins: int) -> float:
    """Calculate top-class expected calibration error in equal-frequency bins."""

    confidence = probabilities.max(axis=1)
    predictions = probabilities.argmax(axis=1)
    order = np.argsort(confidence, kind="stable")
    groups = np.array_split(order, bins)
    total = len(labels)
    error = 0.0
    for group in groups:
        if len(group) == 0:
            continue
        accuracy = np.mean(predictions[group] == labels[group])
        mean_confidence = np.mean(confidence[group])
        error += len(group) / total * abs(float(accuracy - mean_confidence))
    return error
