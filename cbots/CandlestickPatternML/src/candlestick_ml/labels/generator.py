"""Cost-complete independent long/short labels for engulfing candidates."""

from __future__ import annotations

from dataclasses import dataclass
from datetime import timedelta

from candlestick_ml.baseline.backtest import CostScenario, EngulfingBaselineBacktester
from candlestick_ml.baseline.state_machine import EngulfingStateMachine, SignalState
from candlestick_ml.domain import Candle, PatternDirection
from candlestick_ml.patterns.engulfing import EngulfingDetection


@dataclass(frozen=True, slots=True)
class DirectionOutcome:
    """One independently simulated direction outcome and excursion diagnostics."""

    direction: PatternDirection
    net_r: float
    mfe_r: float
    mae_r: float
    bars_observed: int
    ambiguous_intrabar: bool


@dataclass(frozen=True, slots=True)
class CandidateLabel:
    """Frozen classification and quality outputs for one complete candidate."""

    direction_label: str
    direction_label_value: int
    long_outcome: DirectionOutcome
    short_outcome: DirectionOutcome
    best_net_r: float
    pattern_direction_net_r: float
    ambiguous_intrabar: bool


class CandidateLabelGenerator:
    """Generate label-schema-v1 by simulating both directions independently."""

    MINIMUM_BEST_NET_R = 0.25
    MINIMUM_DIRECTION_ADVANTAGE_R = 0.50

    def __init__(self, cost: CostScenario | None = None) -> None:
        """Initialize with the frozen base cost scenario."""

        self.cost = cost or CostScenario()
        self.backtester = EngulfingBaselineBacktester(self.cost)

    def generate(
        self,
        detection: EngulfingDetection,
        previous: Candle,
        engulfing: Candle,
        atr_at_signal: float,
        future_bars: list[Candle],
    ) -> CandidateLabel | None:
        """Return a complete label, or None when fewer than 12 future bars exist."""

        if not detection.is_pattern or detection.signal_id is None:
            raise ValueError("Label generation requires a detected candidate")
        if len(future_bars) < EngulfingStateMachine.MAX_HOLDING_BARS:
            return None
        long_outcome = self._simulate(
            detection,
            PatternDirection.BULLISH,
            previous,
            engulfing,
            atr_at_signal,
            future_bars,
        )
        short_outcome = self._simulate(
            detection,
            PatternDirection.BEARISH,
            previous,
            engulfing,
            atr_at_signal,
            future_bars,
        )
        long_edge = long_outcome.net_r - short_outcome.net_r
        short_edge = short_outcome.net_r - long_outcome.net_r
        if long_outcome.net_r >= self.MINIMUM_BEST_NET_R and long_edge >= self.MINIMUM_DIRECTION_ADVANTAGE_R:
            label, value = "long", 2
        elif short_outcome.net_r >= self.MINIMUM_BEST_NET_R and short_edge >= self.MINIMUM_DIRECTION_ADVANTAGE_R:
            label, value = "short", 0
        else:
            label, value = "flat", 1
        pattern_net_r = (
            long_outcome.net_r
            if detection.direction is PatternDirection.BULLISH
            else short_outcome.net_r
        )
        return CandidateLabel(
            direction_label=label,
            direction_label_value=value,
            long_outcome=long_outcome,
            short_outcome=short_outcome,
            best_net_r=max(long_outcome.net_r, short_outcome.net_r),
            pattern_direction_net_r=pattern_net_r,
            ambiguous_intrabar=long_outcome.ambiguous_intrabar or short_outcome.ambiguous_intrabar,
        )

    def _simulate(
        self,
        original_detection: EngulfingDetection,
        direction: PatternDirection,
        previous: Candle,
        engulfing: Candle,
        atr_at_signal: float,
        future_bars: list[Candle],
    ) -> DirectionOutcome:
        """Simulate one direction with the baseline state machine and cost accounting."""

        suffix = "LABEL-LONG" if direction is PatternDirection.BULLISH else "LABEL-SHORT"
        detection = EngulfingDetection(
            direction=direction,
            is_valid_data=True,
            signal_id=f"{original_detection.signal_id}|{suffix}",
            rejection_reason=None,
        )
        machine = EngulfingStateMachine()
        event, _ = machine.register(detection, atr_at_signal)
        entry, stop = self.backtester._entry_and_stop(
            direction,
            future_bars[0].open,
            previous,
            engulfing,
            atr_at_signal,
        )
        machine.enter(event.signal_id, entry, stop)
        if event.state is not SignalState.POSITION_OPEN:
            raise ValueError("Frozen label levels are invalid")
        if event.take_profit_price is None:
            raise RuntimeError("Frozen label target is missing")
        risk = abs(entry - stop)
        mfe = mae = 0.0
        ambiguous = False
        entry_time = future_bars[0].open_time_utc
        exit_time = entry_time
        for candle in future_bars[: EngulfingStateMachine.MAX_HOLDING_BARS]:
            executable = self.backtester._executable_bar(candle, direction)
            if direction is PatternDirection.BULLISH:
                mfe = max(mfe, (executable.high - entry) / risk)
                mae = max(mae, (entry - executable.low) / risk)
                if executable.open > stop and executable.open < event.take_profit_price:
                    ambiguous = ambiguous or (
                        executable.low <= stop and executable.high >= event.take_profit_price
                    )
            else:
                mfe = max(mfe, (entry - executable.low) / risk)
                mae = max(mae, (executable.high - entry) / risk)
                if executable.open < stop and executable.open > event.take_profit_price:
                    ambiguous = ambiguous or (
                        executable.high >= stop and executable.low <= event.take_profit_price
                    )
            machine.process_position_bar(event.signal_id, executable)
            exit_time = candle.open_time_utc + timedelta(hours=1)
            if event.state is SignalState.CLOSED:
                break
        if event.state is not SignalState.CLOSED:
            raise RuntimeError("Complete 12-bar label window did not close")
        trade = self.backtester._build_trade(event, entry_time, exit_time)
        return DirectionOutcome(
            direction=direction,
            net_r=trade.net_r,
            mfe_r=mfe,
            mae_r=mae,
            bars_observed=event.bars_held,
            ambiguous_intrabar=ambiguous,
        )
