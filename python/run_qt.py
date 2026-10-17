"""Start the Qt engine UI: python run_qt.py [module:StrategyClass]."""
from __future__ import annotations
import importlib
import sys
from mt5_engine.qt_app import run_qt


def load_strategy(spec: str):
    module, name = spec.split(":", 1)
    return getattr(importlib.import_module(module), name)


if __name__ == "__main__":
    factory = load_strategy(sys.argv[1]) if len(sys.argv) > 1 else __import__("strategies.simple_sma", fromlist=["SimpleSmaStrategy"]).SimpleSmaStrategy
    raise SystemExit(run_qt(factory))
