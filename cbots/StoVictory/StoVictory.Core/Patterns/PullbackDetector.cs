using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;

namespace StoVictory.Core.Patterns;

/// <summary>
/// 小幅逆趋势回撤检测器：在合格趋势内识别反向摆动，检查回撤幅度、持续 K 线数与 Sto 极值，
/// 并在推进段起点被突破或回撤超限时判为失效。
/// </summary>
public static class PullbackDetector
{
    /// <summary>
    /// 在指定索引评估回撤状态。
    /// </summary>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <param name="slowK">慢化后的 Sto 主线序列。</param>
    /// <param name="trend">当前趋势判定结果。</param>
    /// <param name="index">当前已收盘 K 线索引。</param>
    /// <param name="parameters">策略参数；为 null 时使用 V1 默认值。</param>
    /// <returns>回撤评估结果，包含是否武装、是否失效、理由与量化幅度。</returns>
    /// <exception cref="ArgumentNullException">bars、slowK 或 trend 为 null 时抛出。</exception>
    public static PullbackEvaluation Evaluate(IReadOnlyList<MarketBar> bars, IReadOnlyList<double> slowK, TrendQualification trend, int index, StrategyParameters? parameters = null)
    {
        if (bars is null || slowK is null || trend is null) throw new ArgumentNullException();
        parameters ??= StrategyParameters.V1; parameters.Validate();
        if (!trend.IsQualified || trend.Extreme is null || trend.ImpulseStart is null) return PullbackEvaluation.Waiting("TrendNotQualified");
        if (index < 0 || index >= bars.Count || slowK.Count != bars.Count) return PullbackEvaluation.Waiting("InvalidIndex");
        var extreme = trend.Extreme.Value; var start = trend.ImpulseStart.Value;
        var count = index - extreme.PivotIndex;
        if (count < 1) return PullbackEvaluation.Waiting("BeforePullback");
        var impulse = trend.Direction == TrendDirection.DowntrendForLong ? start.Price - extreme.Price : extreme.Price - start.Price;
        if (!IsFinite(impulse) || impulse <= 0) return PullbackEvaluation.Expired("InvalidImpulse", impulse, double.NaN, double.NaN);
        var priceExtreme = trend.Direction == TrendDirection.DowntrendForLong ? double.NegativeInfinity : double.PositiveInfinity;
        int? stochasticIndex = null;
        for (var i = extreme.PivotIndex + 1; i <= index; i++)
        {
            if (!bars[i].HasPositiveRange || double.IsNaN(slowK[i])) return PullbackEvaluation.Waiting("InvalidInput", impulse);
            if (trend.Direction == TrendDirection.DowntrendForLong)
            {
                priceExtreme = Math.Max(priceExtreme, bars[i].High);
                if (slowK[i] >= parameters.Overbought) stochasticIndex ??= i;
                if (bars[i].Close >= start.Price) return PullbackEvaluation.Expired("ImpulseStartBroken", impulse, priceExtreme - extreme.Price, (priceExtreme - extreme.Price) / impulse);
            }
            else
            {
                priceExtreme = Math.Min(priceExtreme, bars[i].Low);
                if (slowK[i] <= parameters.Oversold) stochasticIndex ??= i;
                if (bars[i].Close <= start.Price) return PullbackEvaluation.Expired("ImpulseStartBroken", impulse, extreme.Price - priceExtreme, (extreme.Price - priceExtreme) / impulse);
            }
        }
        var pullback = trend.Direction == TrendDirection.DowntrendForLong ? priceExtreme - extreme.Price : extreme.Price - priceExtreme;
        var ratio = pullback / impulse;
        if (count > parameters.MaximumPullbackBars) return PullbackEvaluation.Expired("PullbackTooLong", impulse, pullback, ratio);
        if (pullback <= 0) return PullbackEvaluation.Waiting("NoPullback", impulse, pullback, ratio);
        if (ratio > parameters.MaximumPullbackRatio) return PullbackEvaluation.Expired("PullbackTooDeep", impulse, pullback, ratio);
        if (count < 3) return PullbackEvaluation.Waiting("PullbackTooShort", impulse, pullback, ratio);
        if (stochasticIndex is null) return PullbackEvaluation.Waiting("StochasticExtremeMissing", impulse, pullback, ratio);
        return new PullbackEvaluation(true, false, "Armed", impulse, pullback, ratio, stochasticIndex);
    }

    /// <summary>
    /// 判断数值是否为有限值（非 NaN、非无穷）。
    /// </summary>
    /// <param name="value">待检查的数值。</param>
    /// <returns>有限时返回 true。</returns>
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
