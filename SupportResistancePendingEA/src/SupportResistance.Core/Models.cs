using System;
using System.Collections.Generic;

namespace SupportResistance.Core;

/// <summary>
/// 标识支撑区或阻力区。
/// </summary>
public enum ZoneSide
{
    /// <summary>
    /// 由摆动低点形成的支撑区。
    /// </summary>
    Support,

    /// <summary>
    /// 由摆动高点形成的阻力区。
    /// </summary>
    Resistance
}

/// <summary>
/// 标识区域上的 W 底或 M 顶形态。
/// </summary>
public enum PatternType
{
    /// <summary>
    /// 没有形成可用的 W 底或 M 顶结构。
    /// </summary>
    None,

    /// <summary>
    /// 两个摆动低点及中间摆动高点形成的 W 底支撑。
    /// </summary>
    WBottomSupport,

    /// <summary>
    /// 两个摆动高点及中间摆动低点形成的 M 顶阻力。
    /// </summary>
    MTopResistance
}

/// <summary>
/// 标识支撑阻力区域的当前生命周期状态。
/// </summary>
public enum ZoneState
{
    /// <summary>
    /// 摆动点数量尚未达到最低要求。
    /// </summary>
    Candidate,

    /// <summary>
    /// 区域满足最少点数和评分要求，可参与交易候选。
    /// </summary>
    Active,

    /// <summary>
    /// 价格连续越界，区域已失效。
    /// </summary>
    Invalid,

    /// <summary>
    /// 区域超过最大存活时间。
    /// </summary>
    Expired,

    /// <summary>
    /// 区域触碰次数超过上限。
    /// </summary>
    Exhausted,

    /// <summary>
    /// 区域已产生过入场成交，不允许再次交易。
    /// </summary>
    Consumed
}

/// <summary>
/// 标识计划方向。
/// </summary>
public enum TradeSide
{
    /// <summary>
    /// 买入方向。
    /// </summary>
    Buy,

    /// <summary>
    /// 卖出方向。
    /// </summary>
    Sell
}

/// <summary>
/// 提供稳定的拒绝原因码文本。
/// </summary>
public static class ReasonCodes
{
    /// <summary>计划生成成功。</summary>
    public const string Ok = "OK";

    /// <summary>没有可用区域。</summary>
    public const string NoZone = "NO_ZONE";

    /// <summary>区域尚未完成确认。</summary>
    public const string ZoneUnconfirmed = "ZONE_UNCONFIRMED";

    /// <summary>支撑与阻力区发生冲突。</summary>
    public const string ZoneConflict = "ZONE_CONFLICT";

    /// <summary>区域已失效或进入其他终态。</summary>
    public const string ZoneInvalid = "ZONE_INVALID";

    /// <summary>启用形态过滤但未找到匹配形态。</summary>
    public const string PatternRequired = "PATTERN_REQUIRED";

    /// <summary>已找到形态但收盘价尚未越过颈线。</summary>
    public const string PatternNecklineUnconfirmed = "PATTERN_NECKLINE_UNCONFIRMED";

    /// <summary>历史、指标或报价数据不完整。</summary>
    public const string DataUnavailable = "DATA_UNAVAILABLE";

    /// <summary>报价时间过旧。</summary>
    public const string QuoteStale = "QUOTE_STALE";

    /// <summary>点差超过允许上限。</summary>
    public const string SpreadHigh = "SPREAD_HIGH";

    /// <summary>趋势过滤不允许该方向。</summary>
    public const string TrendBlock = "TREND_BLOCK";

    /// <summary>当前时间不在允许交易时段。</summary>
    public const string SessionClosed = "SESSION_CLOSED";

    /// <summary>挂单价距离当前报价过近。</summary>
    public const string TooClose = "TOO_CLOSE";

    /// <summary>挂单价距离当前报价过远。</summary>
    public const string TooFar = "TOO_FAR";

    /// <summary>对齐后的入场价不在来源区域内。</summary>
    public const string EntryOutsideZone = "ENTRY_OUTSIDE_ZONE";

    /// <summary>没有合格的对侧目标区域。</summary>
    public const string NoTarget = "NO_TARGET";

