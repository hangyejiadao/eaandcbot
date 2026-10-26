using System;
using System.Collections.Generic;
using System.Linq;

namespace SupportResistance.Core;

/// <summary>
/// 执行支撑阻力、W 底/M 顶、触碰失效和交易计划的纯离线分析。
/// </summary>
public static class SupportResistanceAnalyzer
{
    /// <summary>
    /// 对一次已收盘数据快照执行完整因果回放并返回唯一计划。
    /// </summary>
    /// <param name="request">市场数据、参数和决策截止时间。</param>
    /// <param name="valuation">品种规格与金额估值。</param>
    /// <returns>区域、候选计划、拒绝原因和最终计划。</returns>
    /// <exception cref="ArgumentNullException">请求或估值对象为空时抛出。</exception>
    public static AnalysisResult Analyze(AnalysisRequest request, IInstrumentValuation valuation)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (valuation is null)
        {
            throw new ArgumentNullException(nameof(valuation));
        }

        string parameterFailure = ValidateParameters(request.Parameters);
        if (parameterFailure.Length > 0)
        {
            return EmptyResult(ReasonCodes.DataUnavailable, parameterFailure);
        }

        if (valuation.TickSize <= 0 || valuation.PipSize <= 0)
        {
            return EmptyResult(ReasonCodes.ValuationUnavailable, "tickSize 或 pipSize 无效。");
        }

        DateTime cutoff = MarketMath.AsUtc(request.CutoffUtc);
        IReadOnlyList<PriceBar> h1Bars = TrimClosedBars(request.H1Bars, cutoff, request.SrTimeframeMinutes);
        IReadOnlyList<PriceBar> entryBars = TrimClosedBars(request.EntryBars, cutoff, request.EntryTimeframeMinutes);
        if (!MarketMath.TryValidateBars(h1Bars, out string h1Failure))
        {
            return EmptyResult(ReasonCodes.DataUnavailable, "H1 数据不可用：" + h1Failure);
        }

        if (!MarketMath.TryValidateBars(entryBars, out string entryFailure))
        {
            return EmptyResult(ReasonCodes.DataUnavailable, "进场周期数据不可用：" + entryFailure);
        }

        int minimumH1Bars = Math.Max(
            request.Parameters.AtrPeriod + 2,
            request.Parameters.SwingLeft + request.Parameters.SwingRight + 2);
        if (h1Bars.Count < minimumH1Bars)
        {
            return EmptyResult(ReasonCodes.DataUnavailable, "H1 历史根数不足。");
        }

        if (entryBars.Count < request.Parameters.AtrPeriod + 2)
        {
            return EmptyResult(ReasonCodes.DataUnavailable, "进场周期历史根数不足。");
        }

        double[] h1Atr = MarketMath.CalculateAtr(h1Bars, request.Parameters.AtrPeriod);
        double[] entryAtr = MarketMath.CalculateAtr(entryBars, request.Parameters.AtrPeriod);
        double latestEntryAtr = entryAtr[entryAtr.Length - 1];
        if (!MarketMath.IsFinite(latestEntryAtr) || latestEntryAtr <= 0)
        {
            return EmptyResult(ReasonCodes.DataUnavailable, "ATR_ENTRY 不可用。");
        }

        if (!MarketMath.IsFinite(request.Bid)
            || !MarketMath.IsFinite(request.Ask)
            || request.Bid <= 0
            || request.Ask <= 0
            || request.Ask < request.Bid)
        {
            return EmptyResult(ReasonCodes.DataUnavailable, "Bid/Ask 报价无效。");
        }

        bool trendAllowsBuy = true;
        bool trendAllowsSell = true;
        string? marketBlockReason = null;
        string marketBlockMessage = string.Empty;
        if (request.Parameters.UseTrendFilter)
        {
            (bool available, bool allowBuy, bool allowSell) = EvaluateTrend(h1Bars, request.Parameters);
            if (!available)
            {
                marketBlockReason = ReasonCodes.DataUnavailable;
                marketBlockMessage = "趋势 EMA 数据不可用。";
            }
            else
            {
                trendAllowsBuy = allowBuy;
                trendAllowsSell = allowSell;
                if (!allowBuy && !allowSell)
                {
                    marketBlockReason = ReasonCodes.TrendBlock;
                    marketBlockMessage = "EMA 方向不一致或价格位于均线中性区。";
                }
            }
        }

        DateTime quoteTime = MarketMath.AsUtc(request.QuoteTimeUtc);
        double quoteAgeSeconds = (cutoff - quoteTime).TotalSeconds;
        if (quoteAgeSeconds > request.Parameters.MaxQuoteAgeSeconds)
        {
            marketBlockReason = ReasonCodes.QuoteStale;
            marketBlockMessage = "报价时间超过允许滞后。";
        }

