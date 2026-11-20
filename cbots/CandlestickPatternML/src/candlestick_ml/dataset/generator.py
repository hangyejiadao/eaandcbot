"""Generate causal event, sequence, and label samples from Reference OHLC v2."""

from __future__ import annotations

import hashlib
import json
from collections import Counter
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path

from candlestick_ml.baseline.backtest import CostScenario, EngulfingBaselineBacktester
from candlestick_ml.data.history import ReferenceHistoryRow
from candlestick_ml.features.calculator import (
    calculate_event_features,
    calculate_segment_bar_features,
    sequence_window,
)
from candlestick_ml.labels.generator import CandidateLabel, CandidateLabelGenerator
from candlestick_ml.patterns.engulfing import EngulfingDetector


TRAIN_END = datetime(2022, 12, 31, 23, 59, 59, tzinfo=timezone.utc)
VALIDATION_START = datetime(2023, 1, 1, tzinfo=timezone.utc)
VALIDATION_END = datetime(2023, 12, 31, 23, 59, 59, tzinfo=timezone.utc)
UNEXPLAINED_GAPS = {
    (
        datetime(2021, 6, 16, 20, tzinfo=timezone.utc),
        datetime(2021, 6, 17, 4, tzinfo=timezone.utc),
    )
}


@dataclass(frozen=True, slots=True)
class DatasetSample:
    """One complete model sample with fixed event, sequence, and label fields."""

    signal_id: str
    signal_time_utc: datetime
    sequence_start_time_utc: datetime
    label_end_time_utc: datetime
    split: str
    pattern_direction: str
    event_features: tuple[float, ...]
    sequence_features: tuple[tuple[float, ...], ...]
    label: CandidateLabel


@dataclass(frozen=True, slots=True)
class ExcludedCandidate:
    """One detected candidate retained with its deterministic exclusion reason."""

    signal_id: str
    signal_time_utc: datetime
    reason: str


@dataclass(frozen=True, slots=True)
class DatasetGenerationResult:
    """Complete samples plus unbiased candidate and exclusion counts."""

    candidate_count: int
    samples: tuple[DatasetSample, ...]
    excluded_candidates: tuple[ExcludedCandidate, ...]
    exclusion_counts: dict[str, int]
    class_counts_by_split: dict[str, dict[str, int]]


class EngulfingDatasetGenerator:
    """Build deterministic v1 samples without crossing hard or time-split boundaries."""

    def __init__(self, cost: CostScenario | None = None) -> None:
        """Initialize feature eligibility and label simulation with base costs."""

        self.cost = cost or CostScenario()
        self.backtester = EngulfingBaselineBacktester(self.cost)
        self.label_generator = CandidateLabelGenerator(self.cost)

    def generate(self, rows: list[ReferenceHistoryRow]) -> DatasetGenerationResult:
        """Generate all complete training and validation samples."""

        samples: list[DatasetSample] = []
        excluded_candidates: list[ExcludedCandidate] = []
        exclusions: Counter[str] = Counter()
        candidate_count = 0
        for segment in _split_segments(rows):
            candles = [row.candle for row in segment]
            calculated = calculate_segment_bar_features(candles)
            for index in range(1, len(candles)):
                detection = EngulfingDetector.detect(candles[index - 1], candles[index])
                if not detection.is_pattern or detection.signal_id is None:
                    continue
                candidate_count += 1
                event_features = calculate_event_features(candles, calculated, index, detection.direction)
                sequence_features = sequence_window(calculated, index, 60)
                if event_features is None or sequence_features is None:
                    _exclude(exclusions, excluded_candidates, detection.signal_id, candles[index].open_time_utc, "feature_warmup_or_invalid")
                    continue
                atr = calculated[index].atr14
                if atr is None:
                    _exclude(exclusions, excluded_candidates, detection.signal_id, candles[index].open_time_utc, "feature_warmup_or_invalid")
                    continue
                future = candles[index + 1 : index + 13]
                if len(future) < 12:
                    _exclude(exclusions, excluded_candidates, detection.signal_id, candles[index].open_time_utc, "dataset_end_or_hard_break")
                    continue
                filter_entry, filter_stop = self.backtester._entry_and_stop_for_cost(
                    self.cost,
                    detection.direction,
                    future[0].open,
                    candles[index - 1],
                    candles[index],
                    atr,
                )
                if not self.backtester._passes_cost_filter(detection.direction, filter_entry, filter_stop):
                    _exclude(exclusions, excluded_candidates, detection.signal_id, candles[index].open_time_utc, "cost_filter")
                    continue
                split = _assign_split(candles, index)
                if split is None:
                    _exclude(exclusions, excluded_candidates, detection.signal_id, candles[index].open_time_utc, "split_boundary")
                    continue
                label = self.label_generator.generate(
                    detection,
                    candles[index - 1],
                    candles[index],
                    atr,
                    future,
                )
                if label is None:
                    _exclude(exclusions, excluded_candidates, detection.signal_id, candles[index].open_time_utc, "label_incomplete")
                    continue
                samples.append(
                    DatasetSample(
                        signal_id=detection.signal_id,
                        signal_time_utc=candles[index].open_time_utc,
                        sequence_start_time_utc=candles[index - 59].open_time_utc,
                        label_end_time_utc=candles[index + 12].open_time_utc,
                        split=split,
                        pattern_direction=detection.direction.value,
                        event_features=event_features,
                        sequence_features=sequence_features,
                        label=label,
                    )
                )
        class_counts: dict[str, dict[str, int]] = {}
        for split in ("train", "validation"):
            counts = Counter(sample.label.direction_label for sample in samples if sample.split == split)
            class_counts[split] = {label: counts.get(label, 0) for label in ("short", "flat", "long")}
        return DatasetGenerationResult(
            candidate_count=candidate_count,
            samples=tuple(samples),
            excluded_candidates=tuple(excluded_candidates),
            exclusion_counts=dict(sorted(exclusions.items())),
            class_counts_by_split=class_counts,
        )


