using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;

namespace StoVictory.Core.Indicators;

/// <summary>
/// Stochastic Oscillator 三线结果：原始 %K、慢化后的 %K 主线和 %D 信号线。
/// </summary>
/// <param name="RawK">未慢化的原始 %K 序列。</param>
/// <param name="SlowK">慢化后的 %K 主线序列。</param>
/// <param name="PercentD">%D 信号线序列。</param>
public sealed record StochasticSeries(double[] RawK, double[] SlowK, double[] PercentD);

/// <summary>
/// Stochastic 计算器：按冻结的默认参数（K=14、慢化=3、D=3）生成与 cTrader 黄金样本核对一致的序列。
/// 只使用已收盘 K 线，窗口内任一 K 线无效或零波幅时保持 NaN。
/// </summary>
public static class StochasticCalculator
{
    /// <summary>
    /// 计算指定参数下的随机指标三线序列。
    /// </summary>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <param name="kPeriods">%K 周期。</param>
    /// <param name="kSlowing">%K 慢化周期。</param>
    /// <param name="dPeriods">%D 周期。</param>
    /// <returns>包含 RawK、SlowK、PercentD 的计算结果。</returns>
    /// <exception cref="ArgumentNullException">bars 为 null 时抛出。</exception>
    /// <exception cref="ArgumentOutOfRangeException">任一周期小于 1 时抛出。</exception>
    public static StochasticSeries Calculate(IReadOnlyList<MarketBar> bars, int kPeriods = 14, int kSlowing = 3, int dPeriods = 3)
    {
        if (bars is null) throw new ArgumentNullException(nameof(bars));
        if (kPeriods < 1 || kSlowing < 1 || dPeriods < 1) throw new ArgumentOutOfRangeException();
        var raw = NaNs(bars.Count); var slow = NaNs(bars.Count); var signal = NaNs(bars.Count);
        for (var i = kPeriods - 1; i < bars.Count; i++)
        {
            var high = double.NegativeInfinity; var low = double.PositiveInfinity; var valid = true;
            for (var j = i - kPeriods + 1; j <= i; j++) { valid &= bars[j].HasPositiveRange; high = Math.Max(high, bars[j].High); low = Math.Min(low, bars[j].Low); }
            if (valid && high > low) raw[i] = 100.0 * (bars[i].Close - low) / (high - low);
        }
        SimpleAverage(raw, slow, kSlowing);
        SimpleAverage(slow, signal, dPeriods);
        return new StochasticSeries(raw, slow, signal);
    }

    /// <summary>
    /// 对源序列做滑动简单平均写入目标序列；窗口内存在 NaN 时目标保持 NaN。
    /// </summary>
    /// <param name="source">源序列。</param>
    /// <param name="destination">目标序列，与源等长。</param>
    /// <param name="period">平均周期。</param>
    private static void SimpleAverage(double[] source, double[] destination, int period)
    {
        for (var i = period - 1; i < source.Length; i++)
        {
            var sum = 0.0; var valid = true;
            for (var j = i - period + 1; j <= i; j++) { valid &= !double.IsNaN(source[j]); sum += source[j]; }
            if (valid) destination[i] = sum / period;
        }
    }

    /// <summary>
    /// 创建全部为 NaN 的数组。
    /// </summary>
    /// <param name="count">数组长度。</param>
    /// <returns>全 NaN 数组。</returns>
    private static double[] NaNs(int count) { var values = new double[count]; for (var i = 0; i < count; i++) values[i] = double.NaN; return values; }
}
