using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Internals;
using SupportResistance.Core;

namespace cAlgo.Robots;

/// <summary>
/// 在 cTrader 中执行 H1 支撑阻力与 W 底/M 顶回踩挂单策略。
/// </summary>
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
public sealed class SupportResistancePendingBot : Robot
{
    /// <summary>固定策略标签前缀；不得通过参数放宽唯一交易约束。</summary>
    private const string StrategyLabel = "SRPending";

    /// <summary>唯一交易名额内部常量。</summary>
    private const int MaxActiveTrades = 1;

    /// <summary>当前目标交易品种。</summary>
    private Symbol targetSymbol = null!;

    /// <summary>H1 区域周期 K 线。</summary>
    private Bars srBars = null!;

    /// <summary>进场周期 K 线。</summary>
    private Bars entryBars = null!;

    /// <summary>cTrader 金额估值适配器。</summary>
    private CtraderInstrumentValuation valuation = null!;

    /// <summary>已消耗区域 ID。</summary>
    private readonly HashSet<string> consumedZoneIds = new(StringComparer.Ordinal);

    /// <summary>正在占用唯一名额的区域 ID。</summary>
    private string activeZoneId = string.Empty;

    /// <summary>上一次已完成评估的进场 K 线时间。</summary>
    private DateTime lastDecisionBarTimeUtc = DateTime.MinValue;

    /// <summary>是否正在发送或核对交易操作。</summary>
    private bool operationInProgress;

    /// <summary>是否因保护或所有权异常停止新增。</summary>
    private bool errorLocked;

    /// <summary>UTC 日初时间。</summary>
    private DateTime dayStartUtc = DateTime.MinValue;

    /// <summary>UTC 日初账户权益。</summary>
    private double dayStartEquity;

    /// <summary>当日是否已触发亏损锁定。</summary>
    private bool dailyLocked;

    /// <summary>连续亏损交易数。</summary>
    private int consecutiveLosses;

    /// <summary>连亏暂停结束 UTC 时间。</summary>
    private DateTime pauseUntilUtc = DateTime.MinValue;

    /// <summary>LocalStorage 键前缀。</summary>
    private string statePrefix = string.Empty;

    /// <summary>正在请求关闭的自有持仓 ID，避免每个定时器重复发送。</summary>
    private readonly HashSet<int> closeRequestedPositionIds = new();

    /// <summary>
    /// 获取或设置是否允许实际发送交易；默认只分析。
    /// </summary>
    [Parameter("Enable Trading", DefaultValue = false, Group = "Safety")]
    public bool EnableTrading { get; set; }

