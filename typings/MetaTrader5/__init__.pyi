"""MetaTrader5 5.0.5735 ???????? Pylance / Pyright ???"""

from datetime import datetime
from typing import Any, Final, Mapping, NamedTuple, overload

import numpy as np

__version__: Final[str] = "5.0.5735"
__author__: Final[str] = "MetaQuotes Ltd."

DateLike = datetime | int | float

class AccountInfo(NamedTuple):
    login: int
    trade_mode: int
    leverage: int
    limit_orders: int
    margin_so_mode: int
    trade_allowed: bool
    trade_expert: bool
    margin_mode: int
    currency_digits: int
    fifo_close: bool
    balance: float
    credit: float
    profit: float
    equity: float
    margin: float
    margin_free: float
    margin_level: float
    margin_so_call: float
    margin_so_so: float
    margin_initial: float
    margin_maintenance: float
    assets: float
    liabilities: float
    commission_blocked: float
    name: str
    server: str
    currency: str
    company: str


class BookInfo(NamedTuple):
    type: int
    price: float
    volume: int
    volume_dbl: float


class OrderCheckResult(NamedTuple):
    retcode: int
    balance: float
    equity: float
    profit: float
    margin: float
    margin_free: float
    margin_level: float
    comment: str
    request: TradeRequest


class OrderSendResult(NamedTuple):
    retcode: int
    deal: int
    order: int
    volume: float
    price: float
    bid: float
    ask: float
    comment: str
    request_id: int
    retcode_external: int
    request: TradeRequest


class SymbolInfo(NamedTuple):
    custom: bool
    chart_mode: int
    select: bool
    visible: bool
    session_deals: int
    session_buy_orders: int
    session_sell_orders: int
    volume: int
    volumehigh: int
    volumelow: int
    time: int
    digits: int
    spread: int
    spread_float: bool
    ticks_bookdepth: int
    trade_calc_mode: int
    trade_mode: int
    start_time: int
    expiration_time: int
    trade_stops_level: int
    trade_freeze_level: int
    trade_exemode: int
    swap_mode: int
    swap_rollover3days: int
    margin_hedged_use_leg: bool
    expiration_mode: int
    filling_mode: int
    order_mode: int
    order_gtc_mode: int
    option_mode: int
    option_right: int
    bid: float
    bidhigh: float
    bidlow: float
    ask: float
    askhigh: float
    asklow: float
    last: float
    lasthigh: float
    lastlow: float
    volume_real: float
    volumehigh_real: float
    volumelow_real: float
    option_strike: float
    point: float
    trade_tick_value: float
    trade_tick_value_profit: float
    trade_tick_value_loss: float
    trade_tick_size: float
    trade_contract_size: float
    trade_accrued_interest: float
    trade_face_value: float
    trade_liquidity_rate: float
    volume_min: float
    volume_max: float
    volume_step: float
    volume_limit: float
    swap_long: float
    swap_short: float
    margin_initial: float
    margin_maintenance: float
    session_volume: float
    session_turnover: float
    session_interest: float
    session_buy_orders_volume: float
    session_sell_orders_volume: float
    session_open: float
    session_close: float
    session_aw: float
    session_price_settlement: float
    session_price_limit_min: float
    session_price_limit_max: float
    margin_hedged: float
    price_change: float
    price_volatility: float
    price_theoretical: float
    price_greeks_delta: float
    price_greeks_theta: float
    price_greeks_gamma: float
    price_greeks_vega: float
    price_greeks_rho: float
    price_greeks_omega: float
    price_sensitivity: float
    basis: str
    category: str
    currency_base: str
    currency_profit: str
    currency_margin: str
    bank: str
    description: str
    exchange: str
    formula: str
    isin: str
    name: str
    page: str
    path: str


class TerminalInfo(NamedTuple):
    community_account: bool
    community_connection: bool
    connected: bool
    dlls_allowed: bool
    trade_allowed: bool
    tradeapi_disabled: bool
    email_enabled: bool
    ftp_enabled: bool
    notifications_enabled: bool
    mqid: bool
    build: int
    maxbars: int
    codepage: int
    ping_last: int
    community_balance: float
    retransmission: float
    company: str
    name: str
    language: str
    path: str
    data_path: str
    commondata_path: str


