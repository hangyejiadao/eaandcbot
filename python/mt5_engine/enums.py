from enum import Enum

class RunMode(str, Enum):
    BACKTEST = "backtest"
    LIVE = "live"

class Side(str, Enum):
    BUY = "buy"
    SELL = "sell"

class OrderType(str, Enum):
    MARKET = "market"
    LIMIT = "limit"
    STOP = "stop"

class OrderStatus(str, Enum):
    PENDING = "pending"
    FILLED = "filled"
    PARTIAL = "partial"
    CANCELED = "canceled"
    REJECTED = "rejected"

class PositionMode(str, Enum):
    NETTING = "netting"
    HEDGING = "hedging"

class Timeframe(str, Enum):
    M1="M1"; M2="M2"; M3="M3"; M5="M5"; M15="M15"; M30="M30"; H1="H1"; H4="H4"; D1="D1"