    /// <summary>净收益风险比不足。</summary>
    public const string RewardRiskLow = "RR_LOW";

    /// <summary>手数低于品种最小下单量。</summary>
    public const string VolumeTooSmall = "VOLUME_TOO_SMALL";

    /// <summary>规范化后的实际风险或仓位超过预算。</summary>
    public const string RiskLimit = "RISK_LIMIT";

    /// <summary>佣金尚未配置。</summary>
    public const string CostUnconfigured = "COST_UNCONFIGURED";

    /// <summary>保证金不足。</summary>
    public const string MarginLow = "MARGIN_LOW";

    /// <summary>账户估值或合约价值数据不可用。</summary>
    public const string ValuationUnavailable = "VALUATION_UNAVAILABLE";

    /// <summary>止损距离超出计划允许范围。</summary>
    public const string StopDistanceInvalid = "STOP_DISTANCE_INVALID";
}

/// <summary>
/// 表示一根已收盘价格 K 线。
/// </summary>
public sealed class PriceBar
{
    /// <summary>
    /// 初始化空 K 线，供 JSON 反序列化使用。
    /// </summary>
    public PriceBar()
    {
    }

    /// <summary>
    /// 初始化 K 线。
    /// </summary>
    /// <param name="openTimeUtc">K 线开盘 UTC 时间。</param>
    /// <param name="open">开盘价。</param>
    /// <param name="high">最高价。</param>
    /// <param name="low">最低价。</param>
    /// <param name="close">收盘价。</param>
    /// <param name="volume">成交量，可为 0。</param>
    public PriceBar(DateTime openTimeUtc, double open, double high, double low, double close, double volume = 0)
    {
        OpenTimeUtc = openTimeUtc;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
    }

    /// <summary>
    /// 获取或设置 K 线开盘 UTC 时间。
    /// </summary>
    public DateTime OpenTimeUtc { get; init; }

    /// <summary>
    /// 获取或设置开盘价。
    /// </summary>
    public double Open { get; init; }

    /// <summary>
    /// 获取或设置最高价。
    /// </summary>
    public double High { get; init; }

    /// <summary>
    /// 获取或设置最低价。
    /// </summary>
    public double Low { get; init; }

    /// <summary>
    /// 获取或设置收盘价。
    /// </summary>
    public double Close { get; init; }

    /// <summary>
    /// 获取或设置成交量。
    /// </summary>
    public double Volume { get; init; }
}

/// <summary>
/// 汇总区域分析所需参数。
/// </summary>
public sealed class AnalysisParameters
{
    /// <summary>获取或设置是否允许 Buy Limit。</summary>
    public bool AllowBuy { get; init; } = true;

    /// <summary>获取或设置是否允许 Sell Limit。</summary>
    public bool AllowSell { get; init; } = true;

    /// <summary>获取或设置 H1 冷却回放根数。</summary>
    public int SrLookbackBars { get; init; } = 500;

    /// <summary>获取或设置摆动左侧观察根数。</summary>
    public int SwingLeft { get; init; } = 3;

    /// <summary>获取或设置摆动右侧确认根数。</summary>
    public int SwingRight { get; init; } = 3;

    /// <summary>获取或设置同类型摆动点最小间隔，单位 H1 根数。</summary>
    public int MinPivotGapBars { get; init; } = 3;

    /// <summary>获取或设置区域所需最少摆动点数。</summary>
    public int MinZonePivots { get; init; } = 2;

    /// <summary>获取或设置区域边界缓冲，相对于锚定 ATR。</summary>
    public double ZoneHalfWidthAtr { get; init; } = 0.10;

    /// <summary>获取或设置区域聚类距离，相对于锚定 ATR。</summary>
    public double ZoneMergeDistanceAtr { get; init; } = 0.25;

    /// <summary>获取或设置区域最大宽度，相对于锚定 ATR。</summary>
    public double MaxZoneWidthAtr { get; init; } = 0.60;

    /// <summary>获取或设置进入交易候选的最低评分。</summary>
    public double MinZoneScore { get; init; } = 60;

    /// <summary>获取或设置区域从创建起最大存活 H1 根数。</summary>
    public int MaxZoneAgeBars { get; init; } = 120;