class Tick(NamedTuple):
    time: int
    bid: float
    ask: float
    last: float
    volume: int
    time_msc: int
    flags: int
    volume_real: float


class TradeDeal(NamedTuple):
    ticket: int
    order: int
    time: int
    time_msc: int
    type: int
    entry: int
    magic: int
    position_id: int
    reason: int
    volume: float
    price: float
    commission: float
    swap: float
    profit: float
    fee: float
    symbol: str
    comment: str
    external_id: str


class TradeOrder(NamedTuple):
    ticket: int
    time_setup: int
    time_setup_msc: int
    time_done: int
    time_done_msc: int
    time_expiration: int
    type: int
    type_time: int
    type_filling: int
    state: int
    magic: int
    position_id: int
    position_by_id: int
    reason: int
    volume_initial: float
    volume_current: float
    price_open: float
    sl: float
    tp: float
    price_current: float
    price_stoplimit: float
    symbol: str
    comment: str
    external_id: str


class TradePosition(NamedTuple):
    ticket: int
    time: int
    time_msc: int
    time_update: int
    time_update_msc: int
    type: int
    magic: int
    identifier: int
    reason: int
    volume: float
    price_open: float
    sl: float
    tp: float
    price_current: float
    swap: float
    profit: float
    symbol: str
    comment: str
    external_id: str


class TradeRequest(NamedTuple):
    action: int
    magic: int
    order: int
    symbol: str
    volume: float
    price: float
    stoplimit: float
    sl: float
    tp: float
    deviation: int
    type: int
    type_filling: int
    type_time: int
    expiration: DateLike
    comment: str
    position: int
    position_by: int


RequestLike = TradeRequest | Mapping[str, Any]

# --- module functions ---
def initialize(
    path: str | None = ...,
    *,
    login: int | None = ...,
    password: str | None = ...,
    server: str | None = ...,
    timeout: int | None = ...,
    portable: bool | None = ...,
) -> bool: ...

def login(
    login: int,
    password: str | None = ...,
    server: str | None = ...,
) -> bool: ...

def shutdown() -> bool: ...

def version() -> tuple[int, int, str]: ...

def last_error() -> tuple[int, str]: ...

def terminal_info() -> TerminalInfo | None: ...
def account_info() -> AccountInfo | None: ...

def symbols_total() -> int: ...
def symbols_get(group: str | None = ...) -> tuple[SymbolInfo, ...] | None: ...
def symbol_info(symbol: str) -> SymbolInfo | None: ...
def symbol_info_tick(symbol: str) -> Tick | None: ...
def symbol_select(symbol: str, enable: bool = True) -> bool: ...

def market_book_add(symbol: str) -> bool: ...
def market_book_get(symbol: str) -> tuple[BookInfo, ...] | None: ...
def market_book_release(symbol: str) -> bool: ...

def copy_rates_from(
    symbol: str, timeframe: int, date_from: DateLike, count: int
) -> np.ndarray | None: ...
def copy_rates_from_pos(
    symbol: str, timeframe: int, start_pos: int, count: int
) -> np.ndarray | None: ...
def copy_rates_range(
    symbol: str, timeframe: int, date_from: DateLike, date_to: DateLike
) -> np.ndarray | None: ...
def copy_ticks_from(
    symbol: str, date_from: DateLike, count: int, flags: int
) -> np.ndarray | None: ...
def copy_ticks_range(
    symbol: str, date_from: DateLike, date_to: DateLike, flags: int
) -> np.ndarray | None: ...

def orders_total() -> int: ...
def orders_get(
    symbol: str | None = ..., ticket: int | None = ..., group: str | None = ...
) -> tuple[TradeOrder, ...] | None: ...

def positions_total() -> int: ...
def positions_get(
    symbol: str | None = ..., ticket: int | None = ..., group: str | None = ...
) -> tuple[TradePosition, ...] | None: ...

