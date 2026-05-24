using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.Risk;

/// <summary>
/// 负责评估点差、保证金、日内亏损和浮亏等交易风险。
/// </summary>
public sealed class RiskManager
{
    /// <summary>
    /// 根据当前账户、配置、持仓和策略状态评估可执行动作。
    /// </summary>
    /// <param name="robot">提供账户、品种和服务器时间的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>当前风控允许状态。</returns>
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

    /// <summary>
    /// 判断当前状态是否满足对冲的基础风控条件。
    /// </summary>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果允许尝试对冲，则返回 true。</returns>
    private static bool BasicHedgeAllowed(StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        return !stats.HasNoPositions
               && stats.NetTradeType != null
               && stats.NetLots > 0
               && stats.OrderCount < config.MaxOrders
               && stats.TotalLots < config.MaxTotalLots + config.MaxHedgeLots
               && state.CurrentState is not StrategyPhase.HedgeActive and not StrategyPhase.Closing and not StrategyPhase.Stopped;
    }

    /// <summary>
    /// 判断账户保证金水平是否安全。
    /// </summary>
    /// <param name="robot">提供账户保证金信息的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <returns>如果保证金水平满足配置要求，则返回 true。</returns>
    private static bool IsMarginSafe(Robot robot, StrategyConfig config)
    {
        return robot.Account.Margin <= 0
               || robot.Account.MarginLevel == null
               || robot.Account.MarginLevel >= config.MinMarginLevel;
    }

    /// <summary>
    /// 判断服务器时间是否位于允许开新仓的时间窗口内。
    /// </summary>
    /// <param name="serverTime">cTrader 服务器时间。</param>
    /// <param name="startHour">允许开仓的起始小时。</param>
    /// <param name="endHour">允许开仓的结束小时。</param>
    /// <returns>如果服务器时间处于交易窗口内，则返回 true。</returns>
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
