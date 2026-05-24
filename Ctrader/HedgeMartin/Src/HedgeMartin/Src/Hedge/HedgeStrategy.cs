using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.Hedge;

/// <summary>
/// 负责评估并执行亏损保护对冲。
/// </summary>
public sealed class HedgeStrategy
{
    /// <summary>
    /// 保护异步对冲请求状态，避免重复提交对冲单。
    /// </summary>
    private readonly object _hedgeOrderLock = new();

    /// <summary>
    /// 表示当前是否存在尚未回调完成的异步对冲请求。
    /// </summary>
    private bool _isHedgeOrderActive;

    /// <summary>
    /// 根据当前浮亏、净持仓和配置评估是否需要开对冲仓。
    /// </summary>
    /// <param name="robot">提供账户和行情信息的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>对冲决策。</returns>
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

    /// <summary>
    /// 按对冲决策异步提交单笔市价对冲下单。
    /// </summary>
    /// <param name="robot">执行下单操作的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="decision">对冲决策。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果对冲下单请求已提交，则返回 true。</returns>
    public bool Execute(Robot robot, StrategyConfig config, HedgeDecision decision, StrategyStateManager state)
    {
        if (!decision.ShouldHedge || decision.Lot <= 0)
        {
            return false;
        }

        if (IsHedgeOrderActive())
        {
            return true;
        }

        double volume = robot.Symbol.QuantityToVolumeInUnits(decision.Lot);
        volume = robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
        SetHedgeOrderActive(true);
        return AsyncTradeExecutor.ExecuteMarketOrderAsync(robot, decision.TradeType, robot.SymbolName, volume, config.Label, result =>
        {
            SetHedgeOrderActive(false);
            if (!result.IsSuccessful || result.Position == null)
            {
                robot.Print($"Hedge failed: {result.Error}");
                return;
            }

            state.OnHedgeOpened(result.Position, robot.Bars.Count - 2);
            robot.Print($"Hedge {decision.TradeType}: lot={decision.Lot}, reason={decision.Reason}");
        });
    }

    /// <summary>
    /// 判断是否已有异步对冲请求正在等待回调。
    /// </summary>
    /// <returns>如果已有对冲请求正在执行，则返回 true。</returns>
    private bool IsHedgeOrderActive()
    {
        lock (_hedgeOrderLock)
        {
            return _isHedgeOrderActive;
        }
    }

    /// <summary>
    /// 设置异步对冲请求的执行状态。
    /// </summary>
    /// <param name="isActive">是否存在正在等待回调的对冲请求。</param>
    private void SetHedgeOrderActive(bool isActive)
    {
        lock (_hedgeOrderLock)
        {
            _isHedgeOrderActive = isActive;
        }
    }

    /// <summary>
    /// 计算当前亏损状态触发对冲的原因。
    /// </summary>
    /// <param name="robot">提供账户权益和余额的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>对冲触发原因；未触发时返回 null。</returns>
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