def history_orders_total(date_from: DateLike, date_to: DateLike) -> int: ...
def history_orders_get(
    date_from: DateLike | None = ...,
    date_to: DateLike | None = ...,
    group: str | None = ...,
    *,
    position: int | None = ...,
    ticket: int | None = ...,
) -> tuple[TradeOrder, ...] | None: ...
def history_deals_total(date_from: DateLike, date_to: DateLike) -> int: ...
def history_deals_get(
    date_from: DateLike | None = ...,
    date_to: DateLike | None = ...,
    group: str | None = ...,
    *,
    position: int | None = ...,
    ticket: int | None = ...,
) -> tuple[TradeDeal, ...] | None: ...

def order_calc_margin(
    action: int, symbol: str, volume: float, price: float, /
) -> float | None: ...
def order_calc_profit(
    action: int, symbol: str, volume: float, price_open: float, price_close: float, /
) -> float | None: ...
def order_check(request: RequestLike) -> OrderCheckResult | None: ...
def order_send(request: RequestLike) -> OrderSendResult | None: ...

def Buy(
    symbol: str, volume: float, price: float | None = ..., *,
    comment: str | None = ..., ticket: int | None = ...
) -> OrderSendResult | None: ...
def Sell(
    symbol: str, volume: float, price: float | None = ..., *,
    comment: str | None = ..., ticket: int | None = ...
) -> OrderSendResult | None: ...
def Close(
    symbol: str, *, comment: str | None = ..., ticket: int | None = ...
) -> bool | str | None: ...

