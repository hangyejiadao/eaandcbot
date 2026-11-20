using System;

namespace VsCodeDebugBot.Core;

/// <summary>
/// 已收盘均线交叉方向。数值与常见多空信号一致：1 为多，-1 为空，0 为中性。
/// </summary>
public enum SignalDirection
{
    /// <summary>
    /// 空头交叉。
    /// </summary>
    Bearish = -1,

    /// <summary>
    /// 中性：相等、数据不足或数值无效。
    /// </summary>
    Neutral = 0,

    /// <summary>
    /// 多头交叉。
    /// </summary>
    Bullish = 1
}

/// <summary>
/// 只根据两根已收盘均线判断是否发生交叉。不读取行情，也不发送交易请求。
/// </summary>
public static class ClosedBarSignal
{
    /// <summary>
    /// 判断最近两根已收盘 K 线上的快慢均线是否发生交叉。
    /// 金叉要求前一根快线小于或等于慢线，且当前快线大于慢线；死叉相反。
    /// 相等、持续同向或任一数值无效时返回中性，避免把持续关系重复标成交叉。
    /// </summary>
    /// <param name="previousFast">前一根已收盘 K 线的快均线价格。</param>
    /// <param name="previousSlow">前一根已收盘 K 线的慢均线价格。</param>
    /// <param name="currentFast">最近一根已收盘 K 线的快均线价格。</param>
    /// <param name="currentSlow">最近一根已收盘 K 线的慢均线价格。</param>
    /// <returns>金叉返回 Bullish，死叉返回 Bearish，其余返回 Neutral。</returns>
    public static SignalDirection EvaluateCross(
        double previousFast,
        double previousSlow,
        double currentFast,
        double currentSlow)
    {
        if (!IsFinite(previousFast) || !IsFinite(previousSlow) || !IsFinite(currentFast) || !IsFinite(currentSlow))
        {
            return SignalDirection.Neutral;
        }

        if (previousFast <= previousSlow && currentFast > currentSlow)
        {
            return SignalDirection.Bullish;
        }

        if (previousFast >= previousSlow && currentFast < currentSlow)
        {
            return SignalDirection.Bearish;
        }

        return SignalDirection.Neutral;
    }

    /// <summary>
    /// 判断价格或指标值是否为可用的有限数。
    /// </summary>
    /// <param name="value">待检查的价格或指标值。</param>
    /// <returns>不是 NaN 且不是无穷大时返回 true。</returns>
    public static bool IsFinite(double value)
    {
        return !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
