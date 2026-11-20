"""Frozen temperature calibration and directional threshold research."""

from __future__ import annotations

import json
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path

import numpy as np

from candlestick_ml.models.metrics import ClassificationMetrics, calculate_classification_metrics


TEMPERATURE_GRID = tuple(round(0.5 + index * 0.1, 1) for index in range(26))
PROBABILITY_THRESHOLD_GRID = tuple(round(0.34 + index * 0.02, 2) for index in range(19))
PROBABILITY_EDGE_GRID = (0.0, 0.025, 0.05, 0.075, 0.10)
QUALITY_THRESHOLD_GRID = (0.0, 0.05, 0.25, 0.50, 0.75, 1.00)


@dataclass(frozen=True, slots=True)
class ValidationTradeRecord:
    """One validation event with directional outcomes and a conservative lock time."""

    signal_id: str
    signal_time_utc: datetime
    label_end_time_utc: datetime
    label_value: int
    short_net_r: float
    long_net_r: float


@dataclass(frozen=True, slots=True)
class TemperatureCalibrationResult:
    """Selected scalar temperature and resulting validation probabilities."""

    temperature: float
    probabilities: np.ndarray
    metrics: ClassificationMetrics


@dataclass(frozen=True, slots=True)
class ThresholdPolicyMetrics:
    """Cost-after-R metrics for one fixed probability and edge threshold pair."""

    probability_threshold: float
    minimum_probability_edge: float
    trade_count: int
    short_count: int
    long_count: int
    net_r: float
    mean_net_r: float
    profit_factor: float | None
    max_drawdown_r: float
    longest_losing_streak: int
    net_r_without_top_five: float
    passes_trade_gate: bool
    minimum_expected_net_r: float | None = None


def load_validation_trade_records(path: Path) -> tuple[ValidationTradeRecord, ...]:
    """Load ordered complete validation events without reading a final-test split."""

    records: list[ValidationTradeRecord] = []
    with path.open("r", encoding="utf-8") as stream:
        for line in stream:
            payload = json.loads(line)
            if payload.get("status") != "complete" or payload.get("split") != "validation":
                continue
            label = payload["label"]
            records.append(
                ValidationTradeRecord(
                    signal_id=payload["signal_id"],
                    signal_time_utc=_parse_utc(payload["signal_time_utc"]),
                    label_end_time_utc=_parse_utc(payload["label_end_time_utc"]),
                    label_value=int(label["direction_label_value"]),
                    short_net_r=float(label["short_net_r"]),
                    long_net_r=float(label["long_net_r"]),
                )
            )
    if records != sorted(records, key=lambda record: (record.signal_time_utc, record.signal_id)):
        raise ValueError("Validation trade records are not in deterministic time order")
    return tuple(records)


def temperature_scale(probabilities: np.ndarray, temperature: float) -> np.ndarray:
    """Apply one positive scalar temperature to multiclass probabilities."""

    values = np.asarray(probabilities, dtype=np.float64)
    if values.ndim != 2 or values.shape[1] != 3:
        raise ValueError("Temperature scaling requires an N x 3 probability matrix")
    if not np.isfinite(temperature) or temperature <= 0:
        raise ValueError("Temperature must be finite and positive")
    clipped = np.clip(values, 1e-12, 1.0)
    logits = np.log(clipped) / temperature
    logits -= logits.max(axis=1, keepdims=True)
    exponentials = np.exp(logits)
    return exponentials / exponentials.sum(axis=1, keepdims=True)


def select_temperature(
    labels: np.ndarray,
    probabilities: np.ndarray,
    candidates: tuple[float, ...] = TEMPERATURE_GRID,
) -> TemperatureCalibrationResult:
    """Select the frozen-grid temperature by Brier, then ECE and proximity to one."""

    if not candidates:
        raise ValueError("At least one temperature candidate is required")
    evaluated: list[TemperatureCalibrationResult] = []
    for temperature in candidates:
        scaled = temperature_scale(probabilities, temperature)
        evaluated.append(
            TemperatureCalibrationResult(
                temperature=temperature,
                probabilities=scaled,
                metrics=calculate_classification_metrics(labels, scaled),
            )
        )
    return min(
        evaluated,
        key=lambda result: (
            result.metrics.multiclass_brier,
            result.metrics.ece_10_equal_frequency,
            abs(result.temperature - 1.0),
        ),
    )


def evaluate_threshold_grid(
    records: tuple[ValidationTradeRecord, ...],
    probabilities: np.ndarray,
) -> tuple[ThresholdPolicyMetrics, ...]:
    """Evaluate every frozen probability/edge pair in deterministic order."""

    return tuple(
        evaluate_threshold_policy(records, probabilities, probability_threshold, minimum_edge)
        for probability_threshold in PROBABILITY_THRESHOLD_GRID
        for minimum_edge in PROBABILITY_EDGE_GRID
    )


def evaluate_quality_threshold_grid(
    records: tuple[ValidationTradeRecord, ...],
    probabilities: np.ndarray,
    quality_scores: np.ndarray,
) -> tuple[ThresholdPolicyMetrics, ...]:
    """Evaluate the frozen probability, edge, and expected-net-R grid."""

    return tuple(
        evaluate_threshold_policy(
            records,
            probabilities,
            probability_threshold,
            minimum_edge,
            quality_scores,
            minimum_quality,
        )
        for probability_threshold in PROBABILITY_THRESHOLD_GRID
        for minimum_edge in PROBABILITY_EDGE_GRID
        for minimum_quality in QUALITY_THRESHOLD_GRID
    )


