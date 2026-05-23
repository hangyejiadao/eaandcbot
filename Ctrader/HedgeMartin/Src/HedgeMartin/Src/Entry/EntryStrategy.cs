using cAlgo.API;
using cAlgo.API.Indicators;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.Signals;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.Entry;

public sealed class EntryStrategy
{
    private readonly MarketSignalService _signals;
    private MacdCrossOver? _macd;

    public EntryStrategy(MarketSignalService signals)
    {
        _signals = signals;
    }

    public void OnStart(Robot robot, StrategyConfig config)
    {
        _macd = robot.Indicators.MacdCrossOver(
            robot.Bars.ClosePrices,
            config.Entry.LongCycle,
            config.Entry.ShortCycle,
            config.Entry.SignalPeriods);
    }

    public EntrySignal GetSignal(Robot robot, StrategyConfig config)
    {
        if (robot.Bars.Count < Math.Max(config.Entry.LongCycle, config.Entry.SlowPeriod) + 5)
        {
            return new EntrySignal();
        }

        EntrySignal signal = config.Entry.EntryMode switch
        {
            EntryMode.MacdCross => GetMacdCrossSignal(robot),
            EntryMode.MacdZeroFilter => GetMacdZeroSignal(robot),
            EntryMode.MovingAverageAlignment => GetMovingAverageSignal(robot, config),
            EntryMode.PreviousHighLowBreakout or EntryMode.VolumeBreakout => GetBreakoutSignal(robot, config),
            EntryMode.PinBarReversal or EntryMode.VolumePinBar => GetPinBarSignal(robot, config),
            EntryMode.EngulfingReversal or EntryMode.VolumeEngulfing => GetEngulfingSignal(robot, config),
            EntryMode.VolumePullbackContinuation => GetVolumePullbackSignal(robot, config),
            EntryMode.TimeFrameResonance or EntryMode.HigherTimeFrameTrendFilter => GetResonanceOnlySignal(robot, config),
            _ => GetMacdCrossSignal(robot)
        };

        if (signal.Direction == Direction.None)
        {
            return signal;
        }

        if (!_signals.PassEntryResonance(robot, config, signal.Direction))
        {
            return new EntrySignal { Reason = $"Resonance rejected: {signal.Reason}" };
        }

        if (!PassVolumeFilter(robot, config, signal))
        {
            return new EntrySignal { Reason = $"Volume rejected: {signal.Reason}" };
        }

        return signal;
    }

    public bool Execute(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (!stats.HasNoPositions)
        {
            return false;
        }

        var signal = GetSignal(robot, config);
        if (signal.Direction == Direction.None)
        {
            return false;
        }

        TradeType tradeType = signal.Direction == Direction.Bullish ? TradeType.Buy : TradeType.Sell;
        double volume = robot.Symbol.QuantityToVolumeInUnits(config.BaseLot);
        volume = robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);

        var result = robot.ExecuteMarketOrder(tradeType, robot.SymbolName, volume, config.Label);
        if (!result.IsSuccessful || result.Position == null)
        {
            robot.Print($"Entry failed: {result.Error}");
            return false;
        }

