using System;
using System.Collections.Generic;
using System.Linq;

namespace SupportResistance.Core;

/// <summary>
/// 按时间回放摆动点和进场 K 线，维护支撑阻力区域及其 W/M 形态状态。
/// </summary>
internal sealed class ZoneTracker
{
    /// <summary>区域所属品种名称。</summary>
    private readonly string symbol;

    /// <summary>H1 周期分钟数。</summary>
    private readonly int srTimeframeMinutes;

    /// <summary>进场周期分钟数。</summary>
    private readonly int entryTimeframeMinutes;

    /// <summary>按时间升序排列的 H1 K 线。</summary>
    private readonly IReadOnlyList<PriceBar> h1Bars;

    /// <summary>用于快速统计 H1 年龄的开盘时间数组。</summary>
    private readonly DateTime[] h1OpenTimes;

    /// <summary>分析参数。</summary>
    private readonly AnalysisParameters parameters;

    /// <summary>最小价格步长。</summary>
    private readonly double tickSize;

    /// <summary>已经确认并加入回放的摆动点。</summary>
    private readonly List<SwingPoint> pivots = new();

    /// <summary>参数摘要，用于构造稳定区域 ID。</summary>
    private readonly string parameterSignature;

    /// <summary>已经产生过成交的区域 ID。</summary>
    private readonly HashSet<string> consumedZoneIds;

    /// <summary>当前维护的区域集合。</summary>
    private readonly List<MutableZone> zones = new();

    /// <summary>
    /// 初始化区域跟踪器。
    /// </summary>
    /// <param name="symbol">品种名称。</param>
    /// <param name="srTimeframeMinutes">H1 周期分钟数。</param>
    /// <param name="entryTimeframeMinutes">进场周期分钟数。</param>
    /// <param name="h1Bars">按时间升序排列的 H1 K 线。</param>
    /// <param name="parameters">分析参数。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <param name="consumedZoneIds">已消耗区域 ID。</param>
    public ZoneTracker(
        string symbol,
        int srTimeframeMinutes,
        int entryTimeframeMinutes,
        IReadOnlyList<PriceBar> h1Bars,
        AnalysisParameters parameters,
        double tickSize,
        IReadOnlyCollection<string> consumedZoneIds)
    {
        this.symbol = symbol;
        this.srTimeframeMinutes = srTimeframeMinutes;
        this.entryTimeframeMinutes = entryTimeframeMinutes;
        this.h1Bars = h1Bars;
        this.parameters = parameters;
        this.tickSize = tickSize;
        h1OpenTimes = h1Bars.Select(static bar => MarketMath.AsUtc(bar.OpenTimeUtc)).ToArray();
        this.consumedZoneIds = new HashSet<string>(consumedZoneIds, StringComparer.Ordinal);
        parameterSignature = MarketMath.StableId(
            parameters.SwingLeft.ToString(),
            parameters.SwingRight.ToString(),
            parameters.MinPivotGapBars.ToString(),
            parameters.ZoneHalfWidthAtr.ToString("R"),
            parameters.ZoneMergeDistanceAtr.ToString("R"),
            parameters.MaxZoneWidthAtr.ToString("R"));
    }

    /// <summary>
    /// 获取当前区域内部对象，供同一分析事务生成计划。
    /// </summary>
    internal IReadOnlyList<MutableZone> Zones => zones;

