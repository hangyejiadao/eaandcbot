using cAlgo.API;
using cAlgo.API.Indicators;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;

namespace HedgeMartin.Src.Signals;

/// <summary>
/// 提供多周期方向、共振和成交量过滤信号。
/// </summary>
public sealed class MarketSignalService
{
    /// <summary>
    /// 根据指定周期的均线排列计算市场方向。
    /// </summary>
    /// <param name="robot">提供市场数据和指标工厂的 cBot 实例。</param>
    /// <param name="timeFrame">需要评估的时间周期。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>指定周期的市场方向。</returns>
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

    /// <summary>
    /// 判断入场信号是否通过多周期共振过滤。
    /// </summary>
    /// <param name="robot">提供市场数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="signalDirection">入场信号方向。</param>
    /// <returns>如果入场信号通过共振过滤，则返回 true。</returns>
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

    /// <summary>
    /// 判断加仓方向是否通过多周期共振过滤。
    /// </summary>
    /// <param name="robot">提供市场数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="positionDirection">当前净持仓方向。</param>
    /// <param name="kind">加仓类型。</param>
    /// <returns>如果加仓条件通过共振过滤，则返回 true。</returns>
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

    /// <summary>
    /// 判断最近一根已收盘 K 线是否出现成交量放大。
    /// </summary>
    /// <param name="bars">用于检查成交量的 K 线集合。</param>
    /// <param name="period">计算平均成交量的周期。</param>
    /// <param name="multiplier">放量阈值倍数。</param>
    /// <returns>如果当前成交量达到平均量的指定倍数，则返回 true。</returns>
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

    /// <summary>
    /// 判断最近一根已收盘 K 线是否出现成交量萎缩。
    /// </summary>
    /// <param name="bars">用于检查成交量的 K 线集合。</param>
    /// <param name="period">计算平均成交量的周期。</param>
    /// <param name="multiplier">缩量阈值倍数。</param>
    /// <returns>如果当前成交量低于平均量的指定倍数，则返回 true。</returns>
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

    /// <summary>
    /// 根据入场共振模式判断三个周期方向是否满足要求。
    /// </summary>
    /// <param name="mode">入场共振模式。</param>
    /// <param name="expected">期望方向。</param>
    /// <param name="trend">趋势周期方向。</param>
    /// <param name="middle">中间周期方向。</param>
    /// <param name="signal">信号周期方向。</param>
    /// <param name="minScore">评分模式下的最低分数。</param>
    /// <returns>如果共振条件满足要求，则返回 true。</returns>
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

    /// <summary>
    /// 判断顺势加仓是否满足多周期共振规则。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <param name="expected">期望方向。</param>
    /// <param name="trend">趋势周期方向。</param>
    /// <param name="middle">中间周期方向。</param>
    /// <param name="signal">信号周期方向。</param>
    /// <returns>如果顺势加仓共振通过，则返回 true。</returns>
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

    /// <summary>
    /// 判断恢复加仓是否满足多周期共振规则。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <param name="expected">当前净持仓方向。</param>
    /// <param name="trend">趋势周期方向。</param>
    /// <param name="middle">中间周期方向。</param>
    /// <param name="signal">信号周期方向。</param>
    /// <returns>如果恢复加仓共振通过，则返回 true。</returns>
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

    /// <summary>
    /// 计算多周期方向相对期望方向的共振分数。
    /// </summary>
    /// <param name="expected">期望方向。</param>
    /// <param name="trend">趋势周期方向。</param>
    /// <param name="middle">中间周期方向。</param>
    /// <param name="signal">信号周期方向。</param>
    /// <returns>共振分数。</returns>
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

    /// <summary>
    /// 获取指定方向的相反方向。
    /// </summary>
    /// <param name="direction">需要取反的方向。</param>
    /// <returns>相反方向；无方向时返回无方向。</returns>
    private static Direction Opposite(Direction direction)
    {
        return direction == Direction.Bullish
            ? Direction.Bearish
            : direction == Direction.Bearish
                ? Direction.Bullish
                : Direction.None;
    }
}