    /// <summary>获取或设置区域最大触碰次数。</summary>
    public int MaxZoneTouches { get; init; } = 4;

    /// <summary>获取或设置每侧活动区域上限。</summary>
    public int MaxZonesPerSide { get; init; } = 30;

    /// <summary>获取或设置是否要求 W 底/M 顶及颈线确认。</summary>
    public bool UsePatternNecklineConfirmation { get; init; }

    /// <summary>获取或设置 ATR 周期。</summary>
    public int AtrPeriod { get; init; } = 14;

    /// <summary>获取或设置区域失效所需的连续收盘根数。</summary>
    public int InvalidationCloseBars { get; init; } = 2;

    /// <summary>获取或设置区域失效缓冲，相对于 ATR_ENTRY。</summary>
    public double InvalidationBufferAtr { get; init; } = 0.10;

    /// <summary>获取或设置独立触碰所需的离开距离，相对于 ATR_ENTRY。</summary>
    public double DepartureDistanceAtr { get; init; } = 0.25;

    /// <summary>获取或设置区域进场深度比例。</summary>
    public double EntryDepth { get; init; } = 0.25;

    /// <summary>获取或设置最小挂单距离，相对于 ATR_ENTRY。</summary>
    public double MinEntryDistanceAtr { get; init; } = 0.25;

    /// <summary>获取或设置最大挂单距离，相对于 ATR_ENTRY。</summary>
    public double MaxEntryDistanceAtr { get; init; } = 1.50;

    /// <summary>获取或设置止损缓冲，相对于 ATR_ENTRY。</summary>
    public double StopBufferAtr { get; init; } = 0.25;

    /// <summary>获取或设置止盈缓冲，相对于 ATR_ENTRY。</summary>
    public double TargetBufferAtr { get; init; } = 0.10;

    /// <summary>获取或设置最小止损距离，相对于 ATR_ENTRY。</summary>
    public double MinStopAtr { get; init; } = 0.50;

    /// <summary>获取或设置最大止损距离，相对于 ATR_ENTRY。</summary>
    public double MaxStopAtr { get; init; } = 2.50;

    /// <summary>获取或设置最低净收益风险比。</summary>
    public double MinNetRewardRisk { get; init; } = 1.80;

    /// <summary>获取或设置单笔风险百分比。</summary>
    public double RiskPercent { get; init; } = 0.50;

    /// <summary>获取或设置每手往返佣金，账户货币。</summary>
    public double CommissionPerLot { get; init; } = -1;

    /// <summary>获取或设置不利滑点预算 tick 数。</summary>
    public int SlippageBudgetTicks { get; init; } = 2;

    /// <summary>获取或设置每手隔夜费预留，账户货币。</summary>
    public double SwapCostReservePerLot { get; init; }

    /// <summary>获取或设置挂单有效期，单位 M15 根数。</summary>
    public int PendingExpiryBars { get; init; } = 8;

    /// <summary>获取或设置最大点差，相对于 ATR_ENTRY。</summary>
    public double MaxSpreadAtr { get; init; } = 0.08;

    /// <summary>获取或设置报价允许的最大滞后秒数。</summary>
    public int MaxQuoteAgeSeconds { get; init; } = 5;

    /// <summary>获取或设置经纪商距离安全缓冲 tick 数。</summary>
    public int BrokerSafetyTicks { get; init; } = 2;

    /// <summary>获取或设置是否启用 EMA 趋势过滤。</summary>
    public bool UseTrendFilter { get; init; }

    /// <summary>获取或设置快速 EMA 周期。</summary>
    public int TrendFastEma { get; init; } = 50;

    /// <summary>获取或设置慢速 EMA 周期。</summary>
    public int TrendSlowEma { get; init; } = 200;

    /// <summary>获取或设置是否启用 UTC 交易时段过滤。</summary>
    public bool UseSessionFilter { get; init; }

    /// <summary>获取或设置允许交易时段开始时间，包含边界。</summary>
    public TimeSpan SessionStart { get; init; } = TimeSpan.Zero;

