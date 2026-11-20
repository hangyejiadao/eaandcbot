"""Tests for the frozen event and LSTM sequence feature contract."""

import json
from pathlib import Path

import pytest

from candlestick_ml.features.schema import load_feature_schema


SCHEMA_PATH = Path(__file__).parents[1] / "schemas" / "feature-schema-v1.json"


def test_schema_has_frozen_counts_order_and_sequence_shape() -> None:
    """The checked-in schema must expose exact event and sequence dimensions."""

    schema = load_feature_schema(SCHEMA_PATH)

    assert schema.version == "engulfing-feature-schema-v1"
    assert schema.sequence_length == 60
    assert len(schema.event_features) == 34
    assert len(schema.sequence_features) == 20
    assert schema.event_features[0].name == "pattern_direction"
    assert schema.event_features[-1].name == "weekday_cos"
    assert schema.sequence_features[0].name == "open_return_1"
    assert schema.sequence_features[-1].name == "weekday_cos"


def test_schema_requires_training_only_scaling_and_forbids_future_state() -> None:
    """The contract must keep scaling causal and list unsafe model inputs."""

    payload = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))

    assert "training split only" in payload["scaling_policy"]
    assert "future bars" in payload["forbidden_inputs"]
    assert "label values" in payload["forbidden_inputs"]
    assert "account equity" in payload["forbidden_inputs"]
    assert payload["missing_value_policy"].startswith("fail sample")


def test_schema_warmup_covers_percentiles_and_lstm_feature_history() -> None:
    """Long rolling features must require complete causal warmup windows."""

    schema = load_feature_schema(SCHEMA_PATH)
    event = {feature.name: feature for feature in schema.event_features}
    sequence = {feature.name: feature for feature in schema.sequence_features}

    assert event["atr_percentile_100"].warmup == 113
    assert event["bollinger_width_percentile_100"].warmup == 119
    assert sequence["ema50_distance_atr"].warmup == 50


def test_loader_rejects_duplicate_feature_names(tmp_path) -> None:
    """A schema cannot silently alias two columns to the same model input."""

    payload = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))
    payload["event_features"][1]["name"] = payload["event_features"][0]["name"]
    path = tmp_path / "invalid.json"
    path.write_text(json.dumps(payload), encoding="utf-8")

    with pytest.raises(ValueError, match="names must be unique"):
        load_feature_schema(path)
