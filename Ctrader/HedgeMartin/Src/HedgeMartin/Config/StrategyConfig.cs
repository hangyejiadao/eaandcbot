using cAlgo.API;
using System.ComponentModel;

namespace HedgeMartin.Config;

/// <summary>
/// 表示对冲马丁策略的完整运行配置。
/// </summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class StrategyConfig
{
    /// <summary>
    /// 用于识别本策略持仓的订单标签。
    /// </summary>
    [Category("General")]
    [Description("Order label used to identify strategy positions.")]
    public string Label { get; set; } = "HedgeMartin";

    /// <summary>
    /// 初始入场手数。
    /// </summary>
    [Category("General")]
    [Description("Initial entry lot size.")]
    public double BaseLot { get; set; } = 0.01;

    /// <summary>
    /// 策略允许使用的最大总手数。
    /// </summary>
    [Category("Risk")]
    [Description("Maximum total lots allowed for all strategy positions.")]
    public double MaxTotalLots { get; set; } = 0.20;

    /// <summary>
    /// 为对冲订单预留的手数容量。
    /// </summary>
    [Category("Risk")]
    [Description("Lot capacity reserved for hedge orders.")]
    public double ReserveLotsForHedge { get; set; } = 0.10;

    /// <summary>
    /// 普通入场和加仓允许使用的最大手数。
    /// </summary>
    [Category("Risk")]
    [Description("Maximum lots allowed for normal entry and add positions.")]
    public double MaxTradingLots { get; set; } = 0.10;

    /// <summary>
    /// 对冲订单允许使用的最大手数。
    /// </summary>
    [Category("Risk")]
    [Description("Maximum hedge lots allowed.")]
    public double MaxHedgeLots { get; set; } = 0.20;

    /// <summary>
    /// 策略允许持有的最大订单数量。
    /// </summary>
    [Category("Risk")]
    [Description("Maximum strategy order count.")]
    public int MaxOrders { get; set; } = 12;

    /// <summary>
    /// 允许交易的最大点差，单位为点。
    /// </summary>
    [Category("Risk")]
    [Description("Maximum spread in pips.")]
    public double MaxSpreadPips { get; set; } = 35;

    /// <summary>
    /// 硬性浮亏限制，单位为账户货币。
    /// </summary>
    [Category("Risk")]
    [Description("Hard floating loss limit in account currency.")]
    public double MaxFloatingLossMoney { get; set; } = 150;

    /// <summary>
    /// 单日权益亏损限制，单位为账户货币。
    /// </summary>
    [Category("Risk")]
    [Description("Daily equity loss limit in account currency.")]
    public double DailyLossLimit { get; set; } = 200;

    /// <summary>
    /// 允许继续交易的最低保证金比例。
    /// </summary>
    [Category("Risk")]
    [Description("Minimum margin level percentage.")]
    public double MinMarginLevel { get; set; } = 300;

    /// <summary>
    /// 允许开新仓的服务器起始小时。
    /// </summary>
    [Category("Session")]
    [Description("Server hour when new entries are allowed to start.")]
    public int TradeStartHour { get; set; } = 1;

    /// <summary>
    /// 停止开新仓的服务器结束小时。
    /// </summary>
    [Category("Session")]
    [Description("Server hour when new entries stop.")]
    public int TradeEndHour { get; set; } = 23;

    /// <summary>
    /// 初始入场模块配置。
    /// </summary>
    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public EntryConfig Entry { get; set; } = new();

    /// <summary>
    /// 加仓模块配置。
    /// </summary>
    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public AddPositionConfig AddPosition { get; set; } = new();

    /// <summary>
    /// 对冲模块配置。
    /// </summary>
    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public HedgeConfig Hedge { get; set; } = new();

    /// <summary>
    /// 平仓模块配置。
    /// </summary>
    [Category("Modules")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public CloseConfig Close { get; set; } = new();

    /// <summary>
    /// 规范化配置数值，保证风险、手数和时间参数处于有效范围。
    /// </summary>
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

        Entry.Normalize();
        AddPosition.Normalize(BaseLot, MaxTradingLots);
        Hedge.Normalize();
        Close.Normalize();
    }
}

