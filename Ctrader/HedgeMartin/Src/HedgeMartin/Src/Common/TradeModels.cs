using cAlgo.API;

namespace HedgeMartin.Src.Common;

public enum Direction
{
    None,
    Bullish,
    Bearish
}

public enum StrategyPhase
{
    Idle,
    InitialPosition,
    Adding,
    HedgePending,
    HedgeActive,
    Recovery,
    Closing,
    Stopped
}

public enum AddKind
{
    Trend,
    Recovery
}

public sealed class EntrySignal
{
    public Direction Direction { get; init; }

    public string Reason { get; init; } = string.Empty;

    public int Score { get; init; }
}

public sealed class AddDecision
{
    public bool ShouldAdd { get; init; }

    public TradeType TradeType { get; init; }

    public AddKind Kind { get; init; }

    public double Lot { get; init; }

    public string Reason { get; init; } = string.Empty;
}

public sealed class HedgeDecision
{
    public bool ShouldHedge { get; init; }

    public TradeType TradeType { get; init; }

    public double Lot { get; init; }

    public string Reason { get; init; } = string.Empty;
}

public sealed class RiskState
{
    public bool CanOpen { get; init; }

    public bool CanAdd { get; init; }

    public bool CanHedge { get; init; }

    public bool ShouldStopTrading { get; init; }

    public string Reason { get; init; } = string.Empty;
}
