using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.Hedge;

public sealed class HedgeStrategy
{
    public HedgeDecision Evaluate(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (!config.Hedge.EnableLossHedge || stats.HasNoPositions || stats.NetTradeType == null || stats.NetLots <= 0)
        {
            return new HedgeDecision();
        }

        if (state.CurrentState == StrategyPhase.HedgeActive)
        {
            return new HedgeDecision();
        }

        if (!state.IsCooldownPassed(robot.Bars.Count - 2, state.LastHedgeBarIndex, config.Hedge.HedgeCooldownBars))
        {
            return new HedgeDecision();
        }

        string? reason = GetTriggerReason(robot, config, stats, state);
        if (reason == null)
        {
            return new HedgeDecision();
        }

        double ratio = config.Hedge.UseFullLockHedge ? config.Hedge.HedgeLockRatio : config.Hedge.PartialHedgeRatio;
        double lot = Math.Min(stats.NetLots * ratio, config.MaxHedgeLots);
        lot = Math.Min(lot, Math.Max(0, config.MaxTotalLots + config.MaxHedgeLots - stats.TotalLots));
        if (lot <= 0)
        {
            return new HedgeDecision();
        }

        return new HedgeDecision
        {
            ShouldHedge = true,
            TradeType = stats.NetTradeType == TradeType.Buy ? TradeType.Sell : TradeType.Buy,
            Lot = lot,
            Reason = reason
        };
    }

    public bool Execute(Robot robot, StrategyConfig config, HedgeDecision decision, StrategyStateManager state)
    {
        if (!decision.ShouldHedge || decision.Lot <= 0)
        {
            return false;
        }

        double volume = robot.Symbol.QuantityToVolumeInUnits(decision.Lot);
        volume = robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
        var result = robot.ExecuteMarketOrder(decision.TradeType, robot.SymbolName, volume, config.Label);

        if (!result.IsSuccessful || result.Position == null)
        {
            robot.Print($"Hedge failed: {result.Error}");
            return false;
        }

        state.OnHedgeOpened(result.Position, robot.Bars.Count - 2);
        robot.Print($"Hedge {decision.TradeType}: lot={decision.Lot}, reason={decision.Reason}");
        return true;
    }

    private static string? GetTriggerReason(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        double floatingLoss = Math.Abs(Math.Min(stats.NetProfit, 0));
        double baseValue = config.Hedge.HedgeLossPercentBase switch
        {
            HedgeLossPercentBase.Equity => robot.Account.Equity,
            HedgeLossPercentBase.StartEquity => state.StartEquity > 0 ? state.StartEquity : robot.Account.Balance,
            _ => robot.Account.Balance
        };
        double lossPercent = baseValue > 0 ? floatingLoss / baseValue * 100 : 0;

        bool money = floatingLoss >= config.Hedge.HedgeTriggerLossMoney;
        bool percent = lossPercent >= config.Hedge.HedgeTriggerLossPercent;
        bool pips = stats.EquivalentProfitPips.HasValue && stats.EquivalentProfitPips.Value <= -config.Hedge.HedgeTriggerLossPips;
        bool lossGuard = floatingLoss >= config.MaxFloatingLossMoney * 0.7;

        bool triggered = config.Hedge.HedgeTriggerMode switch
        {
            HedgeTriggerMode.Money => money,
            HedgeTriggerMode.Percent => percent,
            HedgeTriggerMode.MoneyAndPercent => money && percent,
            HedgeTriggerMode.MoneyOrPercent => money || percent,
            _ => false
        };

        if (triggered)
        {
            return $"Loss hedge money={floatingLoss:F2}, percent={lossPercent:F2}%";
        }

        if (lossGuard)
        {
            return $"Loss hedge guard={floatingLoss:F2}";
        }

        return pips ? $"Loss hedge pips={stats.EquivalentProfitPips:F1}" : null;
    }
}
