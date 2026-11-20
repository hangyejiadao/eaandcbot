"""Structured validation for the frozen direction and quality label schema."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path


@dataclass(frozen=True, slots=True)
class LabelSchema:
    """Frozen classes, thresholds, horizon, outputs, and split protection."""

    version: str
    class_order: tuple[str, ...]
    class_values: dict[str, int]
    maximum_holding_bars: int
    minimum_best_net_r: float
    minimum_direction_advantage_r: float
    output_fields: tuple[str, ...]
    incomplete_reasons: tuple[str, ...]
    feature_exclusion: tuple[str, ...]
    purge_bars: int
    embargo_bars: int


def load_label_schema(path: Path) -> LabelSchema:
    """Load and validate the complete frozen label JSON contract."""

    payload = json.loads(path.read_text(encoding="utf-8"))
    class_order = tuple(payload["class_order"])
    class_values = {str(key): int(value) for key, value in payload["class_values"].items()}
    if class_order != ("short", "flat", "long"):
        raise ValueError("class_order must remain short, flat, long")
    if tuple(class_values) != class_order or tuple(class_values.values()) != (0, 1, 2):
        raise ValueError("class_values must map the frozen class order to 0, 1, 2")
    if payload["maximum_holding_bars"] != 12 or payload["take_profit_r"] != 2.0:
        raise ValueError("Label horizon and target must match engulfing-rules-v1")
    if payload["minimum_best_net_r"] <= 0 or payload["minimum_direction_advantage_r"] <= 0:
        raise ValueError("Label thresholds must be positive")
    outputs = tuple(payload["output_fields"])
    exclusions = tuple(payload["feature_exclusion"])
    if len(outputs) != len(set(outputs)) or not set(exclusions).issubset(outputs):
        raise ValueError("Label outputs or feature exclusions are inconsistent")
    split = payload["split_policy"]
    if split["purge_bars"] < payload["maximum_holding_bars"]:
        raise ValueError("Purge must cover the complete label horizon")
    if split["embargo_bars"] < payload["maximum_holding_bars"]:
        raise ValueError("Embargo must cover the complete label horizon")
    return LabelSchema(
        version=payload["schema_version"],
        class_order=class_order,
        class_values=class_values,
        maximum_holding_bars=payload["maximum_holding_bars"],
        minimum_best_net_r=payload["minimum_best_net_r"],
        minimum_direction_advantage_r=payload["minimum_direction_advantage_r"],
        output_fields=outputs,
        incomplete_reasons=tuple(payload["incomplete_reasons"]),
        feature_exclusion=exclusions,
        purge_bars=split["purge_bars"],
        embargo_bars=split["embargo_bars"],
    )