        state.OnPositionOpened(result.Position, robot.Bars.Count - 2);
        robot.Print($"Entry {tradeType}: {signal.Reason}, lot={config.BaseLot}");
        return true;
    }

    private EntrySignal GetMacdCrossSignal(Robot robot)
    {
        if (_macd == null)
        {
            return new EntrySignal();
        }

        int index = robot.Bars.Count - 2;
        int previous = index - 1;
        bool golden = _macd.MACD[previous] <= _macd.Signal[previous] && _macd.MACD[index] > _macd.Signal[index];
        bool death = _macd.MACD[previous] >= _macd.Signal[previous] && _macd.MACD[index] < _macd.Signal[index];

        if (golden) return new EntrySignal { Direction = Direction.Bullish, Reason = "MACD golden cross", Score = 1 };
        if (death) return new EntrySignal { Direction = Direction.Bearish, Reason = "MACD death cross", Score = 1 };
        return new EntrySignal();
    }

    private EntrySignal GetMacdZeroSignal(Robot robot)
    {
        var signal = GetMacdCrossSignal(robot);
        if (_macd == null || signal.Direction == Direction.None)
        {
            return signal;
        }

        int index = robot.Bars.Count - 2;
        if (signal.Direction == Direction.Bullish && _macd.MACD[index] > 0)
        {
            return signal.WithReason("MACD golden cross above zero");
        }

        if (signal.Direction == Direction.Bearish && _macd.MACD[index] < 0)
        {
            return signal.WithReason("MACD death cross below zero");
        }

        return new EntrySignal();
    }

    private EntrySignal GetMovingAverageSignal(Robot robot, StrategyConfig config)
    {
        var direction = _signals.GetTimeFrameDirection(robot, robot.TimeFrame, config);
        return direction == Direction.None
            ? new EntrySignal()
            : new EntrySignal { Direction = direction, Reason = "MA alignment", Score = 1 };
    }

    private EntrySignal GetBreakoutSignal(Robot robot, StrategyConfig config)
    {
        int index = robot.Bars.Count - 2;
        int lookback = config.Entry.BreakoutLookbackBars;
        if (robot.Bars.Count < lookback + 3)
        {
            return new EntrySignal();
        }

        double high = Enumerable.Range(index - lookback, lookback).Max(i => robot.Bars.HighPrices[i]);
        double low = Enumerable.Range(index - lookback, lookback).Min(i => robot.Bars.LowPrices[i]);
        double close = robot.Bars.ClosePrices[index];

        if (close > high)
        {
            return new EntrySignal { Direction = Direction.Bullish, Reason = "Breakout high", Score = 1 };
        }

        if (close < low)
        {
            return new EntrySignal { Direction = Direction.Bearish, Reason = "Breakout low", Score = 1 };
        }

        return new EntrySignal();
    }

    private EntrySignal GetEngulfingSignal(Robot robot, StrategyConfig config)
    {
        int index = robot.Bars.Count - 2;
        int previous = index - 1;
        double open = robot.Bars.OpenPrices[index];
        double close = robot.Bars.ClosePrices[index];
        double prevOpen = robot.Bars.OpenPrices[previous];
        double prevClose = robot.Bars.ClosePrices[previous];

        bool bullish = prevClose < prevOpen && close > open && open <= prevClose && close >= prevOpen;
        bool bearish = prevClose > prevOpen && close < open && open >= prevClose && close <= prevOpen;

        if (bullish) return new EntrySignal { Direction = Direction.Bullish, Reason = "Bullish engulfing", Score = 1 };
        if (bearish) return new EntrySignal { Direction = Direction.Bearish, Reason = "Bearish engulfing", Score = 1 };
        return new EntrySignal();
    }

    private EntrySignal GetPinBarSignal(Robot robot, StrategyConfig config)
    {
        int index = robot.Bars.Count - 2;
        double open = robot.Bars.OpenPrices[index];
        double close = robot.Bars.ClosePrices[index];
        double high = robot.Bars.HighPrices[index];
        double low = robot.Bars.LowPrices[index];
        double body = Math.Max(Math.Abs(close - open), robot.Symbol.PipSize);
        double upper = high - Math.Max(open, close);
        double lower = Math.Min(open, close) - low;

        if (lower >= body * 2 && upper <= lower * 0.35)
        {
            return new EntrySignal { Direction = Direction.Bullish, Reason = "Bullish pin bar", Score = 1 };
        }

        if (upper >= body * 2 && lower <= upper * 0.35)
        {
            return new EntrySignal { Direction = Direction.Bearish, Reason = "Bearish pin bar", Score = 1 };
        }

        return new EntrySignal();
    }

    private EntrySignal GetVolumePullbackSignal(Robot robot, StrategyConfig config)
    {
        if (!_signals.IsVolumeSpike(robot.Bars, config.Entry.VolumePeriod, config.Entry.VolumeSpikeMultiplier))
        {
            return new EntrySignal();
        }

        return GetMovingAverageSignal(robot, config).WithReason("Volume pullback continuation");
    }

    private EntrySignal GetResonanceOnlySignal(Robot robot, StrategyConfig config)
    {
        var direction = _signals.GetTimeFrameDirection(robot, config.Entry.TrendTimeFrame, config);
        return direction == Direction.None
            ? new EntrySignal()
            : new EntrySignal { Direction = direction, Reason = "Timeframe resonance direction", Score = 1 };
    }

    private bool PassVolumeFilter(Robot robot, StrategyConfig config, EntrySignal signal)
    {
        if (!config.Entry.EnableVolumeFilter)
        {
            return true;
        }

        bool isVolumeStrategy = config.Entry.EntryMode is EntryMode.VolumeBreakout
            or EntryMode.VolumeEngulfing
            or EntryMode.VolumePinBar
            or EntryMode.VolumePullbackContinuation;

        if (!isVolumeStrategy)
        {
            return true;
        }

        return _signals.IsVolumeSpike(robot.Bars, config.Entry.VolumePeriod, config.Entry.VolumeSpikeMultiplier);
    }
}

internal static class EntrySignalExtensions
{
    public static EntrySignal WithReason(this EntrySignal signal, string reason)
    {
        return new EntrySignal { Direction = signal.Direction, Reason = reason, Score = signal.Score };
    }
}
