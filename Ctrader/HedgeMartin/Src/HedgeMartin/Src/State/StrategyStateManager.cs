using cAlgo.API;
using HedgeMartin.Src.Common;

namespace HedgeMartin.Src.State;

/// <summary>
/// 管理对冲马丁策略的运行阶段、加仓层级和日内权益状态。
/// </summary>
public sealed class StrategyStateManager
{
    /// <summary>
    /// 当前策略运行阶段。
    /// </summary>
    public StrategyPhase CurrentState { get; private set; } = StrategyPhase.Idle;

    /// <summary>
    /// 策略启动时的账户权益。
    /// </summary>
    public double StartEquity { get; private set; }

    /// <summary>
    /// 已执行的加仓层数。
    /// </summary>
    public int AddLayerCount { get; private set; }

    /// <summary>
    /// 最近一次恢复加仓的成交价格。
    /// </summary>
    public double? LastAddPrice { get; private set; }

    /// <summary>
    /// 最近一次顺势加仓的成交价格。
    /// </summary>
    public double? LastTrendAddPrice { get; private set; }

    /// <summary>
    /// 最近一次开仓或加仓发生的 K 线索引。
    /// </summary>
    public int LastTradeBarIndex { get; private set; } = -99999;

    /// <summary>
    /// 最近一次对冲仓位开出的 K 线索引。
    /// </summary>
    public int LastHedgeBarIndex { get; private set; } = -99999;

    /// <summary>
    /// 最近一次触发对冲请求的 K 线索引。
    /// </summary>
    public int LastHedgeRequestBarIndex { get; private set; } = -99999;

    /// <summary>
    /// 最近一次请求的对冲手数。
    /// </summary>
    public double HedgeRequestedLots { get; private set; }

    /// <summary>
    /// 最近一次对冲触发原因。
    /// </summary>
    public string HedgeTriggerReason { get; private set; } = string.Empty;

    /// <summary>
    /// 当前记录日内权益的交易日期。
    /// </summary>
    public DateTime CurrentTradingDate { get; private set; }

    /// <summary>
    /// 当前交易日开始时的账户权益。
    /// </summary>
    public double DayStartEquity { get; private set; }

    /// <summary>
    /// 在机器人启动时初始化权益基准。
    /// </summary>
    /// <param name="equity">启动时账户权益。</param>
    public void OnStart(double equity)
    {
        StartEquity = equity;
        DayStartEquity = equity;
        CurrentTradingDate = DateTime.MinValue;
    }

    /// <summary>
    /// 根据服务器时间更新日内权益基准。
    /// </summary>
    /// <param name="serverTime">cTrader 服务器时间。</param>
    /// <param name="equity">当前账户权益。</param>
    public void UpdateDailyEquity(DateTime serverTime, double equity)
    {
        if (CurrentTradingDate == serverTime.Date)
        {
            return;
        }

        CurrentTradingDate = serverTime.Date;
        DayStartEquity = equity;
    }

    /// <summary>
    /// 根据是否仍有策略持仓同步策略阶段。
    /// </summary>
    /// <param name="hasPositions">当前是否存在策略持仓。</param>
    public void SyncWithPositions(bool hasPositions)
    {
        if (!hasPositions)
        {
            CurrentState = StrategyPhase.Idle;
            AddLayerCount = 0;
            LastAddPrice = null;
            LastTrendAddPrice = null;
            HedgeRequestedLots = 0;
            HedgeTriggerReason = string.Empty;
            return;
        }

        if (CurrentState == StrategyPhase.Idle)
        {
            CurrentState = StrategyPhase.InitialPosition;
        }
    }

    /// <summary>
    /// 记录初始持仓开出后的状态。
    /// </summary>
    /// <param name="position">新开出的初始持仓。</param>
    /// <param name="barIndex">开仓所在 K 线索引。</param>
    public void OnPositionOpened(Position position, int barIndex)
    {
        CurrentState = StrategyPhase.InitialPosition;
        LastTradeBarIndex = barIndex;
    }

    /// <summary>
    /// 记录加仓成交后的状态。
    /// </summary>
    /// <param name="position">新加仓持仓。</param>
    /// <param name="barIndex">加仓所在 K 线索引。</param>
    /// <param name="kind">加仓类型。</param>
    public void OnPositionAdded(Position position, int barIndex, AddKind kind)
    {
        CurrentState = StrategyPhase.Adding;
        AddLayerCount++;
        LastTradeBarIndex = barIndex;

        if (kind == AddKind.Trend)
        {
            LastTrendAddPrice = position.EntryPrice;
        }
        else
        {
            LastAddPrice = position.EntryPrice;
        }
    }

    /// <summary>
    /// 记录对冲请求状态。
    /// </summary>
    /// <param name="reason">对冲触发原因。</param>
    /// <param name="requestedLots">请求对冲的手数。</param>
    /// <param name="barIndex">触发请求的 K 线索引。</param>
    public void OnHedgeRequested(string reason, double requestedLots, int barIndex)
    {
        CurrentState = StrategyPhase.HedgePending;
        HedgeTriggerReason = reason;
        HedgeRequestedLots = requestedLots;
        LastHedgeRequestBarIndex = barIndex;
    }

    /// <summary>
    /// 记录对冲仓位开出后的状态。
    /// </summary>
    /// <param name="position">新开出的对冲持仓。</param>
    /// <param name="barIndex">对冲仓位开出所在 K 线索引。</param>
    public void OnHedgeOpened(Position position, int barIndex)
    {
        CurrentState = StrategyPhase.HedgeActive;
        LastHedgeBarIndex = barIndex;
    }

    /// <summary>
    /// 将策略状态切换为平仓阶段。
    /// </summary>
    public void OnClosing()
    {
        CurrentState = StrategyPhase.Closing;
    }

    /// <summary>
    /// 计算当前交易日内权益变化。
    /// </summary>
    /// <param name="serverDate">cTrader 服务器日期。</param>
    /// <param name="currentEquity">当前账户权益。</param>
    /// <returns>当前交易日权益变化金额。</returns>
    public double GetDailyProfit(DateTime serverDate, double currentEquity)
    {
        return CurrentTradingDate == serverDate ? currentEquity - DayStartEquity : 0;
    }

    /// <summary>
    /// 判断指定动作的 K 线冷却期是否已经结束。
    /// </summary>
    /// <param name="currentBarIndex">当前 K 线索引。</param>
    /// <param name="lastActionBarIndex">上次动作发生的 K 线索引。</param>
    /// <param name="cooldownBars">需要等待的 K 线数量。</param>
    /// <returns>如果冷却期已经结束，则返回 true。</returns>
    public bool IsCooldownPassed(int currentBarIndex, int lastActionBarIndex, int cooldownBars)
    {
        return currentBarIndex - lastActionBarIndex >= cooldownBars;
    }

}
