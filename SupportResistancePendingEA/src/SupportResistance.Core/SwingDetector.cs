using System;
using System.Collections.Generic;
using System.Linq;

namespace SupportResistance.Core;

/// <summary>
/// 从已收盘 H1 K 线中识别具有右侧确认窗的摆动高点和低点。
/// </summary>
public static class SwingDetector
{
    /// <summary>
    /// 识别截止时间之前已经确认的摆动点。
    /// </summary>
    /// <param name="bars">按时间升序排列的 H1 已收盘 K 线。</param>
    /// <param name="parameters">摆动点与最小间隔参数。</param>
    /// <param name="srTimeframeMinutes">H1 周期分钟数。</param>
    /// <param name="cutoffUtc">决策截止 UTC 时间。</param>
    /// <param name="tickSize">用于整数 tick 比较的最小价格步长。</param>
    /// <returns>按确认时间和极值时间排序的摆动点列表。</returns>
    public static IReadOnlyList<SwingPoint> Detect(
        IReadOnlyList<PriceBar> bars,
        AnalysisParameters parameters,
        int srTimeframeMinutes,
        DateTime cutoffUtc,
        double tickSize)
    {
        if (bars is null)
        {
            throw new ArgumentNullException(nameof(bars));
        }

        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        int left = parameters.SwingLeft;
        int right = parameters.SwingRight;
        if (left < 1 || right < 1 || bars.Count < left + right + 1)
        {
            return Array.Empty<SwingPoint>();
        }

        DateTime cutoff = MarketMath.AsUtc(cutoffUtc);
        List<SwingPoint> candidates = new();
        for (int index = left; index < bars.Count - right; index++)
        {
            PriceBar current = bars[index];
            DateTime confirmedAt = MarketMath.AsUtc(bars[index + right].OpenTimeUtc).AddMinutes(srTimeframeMinutes);
            if (confirmedAt > cutoff)
            {
                continue;
            }

            if (IsSwingHigh(bars, index, left, right, tickSize))
            {
                candidates.Add(new SwingPoint(
                    ZoneSide.Resistance,
                    current.High,
                    MarketMath.AsUtc(current.OpenTimeUtc),
                    confirmedAt,
                    index));
            }

            if (IsSwingLow(bars, index, left, right, tickSize))
            {
                candidates.Add(new SwingPoint(
                    ZoneSide.Support,
                    current.Low,
                    MarketMath.AsUtc(current.OpenTimeUtc),
                    confirmedAt,
                    index));
            }
        }

        List<SwingPoint> accepted = new();
        int lastSupportIndex = int.MinValue;
        int lastResistanceIndex = int.MinValue;
        foreach (SwingPoint point in candidates
            .OrderBy(static item => item.ConfirmedAtUtc)
            .ThenBy(static item => item.BarIndex)
            .ThenBy(static item => item.Side))
        {
            int lastIndex = point.Side == ZoneSide.Support ? lastSupportIndex : lastResistanceIndex;
            if (lastIndex != int.MinValue && point.BarIndex - lastIndex < parameters.MinPivotGapBars)
            {
                continue;
            }

            accepted.Add(point);
            if (point.Side == ZoneSide.Support)
            {
                lastSupportIndex = point.BarIndex;
            }
            else
            {
                lastResistanceIndex = point.BarIndex;
            }
        }

        return accepted;
    }

    /// <summary>
    /// 判断候选 K 线是否满足左侧严格更高、右侧不更低的摆动高点规则。
    /// </summary>
    /// <param name="bars">H1 K 线序列。</param>
    /// <param name="index">候选索引。</param>
    /// <param name="left">左侧观察根数。</param>
    /// <param name="right">右侧观察根数。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <returns>满足摆动高点规则时返回 true。</returns>
    private static bool IsSwingHigh(
        IReadOnlyList<PriceBar> bars,
        int index,
        int left,
        int right,
        double tickSize)
    {
        long candidate = MarketMath.ToTicks(bars[index].High, tickSize);
        for (int offset = 1; offset <= left; offset++)
        {
            if (candidate <= MarketMath.ToTicks(bars[index - offset].High, tickSize))
            {
                return false;
            }
        }

        for (int offset = 1; offset <= right; offset++)
        {
            if (candidate < MarketMath.ToTicks(bars[index + offset].High, tickSize))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 判断候选 K 线是否满足左侧严格更低、右侧不更高的摆动低点规则。
    /// </summary>
    /// <param name="bars">H1 K 线序列。</param>
    /// <param name="index">候选索引。</param>
    /// <param name="left">左侧观察根数。</param>
    /// <param name="right">右侧观察根数。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <returns>满足摆动低点规则时返回 true。</returns>
    private static bool IsSwingLow(
        IReadOnlyList<PriceBar> bars,
        int index,
        int left,
        int right,
        double tickSize)
    {
        long candidate = MarketMath.ToTicks(bars[index].Low, tickSize);
        for (int offset = 1; offset <= left; offset++)
        {
            if (candidate >= MarketMath.ToTicks(bars[index - offset].Low, tickSize))
            {
                return false;
            }
        }

        for (int offset = 1; offset <= right; offset++)
        {
            if (candidate > MarketMath.ToTicks(bars[index + offset].Low, tickSize))
            {
                return false;
            }
        }

        return true;
    }
}
