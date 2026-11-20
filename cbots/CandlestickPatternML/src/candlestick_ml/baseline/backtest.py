"""Cost-complete rule baseline over materialized Reference OHLC history."""

from __future__ import annotations

from dataclasses import asdict, dataclass
from datetime import datetime, timedelta, timezone
from math import isfinite

from candlestick_ml.baseline.state_machine import (
    EngulfingStateMachine,
    ExecutableBar,
    ExitReason,
    RejectionReason,
    SignalState,
    TradeEvent,
)
from candlestick_ml.data.history import ReferenceHistoryRow
from candlestick_ml.domain import Candle, PatternDirection
from candlestick_ml.patterns.engulfing import EngulfingDetector


@dataclass(frozen=True, slots=True)
class CostScenario:
    """Frozen synthetic quote and proportional trading-cost assumptions."""

    name: str = "base"
    pip_size: float = 0.01
    spread_pips: float = 25.0
    entry_slippage_pips: float = 5.0
    exit_slippage_pips: float = 5.0
    commission_usd_per_million_per_side: float = 35.0
    rollover_usd_per_100_oz: float = 10.0
    research_quantity_oz: float = 100.0

    def validate(self) -> None:
        """Reject non-finite or unsafe research cost parameters."""

        values = asdict(self)
        numeric = [value for key, value in values.items() if key != "name"]
        if not self.name or not all(isfinite(value) and value >= 0 for value in numeric):
            raise ValueError("Cost scenario contains invalid values")
        if self.pip_size <= 0 or self.research_quantity_oz <= 0:
            raise ValueError("Pip size and research quantity must be positive")

    @property
    def spread_price(self) -> float:
        """Return the complete synthetic Bid/Ask spread in price units."""

        return self.spread_pips * self.pip_size

    @property
    def half_spread_price(self) -> float:
        """Return half of the synthetic spread in price units."""

        return self.spread_price / 2.0

    @property
    def entry_slippage_price(self) -> float:
        """Return adverse entry slippage in price units."""

        return self.entry_slippage_pips * self.pip_size

    @property
    def exit_slippage_price(self) -> float:
        """Return adverse exit slippage in price units."""

        return self.exit_slippage_pips * self.pip_size


@dataclass(frozen=True, slots=True)
class BaselineTrade:
    """One completed cost-accounted baseline trade."""

    signal_id: str
    direction: str
    signal_time_utc: datetime
    entry_time_utc: datetime
    exit_time_utc: datetime
    entry_price: float
    stop_price: float
    take_profit_price: float
    raw_exit_price: float
    net_exit_price: float
    exit_reason: str
    bars_held: int
    initial_risk_price: float
    gross_pnl_usd: float
    commission_usd: float
    rollover_usd: float
    net_pnl_usd: float
    net_r: float


@dataclass(frozen=True, slots=True)
class BaselineMetrics:
    """Aggregate rule-baseline metrics expressed in normalized R."""

    trade_count: int
    win_count: int
    loss_count: int
    net_r: float
    mean_net_r: float
    profit_factor: float | None
    max_drawdown_r: float
    longest_losing_streak: int
    net_r_without_top_five: float


@dataclass(frozen=True, slots=True)
class BaselineResult:
    """Complete signal, rejection, incomplete, trade, and metric result."""

    signal_count: int
    bullish_signal_count: int
    bearish_signal_count: int
    rejected_invalid_atr: int
    rejected_position_limit: int
    rejected_invalid_levels: int
    rejected_cost_filter: int
    expired_signal_count: int
    incomplete_position_count: int
    signals_by_year: dict[int, int]
    signals_by_month: dict[str, int]
    trades: tuple[BaselineTrade, ...]
    metrics: BaselineMetrics
    metrics_by_entry_year: dict[int, BaselineMetrics]


class WilderAtr:
    """Segment-local Wilder ATR that never crosses a hard data break."""

    def __init__(self, period: int = 14) -> None:
        """Initialize one empty ATR segment."""

        if period < 2:
            raise ValueError("ATR period must be at least two")
        self.period = period
        self._true_ranges: list[float] = []
        self._value: float | None = None
        self._previous_close: float | None = None

    def update(self, candle: Candle) -> float | None:
        """Append one valid candle and return ATR once warmup is complete."""

        true_range = candle.range
        if self._previous_close is not None:
            true_range = max(
                candle.range,
                abs(candle.high - self._previous_close),
                abs(candle.low - self._previous_close),
            )
        self._previous_close = candle.close
        if self._value is None:
            self._true_ranges.append(true_range)
            if len(self._true_ranges) < self.period:
                return None
            self._value = sum(self._true_ranges) / self.period
        else:
            self._value = ((self.period - 1) * self._value + true_range) / self.period
        return self._value