# --- constants ---
ACCOUNT_MARGIN_MODE_EXCHANGE: Final[int] = 1
ACCOUNT_MARGIN_MODE_RETAIL_HEDGING: Final[int] = 2
ACCOUNT_MARGIN_MODE_RETAIL_NETTING: Final[int] = 0
ACCOUNT_STOPOUT_MODE_MONEY: Final[int] = 1
ACCOUNT_STOPOUT_MODE_PERCENT: Final[int] = 0
ACCOUNT_TRADE_MODE_CONTEST: Final[int] = 1
ACCOUNT_TRADE_MODE_DEMO: Final[int] = 0
ACCOUNT_TRADE_MODE_REAL: Final[int] = 2
BOOK_TYPE_BUY: Final[int] = 2
BOOK_TYPE_BUY_MARKET: Final[int] = 4
BOOK_TYPE_SELL: Final[int] = 1
BOOK_TYPE_SELL_MARKET: Final[int] = 3
COPY_TICKS_ALL: Final[int] = -1
COPY_TICKS_INFO: Final[int] = 1
COPY_TICKS_TRADE: Final[int] = 2
DAY_OF_WEEK_FRIDAY: Final[int] = 5
DAY_OF_WEEK_MONDAY: Final[int] = 1
DAY_OF_WEEK_SATURDAY: Final[int] = 6
DAY_OF_WEEK_SUNDAY: Final[int] = 0
DAY_OF_WEEK_THURSDAY: Final[int] = 4
DAY_OF_WEEK_TUESDAY: Final[int] = 2
DAY_OF_WEEK_WEDNESDAY: Final[int] = 3
DEAL_DIVIDEND: Final[int] = 15
DEAL_DIVIDEND_FRANKED: Final[int] = 16
DEAL_ENTRY_IN: Final[int] = 0
DEAL_ENTRY_INOUT: Final[int] = 2
DEAL_ENTRY_OUT: Final[int] = 1
DEAL_ENTRY_OUT_BY: Final[int] = 3
DEAL_REASON_CLIENT: Final[int] = 0
DEAL_REASON_EXPERT: Final[int] = 3
DEAL_REASON_MOBILE: Final[int] = 1
DEAL_REASON_ROLLOVER: Final[int] = 7
DEAL_REASON_SL: Final[int] = 4
DEAL_REASON_SO: Final[int] = 6
DEAL_REASON_SPLIT: Final[int] = 9
DEAL_REASON_TP: Final[int] = 5
DEAL_REASON_VMARGIN: Final[int] = 8
DEAL_REASON_WEB: Final[int] = 2
DEAL_TAX: Final[int] = 17
DEAL_TYPE_BALANCE: Final[int] = 2
DEAL_TYPE_BONUS: Final[int] = 6
DEAL_TYPE_BUY: Final[int] = 0
DEAL_TYPE_BUY_CANCELED: Final[int] = 13
DEAL_TYPE_CHARGE: Final[int] = 4
DEAL_TYPE_COMMISSION: Final[int] = 7
DEAL_TYPE_COMMISSION_AGENT_DAILY: Final[int] = 10
DEAL_TYPE_COMMISSION_AGENT_MONTHLY: Final[int] = 11
DEAL_TYPE_COMMISSION_DAILY: Final[int] = 8
DEAL_TYPE_COMMISSION_MONTHLY: Final[int] = 9
DEAL_TYPE_CORRECTION: Final[int] = 5
DEAL_TYPE_CREDIT: Final[int] = 3
DEAL_TYPE_INTEREST: Final[int] = 12
DEAL_TYPE_SELL: Final[int] = 1
DEAL_TYPE_SELL_CANCELED: Final[int] = 14
ORDER_FILLING_BOC: Final[int] = 3
ORDER_FILLING_FOK: Final[int] = 0
ORDER_FILLING_IOC: Final[int] = 1
ORDER_FILLING_RETURN: Final[int] = 2
ORDER_REASON_CLIENT: Final[int] = 0
ORDER_REASON_EXPERT: Final[int] = 3
ORDER_REASON_MOBILE: Final[int] = 1
ORDER_REASON_SL: Final[int] = 4
ORDER_REASON_SO: Final[int] = 6
ORDER_REASON_TP: Final[int] = 5
ORDER_REASON_WEB: Final[int] = 2
ORDER_STATE_CANCELED: Final[int] = 2
ORDER_STATE_EXPIRED: Final[int] = 6
ORDER_STATE_FILLED: Final[int] = 4
ORDER_STATE_PARTIAL: Final[int] = 3
ORDER_STATE_PLACED: Final[int] = 1
ORDER_STATE_REJECTED: Final[int] = 5
ORDER_STATE_REQUEST_ADD: Final[int] = 7
ORDER_STATE_REQUEST_CANCEL: Final[int] = 9
ORDER_STATE_REQUEST_MODIFY: Final[int] = 8
ORDER_STATE_STARTED: Final[int] = 0
ORDER_TIME_DAY: Final[int] = 1
ORDER_TIME_GTC: Final[int] = 0
ORDER_TIME_SPECIFIED: Final[int] = 2
ORDER_TIME_SPECIFIED_DAY: Final[int] = 3
ORDER_TYPE_BUY: Final[int] = 0
ORDER_TYPE_BUY_LIMIT: Final[int] = 2
ORDER_TYPE_BUY_STOP: Final[int] = 4
ORDER_TYPE_BUY_STOP_LIMIT: Final[int] = 6
ORDER_TYPE_CLOSE_BY: Final[int] = 8
ORDER_TYPE_SELL: Final[int] = 1
ORDER_TYPE_SELL_LIMIT: Final[int] = 3
ORDER_TYPE_SELL_STOP: Final[int] = 5
ORDER_TYPE_SELL_STOP_LIMIT: Final[int] = 7
POSITION_REASON_CLIENT: Final[int] = 0
POSITION_REASON_EXPERT: Final[int] = 3
POSITION_REASON_MOBILE: Final[int] = 1
POSITION_REASON_WEB: Final[int] = 2
POSITION_TYPE_BUY: Final[int] = 0
POSITION_TYPE_SELL: Final[int] = 1
RES_E_AUTH_FAILED: Final[int] = -6
RES_E_AUTO_TRADING_DISABLED: Final[int] = -8
RES_E_FAIL: Final[int] = -1
RES_E_INTERNAL_FAIL: Final[int] = -10000
RES_E_INTERNAL_FAIL_CONNECT: Final[int] = -10004
RES_E_INTERNAL_FAIL_INIT: Final[int] = -10003
RES_E_INTERNAL_FAIL_RECEIVE: Final[int] = -10002
RES_E_INTERNAL_FAIL_SEND: Final[int] = -10001
RES_E_INTERNAL_FAIL_TIMEOUT: Final[int] = -10005
RES_E_INVALID_PARAMS: Final[int] = -2
RES_E_INVALID_VERSION: Final[int] = -5
RES_E_NOT_FOUND: Final[int] = -4
RES_E_NO_MEMORY: Final[int] = -3
RES_E_UNSUPPORTED: Final[int] = -7
RES_S_OK: Final[int] = 1
SYMBOL_CALC_MODE_CFD: Final[int] = 2
SYMBOL_CALC_MODE_CFDINDEX: Final[int] = 3
SYMBOL_CALC_MODE_CFDLEVERAGE: Final[int] = 4
SYMBOL_CALC_MODE_EXCH_BONDS: Final[int] = 37
SYMBOL_CALC_MODE_EXCH_BONDS_MOEX: Final[int] = 39
SYMBOL_CALC_MODE_EXCH_FUTURES: Final[int] = 33
SYMBOL_CALC_MODE_EXCH_OPTIONS: Final[int] = 34
SYMBOL_CALC_MODE_EXCH_OPTIONS_MARGIN: Final[int] = 36
SYMBOL_CALC_MODE_EXCH_STOCKS: Final[int] = 32
SYMBOL_CALC_MODE_EXCH_STOCKS_MOEX: Final[int] = 38
SYMBOL_CALC_MODE_FOREX: Final[int] = 0
SYMBOL_CALC_MODE_FOREX_NO_LEVERAGE: Final[int] = 5
SYMBOL_CALC_MODE_FUTURES: Final[int] = 1
SYMBOL_CALC_MODE_SERV_COLLATERAL: Final[int] = 64
SYMBOL_CHART_MODE_BID: Final[int] = 0
SYMBOL_CHART_MODE_LAST: Final[int] = 1
SYMBOL_OPTION_MODE_AMERICAN: Final[int] = 1
SYMBOL_OPTION_MODE_EUROPEAN: Final[int] = 0
SYMBOL_OPTION_RIGHT_CALL: Final[int] = 0
SYMBOL_OPTION_RIGHT_PUT: Final[int] = 1
SYMBOL_ORDERS_DAILY: Final[int] = 1
SYMBOL_ORDERS_DAILY_NO_STOPS: Final[int] = 2
SYMBOL_ORDERS_GTC: Final[int] = 0
SYMBOL_SWAP_MODE_CURRENCY_DEPOSIT: Final[int] = 4
SYMBOL_SWAP_MODE_CURRENCY_MARGIN: Final[int] = 3
SYMBOL_SWAP_MODE_CURRENCY_SYMBOL: Final[int] = 2
SYMBOL_SWAP_MODE_DISABLED: Final[int] = 0
SYMBOL_SWAP_MODE_INTEREST_CURRENT: Final[int] = 5
SYMBOL_SWAP_MODE_INTEREST_OPEN: Final[int] = 6
SYMBOL_SWAP_MODE_POINTS: Final[int] = 1
SYMBOL_SWAP_MODE_REOPEN_BID: Final[int] = 8
SYMBOL_SWAP_MODE_REOPEN_CURRENT: Final[int] = 7
SYMBOL_TRADE_EXECUTION_EXCHANGE: Final[int] = 3
SYMBOL_TRADE_EXECUTION_INSTANT: Final[int] = 1
SYMBOL_TRADE_EXECUTION_MARKET: Final[int] = 2
SYMBOL_TRADE_EXECUTION_REQUEST: Final[int] = 0
SYMBOL_TRADE_MODE_CLOSEONLY: Final[int] = 3
SYMBOL_TRADE_MODE_DISABLED: Final[int] = 0
SYMBOL_TRADE_MODE_FULL: Final[int] = 4
SYMBOL_TRADE_MODE_LONGONLY: Final[int] = 1
SYMBOL_TRADE_MODE_SHORTONLY: Final[int] = 2
TICK_FLAG_ASK: Final[int] = 4
TICK_FLAG_BID: Final[int] = 2
TICK_FLAG_BUY: Final[int] = 32
TICK_FLAG_LAST: Final[int] = 8
TICK_FLAG_SELL: Final[int] = 64
TICK_FLAG_VOLUME: Final[int] = 16
TIMEFRAME_D1: Final[int] = 16408
TIMEFRAME_H1: Final[int] = 16385
TIMEFRAME_H12: Final[int] = 16396
TIMEFRAME_H2: Final[int] = 16386
TIMEFRAME_H3: Final[int] = 16387
TIMEFRAME_H4: Final[int] = 16388
TIMEFRAME_H6: Final[int] = 16390
TIMEFRAME_H8: Final[int] = 16392
TIMEFRAME_M1: Final[int] = 1
TIMEFRAME_M10: Final[int] = 10
TIMEFRAME_M12: Final[int] = 12
TIMEFRAME_M15: Final[int] = 15
TIMEFRAME_M2: Final[int] = 2
TIMEFRAME_M20: Final[int] = 20
TIMEFRAME_M3: Final[int] = 3
TIMEFRAME_M30: Final[int] = 30
TIMEFRAME_M4: Final[int] = 4
TIMEFRAME_M5: Final[int] = 5
TIMEFRAME_M6: Final[int] = 6
TIMEFRAME_MN1: Final[int] = 49153
TIMEFRAME_W1: Final[int] = 32769
TRADE_ACTION_CLOSE_BY: Final[int] = 10
TRADE_ACTION_DEAL: Final[int] = 1
TRADE_ACTION_MODIFY: Final[int] = 7
TRADE_ACTION_PENDING: Final[int] = 5
TRADE_ACTION_REMOVE: Final[int] = 8
TRADE_ACTION_SLTP: Final[int] = 6
TRADE_RETCODE_CANCEL: Final[int] = 10007
TRADE_RETCODE_CLIENT_DISABLES_AT: Final[int] = 10027
TRADE_RETCODE_CLOSE_ONLY: Final[int] = 10044
TRADE_RETCODE_CLOSE_ORDER_EXIST: Final[int] = 10039
TRADE_RETCODE_CONNECTION: Final[int] = 10031
TRADE_RETCODE_DONE: Final[int] = 10009
TRADE_RETCODE_DONE_PARTIAL: Final[int] = 10010
TRADE_RETCODE_ERROR: Final[int] = 10011
TRADE_RETCODE_FIFO_CLOSE: Final[int] = 10045
TRADE_RETCODE_FROZEN: Final[int] = 10029
TRADE_RETCODE_INVALID: Final[int] = 10013
TRADE_RETCODE_INVALID_CLOSE_VOLUME: Final[int] = 10038
TRADE_RETCODE_INVALID_EXPIRATION: Final[int] = 10022
TRADE_RETCODE_INVALID_FILL: Final[int] = 10030
TRADE_RETCODE_INVALID_ORDER: Final[int] = 10035
TRADE_RETCODE_INVALID_PRICE: Final[int] = 10015
TRADE_RETCODE_INVALID_STOPS: Final[int] = 10016
TRADE_RETCODE_INVALID_VOLUME: Final[int] = 10014
TRADE_RETCODE_LIMIT_ORDERS: Final[int] = 10033
TRADE_RETCODE_LIMIT_POSITIONS: Final[int] = 10040
TRADE_RETCODE_LIMIT_VOLUME: Final[int] = 10034
TRADE_RETCODE_LOCKED: Final[int] = 10028
TRADE_RETCODE_LONG_ONLY: Final[int] = 10042
TRADE_RETCODE_MARKET_CLOSED: Final[int] = 10018
TRADE_RETCODE_NO_CHANGES: Final[int] = 10025
TRADE_RETCODE_NO_MONEY: Final[int] = 10019
TRADE_RETCODE_ONLY_REAL: Final[int] = 10032
TRADE_RETCODE_ORDER_CHANGED: Final[int] = 10023
TRADE_RETCODE_PLACED: Final[int] = 10008
TRADE_RETCODE_POSITION_CLOSED: Final[int] = 10036
TRADE_RETCODE_PRICE_CHANGED: Final[int] = 10020
TRADE_RETCODE_PRICE_OFF: Final[int] = 10021
TRADE_RETCODE_REJECT: Final[int] = 10006
TRADE_RETCODE_REJECT_CANCEL: Final[int] = 10041
TRADE_RETCODE_REQUOTE: Final[int] = 10004
TRADE_RETCODE_SERVER_DISABLES_AT: Final[int] = 10026
TRADE_RETCODE_SHORT_ONLY: Final[int] = 10043
TRADE_RETCODE_TIMEOUT: Final[int] = 10012
TRADE_RETCODE_TOO_MANY_REQUESTS: Final[int] = 10024
TRADE_RETCODE_TRADE_DISABLED: Final[int] = 10017
