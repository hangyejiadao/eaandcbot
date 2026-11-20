"""Tests for ATR, synthetic quote costs, and aggregate baseline metrics."""

from datetime import datetime, timedelta, timezone

import pytest

from candlestick_ml.baseline.backtest import (
    BaselineTrade,
    CostScenario,
    EngulfingBaselineBacktester,
    WilderAtr,
    calculate_metrics,
)
from candlestick_ml.data.history import ReferenceHistoryRow
from candlestick_ml.domain import Candle, PatternDirection


START = datetime(2024, 1, 1, tzinfo=timezone.utc)


def history_row(hour: int, open_price: float, high: float, low: float, close: float) -> ReferenceHistoryRow:
    """Create one valid project Reference OHLC row."""

    return ReferenceHistoryRow(
        Candle(START + timedelta(hours=hour), open_price, high, low, close, 100),
        "XAUUSD",
        "GOLD",
        "Hour",
        "cTrader Desktop MCP",
    )


def test_wilder_atr_warms_up_and_smooths_without_future_data() -> None:
    """ATR14 must appear only after 14 updates and then use Wilder smoothing."""

    atr = WilderAtr(14)
    values = [atr.update(Candle(START + timedelta(hours=i), 100, 101, 99, 100, 1)) for i in range(14)]

    assert all(value is None for value in values[:-1])
    assert values[-1] == pytest.approx(2.0)
    next_value = atr.update(Candle(START + timedelta(hours=14), 100, 104, 99, 103, 1))
    assert next_value == pytest.approx((13 * 2.0 + 5.0) / 14.0)


def test_reference_quote_entry_and_stop_are_directionally_symmetric() -> None:
    """Long and short levels must use opposite synthetic executable sides."""

    backtester = EngulfingBaselineBacktester(CostScenario())
    previous_long = Candle(START, 100, 101, 97, 98, 1)
    current_long = Candle(START + timedelta(hours=1), 97.5, 102, 97, 101, 1)
    long_entry, long_stop = backtester._entry_and_stop(
        PatternDirection.BULLISH, 101.0, previous_long, current_long, 2.0
    )
    previous_short = Candle(START, 98, 101, 97, 100, 1)
    current_short = Candle(START + timedelta(hours=1), 100.5, 101, 96, 97.5, 1)
    short_entry, short_stop = backtester._entry_and_stop(
        PatternDirection.BEARISH, 99.0, previous_short, current_short, 2.0
    )

    assert long_entry == pytest.approx(101.175)
    assert long_stop == pytest.approx(96.675)
    assert short_entry == pytest.approx(98.825)
    assert short_stop == pytest.approx(101.325)


def test_executable_quote_bars_have_full_frozen_spread() -> None:
    """Synthetic Ask and Bid OHLC must differ by the complete scenario spread."""

    backtester = EngulfingBaselineBacktester(CostScenario())
    candle = Candle(START, 100, 101, 99, 100.5, 1)
    bid = backtester._executable_bar(candle, PatternDirection.BULLISH)
    ask = backtester._executable_bar(candle, PatternDirection.BEARISH)

    assert ask.open - bid.open == pytest.approx(0.25)
    assert ask.high - bid.high == pytest.approx(0.25)
    assert ask.low - bid.low == pytest.approx(0.25)
    assert ask.close - bid.close == pytest.approx(0.25)


def test_cost_filter_rejects_spread_that_exceeds_ten_percent_of_risk() -> None:
    """The frozen base spread cannot consume more than ten percent of initial risk."""

    backtester = EngulfingBaselineBacktester(CostScenario())

    assert not backtester._passes_cost_filter(PatternDirection.BULLISH, entry_price=100.0, stop_price=98.0)
    assert backtester._passes_cost_filter(PatternDirection.BULLISH, entry_price=100.0, stop_price=97.0)


def trade(net_r: float, index: int) -> BaselineTrade:
    """Create one minimal completed trade for metric tests."""

    return BaselineTrade(
        signal_id=f"signal-{index}",
        direction="bullish",
        signal_time_utc=START,
        entry_time_utc=START,
        exit_time_utc=START + timedelta(hours=1),
        entry_price=100,
        stop_price=99,
        take_profit_price=102,
        raw_exit_price=100 + net_r,
        net_exit_price=100 + net_r,
        exit_reason="test",
        bars_held=1,
        initial_risk_price=1,
        gross_pnl_usd=net_r * 100,
        commission_usd=0,
        rollover_usd=0,
        net_pnl_usd=net_r * 100,
        net_r=net_r,
    )


def test_metrics_include_drawdown_streak_profit_factor_and_concentration() -> None:
    """Aggregate metrics must retain losses and remove the five best trades."""

    metrics = calculate_metrics([trade(value, index) for index, value in enumerate([2, -1, -1, 2, -1, 2])])

    assert metrics.trade_count == 6
    assert metrics.net_r == pytest.approx(3.0)
    assert metrics.mean_net_r == pytest.approx(0.5)
    assert metrics.profit_factor == pytest.approx(2.0)
    assert metrics.max_drawdown_r == pytest.approx(2.0)
    assert metrics.longest_losing_streak == 2
    assert metrics.net_r_without_top_five == pytest.approx(-1.0)


def test_backtest_detects_and_completes_a_synthetic_trade() -> None:
    """A warmed-up bullish event must enter on the next bar and hit its target."""

    rows = [history_row(i, 100, 101, 99, 100) for i in range(14)]
    rows.extend(
        [
            history_row(14, 100, 101, 97, 98),
            history_row(15, 97.5, 102, 97, 101),
            history_row(16, 101, 112, 100, 110),
        ]
    )

    result = EngulfingBaselineBacktester(CostScenario()).run(rows)

    assert result.signal_count == 1
    assert result.metrics.trade_count == 1
    assert result.trades[0].exit_reason == "take_profit"
    assert result.trades[0].net_r > 1.9
