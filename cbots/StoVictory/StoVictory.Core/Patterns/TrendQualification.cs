namespace StoVictory.Core.Patterns;

/// <summary>
/// 趋势方向：未合格、下跌趋势（为多单准备）或上涨趋势（为空单准备）。
/// </summary>
public enum TrendDirection
{
    /// <summary>未判定出合格趋势。</summary>
    None,
    /// <summary>下跌趋势，为多单反转候选准备。</summary>
    DowntrendForLong,
    /// <summary>上涨趋势，为空单反转候选准备。</summary>
    UptrendForShort
}

/// <summary>
/// 趋势判定结果：方向、理由以及构成趋势的两根关键摆动点（极值端与推进段起点）。
/// </summary>
/// <param name="Direction">判定出的趋势方向。</param>
/// <param name="Reason">判定状态标识，如 Qualified、InsufficientHistory、ConditionsNotMet。</param>
/// <param name="Extreme">趋势末端摆动点（下跌趋势为低点、上涨趋势为高点）。</param>
/// <param name="ImpulseStart">推进段起点摆动点。</param>
public sealed record TrendQualification(TrendDirection Direction, string Reason, ConfirmedPivot? Extreme, ConfirmedPivot? ImpulseStart)
{
    /// <summary>趋势是否合格（方向非 None）。</summary>
    public bool IsQualified => Direction != TrendDirection.None;

    /// <summary>
    /// 构造不合格的趋势判定。
    /// </summary>
    /// <param name="reason">不合格原因标识。</param>
    /// <returns>方向为 None 的判定结果。</returns>
    public static TrendQualification Rejected(string reason) => new(TrendDirection.None, reason, null, null);
}
