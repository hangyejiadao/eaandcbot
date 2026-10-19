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
    /// 当前品种使用的快速指数均线指标实例。
    /// </summary>
    private MovingAverage? _fastMa;

    /// <summary>
    /// 当前品种使用的慢速指数均线指标实例。
    /// </summary>
    private MovingAverage? _slowMa;

    /// <summary>
    /// 当前品种使用的 RSI 指标实例。
    /// </summary>
    private RelativeStrengthIndex? _rsi;

    /// <summary>
    /// 当前品种使用的布林带指标实例。
    /// </summary>
    private BollingerBands? _bollingerBands;

    /// <summary>
    /// 当前品种使用的 ATR 指标实例。
    /// </summary>
    private AverageTrueRange? _atr;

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
        _fastMa = robot.Indicators.MovingAverage(robot.Bars.ClosePrices, config.Entry.FastPeriod, MovingAverageType.Exponential);
        _slowMa = robot.Indicators.MovingAverage(robot.Bars.ClosePrices, config.Entry.SlowPeriod, MovingAverageType.Exponential);
        _rsi = robot.Indicators.RelativeStrengthIndex(robot.Bars.ClosePrices, config.Entry.RsiPeriod);
        _bollingerBands = robot.Indicators.BollingerBands(
            robot.Bars.ClosePrices,
            config.Entry.BollingerPeriod,
            config.Entry.BollingerDeviation,
            MovingAverageType.Simple);
        _atr = robot.Indicators.AverageTrueRange(robot.Bars, config.Entry.AtrPeriod, MovingAverageType.Exponential);
    }

    /// <summary>
    /// 根据配置的入场模式生成当前 K 线的入场信号。
    /// </summary>
    /// <param name="robot">提供行情和指标数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>入场信号。</returns>
    public EntrySignal GetSignal(Robot robot, StrategyConfig config)
    {
        if (robot.Bars.Count < GetRequiredBars(config))
        {
            return new EntrySignal();
        }

        var modes = GetConfiguredEntryModes(config);
        return modes.Count == 1
            ? GetFilteredSignal(robot, config, modes[0])
            : GetCombinedSignal(robot, config, modes);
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
    /// 计算入场模块所有策略运行前需要的最小 K 线数量。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <returns>所需 K 线数量。</returns>
    private static int GetRequiredBars(StrategyConfig config)
    {
        int maxPeriod = new[]
        {
            config.Entry.LongCycle,
            config.Entry.SlowPeriod,
            config.Entry.RsiPeriod,
            config.Entry.BollingerPeriod,
            config.Entry.AtrPeriod,
            config.Entry.BreakoutLookbackBars,
            config.Entry.PullbackLookbackBars,
            config.Entry.VolumePeriod,
            config.Entry.PatternLookbackBars
        }.Max();

        return maxPeriod + 10;
    }

    /// <summary>
    /// 从配置字符串解析需要参与组合确认的入场模式。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <returns>去重后的入场模式集合；配置为空或无效时返回单个 EntryMode。</returns>
    private static IReadOnlyList<EntryMode> GetConfiguredEntryModes(StrategyConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.Entry.EnabledEntryModes))
        {
            return new[] { config.Entry.EntryMode };
        }

        var modes = config.Entry.EnabledEntryModes
            .Split(new[] { ',', ';', '|', '，' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => Enum.TryParse<EntryMode>(value, true, out var mode) ? mode : (EntryMode?)null)
            .Where(mode => mode.HasValue)
            .Select(mode => mode!.Value)
            .Distinct()
            .ToArray();

        return modes.Length > 0 ? modes : new[] { config.Entry.EntryMode };
    }

    /// <summary>
    /// 生成并过滤单个入场模式的信号。
    /// </summary>
    /// <param name="robot">提供行情和指标数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="mode">需要评估的入场模式。</param>
    /// <returns>过滤后的入场信号。</returns>
    private EntrySignal GetFilteredSignal(Robot robot, StrategyConfig config, EntryMode mode)
    {
        var signal = GetRawSignal(robot, config, mode);
        if (signal.Direction == Direction.None)
        {
            return signal;
        }

        if (!_signals.PassEntryResonance(robot, config, signal.Direction))
        {
            return new EntrySignal { Reason = $"Resonance rejected: {signal.Reason}" };
        }

        if (!PassVolumeFilter(robot, config, mode))
        {
            return new EntrySignal { Reason = $"Volume rejected: {signal.Reason}" };
        }

        return signal;
    }

    /// <summary>
    /// 按多信号确认模式合并多个入场模式的信号。
    /// </summary>
    /// <param name="robot">提供行情和指标数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="modes">需要参与确认的入场模式集合。</param>
    /// <returns>组合确认后的入场信号。</returns>
    private EntrySignal GetCombinedSignal(Robot robot, StrategyConfig config, IReadOnlyList<EntryMode> modes)
    {
        var signals = modes
            .Select(mode => GetFilteredSignal(robot, config, mode))
            .Where(signal => signal.Direction != Direction.None)
            .ToArray();

        if (signals.Length == 0)
        {
            return new EntrySignal();
        }

        return config.Entry.SignalConfirmMode switch
        {
            SignalConfirmMode.All => GetAllConfirmedSignal(signals, modes.Count),
            SignalConfirmMode.Score => GetScoreConfirmedSignal(signals, config.Entry.MinSignalScore),
            _ => GetAnyConfirmedSignal(signals)
        };
    }

    /// <summary>
    /// 根据任意一个信号即可确认的规则合成入场信号。
    /// </summary>
    /// <param name="signals">已经通过过滤的入场信号集合。</param>
    /// <returns>合成后的入场信号。</returns>
    private static EntrySignal GetAnyConfirmedSignal(IReadOnlyCollection<EntrySignal> signals)
    {
        int bullishScore = signals.Where(signal => signal.Direction == Direction.Bullish).Sum(signal => Math.Max(1, signal.Score));
        int bearishScore = signals.Where(signal => signal.Direction == Direction.Bearish).Sum(signal => Math.Max(1, signal.Score));

        if (bullishScore > bearishScore)
        {
            return CreateCombinedSignal(Direction.Bullish, signals.Where(signal => signal.Direction == Direction.Bullish), "Any entry");
        }

        if (bearishScore > bullishScore)
        {
            return CreateCombinedSignal(Direction.Bearish, signals.Where(signal => signal.Direction == Direction.Bearish), "Any entry");
        }

        return new EntrySignal { Reason = "Entry signals conflicted" };
    }

    /// <summary>
    /// 根据全部模式同向且全部出信号的规则合成入场信号。
    /// </summary>
    /// <param name="signals">已经通过过滤的入场信号集合。</param>
    /// <param name="expectedCount">配置要求参与确认的入场模式数量。</param>
    /// <returns>合成后的入场信号。</returns>
    private static EntrySignal GetAllConfirmedSignal(IReadOnlyCollection<EntrySignal> signals, int expectedCount)
    {
        if (signals.Count != expectedCount)
        {
            return new EntrySignal { Reason = "Not all entry modes confirmed" };
        }

        var direction = signals.First().Direction;
        return signals.All(signal => signal.Direction == direction)
            ? CreateCombinedSignal(direction, signals, "All entry")
            : new EntrySignal { Reason = "Entry signals conflicted" };
    }

    /// <summary>
    /// 根据方向评分阈值合成入场信号。
    /// </summary>
    /// <param name="signals">已经通过过滤的入场信号集合。</param>
    /// <param name="minScore">确认方向所需的最低分数。</param>
    /// <returns>合成后的入场信号。</returns>
    private static EntrySignal GetScoreConfirmedSignal(IReadOnlyCollection<EntrySignal> signals, int minScore)
    {
        int bullishScore = signals.Where(signal => signal.Direction == Direction.Bullish).Sum(signal => Math.Max(1, signal.Score));
        int bearishScore = signals.Where(signal => signal.Direction == Direction.Bearish).Sum(signal => Math.Max(1, signal.Score));

        if (bullishScore >= minScore && bullishScore > bearishScore)
        {
            return CreateCombinedSignal(Direction.Bullish, signals.Where(signal => signal.Direction == Direction.Bullish), "Score entry");
        }

        if (bearishScore >= minScore && bearishScore > bullishScore)
        {
            return CreateCombinedSignal(Direction.Bearish, signals.Where(signal => signal.Direction == Direction.Bearish), "Score entry");
        }

        return new EntrySignal { Reason = $"Entry score not confirmed: buy={bullishScore}, sell={bearishScore}" };
    }

    /// <summary>
    /// 创建组合信号并汇总各子信号原因和评分。
    /// </summary>
    /// <param name="direction">组合后的入场方向。</param>
    /// <param name="signals">参与合成的同向信号集合。</param>
    /// <param name="prefix">组合信号原因前缀。</param>
    /// <returns>组合后的入场信号。</returns>
    private static EntrySignal CreateCombinedSignal(Direction direction, IEnumerable<EntrySignal> signals, string prefix)
    {
        var selected = signals.ToArray();
        return new EntrySignal
        {
            Direction = direction,
            Reason = $"{prefix}: {string.Join("; ", selected.Select(signal => signal.Reason))}",
            Score = selected.Sum(signal => Math.Max(1, signal.Score))
        };
    }

    /// <summary>
    /// 根据单个入场模式生成未经过滤的原始信号。
    /// </summary>
    /// <param name="robot">提供行情和指标数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="mode">需要评估的入场模式。</param>
    /// <returns>原始入场信号。</returns>
    private EntrySignal GetRawSignal(Robot robot, StrategyConfig config, EntryMode mode)
    {
        return mode switch
        {
            EntryMode.MacdCross => GetMacdCrossSignal(robot),
            EntryMode.MacdZeroFilter => GetMacdZeroSignal(robot),
            EntryMode.MacdHistogramFlip => GetMacdHistogramFlipSignal(robot),
            EntryMode.MovingAverageCross => GetMovingAverageCrossSignal(robot),
            EntryMode.MovingAverageAlignment => GetMovingAverageSignal(robot, config),
            EntryMode.RsiReversal => GetRsiReversalSignal(robot),
            EntryMode.BollingerReversal => GetBollingerReversalSignal(robot),
            EntryMode.DonchianBreakout => GetBreakoutSignal(robot, config).WithReasonPrefix("Donchian breakout"),
            EntryMode.PreviousHighLowBreakout => GetBreakoutSignal(robot, config),
            EntryMode.AsiaRangeBreakout => GetSessionRangeBreakoutSignal(robot, 0, 7, 7, 12, "Asia range breakout"),
            EntryMode.TimeFrameResonance or EntryMode.HigherTimeFrameTrendFilter => GetResonanceOnlySignal(robot, config),
            EntryMode.VolumeBreakout => GetBreakoutSignal(robot, config).WithReasonPrefix("Volume breakout"),
            EntryMode.VolumePullbackContinuation => GetVolumePullbackSignal(robot, config),
            EntryMode.VolumeEngulfing or EntryMode.EngulfingReversal => GetEngulfingSignal(robot, config),
            EntryMode.VolumePinBar or EntryMode.PinBarReversal => GetPinBarSignal(robot, config),
            EntryMode.HaramiBreakout => GetHaramiBreakoutSignal(robot, config),
            EntryMode.InsideBarBreakout => GetInsideBarBreakoutSignal(robot),
            EntryMode.FakeBreakPinBar => GetFakeBreakPinBarSignal(robot, config),
            EntryMode.DojiConfirmation => GetDojiConfirmationSignal(robot, config),
            EntryMode.GoldLondonMomentum => GetMomentumSessionSignal(robot, config, 7, 11, "Gold London momentum"),
            EntryMode.GoldNewYorkMomentum => GetMomentumSessionSignal(robot, config, 13, 16, "Gold New York momentum"),
            EntryMode.HigherTimeFrameTrendPullback => GetHigherTimeFrameTrendPullbackSignal(robot, config),
            _ => new EntrySignal()
        };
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
    /// 根据 MACD 柱体从负转正或从正转负生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线索引的 cBot 实例。</param>
    /// <returns>MACD 柱体翻转入场信号。</returns>
    private EntrySignal GetMacdHistogramFlipSignal(Robot robot)
    {
        if (_macd == null)
        {
            return new EntrySignal();
        }

        int index = robot.Bars.Count - 2;
        int previous = index - 1;
        bool bullish = _macd.Histogram[previous] <= 0 && _macd.Histogram[index] > 0;
        bool bearish = _macd.Histogram[previous] >= 0 && _macd.Histogram[index] < 0;

        if (bullish) return new EntrySignal { Direction = Direction.Bullish, Reason = "MACD histogram bullish flip", Score = 1 };
        if (bearish) return new EntrySignal { Direction = Direction.Bearish, Reason = "MACD histogram bearish flip", Score = 1 };
        return new EntrySignal();
    }

    /// <summary>
    /// 根据快速和慢速均线交叉生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线索引的 cBot 实例。</param>
    /// <returns>均线交叉入场信号。</returns>
    private EntrySignal GetMovingAverageCrossSignal(Robot robot)
    {
        if (_fastMa == null || _slowMa == null)
        {
            return new EntrySignal();
        }

        int index = robot.Bars.Count - 2;
        int previous = index - 1;
        bool golden = _fastMa.Result[previous] <= _slowMa.Result[previous] && _fastMa.Result[index] > _slowMa.Result[index];
        bool death = _fastMa.Result[previous] >= _slowMa.Result[previous] && _fastMa.Result[index] < _slowMa.Result[index];

        if (golden) return new EntrySignal { Direction = Direction.Bullish, Reason = "MA golden cross", Score = 1 };
        if (death) return new EntrySignal { Direction = Direction.Bearish, Reason = "MA death cross", Score = 1 };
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
    /// 根据 RSI 从超卖或超买区间回归生成反转信号。
    /// </summary>
    /// <param name="robot">提供 K 线索引的 cBot 实例。</param>
    /// <returns>RSI 反转入场信号。</returns>
    private EntrySignal GetRsiReversalSignal(Robot robot)
    {
        if (_rsi == null)
        {
            return new EntrySignal();
        }

        int index = robot.Bars.Count - 2;
        int previous = index - 1;
        bool bullish = _rsi.Result[previous] < 30 && _rsi.Result[index] >= 30;
        bool bearish = _rsi.Result[previous] > 70 && _rsi.Result[index] <= 70;

        if (bullish) return new EntrySignal { Direction = Direction.Bullish, Reason = "RSI oversold reversal", Score = 1 };
        if (bearish) return new EntrySignal { Direction = Direction.Bearish, Reason = "RSI overbought reversal", Score = 1 };
        return new EntrySignal();
    }

    /// <summary>
    /// 根据价格跌破或突破布林带后重新收回生成反转信号。
    /// </summary>
    /// <param name="robot">提供 K 线索引的 cBot 实例。</param>
    /// <returns>布林带反转入场信号。</returns>
    private EntrySignal GetBollingerReversalSignal(Robot robot)
    {
        if (_bollingerBands == null)
        {
            return new EntrySignal();
        }

        int index = robot.Bars.Count - 2;
        int previous = index - 1;
        bool bullish = robot.Bars.ClosePrices[previous] < _bollingerBands.Bottom[previous]
                       && robot.Bars.ClosePrices[index] > _bollingerBands.Bottom[index];
        bool bearish = robot.Bars.ClosePrices[previous] > _bollingerBands.Top[previous]
                       && robot.Bars.ClosePrices[index] < _bollingerBands.Top[index];

        if (bullish) return new EntrySignal { Direction = Direction.Bullish, Reason = "Bollinger lower-band reversal", Score = 1 };
        if (bearish) return new EntrySignal { Direction = Direction.Bearish, Reason = "Bollinger upper-band reversal", Score = 1 };
        return new EntrySignal();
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
    /// 根据亚洲盘区间或指定时段区间突破生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线时间和价格数据的 cBot 实例。</param>
    /// <param name="rangeStartHour">统计区间开始小时，使用服务器时间。</param>
    /// <param name="rangeEndHour">统计区间结束小时，使用服务器时间。</param>
    /// <param name="tradeStartHour">允许突破入场开始小时，使用服务器时间。</param>
    /// <param name="tradeEndHour">允许突破入场结束小时，使用服务器时间。</param>
    /// <param name="reason">信号原因。</param>
    /// <returns>时段区间突破信号。</returns>
    private static EntrySignal GetSessionRangeBreakoutSignal(
        Robot robot,
        int rangeStartHour,
        int rangeEndHour,
        int tradeStartHour,
        int tradeEndHour,
        string reason)
    {
        int index = robot.Bars.Count - 2;
        DateTime barTime = robot.Bars.OpenTimes[index];
        if (barTime.Hour < tradeStartHour || barTime.Hour >= tradeEndHour)
        {
            return new EntrySignal();
        }

        var sessionIndexes = Enumerable.Range(0, index)
            .Where(i => robot.Bars.OpenTimes[i].Date == barTime.Date
                        && robot.Bars.OpenTimes[i].Hour >= rangeStartHour
                        && robot.Bars.OpenTimes[i].Hour < rangeEndHour)
            .ToArray();

        if (sessionIndexes.Length == 0)
        {
            return new EntrySignal();
        }

        double high = sessionIndexes.Max(i => robot.Bars.HighPrices[i]);
        double low = sessionIndexes.Min(i => robot.Bars.LowPrices[i]);
        double close = robot.Bars.ClosePrices[index];

        if (close > high) return new EntrySignal { Direction = Direction.Bullish, Reason = $"{reason} high", Score = 1 };
        if (close < low) return new EntrySignal { Direction = Direction.Bearish, Reason = $"{reason} low", Score = 1 };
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
        bool bullish = IsBearishBar(robot.Bars, previous)
                       && IsBullishBar(robot.Bars, index)
                       && BodyLow(robot.Bars, index) <= BodyLow(robot.Bars, previous)
                       && BodyHigh(robot.Bars, index) >= BodyHigh(robot.Bars, previous);
        bool bearish = IsBullishBar(robot.Bars, previous)
                       && IsBearishBar(robot.Bars, index)
                       && BodyHigh(robot.Bars, index) >= BodyHigh(robot.Bars, previous)
                       && BodyLow(robot.Bars, index) <= BodyLow(robot.Bars, previous);

        if (!config.Entry.EngulfBodyOnly)
        {
            bullish = bullish && robot.Bars.LowPrices[index] <= robot.Bars.LowPrices[previous] && robot.Bars.HighPrices[index] >= robot.Bars.HighPrices[previous];
            bearish = bearish && robot.Bars.HighPrices[index] >= robot.Bars.HighPrices[previous] && robot.Bars.LowPrices[index] <= robot.Bars.LowPrices[previous];
        }

        if (config.Entry.RequireTrendBeforePattern)
        {
            bullish = bullish && HasDownTrend(robot.Bars, index - 1, config.Entry.PatternLookbackBars);
            bearish = bearish && HasUpTrend(robot.Bars, index - 1, config.Entry.PatternLookbackBars);
        }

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
        bool bullish = IsBullishPinBar(robot.Bars, index, config, robot.Symbol.PipSize);
        bool bearish = IsBearishPinBar(robot.Bars, index, config, robot.Symbol.PipSize);

        if (config.Entry.RequireTrendBeforePattern)
        {
            bullish = bullish && HasDownTrend(robot.Bars, index - 1, config.Entry.PatternLookbackBars);
            bearish = bearish && HasUpTrend(robot.Bars, index - 1, config.Entry.PatternLookbackBars);
        }

        if (bullish) return new EntrySignal { Direction = Direction.Bullish, Reason = "Bullish pin bar", Score = 1 };
        if (bearish) return new EntrySignal { Direction = Direction.Bearish, Reason = "Bearish pin bar", Score = 1 };
        return new EntrySignal();
    }

    /// <summary>
    /// 根据放量后的缩量回调和再次放量生成延续入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线成交量数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>成交量回调延续入场信号。</returns>
    private EntrySignal GetVolumePullbackSignal(Robot robot, StrategyConfig config)
    {
        if (!_signals.IsVolumeSpike(robot.Bars, config.Entry.VolumePeriod, config.Entry.VolumeSpikeMultiplier)
            || !HasVolumeDryUp(robot.Bars, config.Entry.VolumePeriod, config.Entry.VolumeDryUpMultiplier, config.Entry.PullbackLookbackBars))
        {
            return new EntrySignal();
        }

        return GetMovingAverageSignal(robot, config).WithReason("Volume pullback continuation").WithScore(2);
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
    /// 根据孕线母子 K 线结构和突破确认生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线价格数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>孕线突破入场信号。</returns>
    private static EntrySignal GetHaramiBreakoutSignal(Robot robot, StrategyConfig config)
    {
        int index = robot.Bars.Count - 2;
        int child = index - 1;
        int mother = index - 2;
        bool childInsideBody = BodyHigh(robot.Bars, child) <= BodyHigh(robot.Bars, mother)
                               && BodyLow(robot.Bars, child) >= BodyLow(robot.Bars, mother);
        bool motherLarge = BodyRatio(robot.Bars, mother, robot.Symbol.PipSize) >= config.Entry.MinBodyToRangeRatio;
        bool childSmall = BodyRatio(robot.Bars, child, robot.Symbol.PipSize) <= config.Entry.MaxSmallBodyToRangeRatio;
        double close = robot.Bars.ClosePrices[index];

        if (motherLarge && childSmall && childInsideBody && close > robot.Bars.HighPrices[mother])
        {
            return new EntrySignal { Direction = Direction.Bullish, Reason = "Harami bullish breakout", Score = 1 };
        }

        if (motherLarge && childSmall && childInsideBody && close < robot.Bars.LowPrices[mother])
        {
            return new EntrySignal { Direction = Direction.Bearish, Reason = "Harami bearish breakout", Score = 1 };
        }

        return new EntrySignal();
    }

    /// <summary>
    /// 根据 Inside Bar 母子 K 线结构和突破确认生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线价格数据的 cBot 实例。</param>
    /// <returns>Inside Bar 突破入场信号。</returns>
    private static EntrySignal GetInsideBarBreakoutSignal(Robot robot)
    {
        int index = robot.Bars.Count - 2;
        int child = index - 1;
        int mother = index - 2;
        bool inside = robot.Bars.HighPrices[child] <= robot.Bars.HighPrices[mother]
                      && robot.Bars.LowPrices[child] >= robot.Bars.LowPrices[mother];
        double close = robot.Bars.ClosePrices[index];

        if (inside && close > robot.Bars.HighPrices[mother])
        {
            return new EntrySignal { Direction = Direction.Bullish, Reason = "Inside bar bullish breakout", Score = 1 };
        }

        if (inside && close < robot.Bars.LowPrices[mother])
        {
            return new EntrySignal { Direction = Direction.Bearish, Reason = "Inside bar bearish breakout", Score = 1 };
        }

        return new EntrySignal();
    }

    /// <summary>
    /// 根据假突破并形成 Pin Bar 拒绝形态生成反转信号。
    /// </summary>
    /// <param name="robot">提供 K 线价格数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>假突破 Pin Bar 入场信号。</returns>
    private static EntrySignal GetFakeBreakPinBarSignal(Robot robot, StrategyConfig config)
    {
        int index = robot.Bars.Count - 2;
        int lookback = config.Entry.PatternLookbackBars;
        double previousLow = Enumerable.Range(index - lookback, lookback).Min(i => robot.Bars.LowPrices[i]);
        double previousHigh = Enumerable.Range(index - lookback, lookback).Max(i => robot.Bars.HighPrices[i]);
        bool bullish = robot.Bars.LowPrices[index] < previousLow
                       && robot.Bars.ClosePrices[index] > previousLow
                       && IsBullishPinBar(robot.Bars, index, config, robot.Symbol.PipSize);
        bool bearish = robot.Bars.HighPrices[index] > previousHigh
                       && robot.Bars.ClosePrices[index] < previousHigh
                       && IsBearishPinBar(robot.Bars, index, config, robot.Symbol.PipSize);

        if (bullish) return new EntrySignal { Direction = Direction.Bullish, Reason = "Fake break bullish pin bar", Score = 1 };
        if (bearish) return new EntrySignal { Direction = Direction.Bearish, Reason = "Fake break bearish pin bar", Score = 1 };
        return new EntrySignal();
    }

    /// <summary>
    /// 根据十字星和下一根确认 K 线生成反转信号。
    /// </summary>
    /// <param name="robot">提供 K 线价格数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>十字星确认入场信号。</returns>
    private static EntrySignal GetDojiConfirmationSignal(Robot robot, StrategyConfig config)
    {
        int index = robot.Bars.Count - 2;
        int doji = index - 1;
        if (!IsDoji(robot.Bars, doji, config, robot.Symbol.PipSize))
        {
            return new EntrySignal();
        }

        bool bullish = HasDownTrend(robot.Bars, doji - 1, config.Entry.PatternLookbackBars)
                       && IsBullishBar(robot.Bars, index)
                       && robot.Bars.ClosePrices[index] > robot.Bars.HighPrices[doji];
        bool bearish = HasUpTrend(robot.Bars, doji - 1, config.Entry.PatternLookbackBars)
                       && IsBearishBar(robot.Bars, index)
                       && robot.Bars.ClosePrices[index] < robot.Bars.LowPrices[doji];

        if (bullish) return new EntrySignal { Direction = Direction.Bullish, Reason = "Doji bullish confirmation", Score = 1 };
        if (bearish) return new EntrySignal { Direction = Direction.Bearish, Reason = "Doji bearish confirmation", Score = 1 };
        return new EntrySignal();
    }

    /// <summary>
    /// 根据黄金主要交易时段的短周期动量突破生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线时间和价格数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="startHour">时段开始小时，使用服务器时间。</param>
    /// <param name="endHour">时段结束小时，使用服务器时间。</param>
    /// <param name="reason">信号原因。</param>
    /// <returns>时段动量入场信号。</returns>
    private EntrySignal GetMomentumSessionSignal(Robot robot, StrategyConfig config, int startHour, int endHour, string reason)
    {
        int index = robot.Bars.Count - 2;
        DateTime barTime = robot.Bars.OpenTimes[index];
        if (barTime.Hour < startHour || barTime.Hour >= endHour)
        {
            return new EntrySignal();
        }

        var breakout = GetBreakoutSignal(robot, config);
        if (breakout.Direction == Direction.None || !IsMomentumBody(robot, index, config))
        {
            return new EntrySignal();
        }

        return breakout.WithReason(reason).WithScore(2);
    }

    /// <summary>
    /// 根据高周期趋势和当前周期均线回踩确认生成入场信号。
    /// </summary>
    /// <param name="robot">提供 K 线和多周期行情数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>高周期趋势回调入场信号。</returns>
    private EntrySignal GetHigherTimeFrameTrendPullbackSignal(Robot robot, StrategyConfig config)
    {
        if (_fastMa == null)
        {
            return new EntrySignal();
        }

        int index = robot.Bars.Count - 2;
        var trend = _signals.GetTimeFrameDirection(robot, config.Entry.TrendTimeFrame, config);
        bool bullishPullback = trend == Direction.Bullish
                               && robot.Bars.LowPrices[index] <= _fastMa.Result[index]
                               && robot.Bars.ClosePrices[index] > _fastMa.Result[index]
                               && IsBullishBar(robot.Bars, index);
        bool bearishPullback = trend == Direction.Bearish
                               && robot.Bars.HighPrices[index] >= _fastMa.Result[index]
                               && robot.Bars.ClosePrices[index] < _fastMa.Result[index]
                               && IsBearishBar(robot.Bars, index);

        if (bullishPullback) return new EntrySignal { Direction = Direction.Bullish, Reason = "Higher timeframe bullish pullback", Score = 2 };
        if (bearishPullback) return new EntrySignal { Direction = Direction.Bearish, Reason = "Higher timeframe bearish pullback", Score = 2 };
        return new EntrySignal();
    }

    /// <summary>
    /// 判断当前入场信号是否通过成交量过滤。
    /// </summary>
    /// <param name="robot">提供 K 线成交量数据的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="mode">待过滤信号对应的入场模式。</param>
    /// <returns>如果信号通过成交量过滤，则返回 true。</returns>
    private bool PassVolumeFilter(Robot robot, StrategyConfig config, EntryMode mode)
    {
        if (!config.Entry.EnableVolumeFilter)
        {
            return true;
        }

        if (IsVolumeMode(mode)
            || (config.Entry.RequireVolumeOnBreakout && IsBreakoutMode(mode))
            || (config.Entry.RequireVolumeOnReversal && IsReversalMode(mode)))
        {
            return _signals.IsVolumeSpike(robot.Bars, config.Entry.VolumePeriod, config.Entry.VolumeSpikeMultiplier);
        }

        return true;
    }

    /// <summary>
    /// 判断指定入场模式是否属于成交量确认模式。
    /// </summary>
    /// <param name="mode">入场模式。</param>
    /// <returns>如果模式显式要求成交量确认，则返回 true。</returns>
    private static bool IsVolumeMode(EntryMode mode)
    {
        return mode is EntryMode.VolumeBreakout
            or EntryMode.VolumeEngulfing
            or EntryMode.VolumePinBar
            or EntryMode.VolumePullbackContinuation;
    }

    /// <summary>
    /// 判断指定入场模式是否属于突破模式。
    /// </summary>
    /// <param name="mode">入场模式。</param>
    /// <returns>如果模式属于突破类策略，则返回 true。</returns>
    private static bool IsBreakoutMode(EntryMode mode)
    {
        return mode is EntryMode.PreviousHighLowBreakout
            or EntryMode.DonchianBreakout
            or EntryMode.AsiaRangeBreakout
            or EntryMode.GoldLondonMomentum
            or EntryMode.GoldNewYorkMomentum
            or EntryMode.InsideBarBreakout
            or EntryMode.HaramiBreakout;
    }

    /// <summary>
    /// 判断指定入场模式是否属于反转模式。
    /// </summary>
    /// <param name="mode">入场模式。</param>
    /// <returns>如果模式属于反转类策略，则返回 true。</returns>
    private static bool IsReversalMode(EntryMode mode)
    {
        return mode is EntryMode.RsiReversal
            or EntryMode.BollingerReversal
            or EntryMode.PinBarReversal
            or EntryMode.EngulfingReversal
            or EntryMode.VolumeEngulfing
            or EntryMode.VolumePinBar
            or EntryMode.FakeBreakPinBar
            or EntryMode.DojiConfirmation;
    }

    /// <summary>
    /// 判断最近回调窗口内是否出现过缩量。
    /// </summary>
    /// <param name="bars">用于检查成交量的 K 线集合。</param>
    /// <param name="period">计算均量的周期。</param>
    /// <param name="multiplier">缩量阈值倍数。</param>
    /// <param name="lookback">向前检查的 K 线数量。</param>
    /// <returns>如果回调窗口内出现过缩量，则返回 true。</returns>
    private static bool HasVolumeDryUp(Bars bars, int period, double multiplier, int lookback)
    {
        int index = bars.Count - 2;
        for (int i = Math.Max(period, index - lookback); i < index; i++)
        {
            double average = Enumerable.Range(i - period + 1, period).Average(barIndex => (double)bars.TickVolumes[barIndex]);
            if (average > 0 && bars.TickVolumes[i] / average <= multiplier)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 判断指定 K 线是否为多头实体。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <returns>如果收盘价高于开盘价，则返回 true。</returns>
    private static bool IsBullishBar(Bars bars, int index)
    {
        return bars.ClosePrices[index] > bars.OpenPrices[index];
    }

    /// <summary>
    /// 判断指定 K 线是否为空头实体。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <returns>如果收盘价低于开盘价，则返回 true。</returns>
    private static bool IsBearishBar(Bars bars, int index)
    {
        return bars.ClosePrices[index] < bars.OpenPrices[index];
    }

    /// <summary>
    /// 计算指定 K 线实体高点。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <returns>实体高点价格。</returns>
    private static double BodyHigh(Bars bars, int index)
    {
        return Math.Max(bars.OpenPrices[index], bars.ClosePrices[index]);
    }

    /// <summary>
    /// 计算指定 K 线实体低点。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <returns>实体低点价格。</returns>
    private static double BodyLow(Bars bars, int index)
    {
        return Math.Min(bars.OpenPrices[index], bars.ClosePrices[index]);
    }

    /// <summary>
    /// 计算指定 K 线实体相对整根 K 线波幅的比例。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <param name="pipSize">当前品种的点值，用作最小除数保护。</param>
    /// <returns>实体占比。</returns>
    private static double BodyRatio(Bars bars, int index, double pipSize)
    {
        double range = Math.Max(bars.HighPrices[index] - bars.LowPrices[index], pipSize);
        return Math.Abs(bars.ClosePrices[index] - bars.OpenPrices[index]) / range;
    }

    /// <summary>
    /// 判断指定 K 线是否为看涨 Pin Bar。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="pipSize">当前品种的点值，用作最小实体保护。</param>
    /// <returns>如果满足看涨 Pin Bar 规则，则返回 true。</returns>
    private static bool IsBullishPinBar(Bars bars, int index, StrategyConfig config, double pipSize)
    {
        double body = Math.Max(Math.Abs(bars.ClosePrices[index] - bars.OpenPrices[index]), pipSize);
        double range = Math.Max(bars.HighPrices[index] - bars.LowPrices[index], pipSize);
        double upper = bars.HighPrices[index] - BodyHigh(bars, index);
        double lower = BodyLow(bars, index) - bars.LowPrices[index];
        double closeFromHigh = (bars.HighPrices[index] - bars.ClosePrices[index]) / range;

        return lower >= body * config.Entry.PinBarWickRatio
               && upper <= lower * 0.35
               && closeFromHigh <= config.Entry.PinBarClosePercent;
    }

    /// <summary>
    /// 判断指定 K 线是否为看跌 Pin Bar。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="pipSize">当前品种的点值，用作最小实体保护。</param>
    /// <returns>如果满足看跌 Pin Bar 规则，则返回 true。</returns>
    private static bool IsBearishPinBar(Bars bars, int index, StrategyConfig config, double pipSize)
    {
        double body = Math.Max(Math.Abs(bars.ClosePrices[index] - bars.OpenPrices[index]), pipSize);
        double range = Math.Max(bars.HighPrices[index] - bars.LowPrices[index], pipSize);
        double upper = bars.HighPrices[index] - BodyHigh(bars, index);
        double lower = BodyLow(bars, index) - bars.LowPrices[index];
        double closeFromLow = (bars.ClosePrices[index] - bars.LowPrices[index]) / range;

        return upper >= body * config.Entry.PinBarWickRatio
               && lower <= upper * 0.35
               && closeFromLow <= config.Entry.PinBarClosePercent;
    }

    /// <summary>
    /// 判断指定 K 线是否为十字星或小实体 K 线。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="pipSize">当前品种的点值，用作最小除数保护。</param>
    /// <returns>如果实体占比小于配置阈值，则返回 true。</returns>
    private static bool IsDoji(Bars bars, int index, StrategyConfig config, double pipSize)
    {
        return BodyRatio(bars, index, pipSize) <= config.Entry.MaxSmallBodyToRangeRatio;
    }

    /// <summary>
    /// 判断指定索引前是否存在下跌趋势。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="endIndex">用于判断趋势的结束索引。</param>
    /// <param name="lookback">回看 K 线数量。</param>
    /// <returns>如果收盘价整体下移，则返回 true。</returns>
    private static bool HasDownTrend(Bars bars, int endIndex, int lookback)
    {
        int start = Math.Max(0, endIndex - lookback + 1);
        return endIndex > start && bars.ClosePrices[endIndex] < bars.ClosePrices[start];
    }

    /// <summary>
    /// 判断指定索引前是否存在上涨趋势。
    /// </summary>
    /// <param name="bars">K 线集合。</param>
    /// <param name="endIndex">用于判断趋势的结束索引。</param>
    /// <param name="lookback">回看 K 线数量。</param>
    /// <returns>如果收盘价整体上移，则返回 true。</returns>
    private static bool HasUpTrend(Bars bars, int endIndex, int lookback)
    {
        int start = Math.Max(0, endIndex - lookback + 1);
        return endIndex > start && bars.ClosePrices[endIndex] > bars.ClosePrices[start];
    }

    /// <summary>
    /// 判断指定 K 线实体是否达到动量 K 线标准。
    /// </summary>
    /// <param name="robot">提供 K 线价格数据的 cBot 实例。</param>
    /// <param name="index">K 线索引。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>如果实体大于 ATR 阈值或实体占比足够高，则返回 true。</returns>
    private bool IsMomentumBody(Robot robot, int index, StrategyConfig config)
    {
        double body = Math.Abs(robot.Bars.ClosePrices[index] - robot.Bars.OpenPrices[index]);
        double range = Math.Max(robot.Bars.HighPrices[index] - robot.Bars.LowPrices[index], robot.Symbol.PipSize);
        double bodyRatio = body / range;
        double atrValue = _atr == null ? 0 : _atr.Result[index];

        return bodyRatio >= config.Entry.MinBodyToRangeRatio && (atrValue <= 0 || body >= atrValue * 0.6);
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

    /// <summary>
    /// 复制入场信号并在原始原因前增加模式说明。
    /// </summary>
    /// <param name="signal">原始入场信号。</param>
    /// <param name="prefix">新的信号原因前缀。</param>
    /// <returns>替换原因前缀后的入场信号。</returns>
    public static EntrySignal WithReasonPrefix(this EntrySignal signal, string prefix)
    {
        if (signal.Direction == Direction.None)
        {
            return signal;
        }

        return new EntrySignal { Direction = signal.Direction, Reason = $"{prefix}: {signal.Reason}", Score = signal.Score };
    }

    /// <summary>
    /// 复制入场信号并替换信号评分。
    /// </summary>
    /// <param name="signal">原始入场信号。</param>
    /// <param name="score">新的信号评分。</param>
    /// <returns>替换评分后的入场信号。</returns>
    public static EntrySignal WithScore(this EntrySignal signal, int score)
    {
        return new EntrySignal { Direction = signal.Direction, Reason = signal.Reason, Score = score };
    }
}
