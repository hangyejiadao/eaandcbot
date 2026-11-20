"""Streaming structural, numerical, and time-leakage audit for dataset JSONL."""

from __future__ import annotations

import hashlib
import json
from collections import Counter
from dataclasses import dataclass
from datetime import datetime, timezone
from math import isfinite, sqrt
from pathlib import Path

from candlestick_ml.features.schema import FeatureSchema
from candlestick_ml.labels.schema import LabelSchema


TRAIN_END = datetime(2022, 12, 31, 23, 59, 59, tzinfo=timezone.utc)
VALIDATION_START = datetime(2023, 1, 1, tzinfo=timezone.utc)
VALIDATION_END = datetime(2023, 12, 31, 23, 59, 59, tzinfo=timezone.utc)


@dataclass(slots=True)
class RunningMoments:
    """Numerically stable streaming mean and population variance."""

    count: int = 0
    mean: float = 0.0
    second_moment: float = 0.0

    def update(self, value: float) -> None:
        """Append one finite value."""

        self.count += 1
        delta = value - self.mean
        self.mean += delta / self.count
        self.second_moment += delta * (value - self.mean)

    @property
    def standard_deviation(self) -> float:
        """Return population standard deviation."""

        return sqrt(self.second_moment / self.count) if self.count else 0.0


@dataclass(frozen=True, slots=True)
class DatasetAuditResult:
    """Complete dataset identity, structure, leakage, and distribution audit."""

    sha256: str
    byte_count: int
    record_count: int
    complete_count: int
    excluded_count: int
    duplicate_signal_count: int
    out_of_order_count: int
    invalid_record_count: int
    non_finite_value_count: int
    dimension_error_count: int
    split_boundary_error_count: int
    final_test_record_count: int
    class_counts_by_split: dict[str, dict[str, int]]
    exclusion_counts: dict[str, int]
    event_zero_variance_indices: tuple[int, ...]
    sequence_zero_variance_indices: tuple[int, ...]
    label_feature_name_overlap: tuple[str, ...]
    ambiguous_intrabar_count: int
    mean_best_net_r_by_split: dict[str, float]
    mean_pattern_net_r_by_split: dict[str, float]


