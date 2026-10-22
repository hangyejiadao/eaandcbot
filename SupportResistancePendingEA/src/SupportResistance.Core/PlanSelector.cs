using System;
using System.Collections.Generic;
using System.Linq;

namespace SupportResistance.Core;

/// <summary>
/// 将合格区域转换为带固定入场、保护和风险的交易计划。
/// </summary>
internal static class PlanSelector
{
    /// <summary>
    /// 为全部合格区域生成计划并按稳定规则排序。
    /// </summary>
    /// <param name="request">分析请求。</param>
    /// <param name="tracker">已完成回放的区域跟踪器。</param>
    /// <param name="valuation">品种规格与金额估值。</param>
    /// <param name="snapshots">当前区域只读快照。</param>
    /// <param name="entryAtr">最近已收盘进场 K 线时点的 ATR。</param>
    /// <param name="trendAllowsBuy">趋势过滤是否允许多单。</param>
    /// <param name="trendAllowsSell">趋势过滤是否允许空单。</param>
    /// <returns>候选计划与逐区域拒绝原因。</returns>
    public static (IReadOnlyList<TradePlan> Plans, IReadOnlyList<PlanRejection> Rejections) Build(
        AnalysisRequest request,
        ZoneTracker tracker,
        IInstrumentValuation valuation,
        IReadOnlyList<ZoneSnapshot> snapshots,
        double entryAtr,
        bool trendAllowsBuy,
        bool trendAllowsSell)
    {
        List<TradePlan> plans = new();
        List<PlanRejection> rejections = new();
        Dictionary<string, ZoneSnapshot> snapshotById = snapshots.ToDictionary(
            static zone => zone.ZoneId,
            StringComparer.Ordinal);
        PriceBar lastEntryBar = request.EntryBars[request.EntryBars.Count - 1];
        double bEntry = Math.Max(2 * valuation.TickSize, request.Parameters.InvalidationBufferAtr * entryAtr);

        foreach (MutableZone zone in tracker.Zones)
        {
            if (!snapshotById.TryGetValue(zone.ZoneId, out ZoneSnapshot? snapshot))
            {
                continue;
            }

            TradeSide side = zone.Side == ZoneSide.Support ? TradeSide.Buy : TradeSide.Sell;
            if ((side == TradeSide.Buy && (!request.Parameters.AllowBuy || !trendAllowsBuy))
                || (side == TradeSide.Sell && (!request.Parameters.AllowSell || !trendAllowsSell)))
            {
                continue;
            }

            if (snapshot.IsConflicted)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.ZoneConflict, "区域与相反方向区域重叠。"));
                continue;
            }

            if (!tracker.IsTradable(zone, request.CutoffUtc, out double score))
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.ZoneUnconfirmed, "区域点数、状态或评分未达到门槛。"));
                continue;
            }

            if (request.Parameters.UsePatternNecklineConfirmation)
            {
                PatternType requiredPattern = side == TradeSide.Buy
                    ? PatternType.WBottomSupport
                    : PatternType.MTopResistance;
                if (zone.PatternType != requiredPattern)
                {
                    rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.PatternRequired, "未识别到对应的 W 底或 M 顶。"));
                    continue;
                }

                bool necklineConfirmed = zone.NecklineConfirmedAtUtc != default
                    && zone.NecklineConfirmedAtUtc <= request.CutoffUtc;
                if (!necklineConfirmed)
                {
                    rejections.Add(Reject(
                        zone.ZoneId,
                        side,
                        ReasonCodes.PatternNecklineUnconfirmed,
                        "最近已收盘 M15 未严格越过颈线缓冲。"));
                    continue;
                }
            }

            double entry = side == TradeSide.Buy
                ? MarketMath.AlignPriceDown(
                    zone.ZoneHigh - (request.Parameters.EntryDepth * (zone.ZoneHigh - zone.ZoneLow)),
                    valuation.TickSize)
                : MarketMath.AlignPriceUp(
                    zone.ZoneLow + (request.Parameters.EntryDepth * (zone.ZoneHigh - zone.ZoneLow)),
                    valuation.TickSize);

            if (entry < zone.ZoneLow || entry > zone.ZoneHigh)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.EntryOutsideZone, "对齐后的入场价不在区域内。"));
                continue;
            }

            if (side == TradeSide.Buy)
            {
                if (lastEntryBar.Close <= zone.ZoneHigh + (0.25 * entryAtr) || request.Bid <= zone.ZoneHigh)
                {
                    rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.TooClose, "价格尚未充分离开支撑区。"));
                    continue;
                }
            }
            else if (lastEntryBar.Close >= zone.ZoneLow - (0.25 * entryAtr) || request.Bid >= zone.ZoneLow)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.TooClose, "价格尚未充分离开阻力区。"));
                continue;
            }

            double distance = side == TradeSide.Buy
                ? request.Ask - entry
                : entry - request.Bid;
            double minimumDistance = Math.Max(
                request.Parameters.MinEntryDistanceAtr * entryAtr,
                valuation.BrokerMinStopDistancePrice + (request.Parameters.BrokerSafetyTicks * valuation.TickSize));
            double maximumDistance = request.Parameters.MaxEntryDistanceAtr * entryAtr;
            if (distance < minimumDistance)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.TooClose, "挂单价与当前可执行报价过近。"));
                continue;
            }

            if (distance > maximumDistance)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.TooFar, "挂单价与当前可执行报价过远。"));
                continue;
            }

            double stopLoss = side == TradeSide.Buy
                ? MarketMath.AlignPriceDown(zone.ZoneLow - (request.Parameters.StopBufferAtr * entryAtr), valuation.TickSize)
                : MarketMath.AlignPriceUp(zone.ZoneHigh + (request.Parameters.StopBufferAtr * entryAtr), valuation.TickSize);
            double stopDistance = Math.Abs(entry - stopLoss);
            if (stopDistance < request.Parameters.MinStopAtr * entryAtr
                || stopDistance > request.Parameters.MaxStopAtr * entryAtr
                || stopDistance < valuation.BrokerMinStopDistancePrice)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.StopDistanceInvalid, "对齐后的止损距离不符合计划或经纪商要求。"));
                continue;
            }

            ZoneSnapshot? targetZone = FindTarget(side, entry, snapshots, tracker, request.CutoffUtc);
            if (targetZone is null)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.NoTarget, "没有合格且无冲突的最近对侧区域。"));
                continue;
            }

            double takeProfit = side == TradeSide.Buy
                ? MarketMath.AlignPriceDown(
                    targetZone.ZoneLow - (request.Parameters.TargetBufferAtr * entryAtr),
                    valuation.TickSize)
                : MarketMath.AlignPriceUp(
                    targetZone.ZoneHigh + (request.Parameters.TargetBufferAtr * entryAtr),
                    valuation.TickSize);
            if ((side == TradeSide.Buy && takeProfit <= entry)
                || (side == TradeSide.Sell && takeProfit >= entry))
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.NoTarget, "止盈价不在盈利方向。"));
                continue;
            }

            double targetDistance = Math.Abs(takeProfit - entry);
            if (targetDistance < valuation.BrokerMinTakeProfitDistancePrice)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.NoTarget, "止盈距离低于经纪商最小要求。"));
                continue;
            }

            if (request.Parameters.CommissionPerLot < 0)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.CostUnconfigured, "CommissionPerLot 尚未配置。"));
                continue;
            }

            double slippageDistance = request.Parameters.SlippageBudgetTicks * valuation.TickSize;
            if (!valuation.TryQuote(
                stopDistance,
                targetDistance,
                slippageDistance,
                out RiskQuote quote,
                out string quoteFailure))
            {
                rejections.Add(Reject(zone.ZoneId, side, quoteFailure, "金额估值不可用或两种估值差异过大。"));
                continue;
            }

            double totalLossPerLot = quote.StopLossPerLot
                + quote.CommissionPerLot
                + quote.SlippagePerLot
                + quote.SwapPerLot;
            double netProfitPerLot = quote.TargetProfitPerLot
                - quote.CommissionPerLot
                - quote.SlippagePerLot
                - quote.SwapPerLot;
            if (totalLossPerLot <= 0 || netProfitPerLot <= 0)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.RewardRiskLow, "估值后净收益或风险不为正。"));
                continue;
            }

            double netRewardRisk = netProfitPerLot / totalLossPerLot;
            if (netRewardRisk < request.Parameters.MinNetRewardRisk)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.RewardRiskLow, "净收益风险比低于门槛。"));
                continue;
            }

            double riskBase = Math.Min(valuation.AccountBalance, valuation.AccountEquity);
            if (!MarketMath.IsFinite(riskBase) || riskBase <= 0)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.ValuationUnavailable, "账户余额或权益不可用。"));
                continue;
            }

            double riskBudget = riskBase * request.Parameters.RiskPercent / 100.0;
            double rawLots = riskBudget / totalLossPerLot;
            double rawUnits = valuation.QuantityToVolumeInUnits(rawLots);
            double units = valuation.NormalizeVolumeInUnitsDown(rawUnits);
            units = Math.Min(units, valuation.VolumeInUnitsMax);
            units = valuation.NormalizeVolumeInUnitsDown(units);
            if (!MarketMath.IsFinite(units) || units < valuation.VolumeInUnitsMin)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.VolumeTooSmall, "风险预算换算后的 units 低于最小下单量。"));
                continue;
            }

            if (valuation.VolumeInUnitsPerLot <= 0)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.ValuationUnavailable, "每手 units 不可用。"));
                continue;
            }

            double actualLots = units / valuation.VolumeInUnitsPerLot;
            double plannedRisk = actualLots * totalLossPerLot;
            if (plannedRisk > riskBudget + 1e-9)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.RiskLimit, "规范化后的实际风险超过预算。"));
                continue;
            }

            double margin = valuation.GetEstimatedMargin(side, units);
            if (!MarketMath.IsFinite(margin) || margin > valuation.FreeMargin)
            {
                rejections.Add(Reject(zone.ZoneId, side, ReasonCodes.MarginLow, "保证金估算不足。"));
                continue;
            }

            DateTime decisionBarTime = MarketMath.AsUtc(lastEntryBar.OpenTimeUtc);
            string planId = MarketMath.StableId(
                request.Symbol,
                zone.ZoneId,
                zone.Version.ToString(),
                side.ToString(),
                decisionBarTime.ToString("O"));
            plans.Add(new TradePlan
            {
                PlanId = planId,
                Side = side,
                SourceZoneId = zone.ZoneId,
                SourceZoneVersion = zone.Version,
                TargetZoneId = targetZone.ZoneId,
                PatternType = zone.PatternType,
                NecklinePrice = zone.NecklinePrice,
                DecisionBarTimeUtc = decisionBarTime,
                EntryPrice = entry,
                StopLossPrice = stopLoss,
                TakeProfitPrice = takeProfit,
                VolumeInUnits = units,
                QuantityLots = actualLots,
                NetRewardRisk = netRewardRisk,
                PlannedRiskAmount = plannedRisk,
                AtrEntry = entryAtr,
                ExpiryUtc = decisionBarTime.AddMinutes(
                    (request.Parameters.PendingExpiryBars + 1) * request.EntryTimeframeMinutes)
            });
        }

        IReadOnlyList<TradePlan> ordered = plans
            .OrderByDescending(plan => GetScore(plan.SourceZoneId, tracker, snapshots, request.CutoffUtc))
            .ThenByDescending(static plan => plan.NetRewardRisk)
            .ThenBy(plan => Math.Abs(plan.Side == TradeSide.Buy
                ? request.Ask - plan.EntryPrice
                : plan.EntryPrice - request.Bid))
            .ThenBy(static plan => plan.SourceZoneId, StringComparer.Ordinal)
            .ToArray();
        return (ordered, rejections);
    }

    /// <summary>
    /// 查找最近且合格的对侧区域。
    /// </summary>
    /// <param name="side">交易方向。</param>
    /// <param name="entry">计划入场价。</param>
    /// <param name="snapshots">区域快照。</param>
    /// <param name="tracker">区域跟踪器。</param>
    /// <param name="cutoffUtc">分析截止时间。</param>
    /// <returns>最近合格目标区域；不存在时为 null。</returns>
    private static ZoneSnapshot? FindTarget(
        TradeSide side,
        double entry,
        IReadOnlyList<ZoneSnapshot> snapshots,
        ZoneTracker tracker,
        DateTime cutoffUtc)
    {
        IEnumerable<ZoneSnapshot> candidates = snapshots.Where(zone =>
            !zone.IsConflicted
            && tracker.IsTradable(GetMutableZone(tracker, zone.ZoneId), cutoffUtc, out _));
        if (side == TradeSide.Buy)
        {
            return candidates
                .Where(zone => zone.Side == ZoneSide.Resistance && zone.ZoneLow > entry)
                .OrderBy(static zone => zone.ZoneLow)
                .FirstOrDefault();
        }

        return candidates
            .Where(zone => zone.Side == ZoneSide.Support && zone.ZoneHigh < entry)
            .OrderByDescending(static zone => zone.ZoneHigh)
            .FirstOrDefault();
    }

    /// <summary>
    /// 从跟踪器取回指定快照对应的可变区域。
    /// </summary>
    /// <param name="tracker">区域跟踪器。</param>
    /// <param name="zoneId">区域 ID。</param>
    /// <returns>可变区域。</returns>
    private static MutableZone GetMutableZone(ZoneTracker tracker, string zoneId)
    {
        return tracker.Zones.First(zone => string.Equals(zone.ZoneId, zoneId, StringComparison.Ordinal));
    }

    /// <summary>
    /// 获取区域快照评分。
    /// </summary>
    /// <param name="zoneId">区域 ID。</param>
    /// <param name="tracker">区域跟踪器。</param>
    /// <param name="snapshots">区域快照。</param>
    /// <param name="cutoffUtc">评分截止时间。</param>
    /// <returns>区域评分。</returns>
    private static double GetScore(
        string zoneId,
        ZoneTracker tracker,
        IReadOnlyList<ZoneSnapshot> snapshots,
        DateTime cutoffUtc)
    {
        return snapshots.First(zone => string.Equals(zone.ZoneId, zoneId, StringComparison.Ordinal)).Score;
    }

    /// <summary>
    /// 创建区域级拒绝记录。
    /// </summary>
    /// <param name="zoneId">区域 ID。</param>
    /// <param name="side">方向。</param>
    /// <param name="reasonCode">原因码。</param>
    /// <param name="message">说明。</param>
    /// <returns>拒绝记录。</returns>
    private static PlanRejection Reject(
        string zoneId,
        TradeSide side,
        string reasonCode,
        string message)
    {
        return new PlanRejection
        {
            ZoneId = zoneId,
            Side = side,
            ReasonCode = reasonCode,
            Message = message
        };
    }
}
