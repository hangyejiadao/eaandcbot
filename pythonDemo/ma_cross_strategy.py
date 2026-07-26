"""Moving-average crossover strategy with no backtest dependencies."""

from __future__ import annotations

import pandas as pd

try:
    import MetaTrader5 as mt5
except ImportError:
    mt5 = None


class MovingAverageCrossStrategy:
    """Generate H1 SMA golden-cross and death-cross signals.

    A signal returned for bar ``i`` uses only bars through ``i - 1``. A caller
    can therefore execute it at bar ``i`` open without look-ahead bias.
    """

    LONG = 1
    FLAT = 0
    SHORT = -1

    def __init__(self, fast_period: int = 20, slow_period: int = 50) -> None:
        if fast_period <= 0 or slow_period <= 0 or fast_period >= slow_period:
            raise ValueError("Require 0 < fast_period < slow_period")
        self.fast_period = fast_period
        self.slow_period = slow_period
        self._last_live_bar: pd.Timestamp | None = None

    @property
    def minimum_execution_index(self) -> int:
        return self.slow_period + 1

    def prepare(self, rates: pd.DataFrame) -> pd.DataFrame:
        prepared = rates.copy()
        prepared["fast_ma"] = prepared["close"].rolling(self.fast_period).mean()
        prepared["slow_ma"] = prepared["close"].rolling(self.slow_period).mean()
        return prepared

    def signal_at(self, prepared_rates: pd.DataFrame, execution_index: int) -> int:
        if execution_index < self.minimum_execution_index:
            return self.FLAT

        previous = prepared_rates.iloc[execution_index - 2]
        closed = prepared_rates.iloc[execution_index - 1]

        if previous["fast_ma"] <= previous["slow_ma"] and closed["fast_ma"] > closed["slow_ma"]:
            return self.LONG
        if previous["fast_ma"] >= previous["slow_ma"] and closed["fast_ma"] < closed["slow_ma"]:
            return self.SHORT
        return self.FLAT

    def execute_mt5_signal(
        self,
        symbol: str,
        signal: int,
        volume: float,
        *,
        deviation: int = 20,
        magic: int = 20260726,
        comment: str = "h1_ma_cross",
        filling_type: int | None = None,
    ) -> list:
        """Execute a signal with the official MetaTrader5 order functions.

        MT5 must already be initialized by the caller. Only positions belonging
        to this strategy's symbol and magic number are managed.
        """
        if signal == self.FLAT:
            return []
        if signal not in (self.LONG, self.SHORT):
            raise ValueError("signal must be LONG, SHORT, or FLAT")
        if volume <= 0:
            raise ValueError("volume must be positive")
        if mt5 is None:
            raise RuntimeError("MetaTrader5 is not installed: pip install MetaTrader5")
        if not mt5.symbol_select(symbol, True):
            raise RuntimeError(f"Cannot select symbol {symbol}: {mt5.last_error()}")

        info = mt5.symbol_info(symbol)
        tick = mt5.symbol_info_tick(symbol)
        if info is None or tick is None:
            raise RuntimeError(f"Cannot read symbol or tick data for {symbol}: {mt5.last_error()}")

        positions = mt5.positions_get(symbol=symbol)
        if positions is None:
            raise RuntimeError(f"Cannot read positions for {symbol}: {mt5.last_error()}")
        owned_positions = [position for position in positions if position.magic == magic]
        desired_type = mt5.POSITION_TYPE_BUY if signal == self.LONG else mt5.POSITION_TYPE_SELL
        opposite_positions = [position for position in owned_positions if position.type != desired_type]
        same_side_exists = any(position.type == desired_type for position in owned_positions)
        order_filling = mt5.ORDER_FILLING_IOC if filling_type is None else filling_type
        results = []

        for position in opposite_positions:
            close_type = (
                mt5.ORDER_TYPE_SELL
                if position.type == mt5.POSITION_TYPE_BUY
                else mt5.ORDER_TYPE_BUY
            )
            close_price = tick.bid if close_type == mt5.ORDER_TYPE_SELL else tick.ask
            result = mt5.order_send(
                {
                    "action": mt5.TRADE_ACTION_DEAL,
                    "symbol": symbol,
                    "volume": position.volume,
                    "type": close_type,
                    "position": position.ticket,
                    "price": close_price,
                    "deviation": deviation,
                    "magic": magic,
                    "comment": f"{comment}_close",
                    "type_time": mt5.ORDER_TIME_GTC,
                    "type_filling": order_filling,
                }
            )
            self._require_mt5_fill(result, f"close position {position.ticket}")
            results.append(result)

        if same_side_exists:
            return results

        order_type = mt5.ORDER_TYPE_BUY if signal == self.LONG else mt5.ORDER_TYPE_SELL
        open_price = tick.ask if order_type == mt5.ORDER_TYPE_BUY else tick.bid
        result = mt5.order_send(
            {
                "action": mt5.TRADE_ACTION_DEAL,
                "symbol": symbol,
                "volume": volume,
                "type": order_type,
                "price": open_price,
                "deviation": deviation,
                "magic": magic,
                "comment": comment,
                "type_time": mt5.ORDER_TIME_GTC,
                "type_filling": order_filling,
            }
        )
        self._require_mt5_fill(result, f"open {symbol}")
        results.append(result)
        return results

    def trade_latest_mt5_bar(
        self,
        symbol: str,
        volume: float,
        **execution_options,
    ) -> tuple[pd.Timestamp, int, list]:
        """Read H1 bars and trade the latest fully closed crossover signal."""
        if mt5 is None:
            raise RuntimeError("MetaTrader5 is not installed: pip install MetaTrader5")
        raw = mt5.copy_rates_from_pos(
            symbol,
            mt5.TIMEFRAME_H1,
            0,
            self.minimum_execution_index + 1,
        )
        if raw is None or len(raw) <= self.minimum_execution_index:
            raise RuntimeError(f"Cannot read enough H1 rates for {symbol}: {mt5.last_error()}")
        rates = pd.DataFrame(raw)
        rates["time"] = pd.to_datetime(rates["time"], unit="s", utc=True)
        prepared = self.prepare(rates)
        execution_index = len(prepared) - 1
        signal = self.signal_at(prepared, execution_index)
        closed_time = prepared.iloc[execution_index - 1]["time"]
        if closed_time == self._last_live_bar:
            return closed_time, signal, []
        results = self.execute_mt5_signal(
            symbol,
            signal,
            volume,
            **execution_options,
        )
        self._last_live_bar = closed_time
        return closed_time, signal, results

    @staticmethod
    def _require_mt5_fill(result, operation: str) -> None:
        if result is None:
            raise RuntimeError(f"MT5 failed to {operation}: order_send returned None")
        accepted = {mt5.TRADE_RETCODE_DONE, mt5.TRADE_RETCODE_DONE_PARTIAL}
        if result.retcode not in accepted:
            raise RuntimeError(
                f"MT5 failed to {operation}: retcode={result.retcode}, comment={result.comment}"
            )
