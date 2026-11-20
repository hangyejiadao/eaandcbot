"""Feature schema contracts and future causal calculators."""

from candlestick_ml.features.calculator import (
    EVENT_FEATURE_NAMES,
    SEQUENCE_FEATURE_NAMES,
    CalculatedBarFeatures,
    calculate_event_features,
    calculate_segment_bar_features,
    sequence_window,
)
from candlestick_ml.features.schema import FeatureDefinition, FeatureSchema, load_feature_schema

__all__ = [
    "EVENT_FEATURE_NAMES",
    "SEQUENCE_FEATURE_NAMES",
    "CalculatedBarFeatures",
    "FeatureDefinition",
    "FeatureSchema",
    "calculate_event_features",
    "calculate_segment_bar_features",
    "load_feature_schema",
    "sequence_window",
]