        double spread = request.Ask - request.Bid;
        if (spread > request.Parameters.MaxSpreadAtr * latestEntryAtr)
        {
            marketBlockReason = ReasonCodes.SpreadHigh;
            marketBlockMessage = "点差超过 ATR_ENTRY 上限。";
        }

        if (request.Parameters.UseSessionFilter
            && !MarketMath.IsWithinSession(
                cutoff,
                request.Parameters.SessionStart,
                request.Parameters.SessionEnd))
        {
            marketBlockReason = ReasonCodes.SessionClosed;
            marketBlockMessage = "当前 UTC 时间不在允许交易时段。";
        }

        IReadOnlyList<SwingPoint> pivots = SwingDetector.Detect(
            h1Bars,
            request.Parameters,
            request.SrTimeframeMinutes,
            cutoff,
            valuation.TickSize);
        ZoneTracker tracker = new(
            request.Symbol,
            request.SrTimeframeMinutes,
            request.EntryTimeframeMinutes,
            h1Bars,
            request.Parameters,
            valuation.TickSize,
            request.ConsumedZoneIds);

        List<(DateTime TimeUtc, int Kind, int Index)> events = new(pivots.Count + entryBars.Count);
        for (int index = 0; index < pivots.Count; index++)
        {
            events.Add((MarketMath.AsUtc(pivots[index].ConfirmedAtUtc), 0, index));
        }

        for (int index = 0; index < entryBars.Count; index++)
        {
            DateTime closeTime = MarketMath.AsUtc(entryBars[index].OpenTimeUtc)
                .AddMinutes(request.EntryTimeframeMinutes);
            events.Add((closeTime, 1, index));
        }

        foreach ((DateTime timeUtc, int kind, int index) in events
            .OrderBy(static item => item.TimeUtc)
            .ThenBy(static item => item.Kind)
            .ThenBy(static item => item.Index))
        {
            if (kind == 0)
            {
                SwingPoint pivot = pivots[index];
                int confirmationBarIndex = pivot.BarIndex + request.Parameters.SwingRight;
                if (confirmationBarIndex >= 0
                    && confirmationBarIndex < h1Atr.Length
                    && MarketMath.IsFinite(h1Atr[confirmationBarIndex]))
                {
                    tracker.AddPivot(pivot, h1Atr[confirmationBarIndex]);
                }
            }
            else if (MarketMath.IsFinite(entryAtr[index]))
            {
                tracker.UpdateEntryBar(entryBars[index], entryAtr[index]);
            }
        }

        IReadOnlyList<ZoneSnapshot> snapshots = tracker.CreateSnapshots(cutoff);
        if (marketBlockReason is not null)
        {
            return new AnalysisResult
            {
                Success = false,
                ReasonCode = marketBlockReason,
                Message = marketBlockMessage,
                AtrEntry = latestEntryAtr,
                Zones = snapshots,
                Rejections = Array.Empty<PlanRejection>()
            };
        }

        if (snapshots.Count == 0)
        {
            return new AnalysisResult
            {
                Success = false,
                ReasonCode = ReasonCodes.NoZone,
                Message = "没有识别到支撑阻力区域。",
                AtrEntry = latestEntryAtr,
                Zones = snapshots,
                Rejections = Array.Empty<PlanRejection>()
            };
        }

        (IReadOnlyList<TradePlan> plans, IReadOnlyList<PlanRejection> rejections) = PlanSelector.Build(
            request,
            tracker,
            valuation,
            snapshots,
            latestEntryAtr,
            trendAllowsBuy,
            trendAllowsSell);
        if (plans.Count == 0)
        {
            PlanRejection? first = rejections.FirstOrDefault();
            return new AnalysisResult
            {
                Success = false,
                ReasonCode = first?.ReasonCode ?? ReasonCodes.NoZone,
                Message = first?.Message ?? "没有合格交易计划。",
                AtrEntry = latestEntryAtr,
                Zones = snapshots,
                CandidatePlans = plans,
                Rejections = rejections
            };
        }

