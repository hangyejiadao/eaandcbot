using System;
using StoVictory.Core.Domain;
using StoVictory.Core.Signals;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 一次回测的完整配置：品种、周期、基线、时间范围、成本场景、策略参数与紧止损策略。
/// 提交前必须通过 <see cref="Validate"/> 校验。
/// </summary>
/// <param name="Symbol">交易品种标识（如 EURUSD）。</param>
/// <param name="TimeFrame">回测周期（如 h1）。</param>
/// <param name="Baseline">入场确认基线：价格确认或 Sto 交叉。</param>
/// <param name="FromUtc">回测开始时间（UTC，含）。</param>
/// <param name="ToUtcExclusive">回测结束时间（UTC，不含）。</param>
/// <param name="CostScenario">成本场景，决定点差、滑点、佣金和掉期倍率。</param>
/// <param name="Parameters">策略参数；为 null 时使用 <see cref="StrategyParameters.V1"/> 默认值。</param>
/// <param name="StopPolicy">硬止损距离过小时的处理策略：拒绝交易或向外放宽止损。</param>
public sealed record BacktestSettings(string Symbol, string TimeFrame, StrategyBaseline Baseline, DateTime FromUtc, DateTime ToUtcExclusive, CostScenario CostScenario = CostScenario.Baseline, StrategyParameters? Parameters = null, TightStopPolicy StopPolicy = TightStopPolicy.Reject)
{
    /// <summary>
    /// 校验配置合法性：品种与周期非空、时间范围为合法 UTC 区间，并校验策略参数。
    /// </summary>
    /// <exception cref="ArgumentException">品种/周期为空、时间范围非法或参数校验失败时抛出。</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Symbol) || string.IsNullOrWhiteSpace(TimeFrame)) throw new ArgumentException("Symbol and timeframe are required.");
        if (FromUtc.Kind != DateTimeKind.Utc || ToUtcExclusive.Kind != DateTimeKind.Utc || FromUtc >= ToUtcExclusive) throw new ArgumentException("A valid UTC range is required.");
        (Parameters??StrategyParameters.V1).Validate();
    }
}
