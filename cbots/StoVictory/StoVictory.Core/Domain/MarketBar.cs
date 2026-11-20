using System;

namespace StoVictory.Core.Domain;

/// <summary>
/// 不可变的市场 K 线：只承载 OHLC、开仓 UTC 时间与 tick 成交量，不含任何未来信息。
/// </summary>
/// <param name="OpenTimeUtc">K 线开盘时间（UTC）。</param>
/// <param name="Open">开盘价。</param>
/// <param name="High">最高价。</param>
/// <param name="Low">最低价。</param>
/// <param name="Close">收盘价。</param>
/// <param name="TickVolume">tick 成交量。</param>
public readonly record struct MarketBar(
    DateTime OpenTimeUtc,
    double Open,
    double High,
    double Low,
    double Close,
    long TickVolume)
{
    /// <summary>
    /// 校验 OHLC 不变量：价格为有限值、High 不低于 Open/Close、Low 不高于 Open/Close、成交量非负且时间为 UTC。
    /// </summary>
    public bool IsValid =>
        OpenTimeUtc.Kind == DateTimeKind.Utc &&
        IsFinite(Open) && IsFinite(High) && IsFinite(Low) && IsFinite(Close) &&
        High >= Math.Max(Open, Close) &&
        Low <= Math.Min(Open, Close) &&
        High >= Low &&
        TickVolume >= 0;

    /// <summary>
    /// K 线是否有效且具有正波幅（High 严格大于 Low），正波幅是多数形态计算的前置条件。
    /// </summary>
    public bool HasPositiveRange => IsValid && High > Low;

    /// <summary>
    /// 判断数值是否为有限值（非 NaN、非无穷）。
    /// </summary>
    /// <param name="value">待检查的数值。</param>
    /// <returns>有限时返回 true。</returns>
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