/// <summary>
/// 表示初始入场信号的参数配置。
/// </summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class EntryConfig
{
    /// <summary>
    /// 初始入场使用的信号模式。
    /// </summary>
    public EntryMode EntryMode { get; set; } = EntryMode.MacdCross;

    /// <summary>
    /// 多信号确认模式。
    /// </summary>
    public SignalConfirmMode SignalConfirmMode { get; set; } = SignalConfirmMode.AnyOne;

    /// <summary>
    /// 组合确认时启用的入场模式名称，多个模式用逗号分隔；留空时只使用 EntryMode。
    /// </summary>
    public string EnabledEntryModes { get; set; } = string.Empty;

    /// <summary>
    /// 多信号评分确认时需要达到的最低方向分数。
    /// </summary>
    public int MinSignalScore { get; set; } = 2;

    /// <summary>
    /// 是否启用入场多周期共振过滤。
    /// </summary>
    public bool EnableTimeFrameResonance { get; set; } = true;

    /// <summary>
    /// 是否启用入场成交量过滤。
    /// </summary>
    public bool EnableVolumeFilter { get; set; } = true;

    /// <summary>
    /// 入场信号周期。
    /// </summary>
    public TimeFrame SignalTimeFrame { get; set; } = TimeFrame.Minute5;

    /// <summary>
    /// 入场中间确认周期。
    /// </summary>
    public TimeFrame MiddleTimeFrame { get; set; } = TimeFrame.Minute15;

    /// <summary>
    /// 入场趋势过滤周期。
    /// </summary>
    public TimeFrame TrendTimeFrame { get; set; } = TimeFrame.Hour;

    /// <summary>
    /// 入场多周期共振模式。
    /// </summary>
    public ResonanceMode ResonanceMode { get; set; } = ResonanceMode.TwoOfThree;

    /// <summary>
    /// 评分共振模式下的最低入场分数。
    /// </summary>
    public int MinResonanceScore { get; set; } = 2;

    /// <summary>
    /// MACD 短周期。
    /// </summary>
    public int ShortCycle { get; set; } = 12;

    /// <summary>
    /// MACD 长周期。
    /// </summary>
    public int LongCycle { get; set; } = 26;

    /// <summary>
    /// MACD 信号线周期。
    /// </summary>
    public int SignalPeriods { get; set; } = 9;

    /// <summary>
    /// 快速均线周期。
    /// </summary>
    public int FastPeriod { get; set; } = 10;

    /// <summary>
    /// 中速均线周期。
    /// </summary>
    public int MediumPeriod { get; set; } = 20;

    /// <summary>
    /// 慢速均线周期。
    /// </summary>
    public int SlowPeriod { get; set; } = 50;

    /// <summary>
    /// ATR 指标周期。
    /// </summary>
    public int AtrPeriod { get; set; } = 14;

    /// <summary>
    /// RSI 指标周期。
    /// </summary>
    public int RsiPeriod { get; set; } = 14;

    /// <summary>
    /// 布林带周期。
    /// </summary>
    public int BollingerPeriod { get; set; } = 20;

    /// <summary>
    /// 布林带标准差倍数。
    /// </summary>
    public double BollingerDeviation { get; set; } = 2;

    /// <summary>
    /// 前高前低突破的回看 K 线数量。
    /// </summary>
    public int BreakoutLookbackBars { get; set; } = 20;

    /// <summary>
    /// 回调延续模式的回看 K 线数量。
    /// </summary>
    public int PullbackLookbackBars { get; set; } = 10;

    /// <summary>
    /// 成交量均值计算周期。
    /// </summary>
    public int VolumePeriod { get; set; } = 20;

    /// <summary>
    /// 放量判断阈值倍数。
    /// </summary>
    public double VolumeSpikeMultiplier { get; set; } = 1.5;

    /// <summary>
    /// 缩量判断阈值倍数。
    /// </summary>
    public double VolumeDryUpMultiplier { get; set; } = 0.7;

    /// <summary>
    /// 突破模式是否要求成交量确认。
    /// </summary>
    public bool RequireVolumeOnBreakout { get; set; } = true;

    /// <summary>
    /// 反转模式是否要求成交量确认。
    /// </summary>
    public bool RequireVolumeOnReversal { get; set; }

    /// <summary>
    /// 普通 K 线实体占整根 K 线波幅的最小比例。
    /// </summary>
    public double MinBodyToRangeRatio { get; set; } = 0.35;

    /// <summary>
    /// 孕线、Inside Bar 和十字星允许的最大实体比例。
    /// </summary>
    public double MaxSmallBodyToRangeRatio { get; set; } = 0.30;

    /// <summary>
    /// Pin Bar 主影线相对实体的最小倍数。
    /// </summary>
    public double PinBarWickRatio { get; set; } = 2.0;

    /// <summary>
    /// Pin Bar 收盘价靠近高点或低点的最大区间比例。
    /// </summary>
    public double PinBarClosePercent { get; set; } = 0.30;

    /// <summary>
    /// 吞没形态是否只比较实体而不要求吞没上下影线。
    /// </summary>
    public bool EngulfBodyOnly { get; set; } = true;

    /// <summary>
    /// 裸 K 反转形态前是否要求存在一段反向趋势。
    /// </summary>
    public bool RequireTrendBeforePattern { get; set; } = true;

    /// <summary>
    /// 裸 K 形态判断前置趋势和关键位的回看 K 线数量。
    /// </summary>
    public int PatternLookbackBars { get; set; } = 5;

    /// <summary>
    /// 支撑阻力附近判定允许的价格误差，单位为点。
    /// </summary>
    public double KeyLevelTolerancePips { get; set; } = 50;

    /// <summary>
    /// 规范化入场配置数值，保证指标周期、评分阈值和形态参数处于有效范围。
    /// </summary>
    public void Normalize()
    {
        MinSignalScore = Math.Max(1, MinSignalScore);
        MinResonanceScore = Math.Max(1, MinResonanceScore);
        ShortCycle = Math.Max(1, ShortCycle);
        LongCycle = Math.Max(ShortCycle + 1, LongCycle);
        SignalPeriods = Math.Max(1, SignalPeriods);
        FastPeriod = Math.Max(1, FastPeriod);
        MediumPeriod = Math.Max(FastPeriod + 1, MediumPeriod);
        SlowPeriod = Math.Max(MediumPeriod + 1, SlowPeriod);
        AtrPeriod = Math.Max(1, AtrPeriod);
        RsiPeriod = Math.Max(1, RsiPeriod);
        BollingerPeriod = Math.Max(2, BollingerPeriod);
        BollingerDeviation = Math.Max(0.1, BollingerDeviation);
        BreakoutLookbackBars = Math.Max(2, BreakoutLookbackBars);
        PullbackLookbackBars = Math.Max(2, PullbackLookbackBars);
        VolumePeriod = Math.Max(1, VolumePeriod);
        VolumeSpikeMultiplier = Math.Max(0, VolumeSpikeMultiplier);
        VolumeDryUpMultiplier = Math.Max(0, VolumeDryUpMultiplier);
        MinBodyToRangeRatio = Math.Clamp(MinBodyToRangeRatio, 0.01, 1);
        MaxSmallBodyToRangeRatio = Math.Clamp(MaxSmallBodyToRangeRatio, 0.01, 1);
        PinBarWickRatio = Math.Max(0.1, PinBarWickRatio);
        PinBarClosePercent = Math.Clamp(PinBarClosePercent, 0.01, 0.5);
        PatternLookbackBars = Math.Max(2, PatternLookbackBars);
        KeyLevelTolerancePips = Math.Max(0, KeyLevelTolerancePips);
    }
}

