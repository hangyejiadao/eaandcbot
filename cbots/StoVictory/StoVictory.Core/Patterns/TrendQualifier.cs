using System;
using System.Collections.Generic;
using System.Linq;
using StoVictory.Core.Domain;

namespace StoVictory.Core.Patterns;

/// <summary>
/// 长期单边趋势判定器：综合摆动结构（更低高点/更低低点或其镜像）、EMA50 斜率与位置、
/// 趋势内价格占比和最小 ATR 波动门槛，按 T0.2 冻结口径输出多空对称的判定。
/// </summary>
public static class TrendQualifier
{
    /// <summary>
    /// 在指定索引评估长期趋势。
    /// </summary>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <param name="atr">与 K 线等长的 ATR 序列。</param>
    /// <param name="ema50">与 K 线等长的 EMA50 序列。</param>
    /// <param name="pivots">已确认摆动点列表。</param>
    /// <param name="index">当前已收盘 K 线索引。</param>
    /// <param name="parameters">策略参数；为 null 时使用 V1 默认值。</param>
    /// <returns>趋势判定结果，含方向与关键摆动点锚点。</returns>
    /// <exception cref="ArgumentNullException">bars、atr、ema50 或 pivots 为 null 时抛出。</exception>
    public static TrendQualification Evaluate(IReadOnlyList<MarketBar> bars, IReadOnlyList<double> atr, IReadOnlyList<double> ema50, IReadOnlyList<ConfirmedPivot> pivots, int index, StrategyParameters? parameters = null)
    {
        if (bars is null || atr is null || ema50 is null || pivots is null) throw new ArgumentNullException();
        if (index < 59 || index >= bars.Count || atr.Count != bars.Count || ema50.Count != bars.Count) return TrendQualification.Rejected("InsufficientHistory");
        if (!bars[index].HasPositiveRange || !IsFinite(atr[index]) || atr[index] <= 0 || !IsFinite(ema50[index]) || !IsFinite(ema50[index - 10])) return TrendQualification.Rejected("InvalidInput");
        parameters ??= StrategyParameters.V1; parameters.Validate();
        var highList=new List<ConfirmedPivot>(2);var lowList=new List<ConfirmedPivot>(2);
        for(var i=pivots.Count-1;i>=0&&(highList.Count<2||lowList.Count<2);i--){var pivot=pivots[i];if(pivot.ConfirmedIndex>index)continue;if(pivot.Type==PivotType.High&&highList.Count<2)highList.Add(pivot);if(pivot.Type==PivotType.Low&&lowList.Count<2)lowList.Add(pivot);}
        highList.Reverse();lowList.Reverse();var highs=highList.ToArray();var lows=lowList.ToArray();
        if (highs.Length < 2 || lows.Length < 2) return TrendQualification.Rejected("MissingPivots");
        var below = 0; var above = 0; var maxHigh = double.NegativeInfinity; var minLow = double.PositiveInfinity;
        for (var i = index - 49; i <= index; i++)
        {
            if (!bars[i].HasPositiveRange || !IsFinite(ema50[i])) return TrendQualification.Rejected("InvalidWindow");
            if (bars[i].Close < ema50[i]) below++;
            if (bars[i].Close > ema50[i]) above++;
            maxHigh = Math.Max(maxHigh, bars[i].High); minLow = Math.Min(minLow, bars[i].Low);
        }
        var down = highs[1].Price < highs[0].Price && lows[1].Price < lows[0].Price && ema50[index] < ema50[index - 10] && bars[index].Close < ema50[index] && below >= 33 && maxHigh - bars[index].Close >= parameters.MinimumTrendAtr * atr[index] && lows[1].PivotIndex > highs[1].PivotIndex;
        var up = highs[1].Price > highs[0].Price && lows[1].Price > lows[0].Price && ema50[index] > ema50[index - 10] && bars[index].Close > ema50[index] && above >= 33 && bars[index].Close - minLow >= parameters.MinimumTrendAtr * atr[index] && highs[1].PivotIndex > lows[1].PivotIndex;
        if (down == up) return TrendQualification.Rejected(down ? "AmbiguousTrend" : "ConditionsNotMet");
        return down
            ? new TrendQualification(TrendDirection.DowntrendForLong, "Qualified", lows[1], highs[1])
            : new TrendQualification(TrendDirection.UptrendForShort, "Qualified", highs[1], lows[1]);
    }

    /// <summary>
    /// 判断数值是否为有限值（非 NaN、非无穷）。
    /// </summary>
    /// <param name="value">待检查的数值。</param>
    /// <returns>有限时返回 true。</returns>
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