    /// <summary>获取或设置允许交易时段结束时间，不包含边界。</summary>
    public TimeSpan SessionEnd { get; init; } = new(23, 59, 0);
}

/// <summary>
/// 汇总一次离线或实盘区域分析所需的已收盘数据。
/// </summary>
public sealed class AnalysisRequest
{
    /// <summary>获取或设置品种名称。</summary>
    public string Symbol { get; init; } = string.Empty;

    /// <summary>获取或设置决策截止 UTC 时间。</summary>
    public DateTime CutoffUtc { get; init; }

    /// <summary>获取或设置 H1 已收盘 K 线，按时间升序排列。</summary>
    public IReadOnlyList<PriceBar> H1Bars { get; init; } = Array.Empty<PriceBar>();

    /// <summary>获取或设置进场周期已收盘 K 线，按时间升序排列。</summary>
    public IReadOnlyList<PriceBar> EntryBars { get; init; } = Array.Empty<PriceBar>();

    /// <summary>获取或设置当前 Bid。</summary>
    public double Bid { get; init; }

    /// <summary>获取或设置当前 Ask。</summary>
    public double Ask { get; init; }

    /// <summary>获取或设置最近报价 UTC 时间。</summary>
    public DateTime QuoteTimeUtc { get; init; }

    /// <summary>获取或设置 H1 周期分钟数。</summary>
    public int SrTimeframeMinutes { get; init; } = 60;

    /// <summary>获取或设置进场周期分钟数。</summary>
    public int EntryTimeframeMinutes { get; init; } = 15;

    /// <summary>获取或设置已消耗因成交而不可再次使用的区域 ID。</summary>
    public IReadOnlyCollection<string> ConsumedZoneIds { get; init; } = Array.Empty<string>();

    /// <summary>获取或设置分析参数。</summary>
    public AnalysisParameters Parameters { get; init; } = new();
}

/// <summary>
/// 表示已确认的摆动高点和摆动低点。
/// </summary>
public sealed class SwingPoint
{
    /// <summary>
    /// 初始化摆动点。
    /// </summary>
    /// <param name="side">摆动点所属区域方向。</param>
    /// <param name="price">摆动点价格。</param>
    /// <param name="pivotTimeUtc">极值发生时间。</param>
    /// <param name="confirmedAtUtc">右侧观察窗完成后的可知时间。</param>
    /// <param name="barIndex">极值所在 H1 数组索引。</param>
    public SwingPoint(ZoneSide side, double price, DateTime pivotTimeUtc, DateTime confirmedAtUtc, int barIndex)
    {
        Side = side;
        Price = price;
        PivotTimeUtc = pivotTimeUtc;
        ConfirmedAtUtc = confirmedAtUtc;
        BarIndex = barIndex;
    }

    /// <summary>获取区域方向。</summary>
    public ZoneSide Side { get; }

    /// <summary>获取摆动点价格。</summary>
    public double Price { get; }

    /// <summary>获取极值发生 UTC 时间。</summary>
    public DateTime PivotTimeUtc { get; }

    /// <summary>获取系统最早确认 UTC 时间。</summary>
    public DateTime ConfirmedAtUtc { get; }

    /// <summary>获取极值在 H1 数组中的索引。</summary>
    public int BarIndex { get; }
}

/// <summary>
/// 表示支撑阻力区域的只读输出快照。
/// </summary>
public sealed class ZoneSnapshot
{
    /// <summary>获取或设置稳定区域 ID。</summary>
    public string ZoneId { get; init; } = string.Empty;

    /// <summary>获取或设置区域版本。</summary>
    public int Version { get; init; }

    /// <summary>获取或设置区域方向。</summary>
    public ZoneSide Side { get; init; }

    /// <summary>获取或设置区域下边界。</summary>
    public double ZoneLow { get; init; }

    /// <summary>获取或设置区域上边界。</summary>
    public double ZoneHigh { get; init; }

    /// <summary>获取或设置区域中心价。</summary>
    public double ZoneCenter { get; init; }

    /// <summary>获取或设置摆动点数量。</summary>
    public int PivotCount { get; init; }

    /// <summary>获取或设置区域评分。</summary>
    public double Score { get; init; }