    /// <summary>
    /// 加入一个新确认的摆动点，并在必要时聚类、刷新形态和淘汰超限区域。
    /// </summary>
    /// <param name="pivot">新确认摆动点。</param>
    /// <param name="anchorAtr">确认时点的 H1 ATR，用作新区锚定尺度。</param>
    public void AddPivot(SwingPoint pivot, double anchorAtr)
    {
        if (!MarketMath.IsFinite(anchorAtr) || anchorAtr <= 0)
        {
            return;
        }

        pivots.Add(pivot);
        pivots.Sort(static (left, right) =>
        {
            int timeComparison = left.ConfirmedAtUtc.CompareTo(right.ConfirmedAtUtc);
            return timeComparison != 0 ? timeComparison : left.BarIndex.CompareTo(right.BarIndex);
        });

        ExpireZones(pivot.ConfirmedAtUtc);
        double halfWidth = parameters.ZoneHalfWidthAtr * anchorAtr;
        double mergeDistance = parameters.ZoneMergeDistanceAtr * anchorAtr;
        double maxWidth = parameters.MaxZoneWidthAtr * anchorAtr;

        MutableZone? best = null;
        double bestDistance = double.MaxValue;
        foreach (MutableZone zone in zones)
        {
            if (zone.Side != pivot.Side || IsTerminal(zone.State) || zone.CreatedAtUtc > pivot.ConfirmedAtUtc)
            {
                continue;
            }

            List<double> proposedPrices = zone.MemberPrices();
            proposedPrices.Add(pivot.Price);
            double proposedLow = proposedPrices.Min() - halfWidth;
            double proposedHigh = proposedPrices.Max() + halfWidth;
            double alignedLow = MarketMath.AlignPriceDown(proposedLow, tickSize);
            double alignedHigh = MarketMath.AlignPriceUp(proposedHigh, tickSize);
            if (alignedHigh - alignedLow > maxWidth)
            {
                continue;
            }

            double center = MarketMath.Median(proposedPrices);
            double distance = Math.Abs(pivot.Price - center);
            if (distance > mergeDistance)
            {
                continue;
            }

            bool better = distance < bestDistance - 1e-12
                || (Math.Abs(distance - bestDistance) <= 1e-12
                    && (best is null
                        || zone.CreatedAtUtc < best.CreatedAtUtc
                        || (zone.CreatedAtUtc == best.CreatedAtUtc
                            && string.CompareOrdinal(zone.ZoneId, best.ZoneId) < 0)));
            if (!better)
            {
                continue;
            }

            best = zone;
            bestDistance = distance;
        }

        if (best is null)
        {
            string sideCode = pivot.Side == ZoneSide.Support ? "S" : "R";
            string zoneId = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"SR-{sideCode}-{pivot.PivotTimeUtc:yyyyMMddHHmm}-{parameterSignature}");
            MutableZone created = new(zoneId, pivot.Side, pivot.ConfirmedAtUtc, anchorAtr);
            created.AddMember(pivot);
            zones.Add(created);
            best = created;
        }
        else
        {
            best.AddMember(pivot);
        }