/// <summary>
/// 表示加仓模块的参数配置。
/// </summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class AddPositionConfig
{
    /// <summary>
    /// 加仓手数计算模式。
    /// </summary>
    public AddLotMode AddLotMode { get; set; } = AddLotMode.FixedMultiplier;

    /// <summary>
    /// 固定加仓模式下的单次加仓手数。
    /// </summary>
    public double FixedAddLot { get; set; } = 0.01;

    /// <summary>
    /// 倍数加仓模式下的手数倍率。
    /// </summary>
    public double LotMultiplier { get; set; } = 1.2;

    /// <summary>
    /// 最大加仓层数。
    /// </summary>
    public int MaxAddLayers { get; set; } = 6;

    /// <summary>
    /// 恢复加仓的默认价格间距，单位为点。
    /// </summary>
    public double AddStepPips { get; set; } = 150;

    /// <summary>
    /// 顺势加仓的默认价格间距，单位为点。
    /// </summary>
    public double TrendAddStepPips { get; set; } = 250;

    /// <summary>
    /// 两次加仓之间需要等待的 K 线数量。
    /// </summary>
    public int CooldownBars { get; set; } = 1;

    /// <summary>
    /// 恢复加仓自定义分层手数字符串。
    /// </summary>
    public string CustomRecoveryLayerLots { get; set; } = "0.01,0.02,0.03,0.05";

    /// <summary>
    /// 顺势加仓自定义分层手数字符串。
    /// </summary>
    public string CustomTrendLayerLots { get; set; } = "0.01,0.01,0.01,0.01";

    /// <summary>
    /// 是否启用自定义分层加仓间距。
    /// </summary>
    public bool UseCustomStepPips { get; set; }

    /// <summary>
    /// 恢复加仓自定义分层间距字符串，单位为点。
    /// </summary>
    public string CustomRecoveryLayerStepsPips { get; set; } = "150,200,250,300";

    /// <summary>
    /// 顺势加仓自定义分层间距字符串，单位为点。
    /// </summary>
    public string CustomTrendLayerStepsPips { get; set; } = "250,300,350,500";

    /// <summary>
    /// 单次加仓允许使用的最大手数。
    /// </summary>
    public double MaxSingleAddLot { get; set; } = 0.05;

    /// <summary>
    /// 是否启用加仓多周期共振过滤。
    /// </summary>
    public bool EnableAddTimeFrameResonance { get; set; } = true;

    /// <summary>
    /// 加仓信号周期。
    /// </summary>
    public TimeFrame AddSignalTimeFrame { get; set; } = TimeFrame.Minute5;

    /// <summary>
    /// 加仓中间确认周期。
    /// </summary>
    public TimeFrame AddMiddleTimeFrame { get; set; } = TimeFrame.Minute15;

    /// <summary>
    /// 加仓趋势过滤周期。
    /// </summary>
    public TimeFrame AddTrendTimeFrame { get; set; } = TimeFrame.Hour;

    /// <summary>
    /// 顺势加仓共振模式。
    /// </summary>
    public AddResonanceMode TrendAddResonanceMode { get; set; } = AddResonanceMode.All;

    /// <summary>
    /// 恢复加仓共振模式。
    /// </summary>
    public RecoveryAddResonanceMode RecoveryAddResonanceMode { get; set; } = RecoveryAddResonanceMode.TrendNotOpposite;

    /// <summary>
    /// 加仓评分共振模式下的最低分数。
    /// </summary>
    public int MinAddResonanceScore { get; set; } = 2;

    /// <summary>
    /// 是否启用加仓成交量过滤。
    /// </summary>
    public bool EnableAddVolumeFilter { get; set; } = true;

    /// <summary>
    /// 加仓成交量均值计算周期。
    /// </summary>
    public int AddVolumePeriod { get; set; } = 20;

    /// <summary>
    /// 加仓放量判断阈值倍数。
    /// </summary>
    public double AddVolumeSpikeMultiplier { get; set; } = 1.5;

    /// <summary>
    /// 加仓缩量判断阈值倍数。
    /// </summary>
    public double AddVolumeDryUpMultiplier { get; set; } = 0.7;

    /// <summary>
    /// 顺势加仓是否要求成交量确认。
    /// </summary>
    public bool RequireVolumeForTrendAdd { get; set; } = true;

    /// <summary>
    /// 恢复加仓时是否因对向高成交量而阻止加仓。
    /// </summary>
    public bool BlockRecoveryAddOnHighOppositeVolume { get; set; } = true;

    /// <summary>
    /// 规范化加仓配置数值。
    /// </summary>
    /// <param name="baseLot">策略初始手数。</param>
    /// <param name="maxTradingLots">普通交易允许使用的最大手数。</param>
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

/// <summary>
/// 表示亏损对冲模块的参数配置。
/// </summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class HedgeConfig
{
    /// <summary>
    /// 是否启用亏损对冲。
    /// </summary>
    public bool EnableLossHedge { get; set; } = true;

    /// <summary>
    /// 触发对冲的亏损点数。
    /// </summary>
    public double HedgeTriggerLossPips { get; set; } = 500;

    /// <summary>
    /// 触发对冲的亏损金额。
    /// </summary>
    public double HedgeTriggerLossMoney { get; set; } = 100;

    /// <summary>
    /// 触发对冲的亏损百分比。
    /// </summary>
    public double HedgeTriggerLossPercent { get; set; } = 5;

    /// <summary>
    /// 对冲触发条件组合模式。
    /// </summary>
    public HedgeTriggerMode HedgeTriggerMode { get; set; } = HedgeTriggerMode.MoneyOrPercent;

    /// <summary>
    /// 亏损百分比计算使用的账户基准。
    /// </summary>
    public HedgeLossPercentBase HedgeLossPercentBase { get; set; } = HedgeLossPercentBase.Balance;

    /// <summary>
    /// 是否使用全锁对冲。
    /// </summary>
    public bool UseFullLockHedge { get; set; } = true;

    /// <summary>
    /// 全锁对冲时相对净持仓的锁仓比例。
    /// </summary>
    public double HedgeLockRatio { get; set; } = 1.0;

    /// <summary>
    /// 非全锁对冲时相对净持仓的部分对冲比例。
    /// </summary>
    public double PartialHedgeRatio { get; set; } = 0.6;

    /// <summary>
    /// 两次对冲之间需要等待的 K 线数量。
    /// </summary>
    public int HedgeCooldownBars { get; set; } = 3;

    /// <summary>
    /// 对冲仓位允许平掉的最低盈利金额。
    /// </summary>
    public double MinHedgeProfitMoney { get; set; } = 5;

    /// <summary>
    /// 规范化对冲配置数值。
    /// </summary>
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

/// <summary>
/// 表示平仓模块的参数配置。
/// </summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class CloseConfig
{
    /// <summary>
    /// 触发全部平仓的目标盈利金额。
    /// </summary>
    public double TargetProfitMoney { get; set; } = 20;

    /// <summary>
    /// 触发全部平仓的目标盈利点数。
    /// </summary>
    public double TargetProfitPips { get; set; } = 300;

    /// <summary>
    /// 触发单个持仓部分策略平仓的最低盈利金额。
    /// </summary>
    public double PartialCloseProfitMoney { get; set; } = 5;

    /// <summary>
    /// 触发盈利和亏损持仓配对平仓的最低组合盈利金额。
    /// </summary>
    public double MinPairCloseProfitMoney { get; set; } = 1;

    /// <summary>
    /// 规范化平仓配置数值。
    /// </summary>
    public void Normalize()
    {
        TargetProfitMoney = Math.Max(0, TargetProfitMoney);
        TargetProfitPips = Math.Max(0, TargetProfitPips);
        PartialCloseProfitMoney = Math.Max(0, PartialCloseProfitMoney);
        MinPairCloseProfitMoney = Math.Max(0, MinPairCloseProfitMoney);
    }
}

/// <summary>
/// 表示初始入场信号模式。
/// </summary>
public enum EntryMode
{
    /// <summary>
    /// MACD 金叉或死叉入场。
    /// </summary>
    MacdCross,

    /// <summary>
    /// MACD 交叉并结合零轴过滤入场。
    /// </summary>
    MacdZeroFilter,

    /// <summary>
    /// MACD 柱状图翻转入场。
    /// </summary>
    MacdHistogramFlip,

    /// <summary>
    /// 均线交叉入场。
    /// </summary>
    MovingAverageCross,

    /// <summary>
    /// 均线多头或空头排列入场。
    /// </summary>
    MovingAverageAlignment,

    /// <summary>
    /// RSI 反转入场。
    /// </summary>
    RsiReversal,

    /// <summary>
    /// 布林带反转入场。
    /// </summary>
    BollingerReversal,

    /// <summary>
    /// 唐奇安通道突破入场。
    /// </summary>
    DonchianBreakout,

    /// <summary>
    /// 前高前低突破入场。
    /// </summary>
    PreviousHighLowBreakout,

    /// <summary>
    /// 亚洲盘区间突破入场。
    /// </summary>
    AsiaRangeBreakout,

    /// <summary>
    /// 多周期共振入场。
    /// </summary>
    TimeFrameResonance,

    /// <summary>
    /// 高周期趋势过滤入场。
    /// </summary>
    HigherTimeFrameTrendFilter,

    /// <summary>
    /// 成交量突破入场。
    /// </summary>
    VolumeBreakout,

    /// <summary>
    /// 放量后回调延续入场。
    /// </summary>
    VolumePullbackContinuation,

    /// <summary>
    /// 成交量确认的吞没形态入场。
    /// </summary>
    VolumeEngulfing,

    /// <summary>
    /// 成交量确认的 Pin Bar 入场。
    /// </summary>
    VolumePinBar,

    /// <summary>
    /// Pin Bar 反转入场。
    /// </summary>
    PinBarReversal,

    /// <summary>
    /// 吞没形态反转入场。
    /// </summary>
    EngulfingReversal,

    /// <summary>
    /// 孕线突破入场。
    /// </summary>
    HaramiBreakout,

    /// <summary>
    /// Inside Bar 突破入场。
    /// </summary>
    InsideBarBreakout,

    /// <summary>
    /// 假突破 Pin Bar 入场。
    /// </summary>
    FakeBreakPinBar,

    /// <summary>
    /// 十字星确认入场。
    /// </summary>
    DojiConfirmation,

    /// <summary>
    /// 黄金伦敦盘动量入场。
    /// </summary>
    GoldLondonMomentum,

    /// <summary>
    /// 黄金纽约盘动量入场。
    /// </summary>
    GoldNewYorkMomentum,

    /// <summary>
    /// 高周期趋势回调入场。
    /// </summary>
    HigherTimeFrameTrendPullback
}

/// <summary>
/// 表示多信号确认模式。
/// </summary>
public enum SignalConfirmMode
{
    /// <summary>
    /// 任意一个信号满足即可确认。
    /// </summary>
    AnyOne,

    /// <summary>
    /// 所有信号都满足才确认。
    /// </summary>
    All,

    /// <summary>
    /// 按评分阈值确认。
    /// </summary>
    Score
}

/// <summary>
/// 表示入场多周期共振模式。
/// </summary>
public enum ResonanceMode
{
    /// <summary>
    /// 三个周期全部同向。
    /// </summary>
    All,

    /// <summary>
    /// 三个周期中至少两个同向且趋势周期不反向。
    /// </summary>
    TwoOfThree,

    /// <summary>
    /// 只要求趋势周期同向。
    /// </summary>
    TrendOnly,

    /// <summary>
    /// 使用共振评分判断。
    /// </summary>
    Score
}

/// <summary>
/// 表示加仓手数计算模式。
/// </summary>
public enum AddLotMode
{
    /// <summary>
    /// 使用自定义分层手数。
    /// </summary>
    CustomLayers,

    /// <summary>
    /// 使用固定倍率递增手数。
    /// </summary>
    FixedMultiplier,

    /// <summary>
    /// 使用固定手数。
    /// </summary>
    FixedLot
}

/// <summary>
/// 表示顺势加仓共振模式。
/// </summary>
public enum AddResonanceMode
{
    /// <summary>
    /// 三个周期全部同向。
    /// </summary>
    All,

    /// <summary>
    /// 三个周期中至少两个同向且趋势周期不反向。
    /// </summary>
    TwoOfThree,

    /// <summary>
    /// 只要求趋势周期同向。
    /// </summary>
    TrendOnly,

    /// <summary>
    /// 使用共振评分判断。
    /// </summary>
    Score
}

/// <summary>
/// 表示恢复加仓共振模式。
/// </summary>
public enum RecoveryAddResonanceMode
{
    /// <summary>
    /// 趋势和中间周期不能同时强反向。
    /// </summary>
    TrendNotOpposite,

    /// <summary>
    /// 三个周期中至少两个与净持仓同向。
    /// </summary>
    TwoOfThree,

    /// <summary>
    /// 使用共振评分判断。
    /// </summary>
    Score,

    /// <summary>
    /// 禁用恢复加仓。
    /// </summary>
    Disabled
}

/// <summary>
/// 表示亏损对冲触发条件组合模式。
/// </summary>
public enum HedgeTriggerMode
{
    /// <summary>
    /// 按亏损金额触发。
    /// </summary>
    Money,

    /// <summary>
    /// 按亏损百分比触发。
    /// </summary>
    Percent,

    /// <summary>
    /// 金额或百分比任一条件触发。
    /// </summary>
    MoneyOrPercent,

    /// <summary>
    /// 金额和百分比同时满足才触发。
    /// </summary>
    MoneyAndPercent
}

/// <summary>
/// 表示对冲亏损百分比的计算基准。
/// </summary>
public enum HedgeLossPercentBase
{
    /// <summary>
    /// 使用账户余额作为亏损百分比基准。
    /// </summary>
    Balance,

    /// <summary>
    /// 使用账户权益作为亏损百分比基准。
    /// </summary>
    Equity,

    /// <summary>
    /// 使用策略启动时权益作为亏损百分比基准。
    /// </summary>
    StartEquity
}
