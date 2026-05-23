using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.Risk;

public sealed class RiskManager
{
    public RiskState Evaluate(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        double spreadPips = (robot.Symbol.Ask - robot.Symbol.Bid) / robot.Symbol.PipSize;
        bool spreadOk = spreadPips <= config.MaxSpreadPips;
        bool marginOk = IsMarginSafe(robot, config);
        bool timeOk = IsInTradeWindow(robot.Server.Time, config.TradeStartHour, config.TradeEndHour);
        double dailyProfit = state.GetDailyProfit(robot.Server.Time.Date, robot.Account.Equity);
        bool dailyLossOk = dailyProfit > -config.DailyLossLimit;

        if (spreadPips > config.MaxSpreadPips)
        {
            return new RiskState
            {
                CanHedge = BasicHedgeAllowed(config, stats, state),
                Reason = $"Spread too high: {spreadPips:F1}"
            };
        }

        if (!marginOk)
        {
            return new RiskState
            {
                ShouldStopTrading = true,
                CanHedge = BasicHedgeAllowed(config, stats, state),
                Reason = $"Margin level unsafe: {robot.Account.MarginLevel:F1}"
            };
        }

        if (!dailyLossOk)
        {
            return new RiskState
            {
                ShouldStopTrading = true,
                CanHedge = BasicHedgeAllowed(config, stats, state),
                Reason = $"Daily loss limit reached: {dailyProfit:F2}"
            };
        }

        if (stats.NetProfit <= -config.MaxFloatingLossMoney)
        {
            return new RiskState
            {
                ShouldStopTrading = true,
                CanHedge = BasicHedgeAllowed(config, stats, state),
                Reason = $"Max floating loss reached: {stats.NetProfit:F2}"
            };
        }

        bool canOpen = stats.HasNoPositions && state.CurrentState == StrategyPhase.Idle && timeOk;
        bool canAdd = !stats.HasNoPositions
                      && stats.OrderCount < config.MaxOrders
                      && stats.TotalLots < config.MaxTradingLots
                      && stats.NetProfit > -config.MaxFloatingLossMoney * 0.8
                      && state.CurrentState is not StrategyPhase.HedgeActive and not StrategyPhase.HedgePending and not StrategyPhase.Closing;
        bool canHedge = BasicHedgeAllowed(config, stats, state);

        return new RiskState
        {
            CanOpen = canOpen,
            CanAdd = canAdd,
            CanHedge = canHedge,
            Reason = timeOk ? "OK" : "Outside trade window"
        };
    }

    private static bool BasicHedgeAllowed(StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        return !stats.HasNoPositions
               && stats.NetTradeType != null
               && stats.NetLots > 0
               && stats.OrderCount < config.MaxOrders
               && stats.TotalLots < config.MaxTotalLots + config.MaxHedgeLots
               && state.CurrentState is not StrategyPhase.HedgeActive and not StrategyPhase.Closing and not StrategyPhase.Stopped;
    }

    private static bool IsMarginSafe(Robot robot, StrategyConfig config)
    {
        return robot.Account.Margin <= 0
               || robot.Account.MarginLevel == null
               || robot.Account.MarginLevel >= config.MinMarginLevel;
    }

    private static bool IsInTradeWindow(DateTime serverTime, int startHour, int endHour)
    {
        startHour = Math.Clamp(startHour, 0, 23);
        endHour = Math.Clamp(endHour, 0, 23);
        int hour = serverTime.Hour;

        return startHour <= endHour
            ? hour >= startHour && hour < endHour
            : hour >= startHour || hour < endHour;
    }
}
