using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.Signals;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.AddPosition;

/// <summary>
/// 负责评估并执行顺势加仓与恢复加仓。
/// </summary>
public sealed class AddPositionStrategy
{
    /// <summary>
    /// 用于加仓共振和成交量过滤的市场信号服务。
    /// </summary>
    private readonly MarketSignalService _signals;

    /// <summary>
    /// 保护异步加仓请求状态，避免重复提交加仓单。
    /// </summary>
    private readonly object _addOrderLock = new();

    /// <summary>
    /// 表示当前是否存在尚未回调完成的异步加仓请求。
    /// </summary>
    private bool _isAddOrderActive;

    /// <summary>
    /// 初始化加仓策略。
    /// </summary>
    /// <param name="signals">市场信号服务。</param>
    public AddPositionStrategy(MarketSignalService signals)
    {
        _signals = signals;
    }

    /// <summary>
    /// 根据当前持仓、状态和配置评估是否需要加仓。
    /// </summary>
    /// <param name="robot">提供市场数据和品种信息的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>加仓决策。</returns>
    public AddDecision Evaluate(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (stats.HasNoPositions || stats.NetTradeType == null || state.AddLayerCount >= config.AddPosition.MaxAddLayers)
        {
            return new AddDecision();
        }

        if (!state.IsCooldownPassed(robot.Bars.Count - 2, state.LastTradeBarIndex, config.AddPosition.CooldownBars))
        {
            return new AddDecision();
        }

        if (stats.NetProfit <= -config.MaxFloatingLossMoney * 0.8)
        {
            return new AddDecision();
        }

        var direction = stats.NetDirection;
        if (ShouldTrendAdd(robot, config, stats, state))
        {
            return CreateDecision(robot, config, stats, state, AddKind.Trend, direction);
        }

        if (ShouldRecoveryAdd(robot, config, stats, state))
        {
            return CreateDecision(robot, config, stats, state, AddKind.Recovery, direction);
        }

        return new AddDecision();
    }

    /// <summary>
    /// 按加仓决策异步提交单笔市价加仓。
    /// </summary>
    /// <param name="robot">执行下单操作的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="decision">加仓决策。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果加仓请求已提交，则返回 true。</returns>
    public bool Execute(Robot robot, StrategyConfig config, AddDecision decision, StrategyStateManager state)
    {
        if (!decision.ShouldAdd || decision.Lot <= 0)
        {
            return false;
        }

        if (IsAddOrderActive())
        {
            return true;
        }

        double volume = robot.Symbol.QuantityToVolumeInUnits(decision.Lot);
        volume = robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
        SetAddOrderActive(true);
        return AsyncTradeExecutor.ExecuteMarketOrderAsync(robot, decision.TradeType, robot.SymbolName, volume, config.Label, result =>
        {
            SetAddOrderActive(false);
            if (!result.IsSuccessful || result.Position == null)
            {
                robot.Print($"Add failed: {result.Error}");
                return;
            }

            state.OnPositionAdded(result.Position, robot.Bars.Count - 2, decision.Kind);
            robot.Print($"Add {decision.Kind} {decision.TradeType}: lot={decision.Lot}, reason={decision.Reason}");
        });
    }

    /// <summary>
    /// 判断是否已有异步加仓请求正在等待回调。
    /// </summary>
    /// <returns>如果已有加仓请求正在执行，则返回 true。</returns>
    private bool IsAddOrderActive()
    {
        lock (_addOrderLock)
        {
            return _isAddOrderActive;
        }
    }

    /// <summary>
    /// 设置异步加仓请求的执行状态。
    /// </summary>
    /// <param name="isActive">是否存在正在等待回调的加仓请求。</param>
    private void SetAddOrderActive(bool isActive)
    {
        lock (_addOrderLock)
        {
            _isAddOrderActive = isActive;
        }
    }

    /// <summary>
    /// 判断当前净持仓是否满足顺势加仓条件。
    /// </summary>
    /// <param name="robot">提供行情和品种信息的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果满足顺势加仓条件，则返回 true。</returns>
    private bool ShouldTrendAdd(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (stats.NetProfit <= 0 || stats.NetTradeType == null)
        {
            return false;
        }

        double reference = state.LastTrendAddPrice
                           ?? (stats.NetTradeType == TradeType.Buy ? stats.BuyAveragePrice : stats.SellAveragePrice)
                           ?? stats.NetBreakEvenPrice
                           ?? 0;
        double stepPips = GetStepPips(config, state.AddLayerCount, AddKind.Trend);

        bool reached = stats.NetTradeType == TradeType.Buy
            ? robot.Symbol.Bid >= reference + stepPips * robot.Symbol.PipSize
            : robot.Symbol.Ask <= reference - stepPips * robot.Symbol.PipSize;

        if (!reached)
        {
            return false;
        }

        if (!_signals.PassAddResonance(robot, config, stats.NetDirection, AddKind.Trend))
        {
            return false;
        }

        if (config.AddPosition.EnableAddVolumeFilter && config.AddPosition.RequireVolumeForTrendAdd)
        {
            return _signals.IsVolumeSpike(robot.Bars, config.AddPosition.AddVolumePeriod, config.AddPosition.AddVolumeSpikeMultiplier);
        }

        return true;
    }