class EngulfingBaselineBacktester:
    """Run the frozen rule baseline on Reference OHLC without future leakage."""

    STRUCTURAL_STOP_ATR = 0.10
    MINIMUM_STOP_ATR = 0.50

    def __init__(
        self,
        cost: CostScenario | None = None,
        entry_filter_cost: CostScenario | None = None,
        unexplained_gaps: set[tuple[datetime, datetime]] | None = None,
    ) -> None:
        """Initialize the backtester with one cost scenario and gap allowlist."""

        self.cost = cost or CostScenario()
        self.cost.validate()
        self.entry_filter_cost = entry_filter_cost or CostScenario()
        self.entry_filter_cost.validate()
        self.unexplained_gaps = unexplained_gaps or {
            (
                datetime(2021, 6, 16, 20, tzinfo=timezone.utc),
                datetime(2021, 6, 17, 4, tzinfo=timezone.utc),
            )
        }

    def run(self, rows: list[ReferenceHistoryRow]) -> BaselineResult:
        """Process all rows chronologically and return cost-complete metrics."""

        if not rows:
            raise ValueError("History cannot be empty")
        machine = EngulfingStateMachine()
        atr = WilderAtr()
        previous_row: ReferenceHistoryRow | None = None
        pending: tuple[TradeEvent, Candle, Candle] | None = None
        active_entry_time: datetime | None = None
        trades: list[BaselineTrade] = []
        signal_count = bullish_count = bearish_count = 0
        rejected_invalid_atr = rejected_position = rejected_levels = rejected_cost = expired = incomplete = 0
        signals_by_year: dict[int, int] = {}
        signals_by_month: dict[str, int] = {}

        for row in rows:
            candle = row.candle
            hard_break = self._is_hard_break(previous_row, row)
            if hard_break or candle.high == candle.low:
                if machine.open_position is not None:
                    incomplete += 1
                if pending is not None:
                    expired += 1
                machine = EngulfingStateMachine()
                atr = WilderAtr()
                pending = None
                active_entry_time = None
                previous_row = None if candle.high == candle.low else row
                if candle.high != candle.low:
                    atr.update(candle)
                continue

            if pending is not None:
                event, pattern_previous, pattern_current = pending
                filter_entry, filter_stop = self._entry_and_stop_for_cost(
                    self.entry_filter_cost,
                    event.detection.direction,
                    candle.open,
                    pattern_previous,
                    pattern_current,
                    event.atr_at_signal,
                )
                if not self._passes_cost_filter(event.detection.direction, filter_entry, filter_stop):
                    machine.reject(event.signal_id, RejectionReason.COST_FILTER)
                    rejected_cost += 1
                    pending = None
                else:
                    entry_price, stop_price = self._entry_and_stop(
                        event.detection.direction,
                        candle.open,
                        pattern_previous,
                        pattern_current,
                        event.atr_at_signal,
                    )
                    machine.enter(event.signal_id, entry_price, stop_price)
                    if event.state is SignalState.POSITION_OPEN:
                        active_entry_time = candle.open_time_utc
                    elif event.rejection_reason is RejectionReason.INVALID_LEVELS:
                        rejected_levels += 1
                    pending = None

            if machine.open_position is not None:
                active = machine.open_position
                executable = self._executable_bar(candle, active.detection.direction)
                machine.process_position_bar(active.signal_id, executable)
                if active.state is SignalState.CLOSED:
                    if active_entry_time is None:
                        raise RuntimeError("Closed trade is missing entry time")
                    trades.append(self._build_trade(active, active_entry_time, candle.open_time_utc + timedelta(hours=1)))
                    active_entry_time = None

            atr_value = atr.update(candle)
            if previous_row is not None:
                detection = EngulfingDetector.detect(previous_row.candle, candle)
                if detection.is_pattern:
                    signal_count += 1
                    if detection.direction is PatternDirection.BULLISH:
                        bullish_count += 1
                    else:
                        bearish_count += 1
                    signals_by_year[candle.open_time_utc.year] = signals_by_year.get(candle.open_time_utc.year, 0) + 1
                    month = candle.open_time_utc.strftime("%Y-%m")
                    signals_by_month[month] = signals_by_month.get(month, 0) + 1
                    event, _ = machine.register(detection, atr_value if atr_value is not None else float("nan"))
                    if event.state is SignalState.AWAITING_NEXT_BAR:
                        pending = (event, previous_row.candle, candle)
                    elif event.rejection_reason is RejectionReason.INVALID_ATR:
                        rejected_invalid_atr += 1
                    elif event.rejection_reason is RejectionReason.POSITION_LIMIT:
                        rejected_position += 1
            previous_row = row

        if pending is not None:
            pending[0].state = SignalState.EXPIRED
            expired += 1
        if machine.open_position is not None:
            incomplete += 1

        metrics = calculate_metrics(trades)
        years = sorted({trade.entry_time_utc.year for trade in trades})
        metrics_by_year = {
            year: calculate_metrics([trade for trade in trades if trade.entry_time_utc.year == year]) for year in years
        }
        return BaselineResult(
            signal_count,
            bullish_count,
            bearish_count,
            rejected_invalid_atr,
            rejected_position,
            rejected_levels,
            rejected_cost,
            expired,
            incomplete,
            dict(sorted(signals_by_year.items())),
            dict(sorted(signals_by_month.items())),
            tuple(trades),
            metrics,
            metrics_by_year,
        )

    def _is_hard_break(
        self,
        previous: ReferenceHistoryRow | None,
        current: ReferenceHistoryRow,
    ) -> bool:
        """Return whether the row boundary is a frozen unexplained gap."""

        return previous is not None and (previous.candle.open_time_utc, current.candle.open_time_utc) in self.unexplained_gaps

    def _entry_and_stop(
        self,
        direction: PatternDirection,
        next_reference_open: float,
        previous: Candle,
        engulfing: Candle,
        atr: float,
    ) -> tuple[float, float]:
        """Calculate synthetic executable entry and structural/minimum stop."""

        return self._entry_and_stop_for_cost(
            self.cost,
            direction,
            next_reference_open,
            previous,
            engulfing,
            atr,
        )

    def _entry_and_stop_for_cost(
        self,
        cost: CostScenario,
        direction: PatternDirection,
        next_reference_open: float,
        previous: Candle,
        engulfing: Candle,
        atr: float,
    ) -> tuple[float, float]:
        """Calculate entry and stop using one explicit quote-cost scenario."""

        half = cost.half_spread_price
        if direction is PatternDirection.BULLISH:
            entry = next_reference_open + half + cost.entry_slippage_price
            structural = min(previous.low - half, engulfing.low - half) - self.STRUCTURAL_STOP_ATR * atr
            minimum = entry - self.MINIMUM_STOP_ATR * atr
            return entry, min(structural, minimum)
        entry = next_reference_open - half - cost.entry_slippage_price
        structural = max(previous.high + half, engulfing.high + half) + self.STRUCTURAL_STOP_ATR * atr
        minimum = entry + self.MINIMUM_STOP_ATR * atr
        return entry, max(structural, minimum)

    def _passes_cost_filter(
        self,
        direction: PatternDirection,
        entry_price: float,
        stop_price: float,
    ) -> bool:
        """Apply base spread share and estimated net reward/risk hard gates."""

        cost = self.entry_filter_cost
        risk_price = abs(entry_price - stop_price)
        if not isfinite(risk_price) or risk_price <= 0:
            return False
        if cost.spread_pips > 35.0 or cost.spread_price > 0.10 * risk_price:
            return False
        quantity = cost.research_quantity_oz
        target_price = (
            entry_price + 2.0 * risk_price
            if direction is PatternDirection.BULLISH
            else entry_price - 2.0 * risk_price
        )
        commission = (
            entry_price * quantity / 1_000_000.0 * cost.commission_usd_per_million_per_side
            + target_price * quantity / 1_000_000.0 * cost.commission_usd_per_million_per_side
        )
        estimated_net_reward = (2.0 * risk_price - cost.exit_slippage_price) * quantity - commission
        return estimated_net_reward / (risk_price * quantity) > 1.0

    def _executable_bar(self, candle: Candle, direction: PatternDirection) -> ExecutableBar:
        """Convert Reference OHLC to the frozen exit-side synthetic quote bar."""

        offset = -self.cost.half_spread_price if direction is PatternDirection.BULLISH else self.cost.half_spread_price
        return ExecutableBar(
            candle.open + offset,
            candle.high + offset,
            candle.low + offset,
            candle.close + offset,
        )

    def _build_trade(self, event: TradeEvent, entry_time: datetime, exit_time: datetime) -> BaselineTrade:
        """Convert one closed state-machine event to cost-accounted normalized R."""

        if None in (
            event.entry_price,
            event.stop_price,
            event.take_profit_price,
            event.exit_price,
            event.exit_reason,
        ):
            raise RuntimeError("Closed event is missing trade levels")
        entry = float(event.entry_price)
        raw_exit = float(event.exit_price)
        stop = float(event.stop_price)
        target = float(event.take_profit_price)
        quantity = self.cost.research_quantity_oz
        if event.detection.direction is PatternDirection.BULLISH:
            net_exit = raw_exit - self.cost.exit_slippage_price
            gross_pnl = (net_exit - entry) * quantity
        else:
            net_exit = raw_exit + self.cost.exit_slippage_price
            gross_pnl = (entry - net_exit) * quantity
        commission = (
            entry * quantity / 1_000_000.0 * self.cost.commission_usd_per_million_per_side
            + net_exit * quantity / 1_000_000.0 * self.cost.commission_usd_per_million_per_side
        )
        rollover = self._rollover_count(entry_time, exit_time) * self.cost.rollover_usd_per_100_oz * quantity / 100.0
        risk_price = abs(entry - stop)
        risk_usd = risk_price * quantity
        net_pnl = gross_pnl - commission - rollover
        return BaselineTrade(
            signal_id=event.signal_id,
            direction=event.detection.direction.value,
            signal_time_utc=_signal_time(event.signal_id),
            entry_time_utc=entry_time,
            exit_time_utc=exit_time,
            entry_price=entry,
            stop_price=stop,
            take_profit_price=target,
            raw_exit_price=raw_exit,
            net_exit_price=net_exit,
            exit_reason=event.exit_reason.value,
            bars_held=event.bars_held,
            initial_risk_price=risk_price,
            gross_pnl_usd=gross_pnl,
            commission_usd=commission,
            rollover_usd=rollover,
            net_pnl_usd=net_pnl,
            net_r=net_pnl / risk_usd,
        )

    @staticmethod
    def _rollover_count(entry_time: datetime, exit_time: datetime) -> int:
        """Count 21:00 UTC boundaries strictly after entry and no later than exit."""

        current = datetime(entry_time.year, entry_time.month, entry_time.day, 21, tzinfo=timezone.utc)
        if current <= entry_time:
            current += timedelta(days=1)
        count = 0
        while current <= exit_time:
            count += 1
            current += timedelta(days=1)
        return count


