using cAlgo.API;
using System.ComponentModel;

namespace HedgeMartin.Config;

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class StrategyConfig
{
    [Category("General")]
    [Description("Order label used to identify strategy positions.")]
    public string Label { get; set; } = "HedgeMartin";

    [Category("General")]
    [Description("Initial entry lot size.")]
    public double BaseLot { get; set; } = 0.01;

    [Category("Risk")]
    [Description("Maximum total lots allowed for all strategy positions.")]
    public double MaxTotalLots { get; set; } = 0.20;

    [Category("Risk")]
    [Description("Lot capacity reserved for hedge orders.")]
    public double ReserveLotsForHedge { get; set; } = 0.10;

    [Category("Risk")]
    [Description("Maximum lots allowed for normal entry and add positions.")]
    public double MaxTradingLots { get; set; } = 0.10;

    [Category("Risk")]
    [Description("Maximum hedge lots allowed.")]
    public double MaxHedgeLots { get; set; } = 0.20;

    [Category("Risk")]
    [Description("Maximum strategy order count.")]
    public int MaxOrders { get; set; } = 12;

    [Category("Risk")]
    [Description("Maximum spread in pips.")]
    public double MaxSpreadPips { get; set; } = 35;

    [Category("Risk")]
    [Description("Hard floating loss limit in account currency.")]
    public double MaxFloatingLossMoney { get; set; } = 150;

    [Category("Risk")]
    [Description("Daily equity loss limit in account currency.")]
    public double DailyLossLimit { get; set; } = 200;

    [Category("Risk")]
    [Description("Minimum margin level percentage.")]
    public double MinMarginLevel { get; set; } = 300;

    [Category("Session")]
    [Description("Server hour when new entries are allowed to start.")]
    public int TradeStartHour { get; set; } = 1;

    [Category("Session")]
    [Description("Server hour when new entries stop.")]
    public int TradeEndHour { get; set; } = 23;

    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public EntryConfig Entry { get; set; } = new();

    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public AddPositionConfig AddPosition { get; set; } = new();

    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public HedgeConfig Hedge { get; set; } = new();

    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public CloseConfig Close { get; set; } = new();

    public void Normalize()
    {
        Label = string.IsNullOrWhiteSpace(Label) ? "HedgeMartin" : Label.Trim();
        BaseLot = Math.Max(0.01, BaseLot);
        MaxTotalLots = Math.Max(BaseLot, MaxTotalLots);
        ReserveLotsForHedge = Math.Clamp(ReserveLotsForHedge, 0, MaxTotalLots);
        double maxNormalLots = Math.Max(BaseLot, MaxTotalLots - ReserveLotsForHedge);
        MaxTradingLots = Math.Clamp(MaxTradingLots, BaseLot, maxNormalLots);
        MaxHedgeLots = Math.Max(0, MaxHedgeLots);
        MaxOrders = Math.Max(1, MaxOrders);
        MaxSpreadPips = Math.Max(0, MaxSpreadPips);
        MaxFloatingLossMoney = Math.Max(0, MaxFloatingLossMoney);
        DailyLossLimit = Math.Max(0, DailyLossLimit);
        MinMarginLevel = Math.Max(0, MinMarginLevel);
        TradeStartHour = Math.Clamp(TradeStartHour, 0, 23);
        TradeEndHour = Math.Clamp(TradeEndHour, 0, 23);

        AddPosition.Normalize(BaseLot, MaxTradingLots);
        Hedge.Normalize();
        Close.Normalize();
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class EntryConfig
{
    public EntryMode EntryMode { get; set; } = EntryMode.MacdCross;

    public SignalConfirmMode SignalConfirmMode { get; set; } = SignalConfirmMode.AnyOne;

    public bool EnableTimeFrameResonance { get; set; } = true;

    public bool EnableVolumeFilter { get; set; } = true;

    public TimeFrame SignalTimeFrame { get; set; } = TimeFrame.Minute5;

    public TimeFrame MiddleTimeFrame { get; set; } = TimeFrame.Minute15;

    public TimeFrame TrendTimeFrame { get; set; } = TimeFrame.Hour;

    public ResonanceMode ResonanceMode { get; set; } = ResonanceMode.TwoOfThree;

    public int MinResonanceScore { get; set; } = 2;

    public int ShortCycle { get; set; } = 12;

    public int LongCycle { get; set; } = 26;

    public int SignalPeriods { get; set; } = 9;

    public int FastPeriod { get; set; } = 10;

    public int MediumPeriod { get; set; } = 20;

    public int SlowPeriod { get; set; } = 50;

    public int AtrPeriod { get; set; } = 14;

    public int RsiPeriod { get; set; } = 14;

    public int BollingerPeriod { get; set; } = 20;

    public double BollingerDeviation { get; set; } = 2;

    public int BreakoutLookbackBars { get; set; } = 20;

    public int PullbackLookbackBars { get; set; } = 10;

    public int VolumePeriod { get; set; } = 20;

    public double VolumeSpikeMultiplier { get; set; } = 1.5;

    public double VolumeDryUpMultiplier { get; set; } = 0.7;

    public bool RequireVolumeOnBreakout { get; set; } = true;

    public bool RequireVolumeOnReversal { get; set; }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class AddPositionConfig
{
    public AddLotMode AddLotMode { get; set; } = AddLotMode.FixedMultiplier;

    public double FixedAddLot { get; set; } = 0.01;

    public double LotMultiplier { get; set; } = 1.2;

    public int MaxAddLayers { get; set; } = 6;

    public double AddStepPips { get; set; } = 150;

    public double TrendAddStepPips { get; set; } = 250;

    public int CooldownBars { get; set; } = 1;

    public string CustomRecoveryLayerLots { get; set; } = "0.01,0.02,0.03,0.05";

    public string CustomTrendLayerLots { get; set; } = "0.01,0.01,0.01,0.01";

    public bool UseCustomStepPips { get; set; }

    public string CustomRecoveryLayerStepsPips { get; set; } = "150,200,250,300";

    public string CustomTrendLayerStepsPips { get; set; } = "250,300,350,500";

    public double MaxSingleAddLot { get; set; } = 0.05;

    public bool EnableAddTimeFrameResonance { get; set; } = true;

    public TimeFrame AddSignalTimeFrame { get; set; } = TimeFrame.Minute5;

    public TimeFrame AddMiddleTimeFrame { get; set; } = TimeFrame.Minute15;

    public TimeFrame AddTrendTimeFrame { get; set; } = TimeFrame.Hour;

    public AddResonanceMode TrendAddResonanceMode { get; set; } = AddResonanceMode.All;

    public RecoveryAddResonanceMode RecoveryAddResonanceMode { get; set; } = RecoveryAddResonanceMode.TrendNotOpposite;

    public int MinAddResonanceScore { get; set; } = 2;

    public bool EnableAddVolumeFilter { get; set; } = true;

    public int AddVolumePeriod { get; set; } = 20;

    public double AddVolumeSpikeMultiplier { get; set; } = 1.5;

    public double AddVolumeDryUpMultiplier { get; set; } = 0.7;

    public bool RequireVolumeForTrendAdd { get; set; } = true;

    public bool BlockRecoveryAddOnHighOppositeVolume { get; set; } = true;

    public void Normalize(double baseLot, double maxTradingLots)
    {
        FixedAddLot = Math.Max(0.01, FixedAddLot);
        LotMultiplier = Math.Clamp(LotMultiplier, 1.0, 3.0);
        MaxAddLayers = Math.Max(0, MaxAddLayers);
        AddStepPips = Math.Max(1, AddStepPips);
        TrendAddStepPips = Math.Max(1, TrendAddStepPips);
        CooldownBars = Math.Max(0, CooldownBars);
        MaxSingleAddLot = Math.Clamp(MaxSingleAddLot, 0.01, Math.Max(baseLot, maxTradingLots));
        AddVolumePeriod = Math.Max(1, AddVolumePeriod);
        AddVolumeSpikeMultiplier = Math.Max(0, AddVolumeSpikeMultiplier);
        AddVolumeDryUpMultiplier = Math.Max(0, AddVolumeDryUpMultiplier);
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HedgeConfig
{
    public bool EnableLossHedge { get; set; } = true;

    public double HedgeTriggerLossPips { get; set; } = 500;

    public double HedgeTriggerLossMoney { get; set; } = 100;

    public double HedgeTriggerLossPercent { get; set; } = 5;

    public HedgeTriggerMode HedgeTriggerMode { get; set; } = HedgeTriggerMode.MoneyOrPercent;

    public HedgeLossPercentBase HedgeLossPercentBase { get; set; } = HedgeLossPercentBase.Balance;

    public bool UseFullLockHedge { get; set; } = true;

    public double HedgeLockRatio { get; set; } = 1.0;

    public double PartialHedgeRatio { get; set; } = 0.6;

    public int HedgeCooldownBars { get; set; } = 3;

    public double MinHedgeProfitMoney { get; set; } = 5;

    public void Normalize()
    {
        HedgeTriggerLossPips = Math.Max(0, HedgeTriggerLossPips);
        HedgeTriggerLossMoney = Math.Max(0, HedgeTriggerLossMoney);
        HedgeTriggerLossPercent = Math.Max(0, HedgeTriggerLossPercent);
        HedgeLockRatio = Math.Max(0, HedgeLockRatio);
        PartialHedgeRatio = Math.Max(0, PartialHedgeRatio);
        HedgeCooldownBars = Math.Max(0, HedgeCooldownBars);
        MinHedgeProfitMoney = Math.Max(0, MinHedgeProfitMoney);
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class CloseConfig
{
    public double TargetProfitMoney { get; set; } = 20;

    public double TargetProfitPips { get; set; } = 300;

    public double PartialCloseProfitMoney { get; set; } = 5;

    public double MinPairCloseProfitMoney { get; set; } = 1;

    public void Normalize()
    {
        TargetProfitMoney = Math.Max(0, TargetProfitMoney);
        TargetProfitPips = Math.Max(0, TargetProfitPips);
        PartialCloseProfitMoney = Math.Max(0, PartialCloseProfitMoney);
        MinPairCloseProfitMoney = Math.Max(0, MinPairCloseProfitMoney);
    }
}

public enum EntryMode
{
    MacdCross,
    MacdZeroFilter,
    MacdHistogramFlip,
    MovingAverageCross,
    MovingAverageAlignment,
    RsiReversal,
    BollingerReversal,
    DonchianBreakout,
    PreviousHighLowBreakout,
    AsiaRangeBreakout,
    TimeFrameResonance,
    HigherTimeFrameTrendFilter,
    VolumeBreakout,
    VolumePullbackContinuation,
    VolumeEngulfing,
    VolumePinBar,
    PinBarReversal,
    EngulfingReversal,
    HaramiBreakout,
    InsideBarBreakout,
    FakeBreakPinBar,
    DojiConfirmation,
    GoldLondonMomentum,
    GoldNewYorkMomentum,
    HigherTimeFrameTrendPullback
}

public enum SignalConfirmMode
{
    AnyOne,
    All,
    Score
}

public enum ResonanceMode
{
    All,
    TwoOfThree,
    TrendOnly,
    Score
}

public enum AddLotMode
{
    CustomLayers,
    FixedMultiplier,
    FixedLot
}

public enum AddResonanceMode
{
    All,
    TwoOfThree,
    TrendOnly,
    Score
}

public enum RecoveryAddResonanceMode
{
    TrendNotOpposite,
    TwoOfThree,
    Score,
    Disabled
}

public enum HedgeTriggerMode
{
    Money,
    Percent,
    MoneyOrPercent,
    MoneyAndPercent
}

public enum HedgeLossPercentBase
{
    Balance,
    Equity,
    StartEquity
}
