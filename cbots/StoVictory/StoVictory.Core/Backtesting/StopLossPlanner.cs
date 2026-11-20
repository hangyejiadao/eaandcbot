using System;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 紧止损策略：当原始止损距离不足以覆盖成本（点差占比超过 15% 上限）时，
/// 可选择拒绝交易或在不靠近价格的前提下向外放宽止损。
/// </summary>
public enum TightStopPolicy
{
    /// <summary>拒绝止损距离不足的交易。</summary>
    Reject,
    /// <summary>向外放宽止损至成本下限并重新缩量。</summary>
    WidenToCostFloor
}

/// <summary>
/// 止损调整规划器，将冻结的紧止损策略应用于原始止损价格。
/// </summary>
public static class StopLossPlanner
{
    /// <summary>
    /// 根据紧止损策略返回实际使用的止损价格。
    /// </summary>
    /// <param name="entryPrice">入场价格。</param>
    /// <param name="originalStopPrice">原始止损价格。</param>
    /// <param name="isLong">是否为多单。</param>
    /// <param name="spreadPips">当前点差（pip）。</param>
    /// <param name="policy">紧止损策略。</param>
    /// <returns>实际止损价格；Reject 策略下与原始止损一致。</returns>
    /// <exception cref="ArgumentOutOfRangeException">输入非有限、入场价非正、点差为负或策略未知时抛出。</exception>
    /// <exception cref="ArgumentException">止损未位于入场价格保护侧时抛出。</exception>
    public static double Apply(double entryPrice, double originalStopPrice, bool isLong, double spreadPips, TightStopPolicy policy)
    {
        if (!Finite(entryPrice) || !Finite(originalStopPrice) || !Finite(spreadPips) || entryPrice <= 0 || spreadPips < 0)
            throw new ArgumentOutOfRangeException(nameof(entryPrice));
        if ((isLong && originalStopPrice >= entryPrice) || (!isLong && originalStopPrice <= entryPrice))
            throw new ArgumentException("Stop must remain on the protective side of entry.", nameof(originalStopPrice));
        if (policy == TightStopPolicy.Reject) return originalStopPrice;
        if (policy != TightStopPolicy.WidenToCostFloor) throw new ArgumentOutOfRangeException(nameof(policy));

        var minimumDistance = spreadPips * ExecutionCostModel.PipSize / 0.15 * (1 + 1e-12);
        return isLong
            ? Math.Min(originalStopPrice, entryPrice - minimumDistance)
            : Math.Max(originalStopPrice, entryPrice + minimumDistance);
    }

    /// <summary>
    /// 判断数值是否为有限值（非 NaN、非无穷）。
    /// </summary>
    /// <param name="value">待检查的数值。</param>
    /// <returns>有限时返回 true。</returns>
    private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
