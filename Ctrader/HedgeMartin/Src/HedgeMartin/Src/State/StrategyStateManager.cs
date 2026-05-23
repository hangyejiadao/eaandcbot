using cAlgo.API;
using HedgeMartin.Src.Common;

namespace HedgeMartin.Src.State;

public sealed class StrategyStateManager
{
    public StrategyPhase CurrentState { get; private set; } = StrategyPhase.Idle;

    public double StartEquity { get; private set; }

    public int AddLayerCount { get; private set; }

    public double? LastAddPrice { get; private set; }

    public double? LastTrendAddPrice { get; private set; }

    public int LastTradeBarIndex { get; private set; } = -99999;

    public int LastHedgeBarIndex { get; private set; } = -99999;

    public int LastHedgeRequestBarIndex { get; private set; } = -99999;

    public double HedgeRequestedLots { get; private set; }

    public string HedgeTriggerReason { get; private set; } = string.Empty;

    public DateTime CurrentTradingDate { get; private set; }

    public double DayStartEquity { get; private set; }

    public void OnStart(double equity)
    {
        StartEquity = equity;
        DayStartEquity = equity;
        CurrentTradingDate = DateTime.MinValue;
    }

    public void UpdateDailyEquity(DateTime serverTime, double equity)
    {
        if (CurrentTradingDate == serverTime.Date)
        {
            return;
        }

        CurrentTradingDate = serverTime.Date;
        DayStartEquity = equity;
    }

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

    public void OnPositionOpened(Position position, int barIndex)
    {
        CurrentState = StrategyPhase.InitialPosition;
        LastTradeBarIndex = barIndex;
    }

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

    public void OnHedgeRequested(string reason, double requestedLots, int barIndex)
    {
        CurrentState = StrategyPhase.HedgePending;
        HedgeTriggerReason = reason;
        HedgeRequestedLots = requestedLots;
        LastHedgeRequestBarIndex = barIndex;
    }

    public void OnHedgeOpened(Position position, int barIndex)
    {
        CurrentState = StrategyPhase.HedgeActive;
        LastHedgeBarIndex = barIndex;
    }

    public void OnClosing()
    {
        CurrentState = StrategyPhase.Closing;
    }

    public double GetDailyProfit(DateTime serverDate, double currentEquity)
    {
        return CurrentTradingDate == serverDate ? currentEquity - DayStartEquity : 0;
    }

    public bool IsCooldownPassed(int currentBarIndex, int lastActionBarIndex, int cooldownBars)
    {
        return currentBarIndex - lastActionBarIndex >= cooldownBars;
    }

}
