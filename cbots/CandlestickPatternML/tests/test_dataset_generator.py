"""End-to-end tests for causal event, sequence, and label dataset generation."""

from pathlib import Path

from candlestick_ml.data.history import ReferenceHistoryRow
from candlestick_ml.dataset.generator import EngulfingDatasetGenerator, write_dataset_jsonl
from test_feature_calculator import candles


def rows() -> list[ReferenceHistoryRow]:
    """Wrap the feature-test segment in frozen source metadata."""

    return [
        ReferenceHistoryRow(candle, "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP")
        for candle in candles()
    ]


def test_generator_builds_complete_train_sample() -> None:
    """The synthetic warmed engulfing event must become one complete train sample."""

    result = EngulfingDatasetGenerator().generate(rows())

    assert result.candidate_count == 1
    assert len(result.samples) == 1
    assert len(result.excluded_candidates) == 0
    sample = result.samples[0]
    assert sample.split == "train"
    assert sample.sequence_start_time_utc < sample.signal_time_utc < sample.label_end_time_utc
    assert len(sample.event_features) == 34
    assert len(sample.sequence_features) == 60
    assert sample.label.direction_label in {"short", "flat", "long"}


def test_jsonl_output_is_byte_deterministic(tmp_path: Path) -> None:
    """Identical complete samples must generate identical bytes and SHA-256."""

    result = EngulfingDatasetGenerator().generate(rows())
    first = tmp_path / "first.jsonl"
    second = tmp_path / "second.jsonl"

    first_hash = write_dataset_jsonl(result, first)
    second_hash = write_dataset_jsonl(result, second)

    assert first_hash == second_hash
    assert first.read_bytes() == second.read_bytes()