    /// <summary>获取或设置触碰次数。</summary>
    public int TouchCount { get; init; }

    /// <summary>获取或设置区域状态。</summary>
    public ZoneState State { get; init; }

    /// <summary>获取或设置是否与相反区域冲突。</summary>
    public bool IsConflicted { get; init; }

    /// <summary>获取或设置 W 底或 M 顶形态。</summary>
    public PatternType PatternType { get; init; }

    /// <summary>获取或设置颈线价格；没有形态时为 0。</summary>
    public double NecklinePrice { get; init; }

    /// <summary>获取或设置形态确认 UTC 时间。</summary>
    public DateTime PatternConfirmedAtUtc { get; init; }

    /// <summary>获取或设置形态确认后首次有效突破颈线的 UTC 时间。</summary>
    public DateTime NecklineConfirmedAtUtc { get; init; }

    /// <summary>获取或设置区域创建 UTC 时间。</summary>
    public DateTime CreatedAtUtc { get; init; }

    /// <summary>获取或设置最后纳入摆动点确认 UTC 时间。</summary>
    public DateTime LastPivotConfirmedAtUtc { get; init; }
}

/// <summary>
/// 表示估值层返回的每手风险与收益金额。
/// </summary>
public sealed class RiskQuote
{
    /// <summary>获取或设置每手止损金额。</summary>
    public double StopLossPerLot { get; init; }

    /// <summary>获取或设置每手目标收益金额。</summary>
    public double TargetProfitPerLot { get; init; }

    /// <summary>获取或设置每手往返佣金。</summary>
    public double CommissionPerLot { get; init; }

    /// <summary>获取或设置每手不利滑点金额。</summary>
    public double SlippagePerLot { get; init; }

    /// <summary>获取或设置每手隔夜费预留。</summary>
    public double SwapPerLot { get; init; }
}

/// <summary>
/// 定义计划计算所需的品种规格和金额估值能力。
/// </summary>
public interface IInstrumentValuation
{
    /// <summary>获取最小价格步长。</summary>
    double TickSize { get; }

    /// <summary>获取一个 pip 对应的价格距离。</summary>
    double PipSize { get; }

    /// <summary>获取最小下单 units。</summary>
    double VolumeInUnitsMin { get; }

    /// <summary>获取最大下单 units。</summary>
    double VolumeInUnitsMax { get; }

    /// <summary>获取下单 units 步长。</summary>
    double VolumeInUnitsStep { get; }

    /// <summary>获取每个显示 lot 对应的 units。</summary>
    double VolumeInUnitsPerLot { get; }

    /// <summary>获取经纪商最小止损价格距离。</summary>
    double BrokerMinStopDistancePrice { get; }

    /// <summary>获取经纪商最小止盈价格距离。</summary>
    double BrokerMinTakeProfitDistancePrice { get; }

    /// <summary>获取账户余额。</summary>
    double AccountBalance { get; }

    /// <summary>获取账户权益。</summary>
    double AccountEquity { get; }

    /// <summary>获取账户可用保证金。</summary>
    double FreeMargin { get; }

    /// <summary>
    /// 估算每手风险、目标、佣金、滑点和隔夜费。
    /// </summary>
    /// <param name="stopLossDistance">止损绝对价格距离。</param>
    /// <param name="targetProfitDistance">止盈绝对价格距离。</param>
    /// <param name="slippageDistance">一笔不利滑点预算的价格距离。</param>
    /// <param name="quote">成功时返回金额估值。</param>
    /// <param name="failureReason">失败时返回稳定原因码。</param>
    /// <returns>估值完整、有限且满足容忍度时返回 true。</returns>
    bool TryQuote(
        double stopLossDistance,
        double targetProfitDistance,
        double slippageDistance,
        out RiskQuote quote,
        out string failureReason);

    /// <summary>
    /// 将显示 lot 换算为 units。
    /// </summary>
    /// <param name="lots">显示手数。</param>
    /// <returns>平台对应的 units。</returns>
    double QuantityToVolumeInUnits(double lots);

