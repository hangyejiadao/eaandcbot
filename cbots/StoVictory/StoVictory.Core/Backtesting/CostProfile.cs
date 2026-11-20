namespace StoVictory.Core.Backtesting;

/// <summary>
/// 成本压力测试场景。倍率按 T0.3 冻结：1.5 倍和 2 倍用于稳健性验证。
/// </summary>
public enum CostScenario
{
    /// <summary>基准成本场景。</summary>
    Baseline,
    /// <summary>1.5 倍成本压力场景。</summary>
    OnePointFive,
    /// <summary>2 倍成本压力场景。</summary>
    Double
}

/// <summary>
/// 冻结的成交成本画像：点差、双边滑点、每 10 万基础货币的往返佣金以及隔夜掉期。
/// </summary>
/// <param name="SpreadPips">固定点差（pip）。</param>
/// <param name="SlippagePerSidePips">单边滑点（pip）。</param>
/// <param name="RoundTurnCommissionPer100k">每 10 万基础货币的往返佣金（美元）。</param>
/// <param name="OvernightSwapPer100k">每 10 万基础货币的隔夜掉期（美元）。</param>
public sealed record CostProfile(double SpreadPips, double SlippagePerSidePips, double RoundTurnCommissionPer100k, double OvernightSwapPer100k)
{
    /// <summary>
    /// 返回指定成本场景对应的冻结成本画像。
    /// </summary>
    /// <param name="scenario">成本压力场景。</param>
    /// <returns>该场景的 <see cref="CostProfile"/>。</returns>
    /// <exception cref="System.ArgumentOutOfRangeException">传入未定义的成本场景时抛出。</exception>
    public static CostProfile For(CostScenario scenario) => scenario switch
    {
        CostScenario.Baseline => new(1.2, 0.2, 7.0, 8.0),
        CostScenario.OnePointFive => new(1.8, 0.3, 10.5, 12.0),
        CostScenario.Double => new(2.4, 0.4, 14.0, 16.0),
        _ => throw new System.ArgumentOutOfRangeException(nameof(scenario))
    };
}
