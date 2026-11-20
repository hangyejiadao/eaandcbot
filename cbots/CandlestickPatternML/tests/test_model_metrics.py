"""Tests for multiclass probability and calibration metrics."""

import numpy as np
import pytest

from candlestick_ml.models.metrics import calculate_classification_metrics, constant_probability_baseline


def test_perfect_probabilities_have_perfect_classification_and_zero_ece() -> None:
    """A perfectly confident correct model must score one and calibrate exactly."""

    labels = np.asarray([0, 1, 2, 0, 1, 2])
    probabilities = np.eye(3)[labels]

    metrics = calculate_classification_metrics(labels, probabilities)

    assert metrics.accuracy == 1.0
    assert metrics.macro_f1 == 1.0
    assert metrics.macro_pr_auc == 1.0
    assert metrics.multiclass_brier == 0.0
    assert metrics.ece_10_equal_frequency == 0.0


def test_constant_baseline_uses_training_class_frequencies() -> None:
    """The constant comparator must never learn validation frequencies."""

    probabilities = constant_probability_baseline(np.asarray([0, 1, 1, 2]), 2)

    assert probabilities.shape == (2, 3)
    assert probabilities[0] == pytest.approx([0.25, 0.5, 0.25])
    assert probabilities[1] == pytest.approx(probabilities[0])
