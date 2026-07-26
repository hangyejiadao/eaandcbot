"""H1 bar backtest engine that consumes a strategy object."""

from __future__ import annotations

from dataclasses import asdict, dataclass
from pathlib import Path

import pandas as pd

from ma_cross_strategy import MovingAverageCrossStrategy

try:
    import MetaTrader5 as mt5
except ImportError:
    mt5 = None


@dataclass
class Position:
    side: int
    entry_time: pd.Timestamp
    entry_price: float


@dataclass
class Trade:
    side: str
    entry_time: pd.Timestamp
    exit_time: pd.Timestamp
    entry_price: float
    exit_price: float
    volume: float
    profit: float
    reason: str


class H1MovingAverageBacktest:
    """Backtest engine referencing an injected moving-average strategy."""

    def __init__(
        self,
        strategy: MovingAverageCrossStrategy,
        volume: float = 0.1,
        initial_balance: float = 10_000.0,
        commission_per_lot_side: float = 0.0,
    ) -> None:
        if volume <= 0:
            raise ValueError("volume must be positive")
        if initial_balance <= 0:
            raise ValueError("initial_balance must be positive")
        self.strategy = strategy
        self.volume = volume
        self.initial_balance = initial_balance
        self.commission_per_lot_side = commission_per_lot_side

    @staticmethod
    def load_rates(
        symbol: str,
        bars: int,
        csv_path: Path | None = None,
    ) -> tuple[pd.DataFrame, float, float]:
        if csv_path:
            rates = pd.read_csv(csv_path)
            rates["time"] = pd.to_datetime(rates["time"], utc=True)
            contract_size = 100_000.0
            point = 0.00001
        else:
            if mt5 is None:
                raise RuntimeError("MetaTrader5 is not installed: pip install MetaTrader5")
            if not mt5.initialize():
                raise RuntimeError(f"MT5 initialize failed: {mt5.last_error()}")
            try:
                if not mt5.symbol_select(symbol, True):
                    raise RuntimeError(f"Cannot select symbol {symbol}: {mt5.last_error()}")
                raw = mt5.copy_rates_from_pos(symbol, mt5.TIMEFRAME_H1, 0, bars)
                info = mt5.symbol_info(symbol)
                if raw is None or len(raw) == 0:
                    raise RuntimeError(f"No H1 rates returned for {symbol}: {mt5.last_error()}")
                if info is None:
                    raise RuntimeError(f"No symbol metadata returned for {symbol}")
                rates = pd.DataFrame(raw)
                rates["time"] = pd.to_datetime(rates["time"], unit="s", utc=True)
                contract_size = float(info.trade_contract_size)
                point = float(info.point)
            finally:
                mt5.shutdown()

        required = {"time", "open", "high", "low", "close"}
        missing = required.difference(rates.columns)
        if missing:
            raise ValueError(f"Missing rate columns: {', '.join(sorted(missing))}")
        rates = rates.sort_values("time").drop_duplicates("time").reset_index(drop=True)
        if "spread" not in rates:
            rates["spread"] = 0.0
        return rates, contract_size, point

    def run(
        self,
        rates: pd.DataFrame,
        contract_size: float,
        point: float,
    ) -> tuple[pd.DataFrame, pd.DataFrame, dict[str, float]]:
        if len(rates) <= self.strategy.minimum_execution_index:
            raise ValueError("Not enough bars for the configured slow average")

        data = self.strategy.prepare(rates)
        balance = self.initial_balance
        position: Position | None = None
        trades: list[Trade] = []
        equity_rows: list[dict] = []
        round_trip_commission = self.commission_per_lot_side * self.volume * 2.0

        def spread_price(bar: pd.Series) -> float:
            return max(float(bar.get("spread", 0.0)), 0.0) * point

        def close_position(bar: pd.Series, reason: str) -> None:
            nonlocal balance, position
            if position is None:
                return
            exit_price = float(bar["open"])
            if position.side == self.strategy.SHORT:
                exit_price += spread_price(bar)
            gross = (
                (exit_price - position.entry_price)
                * position.side
                * self.volume
                * contract_size
            )
            net = gross - round_trip_commission
            balance += net
            trades.append(
                Trade(
                    side="LONG" if position.side == self.strategy.LONG else "SHORT",
                    entry_time=position.entry_time,
                    exit_time=bar["time"],
                    entry_price=position.entry_price,
                    exit_price=exit_price,
                    volume=self.volume,
                    profit=net,
                    reason=reason,
                )
            )
            position = None

        for index in range(self.strategy.minimum_execution_index, len(data)):
            bar = data.iloc[index]
            signal = self.strategy.signal_at(data, index)

            if signal == self.strategy.LONG and (position is None or position.side == self.strategy.SHORT):
                close_position(bar, "golden_cross")
                position = Position(signal, bar["time"], float(bar["open"]) + spread_price(bar))
            elif signal == self.strategy.SHORT and (position is None or position.side == self.strategy.LONG):
                close_position(bar, "death_cross")
                position = Position(signal, bar["time"], float(bar["open"]))

            unrealized = 0.0
            if position is not None:
                mark_price = float(bar["close"])
                if position.side == self.strategy.SHORT:
                    mark_price += spread_price(bar)
                unrealized = (
                    (mark_price - position.entry_price)
                    * position.side
                    * self.volume
                    * contract_size
                    - round_trip_commission
                )
            equity_rows.append({"time": bar["time"], "equity": balance + unrealized})

        if position is not None:
            final_bar = data.iloc[-1].copy()
            final_bar["open"] = final_bar["close"]
            close_position(final_bar, "end_of_test")
            equity_rows.append({"time": final_bar["time"], "equity": balance})

        trade_frame = pd.DataFrame(asdict(trade) for trade in trades)
        equity_frame = pd.DataFrame(equity_rows)
        return trade_frame, equity_frame, self._statistics(trade_frame, equity_frame, balance)

    def _statistics(
        self,
        trades: pd.DataFrame,
        equity: pd.DataFrame,
        final_balance: float,
    ) -> dict[str, float]:
        if equity.empty:
            max_drawdown = 0.0
        else:
            peak = equity["equity"].cummax()
            max_drawdown = float(((equity["equity"] - peak) / peak).min() * 100.0)
        wins = trades[trades["profit"] > 0] if not trades.empty else trades
        losses = trades[trades["profit"] < 0] if not trades.empty else trades
        gross_profit = float(wins["profit"].sum()) if not wins.empty else 0.0
        gross_loss = abs(float(losses["profit"].sum())) if not losses.empty else 0.0
        return {
            "initial_balance": self.initial_balance,
            "final_balance": final_balance,
            "net_profit": final_balance - self.initial_balance,
            "return_pct": (final_balance / self.initial_balance - 1.0) * 100.0,
            "trades": float(len(trades)),
            "win_rate_pct": len(wins) / len(trades) * 100.0 if len(trades) else 0.0,
            "profit_factor": gross_profit / gross_loss if gross_loss else float("inf") if gross_profit else 0.0,
            "max_drawdown_pct": max_drawdown,
        }