        RefreshAllPatterns();
        RecalculateGeometry(best);
        EnforceZoneLimit(ZoneSide.Support);
        EnforceZoneLimit(ZoneSide.Resistance);
    }

    /// <summary>
    /// 使用一根已收盘进场周期 K 线更新触碰和连续越界状态。
    /// </summary>
    /// <param name="bar">已收盘进场周期 K 线。</param>
    /// <param name="entryAtr">该 K 线时点的 ATR_ENTRY。</param>
    public void UpdateEntryBar(PriceBar bar, double entryAtr)
    {
        if (!MarketMath.IsFinite(entryAtr) || entryAtr <= 0)
        {
            return;
        }

        DateTime barOpen = MarketMath.AsUtc(bar.OpenTimeUtc);
        DateTime barClose = barOpen.AddMinutes(entryTimeframeMinutes);
        ExpireZones(barClose);
        double invalidationBuffer = Math.Max(2 * tickSize, parameters.InvalidationBufferAtr * entryAtr);
        double departureDistance = parameters.DepartureDistanceAtr * entryAtr;

        foreach (MutableZone zone in zones)
        {
            if (IsTerminal(zone.State) || barOpen < zone.CreatedAtUtc)
            {
                continue;
            }

            bool broke = zone.Side == ZoneSide.Support
                ? bar.Close < zone.ZoneLow - invalidationBuffer
                : bar.Close > zone.ZoneHigh + invalidationBuffer;
            zone.ConsecutiveBreaks = broke ? zone.ConsecutiveBreaks + 1 : 0;
            if (zone.ConsecutiveBreaks >= parameters.InvalidationCloseBars)
            {
                zone.State = ZoneState.Invalid;
                continue;
            }

            if (zone.PatternType != PatternType.None
                && zone.NecklineConfirmedAtUtc == default
                && barClose >= zone.PatternConfirmedAtUtc)
            {
                bool necklineBreakout = zone.PatternType == PatternType.WBottomSupport
                    ? bar.Close > zone.NecklinePrice + invalidationBuffer
                    : bar.Close < zone.NecklinePrice - invalidationBuffer;
                if (necklineBreakout)
                {
                    zone.NecklineConfirmedAtUtc = barClose;
                    zone.Version++;
                }
            }

            bool intersects = bar.Low <= zone.ZoneHigh && bar.High >= zone.ZoneLow;
            if (intersects && zone.CanCountTouch)
            {
                zone.TouchCount++;
                zone.CanCountTouch = false;
            }

            if (!intersects)
            {
                bool departed = bar.Close >= zone.ZoneHigh + departureDistance
                    || bar.Close <= zone.ZoneLow - departureDistance;
                if (departed)
                {
                    zone.CanCountTouch = true;
                }
            }

            UpdateState(zone, barClose);
        }
    }

    /// <summary>
    /// 生成带冲突标记的只读区域快照。
    /// </summary>
    /// <param name="asOfUtc">快照截止 UTC 时间。</param>
    /// <returns>按方向和评分排序的区域快照。</returns>
    public IReadOnlyList<ZoneSnapshot> CreateSnapshots(DateTime asOfUtc)
    {
        DateTime cutoff = MarketMath.AsUtc(asOfUtc);
        ExpireZones(cutoff);
        HashSet<string> conflictedIds = FindConflictedZoneIds();
        List<ZoneSnapshot> snapshots = new(zones.Count);
        foreach (MutableZone zone in zones)
        {
            double score = CalculateScore(zone, cutoff);
            snapshots.Add(new ZoneSnapshot
            {
                ZoneId = zone.ZoneId,
                Version = zone.Version,
                Side = zone.Side,
                ZoneLow = zone.ZoneLow,
                ZoneHigh = zone.ZoneHigh,
                ZoneCenter = zone.ZoneCenter,
                PivotCount = zone.Members.Count,
                Score = score,
                TouchCount = zone.TouchCount,
                State = zone.State,
                IsConflicted = conflictedIds.Contains(zone.ZoneId),
                PatternType = zone.PatternType,
                NecklinePrice = zone.NecklinePrice,
                PatternConfirmedAtUtc = zone.PatternConfirmedAtUtc,
                NecklineConfirmedAtUtc = zone.NecklineConfirmedAtUtc,
                CreatedAtUtc = zone.CreatedAtUtc,
                LastPivotConfirmedAtUtc = zone.LastPivotConfirmedAtUtc
            });
        }

        return snapshots
            .OrderBy(static zone => zone.Side)
            .ThenByDescending(static zone => zone.Score)
            .ThenBy(static zone => zone.ZoneId, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// 计算区域在指定时点的评分。
    /// </summary>
    /// <param name="zone">区域。</param>
    /// <param name="asOfUtc">评分时点。</param>
    /// <returns>0 到 100 的评分。</returns>
    public double CalculateScore(MutableZone zone, DateTime asOfUtc)
    {
        int age = CountCompletedH1Bars(zone.LastPivotConfirmedAtUtc, asOfUtc);
        double freshness = Math.Max(0, 1 - ((double)age / parameters.MaxZoneAgeBars));
        return (60 * Math.Min((double)zone.Members.Count / 3, 1)) + (40 * freshness);
    }

    /// <summary>
    /// 判断区域在指定时点是否可用于生成交易计划。
    /// </summary>
    /// <param name="zone">区域。</param>
    /// <param name="asOfUtc">判断时点。</param>
    /// <param name="score">输出区域评分。</param>
    /// <returns>状态、点数和评分均合格时返回 true。</returns>
    public bool IsTradable(MutableZone zone, DateTime asOfUtc, out double score)
    {
        score = CalculateScore(zone, asOfUtc);
        return zone.State == ZoneState.Active
            && zone.Members.Count >= parameters.MinZonePivots
            && score >= parameters.MinZoneScore;
    }

    /// <summary>
    /// 根据区域成员重新计算边界、中心和中位价格。
    /// </summary>
    /// <param name="zone">待更新区域。</param>
    private void RecalculateGeometry(MutableZone zone)
    {
        List<double> prices = zone.MemberPrices();
        double halfWidth = parameters.ZoneHalfWidthAtr * zone.AnchorAtr;
        zone.ZoneLow = MarketMath.AlignPriceDown(prices.Min() - halfWidth, tickSize);
        zone.ZoneHigh = MarketMath.AlignPriceUp(prices.Max() + halfWidth, tickSize);
        zone.ZoneCenter = MarketMath.Median(prices);
        UpdateState(zone, zone.LastPivotConfirmedAtUtc);
    }

    /// <summary>
    /// 刷新全部区域的 W 底/M 顶形态，并在形态信息变化时递增版本。
    /// </summary>
    private void RefreshAllPatterns()
    {
        foreach (MutableZone zone in zones)
        {
            PatternInfo pattern = FindPattern(zone);
            if (zone.PatternType == pattern.Type
                && MarketMath.AreSameTick(zone.NecklinePrice, pattern.NecklinePrice, tickSize)
                && zone.PatternConfirmedAtUtc == pattern.ConfirmedAtUtc)
            {
                continue;
            }

            zone.PatternType = pattern.Type;
            zone.NecklinePrice = pattern.NecklinePrice;
            zone.PatternConfirmedAtUtc = pattern.ConfirmedAtUtc;
            zone.NecklineConfirmedAtUtc = default;
            zone.Version++;
        }
    }

    /// <summary>
    /// 在区域成员与全部已确认摆动点中寻找最新可成立的 W/M 结构。
    /// </summary>
    /// <param name="zone">待检查区域。</param>
    /// <returns>形态、颈线和确认时间。</returns>
    private PatternInfo FindPattern(MutableZone zone)
    {
        if (zone.Members.Count < 2)
        {
            return PatternInfo.Empty;
        }

        ZoneSide oppositeSide = zone.Side == ZoneSide.Support
            ? ZoneSide.Resistance
            : ZoneSide.Support;
        List<SwingPoint> members = zone.Members.OrderBy(static point => point.PivotTimeUtc).ToList();
        PatternInfo best = PatternInfo.Empty;
        for (int firstIndex = 0; firstIndex < members.Count - 1; firstIndex++)
        {
            for (int secondIndex = firstIndex + 1; secondIndex < members.Count; secondIndex++)
            {
                SwingPoint first = members[firstIndex];
                SwingPoint second = members[secondIndex];
                if (second.PivotTimeUtc <= first.PivotTimeUtc)
                {
                    continue;
                }

                List<SwingPoint> between = pivots
                    .Where(point => point.Side == oppositeSide
                        && point.PivotTimeUtc > first.PivotTimeUtc
                        && point.PivotTimeUtc < second.PivotTimeUtc)
                    .ToList();
                if (between.Count == 0)
                {
                    continue;
                }

                SwingPoint neckline = zone.Side == ZoneSide.Support
                    ? between.OrderByDescending(static point => point.Price)
                        .ThenBy(static point => point.PivotTimeUtc)
                        .First()
                    : between.OrderBy(static point => point.Price)
                        .ThenBy(static point => point.PivotTimeUtc)
                        .First();

                DateTime confirmedAt = new[]
                {
                    first.ConfirmedAtUtc,
                    second.ConfirmedAtUtc,
                    neckline.ConfirmedAtUtc
                }.Max();

                PatternInfo candidate = new(
                    zone.Side == ZoneSide.Support ? PatternType.WBottomSupport : PatternType.MTopResistance,
                    neckline.Price,
                    confirmedAt,
                    second.PivotTimeUtc,
                    first.PivotTimeUtc);

                if (best.Type == PatternType.None
                    || candidate.SecondPivotTimeUtc > best.SecondPivotTimeUtc
                    || (candidate.SecondPivotTimeUtc == best.SecondPivotTimeUtc
                        && candidate.FirstPivotTimeUtc > best.FirstPivotTimeUtc))
                {
                    best = candidate;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// 根据点数和触碰次数更新非终态区域状态。
    /// </summary>
    /// <param name="zone">待更新区域。</param>
    /// <param name="asOfUtc">判断时点。</param>
    private void UpdateState(MutableZone zone, DateTime asOfUtc)
    {
        if (IsTerminal(zone.State))
        {
            return;
        }

        if (consumedZoneIds.Contains(zone.ZoneId))
        {
            zone.State = ZoneState.Consumed;
            return;
        }

        if (zone.TouchCount > parameters.MaxZoneTouches)
        {
            zone.State = ZoneState.Exhausted;
            return;
        }

        if (CountCompletedH1Bars(zone.CreatedAtUtc, asOfUtc) >= parameters.MaxZoneAgeBars)
        {
            zone.State = ZoneState.Expired;
            return;
        }

        zone.State = zone.Members.Count >= parameters.MinZonePivots
            ? ZoneState.Active
            : ZoneState.Candidate;
    }

    /// <summary>
    /// 将超过最大存活时间的区域标记为过期。
    /// </summary>
    /// <param name="asOfUtc">判断时点。</param>
    private void ExpireZones(DateTime asOfUtc)
    {
        foreach (MutableZone zone in zones)
        {
            if (!IsTerminal(zone.State)
                && CountCompletedH1Bars(zone.CreatedAtUtc, asOfUtc) >= parameters.MaxZoneAgeBars)
            {
                zone.State = ZoneState.Expired;
            }
        }
    }

    /// <summary>
    /// 识别全部重叠的支撑与阻力区域。
    /// </summary>
    /// <returns>与相反区域重叠的区域 ID 集合。</returns>
    private HashSet<string> FindConflictedZoneIds()
    {
        HashSet<string> result = new(StringComparer.Ordinal);
        foreach (MutableZone support in zones.Where(static zone => zone.Side == ZoneSide.Support && !IsTerminal(zone.State)))
        {
            foreach (MutableZone resistance in zones.Where(static zone => zone.Side == ZoneSide.Resistance && !IsTerminal(zone.State)))
            {
                bool overlaps = support.ZoneLow <= resistance.ZoneHigh
                    && resistance.ZoneLow <= support.ZoneHigh;
                if (!overlaps)
                {
                    continue;
                }

                result.Add(support.ZoneId);
                result.Add(resistance.ZoneId);
            }
        }

        return result;
    }

    /// <summary>
    /// 按每侧上限淘汰终态、低分和较老区域。
    /// </summary>
    /// <param name="side">需要限制的区域方向。</param>
    private void EnforceZoneLimit(ZoneSide side)
    {
        List<MutableZone> sideZones = zones.Where(zone => zone.Side == side).ToList();
        if (sideZones.Count <= parameters.MaxZonesPerSide)
        {
            return;
        }

        List<MutableZone> toRemove = sideZones
            .OrderBy(zone => IsTerminal(zone.State) ? 0 : 1)
            .ThenBy(zone => CalculateScore(zone, zone.LastPivotConfirmedAtUtc))
            .ThenBy(static zone => zone.CreatedAtUtc)
            .ThenBy(static zone => zone.ZoneId, StringComparer.Ordinal)
            .Take(sideZones.Count - parameters.MaxZonesPerSide)
            .ToList();

        foreach (MutableZone zone in toRemove)
        {
            zones.Remove(zone);
        }
    }

    /// <summary>
    /// 统计从起始时间到截止时间之间完整走完的 H1 根数。
    /// </summary>
    /// <param name="startUtc">起始 UTC 时间。</param>
    /// <param name="endUtc">截止 UTC 时间。</param>
    /// <returns>完整 H1 根数。</returns>
    private int CountCompletedH1Bars(DateTime startUtc, DateTime endUtc)
    {
        DateTime latestOpenAllowed = MarketMath.AsUtc(endUtc).AddMinutes(-srTimeframeMinutes);
        int startIndex = LowerBound(h1OpenTimes, MarketMath.AsUtc(startUtc));
        int endExclusive = UpperBound(h1OpenTimes, latestOpenAllowed);
        return Math.Max(0, endExclusive - startIndex);
    }

    /// <summary>
    /// 查找第一个大于等于目标值的时间索引。
    /// </summary>
    /// <param name="values">升序时间数组。</param>
    /// <param name="target">目标时间。</param>
    /// <returns>插入位置。</returns>
    private static int LowerBound(IReadOnlyList<DateTime> values, DateTime target)
    {
        int low = 0;
        int high = values.Count;
        while (low < high)
        {
            int middle = low + ((high - low) / 2);
            if (values[middle] < target)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>
    /// 查找第一个大于目标值的时间索引。
    /// </summary>
    /// <param name="values">升序时间数组。</param>
    /// <param name="target">目标时间。</param>
    /// <returns>插入位置。</returns>
    private static int UpperBound(IReadOnlyList<DateTime> values, DateTime target)
    {
        int low = 0;
        int high = values.Count;
        while (low < high)
        {
            int middle = low + ((high - low) / 2);
            if (values[middle] <= target)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>
    /// 判断区域状态是否已经终态。
    /// </summary>
    /// <param name="state">区域状态。</param>
    /// <returns>不能再参与交易时返回 true。</returns>
    private static bool IsTerminal(ZoneState state)
    {
        return state is ZoneState.Invalid
            or ZoneState.Expired
            or ZoneState.Exhausted
            or ZoneState.Consumed;
    }

    /// <summary>
    /// 表示内部形态识别结果。
    /// </summary>
    private readonly struct PatternInfo
    {
        /// <summary>
        /// 初始化形态结果。
        /// </summary>
        /// <param name="type">形态类型。</param>
        /// <param name="necklinePrice">颈线价格。</param>
        /// <param name="confirmedAtUtc">形态确认时间。</param>
        /// <param name="secondPivotTimeUtc">第二极值时间。</param>
        /// <param name="firstPivotTimeUtc">第一极值时间。</param>
        public PatternInfo(
            PatternType type,
            double necklinePrice,
            DateTime confirmedAtUtc,
            DateTime secondPivotTimeUtc,
            DateTime firstPivotTimeUtc = default)
        {
            Type = type;
            NecklinePrice = necklinePrice;
            ConfirmedAtUtc = confirmedAtUtc;
            SecondPivotTimeUtc = secondPivotTimeUtc;
            FirstPivotTimeUtc = firstPivotTimeUtc;
        }

        /// <summary>获取形态类型。</summary>
        public PatternType Type { get; }

        /// <summary>获取颈线价格。</summary>
        public double NecklinePrice { get; }

        /// <summary>获取确认时间。</summary>
        public DateTime ConfirmedAtUtc { get; }

        /// <summary>获取第二极值时间。</summary>
        public DateTime SecondPivotTimeUtc { get; }

        /// <summary>获取第一极值时间。</summary>
        public DateTime FirstPivotTimeUtc { get; }

        /// <summary>获取空形态。</summary>
        public static PatternInfo Empty => new(PatternType.None, 0, default, default);
    }
}

/// <summary>
/// 表示算法内部可变支撑阻力区域。
/// </summary>
internal sealed class MutableZone
{
    /// <summary>用于排序和输出数值成员价格的临时列表。</summary>
    private readonly List<SwingPoint> members = new();

    /// <summary>
    /// 初始化区域。
    /// </summary>
    /// <param name="zoneId">稳定区域 ID。</param>
    /// <param name="side">区域方向。</param>
    /// <param name="createdAtUtc">创建 UTC 时间。</param>
    /// <param name="anchorAtr">冻结的锚定 ATR。</param>
    public MutableZone(string zoneId, ZoneSide side, DateTime createdAtUtc, double anchorAtr)
    {
        ZoneId = zoneId;
        Side = side;
        CreatedAtUtc = MarketMath.AsUtc(createdAtUtc);
        AnchorAtr = anchorAtr;
        State = ZoneState.Candidate;
        Version = 1;
        CanCountTouch = true;
    }

    /// <summary>获取稳定区域 ID。</summary>
    public string ZoneId { get; }

    /// <summary>获取区域方向。</summary>
    public ZoneSide Side { get; }

    /// <summary>获取区域创建 UTC 时间。</summary>
    public DateTime CreatedAtUtc { get; }

    /// <summary>获取冻结的锚定 ATR。</summary>
    public double AnchorAtr { get; }

    /// <summary>获取或设置区域版本。</summary>
    public int Version { get; set; }

    /// <summary>获取或设置区域下边界。</summary>
    public double ZoneLow { get; set; }

    /// <summary>获取或设置区域上边界。</summary>
    public double ZoneHigh { get; set; }

    /// <summary>获取或设置区域中心价。</summary>
    public double ZoneCenter { get; set; }

    /// <summary>获取或设置区域状态。</summary>
    public ZoneState State { get; set; }

    /// <summary>获取或设置触碰次数。</summary>
    public int TouchCount { get; set; }

    /// <summary>获取或设置连续越界收盘根数。</summary>
    public int ConsecutiveBreaks { get; set; }

    /// <summary>获取或设置是否允许把下一次相交计为新触碰。</summary>
    public bool CanCountTouch { get; set; }

    /// <summary>获取或设置形态类型。</summary>
    public PatternType PatternType { get; set; }

    /// <summary>获取或设置颈线价格。</summary>
    public double NecklinePrice { get; set; }

    /// <summary>获取或设置形态确认 UTC 时间。</summary>
    public DateTime PatternConfirmedAtUtc { get; set; }

    /// <summary>获取或设置形态确认后首次有效突破颈线的 UTC 时间。</summary>
    public DateTime NecklineConfirmedAtUtc { get; set; }

    /// <summary>获取最后纳入摆动点的确认 UTC 时间。</summary>
    public DateTime LastPivotConfirmedAtUtc => members.Count == 0
        ? CreatedAtUtc
        : members.Max(static point => point.ConfirmedAtUtc);

    /// <summary>获取区域成员只读列表。</summary>
    public IReadOnlyList<SwingPoint> Members => members;

    /// <summary>
    /// 加入区域成员。
    /// </summary>
    /// <param name="pivot">新成员摆动点。</param>
    public void AddMember(SwingPoint pivot)
    {
        members.Add(pivot);
        members.Sort(static (left, right) => left.PivotTimeUtc.CompareTo(right.PivotTimeUtc));
    }

    /// <summary>
    /// 返回成员价格的独立列表，避免调用方修改内部成员集合。
    /// </summary>
    /// <returns>按成员顺序排列的价格列表。</returns>
    public List<double> MemberPrices()
    {
        return members.Select(static point => point.Price).ToList();
    }
}
