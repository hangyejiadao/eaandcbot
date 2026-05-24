using cAlgo.API;
using cAlgo.API.Indicators;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.Signals;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.Entry;

/// <summary>
/// 负责生成初始入场信号并执行首单开仓。
/// </summary>
public sealed class EntryStrategy
{
    /// <summary>
    /// 用于多周期共振和成交量过滤的市场信号服务。
    /// </summary>
    private readonly MarketSignalService _signals;

    /// <summary>
    /// 当前品种使用的 MACD 交叉指标实例。
    /// </summary>
    private MacdCrossOver? _macd;

    /// <summary>
    /// 保护异步初始开仓请求状态，避免重复提交首单。
    /// </summary>
    private readonly object _entryOrderLock = new();

    /// <summary>
    /// 表示当前是否存在尚未回调完成的异步初始开仓请求。
    /// </summary>
    private bool _isEntryOrderActive;

    /// <summary>
    /// 初始化入场策略。
    /// </summary>
    /// <param name="signals">市场信号服务。</param>
    public EntryStrategy(MarketSignalService signals)
    {
        _signals = signals;
    }

    /// <summary>
    /// 在机器人启动时初始化入场策略所需指标。
    /// </summary>
    /// <param name="robot">提供指标工厂和行情数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    public void OnStart(Robot robot, StrategyConfig config)
    {
        _macd = robot.Indicators.MacdCrossOver(
            robot.Bars.ClosePrices,
            config.Entry.LongCycle,
            config.Entry.ShortCycle,
            config.Entry.SignalPeriods);
    }

    /// <summary>
    /// 根据配置的入场模式生成当前 K 线的入场信号。
    /// </summary>
    /// <param name="robot">提供行情和指标数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>入场信号。</returns>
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

    /// <summary>
    /// 在空仓且信号有效时异步提交初始市价开仓。
    /// </summary>
    /// <param name="robot">执行下单操作的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果初始开仓请求已提交，则返回 true。</returns>
    public bool Execute(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (!stats.HasNoPositions)
        {
            return false;
        }

        if (IsEntryOrderActive())
        {
            return true;
        }

        var signal = GetSignal(robot, config);
        if (signal.Direction == Direction.None)
        {
            return false;
        }

        TradeType tradeType = signal.Direction == Direction.Bullish ? TradeType.Buy : TradeType.Sell;
        double volume = robot.Symbol.QuantityToVolumeInUnits(config.BaseLot);
        volume = robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);

        SetEntryOrderActive(true);
        return AsyncTradeExecutor.ExecuteMarketOrderAsync(robot, tradeType, robot.SymbolName, volume, config.Label, result =>
        {
            SetEntryOrderActive(false);
            if (!result.IsSuccessful || result.Position == null)
            {
                robot.Print($"Entry failed: {result.Error}");
                return;
            }

            state.OnPositionOpened(result.Position, robot.Bars.Count - 2);
            robot.Print($"Entry {tradeType}: {signal.Reason}, lot={config.BaseLot}");
        });
    }

    /// <summary>
    /// 判断是否已有异步初始开仓请求正在等待回调。
    /// </summary>
    /// <returns>如果已有开仓请求正在执行，则返回 true。</returns>
    private bool IsEntryOrderActive()
    {
        lock (_entryOrderLock)
        {
            return _isEntryOrderActive;
        }
    }

    /// <summary>
    /// 设置异步初始开仓请求的执行状态。
    /// </summary>
    /// <param name="isActive">是否存在正在等待回调的开仓请求。</param>
    private void SetEntryOrderActive(bool isActive)
    {
        lock (_entryOrderLock)
        {
            _isEntryOrderActive = isActive;
        }
    }

    /// <summary>
    /// 根据 MACD 金叉或死叉生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线索引的 cBot 实例。</param>
    /// <returns>MACD 交叉入场信号。</returns>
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

    /// <summary>
    /// 根据 MACD 交叉和零轴过滤生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线索引的 cBot 实例。</param>
    /// <returns>MACD 零轴过滤后的入场信号。</returns>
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

    /// <summary>
    /// 根据当前周期均线排列生成入场信号。
    /// </summary>
    /// <param name="robot">提供行情数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>均线排列入场信号。</returns>
    private EntrySignal GetMovingAverageSignal(Robot robot, StrategyConfig config)
    {
        var direction = _signals.GetTimeFrameDirection(robot, robot.TimeFrame, config);
        return direction == Direction.None
            ? new EntrySignal()
            : new EntrySignal { Direction = direction, Reason = "MA alignment", Score = 1 };
    }

    /// <summary>
    /// 根据前高前低突破生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>突破入场信号。</returns>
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

    /// <summary>
    /// 根据吞没形态生成反转入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>吞没形态入场信号。</returns>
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

    /// <summary>
    /// 根据 Pin Bar 形态生成反转入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线数据和品种点值的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>Pin Bar 入场信号。</returns>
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

    /// <summary>
    /// 根据放量后的回调延续逻辑生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线成交量数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>成交量回调延续入场信号。</returns>
    private EntrySignal GetVolumePullbackSignal(Robot robot, StrategyConfig config)
    {
        if (!_signals.IsVolumeSpike(robot.Bars, config.Entry.VolumePeriod, config.Entry.VolumeSpikeMultiplier))
        {
            return new EntrySignal();
        }

        return GetMovingAverageSignal(robot, config).WithReason("Volume pullback continuation");
    }

    /// <summary>
    /// 仅根据高周期方向共振生成入场信号。
    /// </summary>
    /// <param name="robot">提供多周期行情数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>高周期共振入场信号。</returns>
    private EntrySignal GetResonanceOnlySignal(Robot robot, StrategyConfig config)
    {
        var direction = _signals.GetTimeFrameDirection(robot, config.Entry.TrendTimeFrame, config);
        return direction == Direction.None
            ? new EntrySignal()
            : new EntrySignal { Direction = direction, Reason = "Timeframe resonance direction", Score = 1 };
    }

    /// <summary>
    /// 判断当前入场信号是否通过成交量过滤。
    /// </summary>
    /// <param name="robot">提供 K 线成交量数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="signal">待过滤的入场信号。</param>
    /// <returns>如果信号通过成交量过滤，则返回 true。</returns>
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

/// <summary>
/// 提供入场信号的不可变复制辅助方法。
/// </summary>
internal static class EntrySignalExtensions
{
    /// <summary>
    /// 复制入场信号并替换信号原因。
    /// </summary>
    /// <param name="signal">原始入场信号。</param>
    /// <param name="reason">新的信号原因。</param>
    /// <returns>替换原因后的入场信号。</returns>
    public static EntrySignal WithReason(this EntrySignal signal, string reason)
    {
        return new EntrySignal { Direction = signal.Direction, Reason = reason, Score = signal.Score };
    }
}
