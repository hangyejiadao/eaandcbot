using cAlgo.API;
using cAlgo.API.Indicators;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;

namespace HedgeMartin.Src.Signals;

public sealed class MarketSignalService
{
    public Direction GetTimeFrameDirection(Robot robot, TimeFrame timeFrame, StrategyConfig config)
    {
        var bars = robot.MarketData.GetBars(timeFrame, robot.SymbolName);
        if (bars.Count < config.Entry.SlowPeriod + 5)
        {
            return Direction.None;
        }

        var fast = robot.Indicators.MovingAverage(bars.ClosePrices, config.Entry.FastPeriod, MovingAverageType.Exponential);
        var medium = robot.Indicators.MovingAverage(bars.ClosePrices, config.Entry.MediumPeriod, MovingAverageType.Exponential);
        var slow = robot.Indicators.MovingAverage(bars.ClosePrices, config.Entry.SlowPeriod, MovingAverageType.Exponential);

        int index = bars.Count - 2;
        if (fast.Result[index] > medium.Result[index] && medium.Result[index] > slow.Result[index])
        {
            return Direction.Bullish;
        }

        if (fast.Result[index] < medium.Result[index] && medium.Result[index] < slow.Result[index])
        {
            return Direction.Bearish;
        }

        return Direction.None;
    }

    public bool PassEntryResonance(Robot robot, StrategyConfig config, Direction signalDirection)
    {
        if (!config.Entry.EnableTimeFrameResonance || signalDirection == Direction.None)
        {
            return true;
        }

        var trend = GetTimeFrameDirection(robot, config.Entry.TrendTimeFrame, config);
        var middle = GetTimeFrameDirection(robot, config.Entry.MiddleTimeFrame, config);
        var signal = GetTimeFrameDirection(robot, config.Entry.SignalTimeFrame, config);

        return PassResonance(config.Entry.ResonanceMode, signalDirection, trend, middle, signal, config.Entry.MinResonanceScore);
    }

    public bool PassAddResonance(Robot robot, StrategyConfig config, Direction positionDirection, AddKind kind)
    {
        if (!config.AddPosition.EnableAddTimeFrameResonance || positionDirection == Direction.None)
        {
            return true;
        }

        var trend = GetTimeFrameDirection(robot, config.AddPosition.AddTrendTimeFrame, config);
        var middle = GetTimeFrameDirection(robot, config.AddPosition.AddMiddleTimeFrame, config);
        var signal = GetTimeFrameDirection(robot, config.AddPosition.AddSignalTimeFrame, config);

        if (kind == AddKind.Trend)
        {
            return PassAddTrendResonance(config, positionDirection, trend, middle, signal);
        }

        return PassRecoveryResonance(config, positionDirection, trend, middle, signal);
    }

    public bool IsVolumeSpike(Bars bars, int period, double multiplier)
    {
        if (bars.Count < period + 2)
        {
            return false;
        }

        int index = bars.Count - 2;
        double average = Enumerable.Range(index - period + 1, period).Average(i => (double)bars.TickVolumes[i]);
        return average > 0 && bars.TickVolumes[index] / average >= multiplier;
    }

    public bool IsVolumeDryUp(Bars bars, int period, double multiplier)
    {
        if (bars.Count < period + 2)
        {
            return false;
        }

        int index = bars.Count - 2;
        double average = Enumerable.Range(index - period + 1, period).Average(i => (double)bars.TickVolumes[i]);
        return average > 0 && bars.TickVolumes[index] / average <= multiplier;
    }

    private static bool PassResonance(ResonanceMode mode, Direction expected, Direction trend, Direction middle, Direction signal, int minScore)
    {
        bool oppositeTrend = trend == Opposite(expected);
        int sameCount = new[] { trend, middle, signal }.Count(direction => direction == expected);

        return mode switch
        {
            ResonanceMode.All => trend == expected && middle == expected && signal == expected,
            ResonanceMode.TwoOfThree => sameCount >= 2 && !oppositeTrend,
            ResonanceMode.TrendOnly => trend == expected,
            ResonanceMode.Score => Score(expected, trend, middle, signal) >= minScore,
            _ => true
        };
    }

    private static bool PassAddTrendResonance(StrategyConfig config, Direction expected, Direction trend, Direction middle, Direction signal)
    {
        int sameCount = new[] { trend, middle, signal }.Count(direction => direction == expected);
        bool oppositeTrend = trend == Opposite(expected);

        return config.AddPosition.TrendAddResonanceMode switch
        {
            AddResonanceMode.All => trend == expected && middle == expected && signal == expected,
            AddResonanceMode.TwoOfThree => sameCount >= 2 && !oppositeTrend,
            AddResonanceMode.TrendOnly => trend == expected,
            AddResonanceMode.Score => Score(expected, trend, middle, signal) >= config.AddPosition.MinAddResonanceScore,
            _ => true
        };
    }

    private static bool PassRecoveryResonance(StrategyConfig config, Direction expected, Direction trend, Direction middle, Direction signal)
    {
        int sameCount = new[] { trend, middle, signal }.Count(direction => direction == expected);
        bool strongOpposite = trend == Opposite(expected) && middle == Opposite(expected);

        return config.AddPosition.RecoveryAddResonanceMode switch
        {
            RecoveryAddResonanceMode.Disabled => false,
            RecoveryAddResonanceMode.TrendNotOpposite => !strongOpposite,
            RecoveryAddResonanceMode.TwoOfThree => sameCount >= 2,
            RecoveryAddResonanceMode.Score => Score(expected, trend, middle, signal) >= config.AddPosition.MinAddResonanceScore,
            _ => true
        };
    }

    private static int Score(Direction expected, Direction trend, Direction middle, Direction signal)
    {
        int score = 0;
        if (trend == expected) score += 2;
        if (middle == expected) score += 1;
        if (signal == expected) score += 1;
        if (trend == Opposite(expected)) score -= 3;
        if (middle == Opposite(expected)) score -= 1;
        return score;
    }

    private static Direction Opposite(Direction direction)
    {
        return direction == Direction.Bullish
            ? Direction.Bearish
            : direction == Direction.Bearish
                ? Direction.Bullish
                : Direction.None;
    }
}
