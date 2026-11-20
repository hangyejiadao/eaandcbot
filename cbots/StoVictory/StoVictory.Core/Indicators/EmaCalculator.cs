using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;

namespace StoVictory.Core.Indicators;

/// <summary>
/// 指数移动平均（EMA）计算器：预热期使用简单平均启动，之后按标准指数权重递推；
/// 无效 K 线会使该位置保持 NaN，并在后续有效窗口内重新启动。
/// </summary>
public static class EmaCalculator
{
    /// <summary>
    /// 计算收盘价的 EMA 序列。
    /// </summary>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <param name="period">EMA 周期，必须大于等于 1。</param>
    /// <returns>与输入等长的 EMA 数组，预热不足或数据无效处为 NaN。</returns>
    /// <exception cref="ArgumentNullException">bars 为 null 时抛出。</exception>
    /// <exception cref="ArgumentOutOfRangeException">period 小于 1 时抛出。</exception>
    public static double[] Calculate(IReadOnlyList<MarketBar> bars, int period)
    {
        if (bars is null) throw new ArgumentNullException(nameof(bars));
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(period));
        var result = new double[bars.Count];
        for (var i = 0; i < result.Length; i++) result[i] = double.NaN;
        for (var i = period - 1; i < bars.Count; i++)
        {
            if (!bars[i].IsValid) continue;
            if (i > 0 && !double.IsNaN(result[i - 1]))
            {
                var alpha = 2.0 / (period + 1.0);
                result[i] = alpha * bars[i].Close + (1.0 - alpha) * result[i - 1];
                continue;
            }
            var sum = 0.0; var valid = true;
            for (var j = i - period + 1; j <= i; j++) { valid &= bars[j].IsValid; sum += bars[j].Close; }
            if (valid) result[i] = sum / period;
        }
        return result;
    }
}