def write_dataset_jsonl(result: DatasetGenerationResult, path: Path) -> str:
    """Write complete samples as deterministic LF JSON Lines and return SHA-256."""

    path.parent.mkdir(parents=True, exist_ok=True)
    digest = hashlib.sha256()
    records: list[tuple[datetime, str, DatasetSample | ExcludedCandidate]] = [
        (sample.signal_time_utc, "complete", sample) for sample in result.samples
    ]
    records.extend(
        (candidate.signal_time_utc, "excluded", candidate) for candidate in result.excluded_candidates
    )
    records.sort(key=lambda item: (item[0], item[1], item[2].signal_id))
    with path.open("wb") as stream:
        for _, status, record in records:
            if status == "excluded":
                assert isinstance(record, ExcludedCandidate)
                payload = {
                    "status": "excluded",
                    "signal_id": record.signal_id,
                    "signal_time_utc": record.signal_time_utc.isoformat().replace("+00:00", "Z"),
                    "reason": record.reason,
                }
                line = json.dumps(payload, ensure_ascii=True, separators=(",", ":"), sort_keys=True)
                encoded = (line + "\n").encode("utf-8")
                stream.write(encoded)
                digest.update(encoded)
                continue
            assert isinstance(record, DatasetSample)
            sample = record
            payload = {
                "status": "complete",
                "signal_id": sample.signal_id,
                "signal_time_utc": sample.signal_time_utc.isoformat().replace("+00:00", "Z"),
                "sequence_start_time_utc": sample.sequence_start_time_utc.isoformat().replace("+00:00", "Z"),
                "label_end_time_utc": sample.label_end_time_utc.isoformat().replace("+00:00", "Z"),
                "split": sample.split,
                "pattern_direction": sample.pattern_direction,
                "event_features": sample.event_features,
                "sequence_features": sample.sequence_features,
                "label": {
                    "direction_label": sample.label.direction_label,
                    "direction_label_value": sample.label.direction_label_value,
                    "long_net_r": sample.label.long_outcome.net_r,
                    "short_net_r": sample.label.short_outcome.net_r,
                    "best_net_r": sample.label.best_net_r,
                    "pattern_direction_net_r": sample.label.pattern_direction_net_r,
                    "long_mfe_r": sample.label.long_outcome.mfe_r,
                    "long_mae_r": sample.label.long_outcome.mae_r,
                    "short_mfe_r": sample.label.short_outcome.mfe_r,
                    "short_mae_r": sample.label.short_outcome.mae_r,
                    "bars_observed": max(
                        sample.label.long_outcome.bars_observed,
                        sample.label.short_outcome.bars_observed,
                    ),
                    "ambiguous_intrabar": sample.label.ambiguous_intrabar,
                    "label_window_complete": True,
                    "incomplete_reason": None,
                },
            }
            line = json.dumps(payload, ensure_ascii=True, separators=(",", ":"), sort_keys=True, default=_json_default)
            encoded = (line + "\n").encode("utf-8")
            stream.write(encoded)
            digest.update(encoded)
    return digest.hexdigest()


def _exclude(
    counts: Counter[str],
    candidates: list[ExcludedCandidate],
    signal_id: str,
    signal_time_utc: datetime,
    reason: str,
) -> None:
    """Retain one excluded identity and increment its unbiased reason count."""

    counts[reason] += 1
    candidates.append(ExcludedCandidate(signal_id, signal_time_utc, reason))


def _split_segments(rows: list[ReferenceHistoryRow]) -> list[list[ReferenceHistoryRow]]:
    """Split raw rows at zero-range bars and the frozen unexplained gap."""

    segments: list[list[ReferenceHistoryRow]] = []
    current: list[ReferenceHistoryRow] = []
    previous: ReferenceHistoryRow | None = None
    for row in rows:
        hard_gap = previous is not None and (
            previous.candle.open_time_utc,
            row.candle.open_time_utc,
        ) in UNEXPLAINED_GAPS
        if hard_gap or row.candle.high == row.candle.low:
            if current:
                segments.append(current)
            current = []
            previous = None
            if row.candle.high == row.candle.low:
                continue
        current.append(row)
        previous = row
    if current:
        segments.append(current)
    return segments


def _assign_split(candles: list, signal_index: int) -> str | None:
    """Assign a sample only when its sequence and label stay inside one split."""

    signal_time = candles[signal_index].open_time_utc
    sequence_start = candles[signal_index - 59].open_time_utc
    label_end = candles[signal_index + 12].open_time_utc
    if signal_time <= TRAIN_END and label_end <= TRAIN_END:
        return "train"
    if (
        signal_time >= VALIDATION_START
        and sequence_start >= VALIDATION_START
        and label_end <= VALIDATION_END
    ):
        return "validation"
    return None


def _json_default(value: object) -> object:
    """Serialize enum and datetime values used inside nested label dataclasses."""

    if hasattr(value, "value"):
        return getattr(value, "value")
    if isinstance(value, datetime):
        return value.isoformat().replace("+00:00", "Z")
    raise TypeError(f"Unsupported JSON value: {type(value)!r}")
