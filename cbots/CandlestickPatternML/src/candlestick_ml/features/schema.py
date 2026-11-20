"""Structured validation for the frozen feature-schema JSON contract."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path


@dataclass(frozen=True, slots=True)
class FeatureDefinition:
    """One ordered, causal feature formula and warmup requirement."""

    index: int
    name: str
    formula: str
    warmup: int


@dataclass(frozen=True, slots=True)
class FeatureSchema:
    """Frozen event and sequence feature order with version metadata."""

    version: str
    sequence_length: int
    event_features: tuple[FeatureDefinition, ...]
    sequence_features: tuple[FeatureDefinition, ...]
    forbidden_inputs: tuple[str, ...]


def load_feature_schema(path: Path) -> FeatureSchema:
    """Load and validate the complete frozen JSON feature contract."""

    payload = json.loads(path.read_text(encoding="utf-8"))
    event_features = _load_definitions(payload["event_features"], "event")
    sequence_features = _load_definitions(payload["sequence_features"], "sequence")
    if payload["event_feature_count"] != len(event_features):
        raise ValueError("event_feature_count does not match feature definitions")
    if payload["sequence_feature_count"] != len(sequence_features):
        raise ValueError("sequence_feature_count does not match feature definitions")
    if payload["sequence_length"] < 2:
        raise ValueError("sequence_length must be at least two")
    if not payload["schema_version"] or not payload["forbidden_inputs"]:
        raise ValueError("Feature schema is missing version or forbidden inputs")
    return FeatureSchema(
        version=payload["schema_version"],
        sequence_length=payload["sequence_length"],
        event_features=event_features,
        sequence_features=sequence_features,
        forbidden_inputs=tuple(payload["forbidden_inputs"]),
    )


def _load_definitions(values: list[dict[str, object]], group: str) -> tuple[FeatureDefinition, ...]:
    """Validate unique contiguous indices and names for one feature group."""

    definitions = tuple(
        FeatureDefinition(
            index=int(value["index"]),
            name=str(value["name"]),
            formula=str(value["formula"]),
            warmup=int(value["warmup"]),
        )
        for value in values
    )
    if [definition.index for definition in definitions] != list(range(len(definitions))):
        raise ValueError(f"{group} feature indices must be contiguous and ordered")
    names = [definition.name for definition in definitions]
    if len(names) != len(set(names)):
        raise ValueError(f"{group} feature names must be unique")
    if any(not definition.name or not definition.formula or definition.warmup < 0 for definition in definitions):
        raise ValueError(f"{group} feature definition is incomplete")
    return definitions
