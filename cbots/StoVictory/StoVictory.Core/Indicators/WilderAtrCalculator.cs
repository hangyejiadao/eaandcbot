using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;

namespace StoVictory.Core.Indicators;

/// <summary>
/// Wilder ATR 计算器：首值取窗口内真实波幅的简单平均，之后按 Wilder 递推平滑；
/// 无效或零波幅 K 线会使对应位置保持 NaN。
/// </summary>
public static class WilderAtrCalculator
{
    /// <summary>
    /// 计算 ATR 序列。
    /// </summary>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <param name="period">ATR 周期，必须大于等于 1。</param>
    /// <returns>与输入等长的 ATR 数组，预热不足或数据无效处为 NaN。</returns>
    /// <exception cref="ArgumentNullException">bars 为 null 时抛出。</exception>
    /// <exception cref="ArgumentOutOfRangeException">period 小于 1 时抛出。</exception>
    public static double[] Calculate(IReadOnlyList<MarketBar> bars, int period = 14)
    {
        if (bars is null) throw new ArgumentNullException(nameof(bars));
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(period));
        var result = CreateNaNArray(bars.Count);
        if (bars.Count < period) return result;
        var trueRanges = CreateNaNArray(bars.Count);
        for (var i = 0; i < bars.Count; i++)
        {
            if (!bars[i].HasPositiveRange || (i > 0 && !bars[i - 1].IsValid)) continue;
            trueRanges[i] = i == 0
                ? bars[i].High - bars[i].Low
                : Math.Max(bars[i].High - bars[i].Low, Math.Max(Math.Abs(bars[i].High - bars[i - 1].Close), Math.Abs(bars[i].Low - bars[i - 1].Close)));
        }
        for (var i = period - 1; i < bars.Count; i++)
        {
            if (double.IsNaN(trueRanges[i])) continue;
            if (i > 0 && !double.IsNaN(result[i - 1])) { result[i] = (result[i - 1] * (period - 1) + trueRanges[i]) / period; continue; }
            var sum=0.0;var valid=true;for(var j=i-period+1;j<=i;j++){valid&=!double.IsNaN(trueRanges[j]);sum+=trueRanges[j];}if(valid)result[i]=sum/period;
        }
        return result;
    }

    /// <summary>
    /// 创建全部为 NaN 的数组。
    /// </summary>
    /// <param name="length">数组长度。</param>
    /// <returns>全 NaN 数组。</returns>
    private static double[] CreateNaNArray(int length)
    {
        var values = new double[length];
        for (var i = 0; i < length; i++) values[i] = double.NaN;
        return values;
    }
}