def evaluate_threshold_policy(
    records: tuple[ValidationTradeRecord, ...],
    probabilities: np.ndarray,
    probability_threshold: float,
    minimum_probability_edge: float,
    quality_scores: np.ndarray | None = None,
    minimum_expected_net_r: float | None = None,
) -> ThresholdPolicyMetrics:
    """Evaluate one conservative non-overlapping directional probability policy."""

    values = np.asarray(probabilities, dtype=np.float64)
    if values.shape != (len(records), 3):
        raise ValueError("Probability rows must align one-to-one with validation records")
    quality_values = None if quality_scores is None else np.asarray(quality_scores, dtype=np.float64)
    if quality_values is not None and quality_values.shape != (len(records),):
        raise ValueError("Quality scores must align one-to-one with validation records")
    if (quality_values is None) != (minimum_expected_net_r is None):
        raise ValueError("Quality scores and minimum expected net R must be provided together")
    selected_values: list[float] = []
    short_count = long_count = 0
    unavailable_until: datetime | None = None
    for index, (record, row) in enumerate(zip(records, values, strict=True)):
        if unavailable_until is not None and record.signal_time_utc < unavailable_until:
            continue
        predicted_class = int(np.argmax(row))
        if predicted_class not in (0, 2):
            continue
        direction_probability = float(row[predicted_class])
        competing_probability = float(
            max(row[class_index] for class_index in range(3) if class_index != predicted_class)
        )
        if direction_probability < probability_threshold:
            continue
        if direction_probability - competing_probability < minimum_probability_edge:
            continue
        if quality_values is not None and float(quality_values[index]) < float(minimum_expected_net_r):
            continue
        if predicted_class == 0:
            selected_values.append(record.short_net_r)
            short_count += 1
        else:
            selected_values.append(record.long_net_r)
            long_count += 1
        unavailable_until = record.label_end_time_utc
    return _calculate_threshold_metrics(
        probability_threshold,
        minimum_probability_edge,
        selected_values,
        short_count,
        long_count,
        minimum_expected_net_r,
    )


def best_trade_gate_policy(results: tuple[ThresholdPolicyMetrics, ...]) -> ThresholdPolicyMetrics | None:
    """Return the strongest passing policy, or None when the frozen gate fails."""

    passing = [result for result in results if result.passes_trade_gate]
    if not passing:
        return None
    return max(
        passing,
        key=lambda result: (
            result.mean_net_r,
            result.net_r_without_top_five,
            -result.max_drawdown_r,
            result.trade_count,
        ),
    )


def best_coverage_policy(results: tuple[ThresholdPolicyMetrics, ...]) -> ThresholdPolicyMetrics:
    """Return the best diagnostic policy that preserves frozen count coverage."""

    covered = [
        result
        for result in results
        if result.trade_count >= 120 and result.short_count >= 40 and result.long_count >= 40
    ]
    if covered:
        return max(
            covered,
            key=lambda result: (
                result.mean_net_r,
                result.net_r_without_top_five,
                -result.max_drawdown_r,
                result.trade_count,
            ),
        )
    return max(
        results,
        key=lambda result: (
            result.trade_count,
            min(result.short_count, result.long_count),
            result.mean_net_r,
        ),
    )


def _calculate_threshold_metrics(
    probability_threshold: float,
    minimum_probability_edge: float,
    values: list[float],
    short_count: int,
    long_count: int,
    minimum_expected_net_r: float | None,
) -> ThresholdPolicyMetrics:
    """Calculate frozen trade-gate metrics from ordered normalized R values."""

    positive = sum(value for value in values if value > 0)
    negative = -sum(value for value in values if value < 0)
    profit_factor = positive / negative if negative > 0 else None
    equity = peak = max_drawdown = 0.0
    losing_streak = longest_losing_streak = 0
    for value in values:
        equity += value
        peak = max(peak, equity)
        max_drawdown = max(max_drawdown, peak - equity)
        if value < 0:
            losing_streak += 1
            longest_losing_streak = max(longest_losing_streak, losing_streak)
        else:
            losing_streak = 0
    total = sum(values)
    without_top_five = total - sum(sorted(values, reverse=True)[:5])
    mean = total / len(values) if values else 0.0
    passes = (
        len(values) >= 120
        and short_count >= 40
        and long_count >= 40
        and mean > 0.05
        and profit_factor is not None
        and profit_factor >= 1.20
        and max_drawdown <= 12.0
        and longest_losing_streak <= 10
        and without_top_five > 0
    )
    return ThresholdPolicyMetrics(
        probability_threshold=probability_threshold,
        minimum_probability_edge=minimum_probability_edge,
        trade_count=len(values),
        short_count=short_count,
        long_count=long_count,
        net_r=total,
        mean_net_r=mean,
        profit_factor=profit_factor,
        max_drawdown_r=max_drawdown,
        longest_losing_streak=longest_losing_streak,
        net_r_without_top_five=without_top_five,
        passes_trade_gate=passes,
        minimum_expected_net_r=minimum_expected_net_r,
    )


def _parse_utc(value: str) -> datetime:
    """Parse one frozen ISO-8601 UTC timestamp."""

    return datetime.fromisoformat(value.replace("Z", "+00:00"))
