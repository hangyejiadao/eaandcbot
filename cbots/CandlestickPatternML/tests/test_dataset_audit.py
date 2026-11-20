"""Tests for streaming dataset structure and time-leakage auditing."""

from pathlib import Path

from candlestick_ml.data.history import ReferenceHistoryRow
from candlestick_ml.dataset.audit import audit_dataset_jsonl
from candlestick_ml.dataset.generator import EngulfingDatasetGenerator, write_dataset_jsonl
from candlestick_ml.features.schema import load_feature_schema
from candlestick_ml.labels.schema import load_label_schema
from test_feature_calculator import candles


ROOT = Path(__file__).parents[1]


def test_complete_synthetic_dataset_passes_structural_audit(tmp_path: Path) -> None:
    """A generated sample must be finite, unique, dimensioned, and split-safe."""

    rows = [
        ReferenceHistoryRow(candle, "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP")
        for candle in candles()
    ]
    generated = EngulfingDatasetGenerator().generate(rows)
    path = tmp_path / "dataset.jsonl"
    expected_hash = write_dataset_jsonl(generated, path)

    audit = audit_dataset_jsonl(
        path,
        load_feature_schema(ROOT / "schemas" / "feature-schema-v1.json"),
        load_label_schema(ROOT / "schemas" / "label-schema-v1.json"),
    )

    assert audit.sha256 == expected_hash
    assert audit.record_count == 1
    assert audit.complete_count == 1
    assert audit.duplicate_signal_count == 0
    assert audit.non_finite_value_count == 0
    assert audit.dimension_error_count == 0
    assert audit.split_boundary_error_count == 0
    assert audit.final_test_record_count == 0
    assert audit.label_feature_name_overlap == ()
