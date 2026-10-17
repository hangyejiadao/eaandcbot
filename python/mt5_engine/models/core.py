from __future__ import annotations
from dataclasses import dataclass, field
from datetime import datetime
from typing import Any
from ..enums import OrderStatus, OrderType, PositionMode, Side

@dataclass(slots=True)
class Tick:
    time: datetime; symbol: str; bid: float; ask: float; last: float | None = None; volume: float = 0.0

@dataclass(slots=True)
class Bar:
    time: datetime; symbol: str; timeframe: str; open: float; high: float; low: float; close: float; volume: float = 0.0; spread: float | None = None

@dataclass(slots=True)
class OrderRequest:
    symbol: str; side: Side; order_type: OrderType; volume: float; price: float | None = None; stop_loss: float | None = None; take_profit: float | None = None; expiration: datetime | None = None; comment: str = ""; magic: int = 0

@dataclass(slots=True)
class Order:
    id: str; request: OrderRequest; status: OrderStatus; created_at: datetime; filled_volume: float = 0.0; fill_price: float | None = None; reason: str = ""

@dataclass(slots=True)
class Trade:
    id: str; order_id: str; symbol: str; side: Side; volume: float; price: float; time: datetime; commission: float = 0.0; swap: float = 0.0; slippage: float = 0.0; pnl: float = 0.0

@dataclass(slots=True)
class Position:
    id: str; symbol: str; side: Side; volume: float; entry_price: float; opened_at: datetime; stop_loss: float | None = None; take_profit: float | None = None; realized_pnl: float = 0.0

@dataclass(slots=True)
class AccountSnapshot:
    time: datetime; balance: float; equity: float; margin: float; free_margin: float; realized_pnl: float; unrealized_pnl: float

@dataclass(slots=True)
class SymbolSpec:
    symbol: str; digits: int = 5; point: float = 0.00001; contract_size: float = 100000.0; volume_min: float = 0.01; volume_max: float = 100.0; volume_step: float = 0.01; tick_value: float = 1.0; leverage: float = 100.0; spread: float = 0.0001; commission_per_lot: float = 0.0; swap_long: float = 0.0; swap_short: float = 0.0

@dataclass(slots=True)
class OrderResult:
    accepted: bool; order: Order | None = None; trade: Trade | None = None; message: str = ""

@dataclass(slots=True)
class BacktestResult:
    orders: list[Order] = field(default_factory=list); trades: list[Trade] = field(default_factory=list); positions: list[Position] = field(default_factory=list); equity_curve: list[AccountSnapshot] = field(default_factory=list); metrics: dict[str, Any] = field(default_factory=dict)
