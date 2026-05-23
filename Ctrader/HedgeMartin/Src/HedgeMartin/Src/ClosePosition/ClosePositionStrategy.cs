using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.ClosePosition;

public sealed class ClosePositionStrategy
{
    public bool Execute(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (stats.HasNoPositions)
        {
            return false;
        }

        bool targetMoney = stats.NetProfit >= config.Close.TargetProfitMoney;
        bool targetPips = stats.EquivalentProfitPips.HasValue && stats.EquivalentProfitPips.Value >= config.Close.TargetProfitPips;
        bool hardLoss = stats.NetProfit <= -config.MaxFloatingLossMoney;

        if (!targetMoney && !targetPips && !hardLoss)
        {
            return TryPairClose(robot, config, stats) || TryPartialClose(robot, config, stats, state);
        }

        if (hardLoss && TryPairClose(robot, config, stats))
        {
            return true;
        }

        state.OnClosing();
        foreach (var position in stats.Positions)
        {
            var result = robot.ClosePosition(position);
            if (!result.IsSuccessful)
            {
                robot.Print($"Close failed: {result.Error}");
            }
        }

        robot.Print($"Close all: profit={stats.NetProfit:F2}, pips={stats.EquivalentProfitPips:F1}, hardLoss={hardLoss}");
        return true;
    }

    private static bool TryPairClose(Robot robot, StrategyConfig config, PositionStatsModel stats)
    {
        var best = stats.BestProfitPosition;
        var worst = stats.WorstLossPosition;
        if (best == null || worst == null || best.Id == worst.Id || best.TradeType == worst.TradeType)
        {
            return false;
        }

        double pairProfit = best.NetProfit + worst.NetProfit;
        if (pairProfit < config.Close.MinPairCloseProfitMoney)
        {
            return false;
        }

        var closeBest = robot.ClosePosition(best);
        var closeWorst = robot.ClosePosition(worst);
        robot.Print($"Pair close: profit={pairProfit:F2}, best={closeBest.IsSuccessful}, worst={closeWorst.IsSuccessful}");
        return closeBest.IsSuccessful || closeWorst.IsSuccessful;
    }

    private static bool TryPartialClose(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (state.CurrentState is not StrategyPhase.HedgeActive and not StrategyPhase.Recovery && stats.OrderCount < config.MaxOrders)
        {
            return false;
        }

        var candidate = stats.Positions
            .Where(position => position.NetProfit >= config.Close.PartialCloseProfitMoney)
            .OrderBy(position => position.VolumeInUnits)
            .ThenByDescending(position => position.NetProfit)
            .FirstOrDefault();

        if (candidate == null)
        {
            return false;
        }

        var result = robot.ClosePosition(candidate);
        robot.Print($"Partial close: id={candidate.Id}, profit={candidate.NetProfit:F2}, success={result.IsSuccessful}");
        return result.IsSuccessful;
    }
}
