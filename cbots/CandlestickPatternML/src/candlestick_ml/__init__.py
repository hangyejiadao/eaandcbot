"""Candlestick pattern machine-learning research package."""

from candlestick_ml.domain import Candle, PatternDirection
from candlestick_ml.patterns.engulfing import EngulfingDetection, EngulfingDetector

__all__ = [
    "Candle",
    "EngulfingDetection",
    "EngulfingDetector",
    "PatternDirection",
]
