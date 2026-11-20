using System.Collections.Generic;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 一次规则回测的汇总结果，包含逐笔成交、事件计数和账户层面的收益/回撤统计。
/// </summary>
/// <param name="Trades">按时间顺序排列的成交记录列表。</param>
/// <param name="EventCounts">信号链各阶段事件（如趋势合格、形态失效、风控拒绝）的计数映射。</param>
/// <param name="InitialBalance">回测起始账户余额。</param>
/// <param name="FinalBalance">回测结束时的账户余额。</param>
/// <param name="TotalR">全部成交的 R 倍数总和（1R 等于单笔计划风险）。</param>
/// <param name="MaximumDrawdownR">以 R 为单位衡量的最大账户回撤。</param>
/// <param name="MaximumDrawdownPercent">以百分比衡量的最大账户回撤。</param>
public sealed record BacktestResult(IReadOnlyList<BacktestTrade> Trades, IReadOnlyDictionary<string,int> EventCounts, double InitialBalance, double FinalBalance, double TotalR, double MaximumDrawdownR, double MaximumDrawdownPercent);