def audit_dataset_jsonl(
    path: Path,
    feature_schema: FeatureSchema,
    label_schema: LabelSchema,
) -> DatasetAuditResult:
    """Audit one deterministic dataset without loading it fully into memory."""

    digest = hashlib.sha256()
    event_moments = [RunningMoments() for _ in feature_schema.event_features]
    sequence_moments = [RunningMoments() for _ in feature_schema.sequence_features]
    signal_ids: set[str] = set()
    duplicate_signal_count = out_of_order_count = invalid_record_count = 0
    non_finite_count = dimension_errors = split_errors = final_test_records = 0
    record_count = complete_count = excluded_count = ambiguous_count = 0
    class_counts: dict[str, Counter[str]] = {"train": Counter(), "validation": Counter()}
    exclusions: Counter[str] = Counter()
    best_sums: Counter[str] = Counter()
    pattern_sums: Counter[str] = Counter()
    previous_time: datetime | None = None
    required_label_fields = {
        "direction_label",
        "direction_label_value",
        "long_net_r",
        "short_net_r",
        "best_net_r",
        "pattern_direction_net_r",
        "long_mfe_r",
        "long_mae_r",
        "short_mfe_r",
        "short_mae_r",
        "bars_observed",
        "ambiguous_intrabar",
        "label_window_complete",
        "incomplete_reason",
    }
    with path.open("rb") as stream:
        for raw_line in stream:
            record_count += 1
            digest.update(raw_line)
            try:
                record = json.loads(raw_line)
                signal_id = str(record["signal_id"])
                signal_time = _parse_utc(record["signal_time_utc"])
            except (KeyError, TypeError, ValueError, json.JSONDecodeError):
                invalid_record_count += 1
                continue
            if signal_id in signal_ids:
                duplicate_signal_count += 1
            signal_ids.add(signal_id)
            if previous_time is not None and signal_time < previous_time:
                out_of_order_count += 1
            previous_time = signal_time
            if signal_time.year >= 2024:
                final_test_records += 1
            status = record.get("status")
            if status == "excluded":
                excluded_count += 1
                exclusions[str(record.get("reason", "missing_reason"))] += 1
                continue
            if status != "complete":
                invalid_record_count += 1
                continue
            complete_count += 1
            split = record.get("split")
            if split not in class_counts:
                invalid_record_count += 1
                continue
            try:
                sequence_start = _parse_utc(record["sequence_start_time_utc"])
                label_end = _parse_utc(record["label_end_time_utc"])
                event_features = record["event_features"]
                sequence_features = record["sequence_features"]
                label = record["label"]
            except (KeyError, TypeError, ValueError):
                invalid_record_count += 1
                continue
            if split == "train":
                if signal_time > TRAIN_END or label_end > TRAIN_END:
                    split_errors += 1
            elif (
                sequence_start < VALIDATION_START
                or signal_time < VALIDATION_START
                or label_end > VALIDATION_END
            ):
                split_errors += 1
            if not (sequence_start <= signal_time < label_end):
                split_errors += 1
            if len(event_features) != len(event_moments) or len(sequence_features) != feature_schema.sequence_length:
                dimension_errors += 1
                continue
            if any(len(step) != len(sequence_moments) for step in sequence_features):
                dimension_errors += 1
                continue
            for index, value in enumerate(event_features):
                if not isinstance(value, (int, float)) or not isfinite(value):
                    non_finite_count += 1
                else:
                    event_moments[index].update(float(value))
            for step in sequence_features:
                for index, value in enumerate(step):
                    if not isinstance(value, (int, float)) or not isfinite(value):
                        non_finite_count += 1
                    else:
                        sequence_moments[index].update(float(value))
            if not required_label_fields.issubset(label):
                invalid_record_count += 1
                continue
            label_name = str(label["direction_label"])
            class_counts[split][label_name] += 1
            best_sums[split] += float(label["best_net_r"])
            pattern_sums[split] += float(label["pattern_direction_net_r"])
            ambiguous_count += bool(label["ambiguous_intrabar"])
            if not label["label_window_complete"] or label["incomplete_reason"] is not None:
                invalid_record_count += 1
    feature_names = {feature.name for feature in feature_schema.event_features + feature_schema.sequence_features}
    overlap = tuple(sorted(feature_names.intersection(label_schema.feature_exclusion)))
    normalized_classes = {
        split: {label: counts.get(label, 0) for label in label_schema.class_order}
        for split, counts in class_counts.items()
    }
    return DatasetAuditResult(
        sha256=digest.hexdigest(),
        byte_count=path.stat().st_size,
        record_count=record_count,
        complete_count=complete_count,
        excluded_count=excluded_count,
        duplicate_signal_count=duplicate_signal_count,
        out_of_order_count=out_of_order_count,
        invalid_record_count=invalid_record_count,
        non_finite_value_count=non_finite_count,
        dimension_error_count=dimension_errors,
        split_boundary_error_count=split_errors,
        final_test_record_count=final_test_records,
        class_counts_by_split=normalized_classes,
        exclusion_counts=dict(sorted(exclusions.items())),
        event_zero_variance_indices=tuple(
            index for index, moments in enumerate(event_moments) if moments.standard_deviation <= 1e-12
        ),
        sequence_zero_variance_indices=tuple(
            index for index, moments in enumerate(sequence_moments) if moments.standard_deviation <= 1e-12
        ),
        label_feature_name_overlap=overlap,
        ambiguous_intrabar_count=ambiguous_count,
        mean_best_net_r_by_split={
            split: (
                best_sums[split] / sum(normalized_classes[split].values())
                if sum(normalized_classes[split].values())
                else 0.0
            )
            for split in normalized_classes
        },
        mean_pattern_net_r_by_split={
            split: (
                pattern_sums[split] / sum(normalized_classes[split].values())
                if sum(normalized_classes[split].values())
                else 0.0
            )
            for split in normalized_classes
        },
    )


def _parse_utc(value: str) -> datetime:
    """Parse one UTC ISO timestamp from dataset metadata."""

    normalized = value[:-1] + "+00:00" if value.endswith("Z") else value
    timestamp = datetime.fromisoformat(normalized)
    if timestamp.tzinfo is None or timestamp.utcoffset().total_seconds() != 0:
        raise ValueError("Dataset timestamp is not UTC")
    return timestamp.astimezone(timezone.utc)