    /// <summary>
    /// 判断当前净持仓是否满足恢复加仓条件。
    /// </summary>
    /// <param name="robot">提供行情和品种信息的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果满足恢复加仓条件，则返回 true。</returns>
    private bool ShouldRecoveryAdd(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (stats.NetProfit >= 0 || stats.NetTradeType == null)
        {
            return false;
        }

        double reference = state.LastAddPrice
                           ?? (stats.NetTradeType == TradeType.Buy ? stats.BuyAveragePrice : stats.SellAveragePrice)
                           ?? stats.NetBreakEvenPrice
                           ?? 0;
        double stepPips = GetStepPips(config, state.AddLayerCount, AddKind.Recovery);

        bool reached = stats.NetTradeType == TradeType.Buy
            ? robot.Symbol.Bid <= reference - stepPips * robot.Symbol.PipSize
            : robot.Symbol.Ask >= reference + stepPips * robot.Symbol.PipSize;

        if (!reached)
        {
            return false;
        }

        if (!_signals.PassAddResonance(robot, config, stats.NetDirection, AddKind.Recovery))
        {
            return false;
        }

        if (config.AddPosition.EnableAddVolumeFilter && config.AddPosition.BlockRecoveryAddOnHighOppositeVolume)
        {
            bool spike = _signals.IsVolumeSpike(robot.Bars, config.AddPosition.AddVolumePeriod, config.AddPosition.AddVolumeSpikeMultiplier);
            if (spike)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 创建满足容量限制后的加仓决策。
    /// </summary>
    /// <param name="robot">提供品种交易量转换的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <param name="kind">加仓类型。</param>
    /// <param name="direction">当前净持仓方向。</param>
    /// <returns>加仓决策。</returns>
    private AddDecision CreateDecision(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state, AddKind kind, Direction direction)
    {
        TradeType tradeType = direction == Direction.Bullish ? TradeType.Buy : TradeType.Sell;
        double lot = CalculateLot(config, state.AddLayerCount, kind);
        lot = Math.Min(lot, config.AddPosition.MaxSingleAddLot);
        lot = Math.Min(lot, Math.Max(0, config.MaxTradingLots - stats.TotalLots));

        return lot <= 0
            ? new AddDecision()
            : new AddDecision
            {
                ShouldAdd = true,
                TradeType = tradeType,
                Kind = kind,
                Lot = lot,
                Reason = $"{kind} add layer {state.AddLayerCount + 1}"
            };
    }

    /// <summary>
    /// 按配置和当前层级计算加仓手数。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <param name="layerIndex">从 0 开始的加仓层级。</param>
    /// <param name="kind">加仓类型。</param>
    /// <returns>加仓手数。</returns>
    private static double CalculateLot(StrategyConfig config, int layerIndex, AddKind kind)
    {
        if (kind == AddKind.Trend && config.AddPosition.AddLotMode != AddLotMode.CustomLayers)
        {
            return config.BaseLot;
        }

        return config.AddPosition.AddLotMode switch
        {
            AddLotMode.FixedLot => config.AddPosition.FixedAddLot,
            AddLotMode.FixedMultiplier => config.BaseLot * Math.Pow(config.AddPosition.LotMultiplier, layerIndex),
            AddLotMode.CustomLayers => CalculateCustomLot(config, layerIndex, kind),
            _ => config.BaseLot
        };
    }

    /// <summary>
    /// 从自定义分层配置中读取加仓手数。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <param name="layerIndex">从 0 开始的加仓层级。</param>
    /// <param name="kind">加仓类型。</param>
    /// <returns>自定义加仓手数。</returns>
    private static double CalculateCustomLot(StrategyConfig config, int layerIndex, AddKind kind)
    {
        string raw = kind == AddKind.Trend
            ? config.AddPosition.CustomTrendLayerLots
            : config.AddPosition.CustomRecoveryLayerLots;
        var lots = ParsingExtensions.ParseDoubles(raw);
        return ParsingExtensions.GetLayerValue(lots, layerIndex);
    }

    /// <summary>
    /// 获取当前加仓层级需要达到的价格间距，单位为点。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <param name="layerIndex">从 0 开始的加仓层级。</param>
    /// <param name="kind">加仓类型。</param>
    /// <returns>加仓间距点数。</returns>
    private static double GetStepPips(StrategyConfig config, int layerIndex, AddKind kind)
    {
        if (!config.AddPosition.UseCustomStepPips)
        {
            return kind == AddKind.Trend
                ? config.AddPosition.TrendAddStepPips
                : config.AddPosition.AddStepPips;
        }

        string raw = kind == AddKind.Trend
            ? config.AddPosition.CustomTrendLayerStepsPips
            : config.AddPosition.CustomRecoveryLayerStepsPips;

        var steps = ParsingExtensions.ParseDoubles(raw);
        double custom = ParsingExtensions.GetLayerValue(steps, layerIndex);
        return custom > 0
            ? custom
            : kind == AddKind.Trend
                ? config.AddPosition.TrendAddStepPips
                : config.AddPosition.AddStepPips;
    }
}
