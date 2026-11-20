using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;

namespace StoVictory.Core.Patterns;

/// <summary>
/// 摆动点检测器：以 5 根 K 线窗口识别严格更高高点或更低低点，并在候选后两根 K 线确认。
/// 平台期（相等价格）不产生摆动点，任何无效 K 线都会使窗口失效。
/// </summary>
public static class PivotDetector
{
    /// <summary>
    /// 检测全部已确认摆动点。
    /// </summary>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <returns>按时间顺序排列的已确认摆动点列表。</returns>
    /// <exception cref="ArgumentNullException">bars 为 null 时抛出。</exception>
    public static IReadOnlyList<ConfirmedPivot> Detect(IReadOnlyList<MarketBar> bars)
    {
        if (bars is null) throw new ArgumentNullException(nameof(bars));
        var pivots = new List<ConfirmedPivot>();
        for (var candidate = 2; candidate <= bars.Count - 3; candidate++)
        {
            var confirmedIndex = candidate + 2;
            var valid = true;
            for (var i = candidate - 2; i <= candidate + 2; i++) valid &= bars[i].HasPositiveRange;
            if (!valid) continue;
            var high = bars[candidate].High;
            var low = bars[candidate].Low;
            var isHigh = high > bars[candidate - 2].High && high > bars[candidate - 1].High && high > bars[candidate + 1].High && high > bars[candidate + 2].High;
            var isLow = low < bars[candidate - 2].Low && low < bars[candidate - 1].Low && low < bars[candidate + 1].Low && low < bars[candidate + 2].Low;
            if (isHigh == isLow) continue;
            pivots.Add(new ConfirmedPivot(isHigh ? PivotType.High : PivotType.Low, candidate, confirmedIndex, bars[candidate].OpenTimeUtc, isHigh ? high : low));
        }
        return pivots;
    }
}
