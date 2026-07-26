"""Command-line entry point for the H1 moving-average backtest demo."""

from __future__ import annotations

import argparse
import time
from pathlib import Path

from h1_backtest import H1MovingAverageBacktest
from ma_cross_strategy import MovingAverageCrossStrategy, mt5


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Backtest an H1 SMA cross strategy")
    parser.add_argument("--mode", choices=("backtest", "live"), default="backtest")
    parser.add_argument("--symbol", default="XAUUSDm")
    parser.add_argument("--bars", type=int, default=5000)
    parser.add_argument("--fast", type=int, default=20)
    parser.add_argument("--slow", type=int, default=50)
    parser.add_argument("--volume", type=float, default=0.1)
    parser.add_argument("--balance", type=float, default=10_000.0)
    parser.add_argument("--commission", type=float, default=0.0)
    parser.add_argument("--csv", type=Path, help="Use OHLC CSV instead of MT5")
    parser.add_argument("--output", type=Path, default=Path("ma_cross_h1_trades.csv"))
    parser.add_argument("--deviation", type=int, default=20)
    parser.add_argument("--magic", type=int, default=20260726)
    parser.add_argument("--poll-seconds", type=int, default=30)
    parser.add_argument("--once", action="store_true", help="Run one live check and exit")
    return parser.parse_args()


def main() -> None:
    args = parse_args()

    strategy = MovingAverageCrossStrategy(args.fast, args.slow)
    if args.mode == "live":
        run_live(strategy, args)
        return

    # The backtest references the same strategy class used by live mode.
    backtest = H1MovingAverageBacktest(
        strategy=strategy,
        volume=args.volume,
        initial_balance=args.balance,
        commission_per_lot_side=args.commission,
    )
    rates, contract_size, point = backtest.load_rates(args.symbol, args.bars, args.csv)
    trades, _, stats = backtest.run(rates, contract_size, point)

    args.output.parent.mkdir(parents=True, exist_ok=True)
    trades.to_csv(args.output, index=False, encoding="utf-8-sig")

    print(f"Symbol / timeframe : {args.symbol} / H1")
    print(f"Bars               : {len(rates)}")
    print(f"SMA                : {args.fast} / {args.slow}")
    print(f"Initial balance    : {stats['initial_balance']:.2f}")
    print(f"Final balance      : {stats['final_balance']:.2f}")
    print(f"Net profit         : {stats['net_profit']:.2f} ({stats['return_pct']:.2f}%)")
    print(f"Trades / win rate  : {int(stats['trades'])} / {stats['win_rate_pct']:.2f}%")
    print(f"Profit factor      : {stats['profit_factor']:.2f}")
    print(f"Max drawdown       : {stats['max_drawdown_pct']:.2f}%")
    print(f"Trade log          : {args.output.resolve()}")


def run_live(strategy: MovingAverageCrossStrategy, args: argparse.Namespace) -> None:
    if mt5 is None:
        raise RuntimeError("MetaTrader5 is not installed: pip install MetaTrader5")
    if not mt5.initialize():
        raise RuntimeError(f"MT5 initialize failed: {mt5.last_error()}")
    last_closed_time = None
    try:
        while True:
            closed_time, signal, results = strategy.trade_latest_mt5_bar(
                args.symbol,
                args.volume,
                deviation=args.deviation,
                magic=args.magic,
            )
            if closed_time != last_closed_time:
                last_closed_time = closed_time
                signal_name = {strategy.LONG: "LONG", strategy.SHORT: "SHORT"}.get(
                    signal, "FLAT"
                )
                print(
                    f"Closed H1 bar: {closed_time}, signal: {signal_name}, "
                    f"orders: {len(results)}"
                )
            if args.once:
                break
            time.sleep(max(args.poll_seconds, 1))
    finally:
        mt5.shutdown()


if __name__ == "__main__":
    main()