def calculate_metrics(trades: list[BaselineTrade]) -> BaselineMetrics:
    """Calculate deterministic R metrics for any completed trade subset."""

    values = [trade.net_r for trade in trades]
    positive = sum(value for value in values if value > 0)
    negative = -sum(value for value in values if value < 0)
    profit_factor = positive / negative if negative > 0 else None
    equity = peak = max_drawdown = 0.0
    losing_streak = longest_losing_streak = 0
    for value in values:
        equity += value
        peak = max(peak, equity)
        max_drawdown = max(max_drawdown, peak - equity)
        if value < 0:
            losing_streak += 1
            longest_losing_streak = max(longest_losing_streak, losing_streak)
        else:
            losing_streak = 0
    top_five = sorted(values, reverse=True)[:5]
    total = sum(values)
    return BaselineMetrics(
        trade_count=len(values),
        win_count=sum(value > 0 for value in values),
        loss_count=sum(value < 0 for value in values),
        net_r=total,
        mean_net_r=total / len(values) if values else 0.0,
        profit_factor=profit_factor,
        max_drawdown_r=max_drawdown,
        longest_losing_streak=longest_losing_streak,
        net_r_without_top_five=total - sum(top_five),
    )


def _signal_time(signal_id: str) -> datetime:
    """Parse the frozen UTC timestamp component from a SignalId."""

    timestamp = signal_id.split("|")[3]
    if timestamp.endswith("Z"):
        timestamp = timestamp[:-1] + "+00:00"
    return datetime.fromisoformat(timestamp).astimezone(timezone.utc)