        return new AnalysisResult
        {
            Success = true,
            ReasonCode = ReasonCodes.Ok,
            Message = "已生成唯一交易计划。",
            AtrEntry = latestEntryAtr,
            Zones = snapshots,
            CandidatePlans = plans,
            SelectedPlan = plans[0],
            Rejections = rejections
        };
    }

    /// <summary>
    /// 按截止时间截取已经收盘的 K 线。
    /// </summary>
    /// <param name="bars">原始 K 线。</param>
    /// <param name="cutoffUtc">决策截止 UTC 时间。</param>
    /// <param name="timeframeMinutes">周期分钟数。</param>
    /// <returns>开盘时间加周期不晚于截止时间的 K 线。</returns>
    private static IReadOnlyList<PriceBar> TrimClosedBars(
        IReadOnlyList<PriceBar> bars,
        DateTime cutoffUtc,
        int timeframeMinutes)
    {
        if (bars is null)
        {
            return Array.Empty<PriceBar>();
        }

        return bars
            .Where(bar => MarketMath.IsValidBar(bar)
                && MarketMath.AsUtc(bar.OpenTimeUtc).AddMinutes(timeframeMinutes) <= cutoffUtc)
            .OrderBy(static bar => bar.OpenTimeUtc)
            .ToArray();
    }

    /// <summary>
    /// 计算并评估 EMA50/EMA200 趋势过滤。
    /// </summary>
    /// <param name="h1Bars">已收盘 H1 K 线。</param>
    /// <param name="parameters">分析参数。</param>
    /// <returns>数据是否可用，以及多空是否分别允许。</returns>
    private static (bool Available, bool AllowBuy, bool AllowSell) EvaluateTrend(
        IReadOnlyList<PriceBar> h1Bars,
        AnalysisParameters parameters)
    {
        if (h1Bars.Count < Math.Max(parameters.TrendFastEma, parameters.TrendSlowEma))
        {
            return (false, false, false);
        }

        double[] fast = MarketMath.CalculateEma(h1Bars, parameters.TrendFastEma);
        double[] slow = MarketMath.CalculateEma(h1Bars, parameters.TrendSlowEma);
        int last = h1Bars.Count - 1;
        if (!MarketMath.IsFinite(fast[last]) || !MarketMath.IsFinite(slow[last]))
        {
            return (false, false, false);
        }

        double close = h1Bars[last].Close;
        bool bullish = close > slow[last] && fast[last] > slow[last];
        bool bearish = close < slow[last] && fast[last] < slow[last];
        return (true, bullish, bearish);
    }

    /// <summary>
    /// 验证分析参数之间的边界关系。
    /// </summary>
    /// <param name="parameters">待验证参数。</param>
    /// <returns>成功时为空字符串，否则返回具体原因。</returns>
    private static string ValidateParameters(AnalysisParameters parameters)
    {
        if (parameters is null)
        {
            return "分析参数为空。";
        }

        if (parameters.SrLookbackBars < 1
            || parameters.SwingLeft < 1
            || parameters.SwingRight < 1
            || parameters.MinPivotGapBars < 1
            || parameters.MinZonePivots < 2
            || parameters.AtrPeriod < 1
            || parameters.MaxZoneAgeBars < 1
            || parameters.MaxZoneTouches < 0
            || parameters.MaxZonesPerSide < 1
            || parameters.InvalidationCloseBars < 1)
        {
            return "整数参数存在非正数或低于最小值。";
        }

        if (parameters.ZoneHalfWidthAtr < 0
            || parameters.ZoneMergeDistanceAtr < 0
            || parameters.MaxZoneWidthAtr <= 0
            || parameters.InvalidationBufferAtr < 0
            || parameters.DepartureDistanceAtr < 0
            || parameters.StopBufferAtr < 0
            || parameters.TargetBufferAtr < 0
            || parameters.MinEntryDistanceAtr < 0
            || parameters.MaxEntryDistanceAtr < parameters.MinEntryDistanceAtr
            || parameters.MinStopAtr <= 0
            || parameters.MaxStopAtr < parameters.MinStopAtr
            || parameters.RiskPercent <= 0
            || parameters.MaxSpreadAtr < 0)
        {
            return "价格比例参数或上下界无效。";
        }

        if (parameters.EntryDepth < 0 || parameters.EntryDepth > 1)
        {
            return "EntryDepth 必须位于 0 到 1。";
        }

        if (parameters.SrLookbackBars <= parameters.MaxZoneAgeBars + parameters.SwingLeft + parameters.SwingRight)
        {
            return "SrLookbackBars 不足以覆盖区域最大年龄和摆动确认窗。";
        }

        return string.Empty;
    }

    /// <summary>
    /// 创建不包含区域和计划的失败结果。
    /// </summary>
    /// <param name="reasonCode">原因码。</param>
    /// <param name="message">说明。</param>
    /// <returns>失败分析结果。</returns>
    private static AnalysisResult EmptyResult(string reasonCode, string message)
    {
        return new AnalysisResult
        {
            Success = false,
            ReasonCode = reasonCode,
            Message = message,
            Zones = Array.Empty<ZoneSnapshot>(),
            CandidatePlans = Array.Empty<TradePlan>(),
            Rejections = Array.Empty<PlanRejection>()
        };
    }
}
