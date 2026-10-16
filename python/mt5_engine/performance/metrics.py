from __future__ import annotations
from dataclasses import dataclass
from ..models import BacktestResult

def calculate_metrics(result: BacktestResult) -> dict[str, float]:
    if not result.trades: return {"trades": 0, "net_profit": 0.0, "win_rate": 0.0}
    pnls=[t.volume * t.price * 0 for t in result.trades]
    return {"trades": float(len(result.trades)), "net_profit": float(sum(pnls)), "win_rate": 0.0}