    /// <summary>
    /// 获取或设置目标品种；空值使用图表当前品种。
    /// </summary>
    [Parameter("Trade Symbol", DefaultValue = "", Group = "Data")]
    public string TradeSymbol { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置是否允许 Buy Limit。
    /// </summary>
    [Parameter("Allow Buy", DefaultValue = true, Group = "Trade")]
    public bool AllowBuy { get; set; } = true;

    /// <summary>
    /// 获取或设置是否允许 Sell Limit。
    /// </summary>
    [Parameter("Allow Sell", DefaultValue = true, Group = "Trade")]
    public bool AllowSell { get; set; } = true;

    /// <summary>
    /// 获取或设置支撑阻力识别周期。
    /// </summary>
    [Parameter("SR Timeframe", DefaultValue = "Hour", Group = "Data")]
    public TimeFrame SrTimeframe { get; set; } = TimeFrame.Hour;

    /// <summary>
    /// 获取或设置决策进场周期。
    /// </summary>
    [Parameter("Entry Timeframe", DefaultValue = "Minute15", Group = "Data")]
    public TimeFrame EntryTimeframe { get; set; } = TimeFrame.Minute15;

    /// <summary>
    /// 获取或设置冷启动 H1 回放根数。
    /// </summary>
    [Parameter("SR Lookback Bars", DefaultValue = 500, MinValue = 140, Group = "Data")]
    public int SRLookbackBars { get; set; } = 500;

    /// <summary>
    /// 获取或设置摆动左侧观察根数。
    /// </summary>
    [Parameter("Swing Left", DefaultValue = 3, MinValue = 1, Group = "Zones")]
    public int SwingLeft { get; set; } = 3;

    /// <summary>
    /// 获取或设置摆动右侧确认根数。
    /// </summary>
    [Parameter("Swing Right", DefaultValue = 3, MinValue = 1, Group = "Zones")]
    public int SwingRight { get; set; } = 3;

    /// <summary>
    /// 获取或设置同类型摆动点最小间隔。
    /// </summary>
    [Parameter("Min Pivot Gap Bars", DefaultValue = 3, MinValue = 1, Group = "Zones")]
    public int MinPivotGapBars { get; set; } = 3;

    /// <summary>
    /// 获取或设置区域最少摆动点数。
    /// </summary>
    [Parameter("Min Zone Pivots", DefaultValue = 2, MinValue = 2, Group = "Zones")]
    public int MinZonePivots { get; set; } = 2;

    /// <summary>
    /// 获取或设置区域边界 ATR 比例。
    /// </summary>
    [Parameter("Zone Half Width ATR", DefaultValue = 0.10, MinValue = 0, Group = "Zones")]
    public double ZoneHalfWidthATR { get; set; } = 0.10;

    /// <summary>
    /// 获取或设置区域合并 ATR 比例。
    /// </summary>
    [Parameter("Zone Merge Distance ATR", DefaultValue = 0.25, MinValue = 0, Group = "Zones")]
    public double ZoneMergeDistanceATR { get; set; } = 0.25;

    /// <summary>
    /// 获取或设置区域最大宽度 ATR 比例。
    /// </summary>
    [Parameter("Max Zone Width ATR", DefaultValue = 0.60, MinValue = 0.01, Group = "Zones")]
    public double MaxZoneWidthATR { get; set; } = 0.60;

    /// <summary>
    /// 获取或设置最低区域评分。
    /// </summary>
    [Parameter("Min Zone Score", DefaultValue = 60, MinValue = 0, MaxValue = 100, Group = "Zones")]
    public double MinZoneScore { get; set; } = 60;

    /// <summary>
    /// 获取或设置区域最大存活 H1 根数。
    /// </summary>
    [Parameter("Max Zone Age Bars", DefaultValue = 120, MinValue = 1, Group = "Zones")]
    public int MaxZoneAgeBars { get; set; } = 120;

    /// <summary>
    /// 获取或设置区域最大触碰次数。
    /// </summary>
    [Parameter("Max Zone Touches", DefaultValue = 4, MinValue = 0, Group = "Zones")]
    public int MaxZoneTouches { get; set; } = 4;

    /// <summary>
    /// 获取或设置每侧活动区域上限。
    /// </summary>
    [Parameter("Max Zones Per Side", DefaultValue = 30, MinValue = 1, Group = "Zones")]
    public int MaxZonesPerSide { get; set; } = 30;

    /// <summary>
    /// 获取或设置是否要求 W 底/M 顶及颈线确认。
    /// </summary>
    [Parameter("Use W/M Neckline Filter", DefaultValue = false, Group = "Pattern")]
    public bool UsePatternNecklineConfirmation { get; set; }

    /// <summary>
    /// 获取或设置 ATR 周期。
    /// </summary>
    [Parameter("ATR Period", DefaultValue = 14, MinValue = 1, Group = "Zones")]
    public int ATRPeriod { get; set; } = 14;

    /// <summary>
    /// 获取或设置区域失效连续收盘根数。
    /// </summary>
    [Parameter("Invalidation Close Bars", DefaultValue = 2, MinValue = 1, Group = "Zones")]
    public int InvalidationCloseBars { get; set; } = 2;

    /// <summary>
    /// 获取或设置失效缓冲 ATR 比例。
    /// </summary>
    [Parameter("Invalidation Buffer ATR", DefaultValue = 0.10, MinValue = 0, Group = "Zones")]
    public double InvalidationBufferATR { get; set; } = 0.10;

    /// <summary>
    /// 获取或设置触碰离开距离 ATR 比例。
    /// </summary>
    [Parameter("Departure Distance ATR", DefaultValue = 0.25, MinValue = 0, Group = "Zones")]
    public double DepartureDistanceATR { get; set; } = 0.25;

    /// <summary>
    /// 获取或设置区域进场深度比例。
    /// </summary>
    [Parameter("Entry Depth", DefaultValue = 0.25, MinValue = 0, MaxValue = 1, Group = "Trade")]
    public double EntryDepth { get; set; } = 0.25;

    /// <summary>
    /// 获取或设置最小挂单距离 ATR 比例。
    /// </summary>
    [Parameter("Min Entry Distance ATR", DefaultValue = 0.25, MinValue = 0, Group = "Trade")]
    public double MinEntryDistanceATR { get; set; } = 0.25;

    /// <summary>
    /// 获取或设置最大挂单距离 ATR 比例。
    /// </summary>
    [Parameter("Max Entry Distance ATR", DefaultValue = 1.50, MinValue = 0.01, Group = "Trade")]
    public double MaxEntryDistanceATR { get; set; } = 1.50;

    /// <summary>
    /// 获取或设置止损缓冲 ATR 比例。
    /// </summary>
    [Parameter("Stop Buffer ATR", DefaultValue = 0.25, MinValue = 0, Group = "Protection")]
    public double StopBufferATR { get; set; } = 0.25;

    /// <summary>
    /// 获取或设置止盈缓冲 ATR 比例。
    /// </summary>
    [Parameter("Target Buffer ATR", DefaultValue = 0.10, MinValue = 0, Group = "Protection")]
    public double TargetBufferATR { get; set; } = 0.10;

    /// <summary>
    /// 获取或设置最小止损 ATR 比例。
    /// </summary>
    [Parameter("Min Stop ATR", DefaultValue = 0.50, MinValue = 0.01, Group = "Protection")]
    public double MinStopATR { get; set; } = 0.50;

    /// <summary>
    /// 获取或设置最大止损 ATR 比例。
    /// </summary>
    [Parameter("Max Stop ATR", DefaultValue = 2.50, MinValue = 0.01, Group = "Protection")]
    public double MaxStopATR { get; set; } = 2.50;

    /// <summary>
    /// 获取或设置最低净收益风险比。
    /// </summary>
    [Parameter("Min Net RR", DefaultValue = 1.80, MinValue = 0.01, Group = "Risk")]
    public double MinNetRR { get; set; } = 1.80;

    /// <summary>
    /// 获取或设置单笔风险百分比。
    /// </summary>
    [Parameter("Risk Percent", DefaultValue = 0.50, MinValue = 0.01, MaxValue = 100, Group = "Risk")]
    public double RiskPercent { get; set; } = 0.50;

    /// <summary>
    /// 获取或设置日内最大亏损百分比。
    /// </summary>
    [Parameter("Max Daily Loss Percent", DefaultValue = 2.00, MinValue = 0, Group = "Risk")]
    public double MaxDailyLossPercent { get; set; } = 2.00;

    /// <summary>
    /// 获取或设置连续亏损暂停阈值。
    /// </summary>
    [Parameter("Max Consecutive Losses", DefaultValue = 3, MinValue = 1, Group = "Risk")]
    public int MaxConsecutiveLosses { get; set; } = 3;

    /// <summary>
    /// 获取或设置连亏暂停进场周期根数。
    /// </summary>
    [Parameter("Pause Bars After Losses", DefaultValue = 12, MinValue = 1, Group = "Risk")]
    public int PauseBarsAfterLosses { get; set; } = 12;

    /// <summary>
    /// 获取或设置每手往返佣金；-1 表示未配置。
    /// </summary>
    [Parameter("Commission Per Lot", DefaultValue = -1, Group = "Cost")]
    public double CommissionPerLot { get; set; } = -1;

    /// <summary>
    /// 获取或设置滑点预算 tick 数。
    /// </summary>
    [Parameter("Slippage Budget Ticks", DefaultValue = 2, MinValue = 0, Group = "Cost")]
    public int SlippageBudgetTicks { get; set; } = 2;

    /// <summary>
    /// 获取或设置每手隔夜费预留。
    /// </summary>
    [Parameter("Swap Cost Reserve Per Lot", DefaultValue = 0, Group = "Cost")]
    public double SwapCostReservePerLot { get; set; }

    /// <summary>
    /// 获取或设置估值相对误差容忍百分比。
    /// </summary>
    [Parameter("Valuation Tolerance Percent", DefaultValue = 2.00, MinValue = 0.01, Group = "Cost")]
    public double ValuationTolerancePercent { get; set; } = 2.00;

    /// <summary>
    /// 获取或设置挂单有效期，单位进场周期根数。
    /// </summary>
    [Parameter("Pending Expiry Bars", DefaultValue = 8, MinValue = 1, Group = "Execution")]
    public int PendingExpiryBars { get; set; } = 8;

    /// <summary>
    /// 获取或设置最大持仓进场周期根数；0 表示关闭时间退出。
    /// </summary>
    [Parameter("Max Holding Bars", DefaultValue = 32, MinValue = 0, Group = "Execution")]
    public int MaxHoldingBars { get; set; } = 32;

    /// <summary>
    /// 获取或设置最大点差 ATR 比例。
    /// </summary>
    [Parameter("Max Spread ATR", DefaultValue = 0.08, MinValue = 0, Group = "Execution")]
    public double MaxSpreadATR { get; set; } = 0.08;

    /// <summary>
    /// 获取或设置最大报价滞后秒数。</summary>
    [Parameter("Max Quote Age Seconds", DefaultValue = 5, MinValue = 1, Group = "Execution")]
    public int MaxQuoteAgeSeconds { get; set; } = 5;

    /// <summary>
    /// 获取或设置经纪商距离安全缓冲 tick 数。
    /// </summary>
    [Parameter("Broker Safety Ticks", DefaultValue = 2, MinValue = 0, Group = "Execution")]
    public int BrokerSafetyTicks { get; set; } = 2;

    /// <summary>
    /// 获取或设置是否启用 EMA 趋势过滤。
    /// </summary>
    [Parameter("Use Trend Filter", DefaultValue = false, Group = "Filters")]
    public bool UseTrendFilter { get; set; }

    /// <summary>
    /// 获取或设置趋势快速 EMA 周期。
    /// </summary>
    [Parameter("Trend Fast EMA", DefaultValue = 50, MinValue = 2, Group = "Filters")]
    public int TrendFastEMA { get; set; } = 50;

    /// <summary>
    /// 获取或设置趋势慢速 EMA 周期。
    /// </summary>
    [Parameter("Trend Slow EMA", DefaultValue = 200, MinValue = 3, Group = "Filters")]
    public int TrendSlowEMA { get; set; } = 200;

    /// <summary>
    /// 获取或设置是否启用 UTC 交易时段过滤。
    /// </summary>
    [Parameter("Use Session Filter", DefaultValue = false, Group = "Filters")]
    public bool UseSessionFilter { get; set; }

    /// <summary>
    /// 获取或设置允许时段开始，格式 HH:mm，包含边界。
    /// </summary>
    [Parameter("Session Start UTC", DefaultValue = "00:00", Group = "Filters")]
    public string SessionStartUTC { get; set; } = "00:00";

    /// <summary>
    /// 获取或设置允许时段结束，格式 HH:mm，不包含边界。
    /// </summary>
    [Parameter("Session End UTC", DefaultValue = "23:59", Group = "Filters")]
    public string SessionEndUTC { get; set; } = "23:59";

    /// <summary>
    /// 获取或设置定时器检查间隔秒数。
    /// </summary>
    [Parameter("Timer Seconds", DefaultValue = 1, MinValue = 1, Group = "Execution")]
    public int TimerSeconds { get; set; } = 1;

    /// <summary>
    /// 获取或设置日志级别文本。
    /// </summary>
    [Parameter("Log Level", DefaultValue = "INFO", Group = "Diagnostics")]
    public string LogLevel { get; set; } = "INFO";

    /// <summary>
    /// 启动 cBot，验证配置、取得数据源并订阅进场 K 线事件。
    /// </summary>
    protected override void OnStart()
    {
        if (!ValidateParameters(out string validationError))
        {
            Print("SRPending config error: {0}", validationError);
            Stop();
            return;
        }

        try
        {
            targetSymbol = string.IsNullOrWhiteSpace(TradeSymbol)
                ? Symbol
                : Symbols.GetSymbol(TradeSymbol);
        }
        catch (Exception exception)
        {
            Print("SRPending symbol error: {0}", exception.Message);
            Stop();
            return;
        }

        if (!TryGetTimeframeMinutes(SrTimeframe, out int srMinutes)
            || !TryGetTimeframeMinutes(EntryTimeframe, out int entryMinutes))
        {
            Print("SRPending timeframe error: only fixed intraday timeframes are supported.");
            Stop();
            return;
        }

        srBars = MarketData.GetBars(SrTimeframe, targetSymbol.Name);
        entryBars = MarketData.GetBars(EntryTimeframe, targetSymbol.Name);
        if (srBars is null || entryBars is null)
        {
            Print("SRPending bars error: MarketData.GetBars returned null.");
            Stop();
            return;
        }

        valuation = new CtraderInstrumentValuation(
            this,
            targetSymbol,
            CommissionPerLot,
            SwapCostReservePerLot,
            ValuationTolerancePercent);
        statePrefix = string.Create(
            CultureInfo.InvariantCulture,
            $"{StrategyLabel}|{Account.Number}|{targetSymbol.Name}|");
        LoadState();
        InitializeDailyState();
        entryBars.BarOpened += OnEntryBarOpened;
        Positions.Closed += OnPositionClosed;
        Timer.Start(TimerSeconds);

        if (srBars.Count < SRLookbackBars)
        {
            srBars.LoadMoreHistoryAsync();
        }

        if (entryBars.Count < SRLookbackBars * srMinutes / entryMinutes)
        {
            entryBars.LoadMoreHistoryAsync();
        }

        Print(
            "SRPending started: symbol={0}, SR={1}, Entry={2}, trading={3}, maxActive={4}",
            targetSymbol.Name,
            SrTimeframe.ShortName,
            EntryTimeframe.ShortName,
            EnableTrading,
            MaxActiveTrades);
    }

    /// <summary>
    /// 停止 cBot 时释放事件订阅和定时器；已有服务器 SL/TP 保持有效。
    /// </summary>
    protected override void OnStop()
    {
        if (entryBars is not null)
        {
            entryBars.BarOpened -= OnEntryBarOpened;
        }

        Positions.Closed -= OnPositionClosed;
        Timer.Stop();
        SaveState();
    }

    /// <summary>
    /// 每个进场周期新 K 线开盘时执行一次有界信号评估。
    /// </summary>
    /// <param name="args">新 K 线开盘事件参数。</param>
    private void OnEntryBarOpened(BarOpenedEventArgs args)
    {
        _ = args;
        if (operationInProgress || entryBars.Count < ATRPeriod + 2)
        {
            return;
        }

        DateTime cutoffUtc = MarketMath.AsUtc(entryBars.OpenTimes.LastValue);
        if (cutoffUtc <= lastDecisionBarTimeUtc)
        {
            return;
        }

        lastDecisionBarTimeUtc = cutoffUtc;
        if (!TryBuildAnalysisRequest(cutoffUtc, out AnalysisRequest request, out string buildError))
        {
            Print("SRPending data unavailable: {0}", buildError);
            return;
        }

        AnalysisResult result = SupportResistanceAnalyzer.Analyze(request, valuation);
        if (!result.Success || result.SelectedPlan is null)
        {
            PrintSkip(result);
            return;
        }

        TradePlan plan = result.SelectedPlan;
        Print(
            "SRPending plan: {0} {1} entry={2} SL={3} TP={4} units={5} NetRR={6:F2} zone={7} pattern={8}",
            plan.Side,
            targetSymbol.Name,
            FormatPrice(plan.EntryPrice),
            FormatPrice(plan.StopLossPrice),
            FormatPrice(plan.TakeProfitPrice),
            plan.VolumeInUnits,
            plan.NetRewardRisk,
            plan.SourceZoneId,
            plan.PatternType);

        if (!EnableTrading)
        {
            return;
        }

        if (!CanCreateNewTrade(out string gateReason))
        {
            Print("SRPending trade slot blocked: {0}", gateReason);
            return;
        }

        PlacePlan(plan);
    }

    /// <summary>
    /// 定时检查日损失、持仓保护、持仓时间和挂单有效性。
    /// </summary>
    protected override void OnTimer()
    {
        if (operationInProgress || targetSymbol is null)
        {
            return;
        }

        UpdateDailyState();
        CheckPositions();
        CheckPendingOrders();
        ReleaseFinishedLifecycle();
    }

    /// <summary>
    /// 创建用于核心算法的只读已收盘数据和参数快照。
    /// </summary>
    /// <param name="cutoffUtc">新进场 K 线开盘 UTC 时间。</param>
    /// <param name="request">成功时输出分析请求。</param>
    /// <param name="error">失败时输出原因。</param>
    /// <returns>数据满足最低分析要求时返回 true。</returns>
    private bool TryBuildAnalysisRequest(
        DateTime cutoffUtc,
        out AnalysisRequest request,
        out string error)
    {
        request = new AnalysisRequest();
        if (!TryGetTimeframeMinutes(SrTimeframe, out int srMinutes)
            || !TryGetTimeframeMinutes(EntryTimeframe, out int entryMinutes))
        {
            error = "unsupported timeframe";
            return false;
        }

        IReadOnlyList<PriceBar> h1 = CollectClosedBars(srBars, srMinutes, cutoffUtc, SRLookbackBars);
        int entryLimit = checked(SRLookbackBars * srMinutes / entryMinutes);
        IReadOnlyList<PriceBar> entries = CollectClosedBars(entryBars, entryMinutes, cutoffUtc, entryLimit);
        if (h1.Count == 0 || entries.Count == 0)
        {
            error = "no closed bars before cutoff";
            return false;
        }

        if (!TryParseUtcTime(SessionStartUTC, out TimeSpan sessionStart)
            || !TryParseUtcTime(SessionEndUTC, out TimeSpan sessionEnd))
        {
            error = "session time parse failed";
            return false;
        }

        request = new AnalysisRequest
        {
            Symbol = targetSymbol.Name,
            CutoffUtc = cutoffUtc,
            H1Bars = h1,
            EntryBars = entries,
            Bid = targetSymbol.Bid,
            Ask = targetSymbol.Ask,
            QuoteTimeUtc = MarketMath.AsUtc(Server.Time),
            SrTimeframeMinutes = srMinutes,
            EntryTimeframeMinutes = entryMinutes,
            ConsumedZoneIds = consumedZoneIds.ToArray(),
            Parameters = new AnalysisParameters
            {
                AllowBuy = AllowBuy,
                AllowSell = AllowSell,
                SrLookbackBars = SRLookbackBars,
                SwingLeft = SwingLeft,
                SwingRight = SwingRight,
                MinPivotGapBars = MinPivotGapBars,
                MinZonePivots = MinZonePivots,
                ZoneHalfWidthAtr = ZoneHalfWidthATR,
                ZoneMergeDistanceAtr = ZoneMergeDistanceATR,
                MaxZoneWidthAtr = MaxZoneWidthATR,
                MinZoneScore = MinZoneScore,
                MaxZoneAgeBars = MaxZoneAgeBars,
                MaxZoneTouches = MaxZoneTouches,
                MaxZonesPerSide = MaxZonesPerSide,
                UsePatternNecklineConfirmation = UsePatternNecklineConfirmation,
                AtrPeriod = ATRPeriod,
                InvalidationCloseBars = InvalidationCloseBars,
                InvalidationBufferAtr = InvalidationBufferATR,
                DepartureDistanceAtr = DepartureDistanceATR,
                EntryDepth = EntryDepth,
                MinEntryDistanceAtr = MinEntryDistanceATR,
                MaxEntryDistanceAtr = MaxEntryDistanceATR,
                StopBufferAtr = StopBufferATR,
                TargetBufferAtr = TargetBufferATR,
                MinStopAtr = MinStopATR,
                MaxStopAtr = MaxStopATR,
                MinNetRewardRisk = MinNetRR,
                RiskPercent = RiskPercent,
                CommissionPerLot = CommissionPerLot,
                SlippageBudgetTicks = SlippageBudgetTicks,
                SwapCostReservePerLot = SwapCostReservePerLot,
                PendingExpiryBars = PendingExpiryBars,
                MaxSpreadAtr = MaxSpreadATR,
                MaxQuoteAgeSeconds = MaxQuoteAgeSeconds,
                BrokerSafetyTicks = BrokerSafetyTicks,
                UseTrendFilter = UseTrendFilter,
                TrendFastEma = TrendFastEMA,
                TrendSlowEma = TrendSlowEMA,
                UseSessionFilter = UseSessionFilter,
                SessionStart = sessionStart,
                SessionEnd = sessionEnd
            }
        };
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// 发送一张随单携带绝对 SL/TP 和服务器到期时间的限价单。
    /// </summary>
    /// <param name="plan">已冻结交易计划。</param>
    private void PlacePlan(TradePlan plan)
    {
        if (!IsValidProtection(plan.Side, plan.EntryPrice, plan.StopLossPrice, plan.TakeProfitPrice))
        {
            Print("SRPending rejected invalid protection before send.");
            return;
        }

        string label = StrategyLabel + "|" + plan.PlanId;
        string comment = "p" + plan.PlanId.Substring(0, Math.Min(8, plan.PlanId.Length));
        operationInProgress = true;
        try
        {
            TradeResult result = PlaceLimitOrder(
                plan.Side == TradeSide.Buy ? TradeType.Buy : TradeType.Sell,
                targetSymbol.Name,
                plan.VolumeInUnits,
                plan.EntryPrice,
                label,
                plan.StopLossPrice,
                plan.TakeProfitPrice,
                ProtectionType.Absolute,
                plan.ExpiryUtc,
                comment);

            if (!result.IsSuccessful || result.PendingOrder is null)
            {
                Print("SRPending order rejected: {0}", result.Error);
                return;
            }

            PendingOrder pending = result.PendingOrder;
            bool protectionOk = pending.StopLoss.HasValue
                && pending.TakeProfit.HasValue
                && pending.ExpirationTime.HasValue
                && MarketMath.AreSameTick(pending.StopLoss.Value, plan.StopLossPrice, targetSymbol.TickSize)
                && MarketMath.AreSameTick(pending.TakeProfit.Value, plan.TakeProfitPrice, targetSymbol.TickSize);
            if (!protectionOk)
            {
                errorLocked = true;
                Print("SRPending server protection mismatch; cancelling order {0}.", pending.Id);
                CancelPendingOrder(pending);
                return;
            }

            activeZoneId = plan.SourceZoneId;
            SaveState();
            Print("SRPending pending order accepted: id={0}, label={1}", pending.Id, pending.Label);
        }
        catch (Exception exception)
        {
            errorLocked = true;
            Print("SRPending send exception: {0}", exception.Message);
        }
        finally
        {
            operationInProgress = false;
        }
    }

    /// <summary>
    /// 检查自有持仓止损、持仓时间、日损失锁定和异常关闭状态。
    /// </summary>
    private void CheckPositions()
    {
        foreach (Position position in Positions.ToArray())
        {
            if (!IsOwnPosition(position) || !string.Equals(position.SymbolName, targetSymbol.Name, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(activeZoneId) && consumedZoneIds.Add(activeZoneId))
            {
                SaveState();
            }

            bool stopMissing = !position.StopLoss.HasValue;
            bool directionInvalid = position.StopLoss.HasValue
                && ((position.TradeType == TradeType.Buy && position.StopLoss.Value >= position.EntryPrice)
                    || (position.TradeType == TradeType.Sell && position.StopLoss.Value <= position.EntryPrice));
            bool timeExit = MaxHoldingBars > 0
                && TryGetTimeframeMinutes(EntryTimeframe, out int entryMinutes)
                && MarketMath.AsUtc(Server.Time) >= MarketMath.AsUtc(position.EntryTime)
                    .AddMinutes((double)MaxHoldingBars * entryMinutes);

            if ((stopMissing || directionInvalid || timeExit || dailyLocked)
                && closeRequestedPositionIds.Add(position.Id))
            {
                if (stopMissing || directionInvalid)
                {
                    errorLocked = true;
                }

                try
                {
                    TradeResult result = ClosePosition(position);
                    Print(
                        "SRPending close position {0}: success={1}, error={2}, reason={3}",
                        position.Id,
                        result.IsSuccessful,
                        result.Error,
                        stopMissing ? "STOP_MISSING" : directionInvalid ? "STOP_INVALID" : timeExit ? "TIME_EXIT" : "DAILY_LOCK");
                }
                catch (Exception exception)
                {
                    Print("SRPending close position exception: {0}", exception.Message);
                }
            }
        }
    }

    /// <summary>
    /// 撤销缺少服务器到期、以及当前风控条件不再允许的自有挂单。
    /// </summary>
    private void CheckPendingOrders()
    {
        foreach (PendingOrder order in PendingOrders.ToArray())
        {
            if (!IsOwnPending(order) || !string.Equals(order.SymbolName, targetSymbol.Name, StringComparison.Ordinal))
            {
                continue;
            }

            bool blocked = dailyLocked
                || errorLocked
                || MarketMath.AsUtc(Server.Time) < pauseUntilUtc
                || !order.ExpirationTime.HasValue
                || IsSessionClosed()
                || IsSpreadTooHigh();
            if (!blocked)
            {
                continue;
            }

            try
            {
                TradeResult result = CancelPendingOrder(order);
                Print("SRPending cancel {0}: success={1}, error={2}", order.Id, result.IsSuccessful, result.Error);
            }
            catch (Exception exception)
            {
                Print("SRPending cancel exception: {0}", exception.Message);
            }
        }
    }

    /// <summary>
    /// 在确认没有自有挂单和持仓后释放唯一交易生命周期。
    /// </summary>
    private void ReleaseFinishedLifecycle()
    {
        bool ownPending = PendingOrders.Any(IsOwnPending);
        bool ownPosition = Positions.Any(IsOwnPosition);
        if (ownPending || ownPosition)
        {
            return;
        }

        closeRequestedPositionIds.Clear();
        if (!string.IsNullOrEmpty(activeZoneId))
        {
            activeZoneId = string.Empty;
            SaveState();
        }
    }

    /// <summary>
    /// 判断是否允许创建新的唯一交易生命周期。
    /// </summary>
    /// <param name="reason">不允许时输出原因。</param>
    /// <returns>全部门禁通过时返回 true。</returns>
    private bool CanCreateNewTrade(out string reason)
    {
        if (!EnableTrading)
        {
            reason = "EnableTrading=false";
            return false;
        }

        if (operationInProgress)
        {
            reason = "operation in progress";
            return false;
        }

        if (errorLocked)
        {
            reason = "error locked";
            return false;
        }

        if (dailyLocked)
        {
            reason = "daily loss locked";
            return false;
        }

        if (MarketMath.AsUtc(Server.Time) < pauseUntilUtc)
        {
            reason = "consecutive-loss pause";
            return false;
        }

        if (IsSessionClosed())
        {
            reason = "session closed";
            return false;
        }

        if (IsSpreadTooHigh())
        {
            reason = "spread high";
            return false;
        }

        if (PendingOrders.Any(IsOwnPending) || Positions.Any(IsOwnPosition))
        {
            reason = "own lifecycle active";
            return false;
        }

        if (HasExternalExposure())
        {
            reason = "external same-symbol exposure";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    /// <summary>
    /// 根据当前 UTC 日期更新账户权益基线和日损失锁定。
    /// </summary>
    private void UpdateDailyState()
    {
        DateTime currentUtc = MarketMath.AsUtc(Server.Time);
        if (dayStartUtc.Date != currentUtc.Date)
        {
            dayStartUtc = currentUtc.Date;
            dayStartEquity = Account.Equity;
            dailyLocked = false;
            SaveState();
        }

        if (!dailyLocked
            && dayStartEquity > 0
            && MaxDailyLossPercent > 0
            && Account.Equity <= dayStartEquity * (1 - (MaxDailyLossPercent / 100.0)))
        {
            dailyLocked = true;
            SaveState();
            Print("SRPending DAILY_LOCKED: dayStartEquity={0:F2}, equity={1:F2}", dayStartEquity, Account.Equity);
        }
    }

    /// <summary>
    /// 处理自有持仓关闭并更新连续亏损暂停。
    /// </summary>
    /// <param name="args">持仓关闭事件参数。</param>
    private void OnPositionClosed(PositionClosedEventArgs args)
    {
        if (!IsOwnPosition(args.Position))
        {
            return;
        }

        closeRequestedPositionIds.Remove(args.Position.Id);
        double netProfit = args.Position.NetProfit;
        if (netProfit < 0)
        {
            consecutiveLosses++;
        }
        else if (netProfit > 0)
        {
            consecutiveLosses = 0;
        }

        if (consecutiveLosses >= MaxConsecutiveLosses
            && TryGetTimeframeMinutes(EntryTimeframe, out int entryMinutes))
        {
            pauseUntilUtc = MarketMath.AsUtc(Server.Time).AddMinutes((double)PauseBarsAfterLosses * entryMinutes);
        }

        SaveState();
        Print("SRPending position closed: id={0}, net={1:F2}, consecutiveLosses={2}", args.Position.Id, netProfit, consecutiveLosses);
    }

    /// <summary>
    /// 判断当前 UTC 时间是否在允许交易时段外。
    /// </summary>
    /// <returns>启用时段过滤且当前在时段外时返回 true。</returns>
    private bool IsSessionClosed()
    {
        if (!UseSessionFilter
            || !TryParseUtcTime(SessionStartUTC, out TimeSpan start)
            || !TryParseUtcTime(SessionEndUTC, out TimeSpan end))
        {
            return false;
        }

        return !MarketMath.IsWithinSession(MarketMath.AsUtc(Server.Time), start, end);
    }

    /// <summary>
    /// 判断当前点差是否超过 ATR 比例上限。
    /// </summary>
    /// <returns>点差不可用或超过上限时返回 true。</returns>
    private bool IsSpreadTooHigh()
    {
        IReadOnlyList<PriceBar> entries = CollectClosedBars(
            entryBars,
            TryGetTimeframeMinutes(EntryTimeframe, out int minutes) ? minutes : 15,
            MarketMath.AsUtc(entryBars.OpenTimes.LastValue),
            Math.Max(ATRPeriod + 2, 20));
        if (entries.Count < ATRPeriod + 2)
        {
            return true;
        }

        double[] atr = MarketMath.CalculateAtr(entries, ATRPeriod);
        double latestAtr = atr[atr.Length - 1];
        if (!MarketMath.IsFinite(latestAtr) || latestAtr <= 0)
        {
            return true;
        }

        return targetSymbol.Ask - targetSymbol.Bid > MaxSpreadATR * latestAtr;
    }

    /// <summary>
    /// 判断账本中是否已有其他策略在同品种上的挂单或持仓。
    /// </summary>
    /// <returns>发现外部同品种暴露时返回 true。</returns>
    private bool HasExternalExposure()
    {
        bool externalPending = PendingOrders.Any(order =>
            string.Equals(order.SymbolName, targetSymbol.Name, StringComparison.Ordinal)
            && !IsOwnPending(order));
        bool externalPosition = Positions.Any(position =>
            string.Equals(position.SymbolName, targetSymbol.Name, StringComparison.Ordinal)
            && !IsOwnPosition(position));
        return externalPending || externalPosition;
    }

    /// <summary>
    /// 判断挂单是否属于当前策略标签前缀。
    /// </summary>
    /// <param name="order">待判断挂单。</param>
    /// <returns>属于当前策略时返回 true。</returns>
    private static bool IsOwnPending(PendingOrder order)
    {
        return order.Label.StartsWith(StrategyLabel + "|", StringComparison.Ordinal);
    }

    /// <summary>
    /// 判断持仓是否属于当前策略标签前缀。
    /// </summary>
    /// <param name="position">待判断持仓。</param>
    /// <returns>属于当前策略时返回 true。</returns>
    private static bool IsOwnPosition(Position position)
    {
        return position.Label.StartsWith(StrategyLabel + "|", StringComparison.Ordinal);
    }

    /// <summary>
    /// 验证挂单随单保护的绝对价格和方向。
    /// </summary>
    /// <param name="side">方向。</param>
    /// <param name="entry">入场价。</param>
    /// <param name="stopLoss">止损价。</param>
    /// <param name="takeProfit">止盈价。</param>
    /// <returns>SL/TP 均有效且位于正确方向时返回 true。</returns>
    private static bool IsValidProtection(TradeSide side, double entry, double stopLoss, double takeProfit)
    {
        if (!MarketMath.IsFinite(entry)
            || !MarketMath.IsFinite(stopLoss)
            || !MarketMath.IsFinite(takeProfit)
            || stopLoss <= 0
            || takeProfit <= 0)
        {
            return false;
        }

        return side == TradeSide.Buy
            ? stopLoss < entry && takeProfit > entry
            : stopLoss > entry && takeProfit < entry;
    }

    /// <summary>
    /// 从 cTrader Bars 提取截止时间前已收盘的 K 线。
    /// </summary>
    /// <param name="bars">数据源。</param>
    /// <param name="timeframeMinutes">周期分钟数。</param>
    /// <param name="cutoffUtc">决策截止 UTC 时间。</param>
    /// <param name="maxBars">最多保留的最近根数。</param>
    /// <returns>按时间升序排列的已收盘 K 线。</returns>
    private static IReadOnlyList<PriceBar> CollectClosedBars(
        Bars bars,
        int timeframeMinutes,
        DateTime cutoffUtc,
        int maxBars)
    {
        if (bars is null || bars.Count == 0 || maxBars <= 0)
        {
            return Array.Empty<PriceBar>();
        }

        int startIndex = Math.Max(0, bars.Count - maxBars);
        List<PriceBar> result = new();
        for (int index = startIndex; index < bars.Count; index++)
        {
            DateTime openUtc = MarketMath.AsUtc(bars.OpenTimes[index]);
            if (openUtc.AddMinutes(timeframeMinutes) > cutoffUtc)
            {
                continue;
            }

            result.Add(new PriceBar(
                openUtc,
                bars.OpenPrices[index],
                bars.HighPrices[index],
                bars.LowPrices[index],
                bars.ClosePrices[index],
                bars.TickVolumes[index]));
        }

        return result;
    }

    /// <summary>
    /// 将支持的固定周期映射为分钟数。
    /// </summary>
    /// <param name="timeframe">cTrader 周期。</param>
    /// <param name="minutes">成功时输出分钟数。</param>
    /// <returns>属于支持的固定分钟周期时返回 true。</returns>
    private static bool TryGetTimeframeMinutes(TimeFrame timeframe, out int minutes)
    {
        minutes = 0;
        string name = timeframe.ShortName.ToUpperInvariant();
        if (name.StartsWith("M", StringComparison.Ordinal)
            && int.TryParse(name.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int minuteValue))
        {
            minutes = minuteValue;
            return minutes > 0;
        }

        if (name.StartsWith("H", StringComparison.Ordinal)
            && int.TryParse(name.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int hourValue))
        {
            minutes = hourValue * 60;
            return minutes > 0;
        }

        return false;
    }

    /// <summary>
    /// 解析 HH:mm 格式 UTC 时间。
    /// </summary>
    /// <param name="value">时间文本。</param>
    /// <param name="time">成功时输出时间。</param>
    /// <returns>格式有效时返回 true。</returns>
    private static bool TryParseUtcTime(string value, out TimeSpan time)
    {
        return TimeSpan.TryParseExact(value, @"hh\:mm", CultureInfo.InvariantCulture, out time);
    }

    /// <summary>
    /// 校验本次运行参数和硬约束。
    /// </summary>
    /// <param name="error">失败时输出原因。</param>
    /// <returns>配置有效时返回 true。</returns>
    private bool ValidateParameters(out string error)
    {
        if (!TryGetTimeframeMinutes(SrTimeframe, out int srMinutes)
            || !TryGetTimeframeMinutes(EntryTimeframe, out int entryMinutes))
        {
            error = "SR and entry timeframes must be fixed minute/hour periods.";
            return false;
        }

        if (srMinutes < entryMinutes || srMinutes % entryMinutes != 0)
        {
            error = "SR timeframe must be greater than or equal to entry and divisible by it.";
            return false;
        }

        if (SRLookbackBars <= MaxZoneAgeBars + SwingLeft + SwingRight)
        {
            error = "SRLookbackBars must exceed MaxZoneAgeBars + SwingLeft + SwingRight.";
            return false;
        }

        if (MinEntryDistanceATR < 0
            || MaxEntryDistanceATR < MinEntryDistanceATR
            || MinStopATR <= 0
            || MaxStopATR < MinStopATR
            || EntryDepth < 0
            || EntryDepth > 1
            || RiskPercent <= 0
            || !MarketMath.IsFinite(CommissionPerLot))
        {
            error = "price distance, entry depth or risk parameters are invalid.";
            return false;
        }

        if (EnableTrading && CommissionPerLot < 0)
        {
            error = "CommissionPerLot must be configured before enabling trading.";
            return false;
        }

        if (UseSessionFilter
            && (!TryParseUtcTime(SessionStartUTC, out _) || !TryParseUtcTime(SessionEndUTC, out _)))
        {
            error = "SessionStartUTC and SessionEndUTC must use HH:mm.";
            return false;
        }

        if (TrendFastEMA >= TrendSlowEMA)
        {
            error = "TrendFastEMA must be lower than TrendSlowEMA.";
            return false;
        }

        if (TimerSeconds < 1 || MaxHoldingBars < 0)
        {
            error = "TimerSeconds or MaxHoldingBars is invalid.";
            return false;
        }

        if (string.Equals(LogLevel, "NONE", StringComparison.OrdinalIgnoreCase))
        {
            error = "LogLevel NONE is not supported because safety audit must remain enabled.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    /// <summary>
    /// 初始化或恢复 UTC 日基线、连亏计数和已消耗区域。
    /// </summary>
    private void LoadState()
    {
        string consumed = LocalStorage.GetString(statePrefix + "ConsumedZones", LocalStorageScope.Type);
        if (!string.IsNullOrWhiteSpace(consumed))
        {
            foreach (string zoneId in consumed.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                consumedZoneIds.Add(zoneId.Trim());
            }
        }

        activeZoneId = LocalStorage.GetString(statePrefix + "ActiveZone", LocalStorageScope.Type) ?? string.Empty;

        string losses = LocalStorage.GetString(statePrefix + "ConsecutiveLosses", LocalStorageScope.Type);
        if (int.TryParse(losses, NumberStyles.Integer, CultureInfo.InvariantCulture, out int savedLosses))
        {
            consecutiveLosses = Math.Max(0, savedLosses);
        }

        string pause = LocalStorage.GetString(statePrefix + "PauseUntilUtc", LocalStorageScope.Type);
        if (DateTime.TryParse(
            pause,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTime savedPause))
        {
            pauseUntilUtc = MarketMath.AsUtc(savedPause);
        }
    }

    /// <summary>
    /// 初始化当前 UTC 交易日的账户权益基线。
    /// </summary>
    private void InitializeDailyState()
    {
        DateTime currentUtc = MarketMath.AsUtc(Server.Time);
        string savedDate = LocalStorage.GetString(statePrefix + "DayStartUtc", LocalStorageScope.Type);
        string savedEquity = LocalStorage.GetString(statePrefix + "DayStartEquity", LocalStorageScope.Type);
        if (DateTime.TryParse(
                savedDate,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTime parsedDate)
            && parsedDate.Date == currentUtc.Date
            && double.TryParse(
                savedEquity,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsedEquity)
            && parsedEquity > 0)
        {
            dayStartUtc = MarketMath.AsUtc(parsedDate);
            dayStartEquity = parsedEquity;
            return;
        }

        dayStartUtc = currentUtc.Date;
        dayStartEquity = Account.Equity;
        dailyLocked = false;
        SaveState();
    }

    /// <summary>
    /// 持久化区域消耗、活动区域、日基线及连亏暂停状态。
    /// </summary>
    private void SaveState()
    {
        if (string.IsNullOrEmpty(statePrefix))
        {
            return;
        }

        LocalStorage.SetString(
            statePrefix + "ConsumedZones",
            string.Join("\n", consumedZoneIds.OrderBy(static id => id, StringComparer.Ordinal)),
            LocalStorageScope.Type);
        LocalStorage.SetString(statePrefix + "ActiveZone", activeZoneId, LocalStorageScope.Type);
        LocalStorage.SetString(
            statePrefix + "ConsecutiveLosses",
            consecutiveLosses.ToString(CultureInfo.InvariantCulture),
            LocalStorageScope.Type);
        LocalStorage.SetString(
            statePrefix + "PauseUntilUtc",
            pauseUntilUtc.ToString("O", CultureInfo.InvariantCulture),
            LocalStorageScope.Type);
        LocalStorage.SetString(
            statePrefix + "DayStartUtc",
            dayStartUtc.ToString("O", CultureInfo.InvariantCulture),
            LocalStorageScope.Type);
        LocalStorage.SetString(
            statePrefix + "DayStartEquity",
            dayStartEquity.ToString("R", CultureInfo.InvariantCulture),
            LocalStorageScope.Type);
        LocalStorage.Flush(LocalStorageScope.Type);
    }

    /// <summary>
    /// 输出带稳定原因码的跳过信息。
    /// </summary>
    /// <param name="result">分析结果。</param>
    private void PrintSkip(AnalysisResult result)
    {
        string rejection = result.Rejections.Count == 0
            ? string.Empty
            : result.Rejections[0].ZoneId + ":" + result.Rejections[0].ReasonCode;
        Print("SRPending skip: reason={0}, detail={1}, rejection={2}", result.ReasonCode, result.Message, rejection);
    }

    /// <summary>
    /// 按品种小数位输出绝对价格。
    /// </summary>
    /// <param name="price">价格。</param>
    /// <returns>固定小数位文本。</returns>
    private string FormatPrice(double price)
    {
        return MarketMath.FormatPrice(price, targetSymbol.Digits);
    }
}
