from __future__ import annotations
from dataclasses import dataclass
from .enums import RunMode
from .backtest import BacktestBroker, BacktestConfig, BacktestRuntime

@dataclass
class Engine:
    mode: RunMode
    broker: object
    runtime: object | None = None

def create_engine(mode: str, *, feed=None, strategy=None, symbol=None, timeframe=None, backtest_config=None, mt5_kwargs=None):
    selected=RunMode(mode)
    if selected is RunMode.BACKTEST:
        if feed is None or strategy is None or symbol is None or timeframe is None: raise ValueError("backtest 需要 feed、strategy、symbol 和 timeframe")
        broker=BacktestBroker(backtest_config or BacktestConfig())
        return Engine(selected, broker, BacktestRuntime(feed, broker, strategy, symbol, timeframe))
    from .live import MT5Broker
    return Engine(selected, MT5Broker(**(mt5_kwargs or {})), None)
