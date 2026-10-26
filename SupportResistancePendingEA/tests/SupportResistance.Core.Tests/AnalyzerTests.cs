using System;
using System.Collections.Generic;
using System.Linq;
using SupportResistance.Core;
using Xunit;

namespace SupportResistance.Core.Tests;

/// <summary>
/// 验证摆动确认、W 底支撑、M 顶阻力、颈线和计划风险的核心行为。
/// </summary>
public sealed class AnalyzerTests
{
    /// <summary>
    /// 右侧确认 K 线尚未收盘时，摆动点不得提前输出。
    /// </summary>
    [Fact]
    public void SwingDetector_DoesNotUseUnconfirmedRightBars()
    {
        DateTime start = new(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc);
        PriceBar[] bars =
        {
            Bar(start, 100.0),
            Bar(start.AddHours(1), 101.0),
            Bar(start.AddHours(2), 103.0),
            Bar(start.AddHours(3), 102.0)
        };
        DateTime cutoff = start.AddHours(3);
        IReadOnlyList<SwingPoint> pivots = SwingDetector.Detect(
            bars,
            new AnalysisParameters
            {
                SwingLeft = 1,
                SwingRight = 1,
                MinPivotGapBars = 1,
                SrLookbackBars = 200,
                MaxZoneAgeBars = 120
            },
            60,
            cutoff,
            0.01);

        Assert.DoesNotContain(pivots, point => point.PivotTimeUtc == start.AddHours(2));
    }

    /// <summary>
    /// W 底颈线突破后即使价格回踩到颈线下方，只要区域未失效，计划仍应成立。
    /// </summary>
    [Fact]
    public void Analyzer_WBottomSupport_PlanSurvivesRetestBelowNeckline()
    {
        DateTime start = new(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc);
        double[] closes =
        {
            100.0, 100.2, 100.4, 100.6, 100.8,
            101.2, 100.5, 99.4, 98.5, 98.0,
            99.1, 100.5, 102.0, 100.9, 99.5, 98.1,
            99.4, 101.0, 102.8, 103.5, 104.2, 105.0,
            105.8, 106.5, 105.2, 104.8, 105.7, 106.5,
            105.0, 104.0, 103.2, 102.4, 101.5, 100.6,
            100.0, 99.6, 99.2, 99.0, 99.2, 99.4
        };
        AnalysisRequest request = CreateRequest(start, closes, withPatternFilter: true, bid: 98.30, ask: 98.35);
        LinearInstrumentValuation valuation = CreateValuation();

        AnalysisResult result = SupportResistanceAnalyzer.Analyze(request, valuation);

        Assert.True(result.Success, result.ReasonCode + ": " + result.Message);
        Assert.NotNull(result.SelectedPlan);
        Assert.Equal(TradeSide.Buy, result.SelectedPlan!.Side);
        Assert.Equal(PatternType.WBottomSupport, result.SelectedPlan.PatternType);
        Assert.True(request.EntryBars[^1].Close < result.SelectedPlan.NecklinePrice);
        Assert.True(result.SelectedPlan.StopLossPrice < result.SelectedPlan.EntryPrice);
        Assert.True(result.SelectedPlan.TakeProfitPrice > result.SelectedPlan.EntryPrice);
        Assert.InRange(result.SelectedPlan.PlannedRiskAmount, 0, 50.0000001);
        ZoneSnapshot source = result.Zones.Single(zone => zone.ZoneId == result.SelectedPlan.SourceZoneId);
        Assert.NotEqual(default, source.NecklineConfirmedAtUtc);
    }

    /// <summary>
    /// M 顶颈线跌破后即使价格反抽到颈线上方，仍可形成阻力 Sell Limit 计划。
    /// </summary>
    [Fact]
    public void Analyzer_MTopResistance_PlanSurvivesRetestAboveNeckline()
    {
        DateTime start = new(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc);
        double[] closes =
        {
            100.4, 100.6, 100.8, 101.0, 100.0,
            99.9, 100.5, 101.2, 102.0, 103.0,
            104.0, 105.0, 106.0, 106.5, 105.4,
            104.3, 103.0, 102.5, 103.2, 104.5,
            105.6, 106.7, 105.4, 104.2, 103.0,
            101.8, 102.4, 103.0, 103.8, 104.4,
            104.9, 105.2, 105.0, 105.1, 105.0,
            104.9, 105.0, 105.1, 105.0, 104.9
        };
        AnalysisRequest request = CreateRequest(start, closes, withPatternFilter: true, bid: 106.30, ask: 106.35);
        LinearInstrumentValuation valuation = CreateValuation();

        AnalysisResult result = SupportResistanceAnalyzer.Analyze(request, valuation);

        Assert.True(result.Success, result.ReasonCode + ": " + result.Message);
        Assert.NotNull(result.SelectedPlan);
        Assert.Equal(TradeSide.Sell, result.SelectedPlan!.Side);
        Assert.Equal(PatternType.MTopResistance, result.SelectedPlan.PatternType);
        Assert.True(request.EntryBars[^1].Close > result.SelectedPlan.NecklinePrice);
        Assert.True(result.SelectedPlan.StopLossPrice > result.SelectedPlan.EntryPrice);
        Assert.True(result.SelectedPlan.TakeProfitPrice < result.SelectedPlan.EntryPrice);
    }