    /// <summary>
    /// 按品种步长向下规范化 units。
    /// </summary>
    /// <param name="units">原始 units。</param>
    /// <returns>不大于输入值的合法 units。</returns>
    double NormalizeVolumeInUnitsDown(double units);

    /// <summary>
    /// 估算指定方向和 units 的保证金。
    /// </summary>
    /// <param name="side">买卖方向。</param>
    /// <param name="units">下单 units。</param>
    /// <returns>账户货币保证金。</returns>
    double GetEstimatedMargin(TradeSide side, double units);
}

/// <summary>
/// 表示冻结的交易计划。
/// </summary>
public sealed class TradePlan
{
    /// <summary>获取或设置稳定计划 ID。</summary>
    public string PlanId { get; init; } = string.Empty;

    /// <summary>获取或设置交易方向。</summary>
    public TradeSide Side { get; init; }

    /// <summary>获取或设置来源支撑阻力区域 ID。</summary>
    public string SourceZoneId { get; init; } = string.Empty;

    /// <summary>获取或设置来源区域版本。</summary>
    public int SourceZoneVersion { get; init; }

    /// <summary>获取或设置目标区域 ID；无目标时为空。</summary>
    public string TargetZoneId { get; init; } = string.Empty;

    /// <summary>获取或设置冻结形态。</summary>
    public PatternType PatternType { get; init; }

    /// <summary>获取或设置冻结颈线价格。</summary>
    public double NecklinePrice { get; init; }

    /// <summary>获取或设置决策 K 线 UTC 时间。</summary>
    public DateTime DecisionBarTimeUtc { get; init; }

    /// <summary>获取或设置限价入场价格。</summary>
    public double EntryPrice { get; init; }

    /// <summary>获取或设置绝对止损价格。</summary>
    public double StopLossPrice { get; init; }

    /// <summary>获取或设置绝对止盈价格。</summary>
    public double TakeProfitPrice { get; init; }

    /// <summary>获取或设置下单 units。</summary>
    public double VolumeInUnits { get; init; }

    /// <summary>获取或设置显示手数。</summary>
    public double QuantityLots { get; init; }

    /// <summary>获取或设置净收益风险比。</summary>
    public double NetRewardRisk { get; init; }

    /// <summary>获取或设置计划账户货币风险。</summary>
    public double PlannedRiskAmount { get; init; }

    /// <summary>获取或设置冻结 ATR_ENTRY。</summary>
    public double AtrEntry { get; init; }

    /// <summary>获取或设置挂单到期 UTC 时间。</summary>
    public DateTime ExpiryUtc { get; init; }
}

/// <summary>
/// 表示某个区域未生成计划的原因。
/// </summary>
public sealed class PlanRejection
{
    /// <summary>获取或设置区域 ID。</summary>
    public string ZoneId { get; init; } = string.Empty;

    /// <summary>获取或设置计划方向。</summary>
    public TradeSide Side { get; init; }

    /// <summary>获取或设置稳定原因码。</summary>
    public string ReasonCode { get; init; } = string.Empty;

    /// <summary>获取或设置便于审计的说明。</summary>
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// 表示一次完整分析结果。
/// </summary>
public sealed class AnalysisResult
{
    /// <summary>获取或设置是否成功生成唯一计划。</summary>
    public bool Success { get; init; }

    /// <summary>获取或设置整体原因码。</summary>
    public string ReasonCode { get; init; } = string.Empty;

    /// <summary>获取或设置整体说明。</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>获取或设置当前 ATR_ENTRY。</summary>
    public double AtrEntry { get; init; }

    /// <summary>获取或设置全部区域快照。</summary>
    public IReadOnlyList<ZoneSnapshot> Zones { get; init; } = Array.Empty<ZoneSnapshot>();

    /// <summary>获取或设置全部合格候选计划。</summary>
    public IReadOnlyList<TradePlan> CandidatePlans { get; init; } = Array.Empty<TradePlan>();

    /// <summary>获取或设置最终选中的唯一计划。</summary>
    public TradePlan? SelectedPlan { get; init; }

    /// <summary>获取或设置区域级拒绝原因。</summary>
    public IReadOnlyList<PlanRejection> Rejections { get; init; } = Array.Empty<PlanRejection>();
}
