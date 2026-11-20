"""Tests for the frozen direction and quality label contract."""

import json
from pathlib import Path

import pytest

from candlestick_ml.labels.schema import load_label_schema


SCHEMA_PATH = Path(__file__).parents[1] / "schemas" / "label-schema-v1.json"


def test_label_schema_freezes_classes_horizon_and_thresholds() -> None:
    """The checked-in label contract must preserve its core business values."""

    schema = load_label_schema(SCHEMA_PATH)

    assert schema.version == "engulfing-label-schema-v1"
    assert schema.class_order == ("short", "flat", "long")
    assert schema.class_values == {"short": 0, "flat": 1, "long": 2}
    assert schema.maximum_holding_bars == 12
    assert schema.minimum_best_net_r == 0.25
    assert schema.minimum_direction_advantage_r == 0.5


def test_label_outputs_are_explicitly_excluded_from_features() -> None:
    """Future outcome fields must never be eligible model inputs."""

    schema = load_label_schema(SCHEMA_PATH)

    assert set(schema.feature_exclusion).issubset(schema.output_fields)
    assert "direction_label" in schema.feature_exclusion
    assert "best_net_r" in schema.feature_exclusion
    assert "long_mfe_r" in schema.feature_exclusion
    assert "label_window_complete" in schema.feature_exclusion


def test_label_split_protection_covers_full_horizon() -> None:
    """Purge and embargo must be no shorter than the maximum future window."""

    schema = load_label_schema(SCHEMA_PATH)

    assert schema.purge_bars >= schema.maximum_holding_bars
    assert schema.embargo_bars >= schema.maximum_holding_bars


def test_loader_rejects_short_purge(tmp_path) -> None:
    """A schema cannot allow label observations to cross time splits."""

    payload = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))
    payload["split_policy"]["purge_bars"] = 11
    path = tmp_path / "invalid.json"
    path.write_text(json.dumps(payload), encoding="utf-8")

    with pytest.raises(ValueError, match="Purge"):
        load_label_schema(path)