    /// <summary>
    /// 启用形态过滤但区域没有 W 底/M 顶时，必须返回形态缺失原因。
    /// </summary>
    [Fact]
    public void Analyzer_PatternFilter_RequiresPattern()
    {
        DateTime start = new(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc);
        double[] closes =
        {
            100.0, 100.2, 100.4, 100.6, 100.8,
            101.0, 101.2, 101.4, 101.6, 101.8,
            102.0, 102.2, 102.4, 102.6, 102.8,
            103.0, 103.2, 103.4, 103.6, 103.8,
            104.0, 104.2, 104.4, 104.6, 104.8,
            105.0, 105.2, 105.4, 105.6, 105.8
        };
        AnalysisRequest request = CreateRequest(start, closes, withPatternFilter: true, bid: 105.75, ask: 105.80);
        LinearInstrumentValuation valuation = CreateValuation();

        AnalysisResult result = SupportResistanceAnalyzer.Analyze(request, valuation);

        Assert.False(result.Success);
        Assert.Equal(ReasonCodes.NoZone, result.ReasonCode);
    }

    /// <summary>
    /// 创建一组具有固定波动区间的 H1 和 M15 K 线。
    /// </summary>
    /// <param name="startUtc">首根 H1 开盘 UTC 时间。</param>
    /// <param name="h1Closes">40 根 H1 收盘价。</param>
    /// <param name="withPatternFilter">是否启用 W/M 颈线过滤。</param>
    /// <param name="bid">最后报价 Bid。</param>
    /// <param name="ask">最后报价 Ask。</param>
    /// <returns>分析请求。</returns>
    private static AnalysisRequest CreateRequest(
        DateTime startUtc,
        IReadOnlyList<double> h1Closes,
        bool withPatternFilter,
        double bid,
        double ask)
    {
        List<PriceBar> h1Bars = h1Closes.Select((close, index) => Bar(startUtc.AddHours(index), close)).ToList();
        DateTime cutoff = startUtc.AddHours(h1Closes.Count);
        List<PriceBar> entryBars = new();
        int entryIndex = 0;
        for (DateTime open = startUtc; open < cutoff; open = open.AddMinutes(15))
        {
            double close = h1Closes[Math.Min(entryIndex / 4, h1Closes.Count - 1)];
            entryBars.Add(Bar(open, close, 0.15));
            entryIndex++;
        }

        return new AnalysisRequest
        {
            Symbol = "TEST",
            CutoffUtc = cutoff,
            H1Bars = h1Bars,
            EntryBars = entryBars,
            Bid = bid,
            Ask = ask,
            QuoteTimeUtc = cutoff.AddSeconds(-1),
            SrTimeframeMinutes = 60,
            EntryTimeframeMinutes = 15,
            Parameters = BaseParameters(withPatternFilter)
        };
    }

    /// <summary>
    /// 创建适合短样本测试的分析参数。
    /// </summary>
    /// <param name="withPatternFilter">是否启用 W/M 颈线过滤。</param>
    /// <returns>分析参数。</returns>
    private static AnalysisParameters BaseParameters(bool withPatternFilter)
    {
        return new AnalysisParameters
        {
            AllowBuy = true,
            AllowSell = true,
            SrLookbackBars = 200,
            SwingLeft = 1,
            SwingRight = 1,
            MinPivotGapBars = 1,
            MinZonePivots = 2,
            ZoneHalfWidthAtr = 0.10,
            ZoneMergeDistanceAtr = 0.25,
            MaxZoneWidthAtr = 0.60,
            MinZoneScore = 60,
            MaxZoneAgeBars = 120,
            MaxZoneTouches = 4,
            MaxZonesPerSide = 30,
            UsePatternNecklineConfirmation = withPatternFilter,
            AtrPeriod = 5,
            InvalidationCloseBars = 2,
            InvalidationBufferAtr = 0.10,
            DepartureDistanceAtr = 0.25,
            EntryDepth = 0.25,
            MinEntryDistanceAtr = 0.25,
            MaxEntryDistanceAtr = 1.50,
            StopBufferAtr = 0.25,
            TargetBufferAtr = 0.10,
            MinStopAtr = 0.50,
            MaxStopAtr = 2.50,
            MinNetRewardRisk = 1.80,
            RiskPercent = 0.50,
            CommissionPerLot = 7,
            SlippageBudgetTicks = 2,
            SwapCostReservePerLot = 0,
            PendingExpiryBars = 8,
            MaxSpreadAtr = 1.00,
            MaxQuoteAgeSeconds = 5,
            BrokerSafetyTicks = 2,
            UseTrendFilter = false,
            UseSessionFilter = false
        };
    }

    /// <summary>
    /// 创建用于计划的线性估值；每手等于 100 units，每 1.0 价格变动等于 100 账户货币。
    /// </summary>
    /// <returns>测试估值。</returns>
    private static LinearInstrumentValuation CreateValuation()
    {
        return new LinearInstrumentValuation(
            tickSize: 0.01,
            pipSize: 0.01,
            volumeInUnitsMin: 1,
            volumeInUnitsMax: 100000,
            volumeInUnitsStep: 1,
            volumeInUnitsPerLot: 100,
            accountValuePerPriceUnitPerLot: 100,
            commissionPerLot: 7,
            swapPerLot: 0,
            accountBalance: 10000,
            accountEquity: 10000,
            freeMargin: 10000);
    }

    /// <summary>
    /// 创建带有固定高低点扩展的 K 线。
    /// </summary>
    /// <param name="openTimeUtc">开盘 UTC 时间。</param>
    /// <param name="close">收盘价。</param>
    /// <param name="padding">高低点相对收盘价的扩展值。</param>
    /// <returns>K 线。</returns>
    private static PriceBar Bar(DateTime openTimeUtc, double close, double padding = 0.20)
    {
        return new PriceBar(
            openTimeUtc,
            close,
            close + padding,
            close - padding,
            close);
    }
}
