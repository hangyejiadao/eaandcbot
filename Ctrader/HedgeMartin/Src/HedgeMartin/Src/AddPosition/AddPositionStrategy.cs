using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.Signals;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.AddPosition;

public sealed class AddPositionStrategy
{
    private readonly MarketSignalService _signals;

    public AddPositionStrategy(MarketSignalService signals)
    {
        _signals = signals;
    }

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

    public bool Execute(Robot robot, StrategyConfig config, AddDecision decision, StrategyStateManager state)
    {
        if (!decision.ShouldAdd || decision.Lot <= 0)
        {
            return false;
        }

        double volume = robot.Symbol.QuantityToVolumeInUnits(decision.Lot);
        volume = robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
        var result = robot.ExecuteMarketOrder(decision.TradeType, robot.SymbolName, volume, config.Label);

        if (!result.IsSuccessful || result.Position == null)
        {
            robot.Print($"Add failed: {result.Error}");
            return false;
        }

        state.OnPositionAdded(result.Position, robot.Bars.Count - 2, decision.Kind);
        robot.Print($"Add {decision.Kind} {decision.TradeType}: lot={decision.Lot}, reason={decision.Reason}");
        return true;
    }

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

    private static double CalculateCustomLot(StrategyConfig config, int layerIndex, AddKind kind)
    {
        string raw = kind == AddKind.Trend
            ? config.AddPosition.CustomTrendLayerLots
            : config.AddPosition.CustomRecoveryLayerLots;
        var lots = ParsingExtensions.ParseDoubles(raw);
        return ParsingExtensions.GetLayerValue(lots, layerIndex);
    }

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
