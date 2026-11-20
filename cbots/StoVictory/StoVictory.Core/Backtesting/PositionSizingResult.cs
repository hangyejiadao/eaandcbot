namespace StoVictory.Core.Backtesting;

/// <summary>
/// 交易量计算的结果：是否允许开仓、拒绝原因、合法化后的交易量、计划风险与保证金水平。
/// </summary>
/// <param name="IsAllowed">是否允许按该交易量开仓。</param>
/// <param name="Reason">拒绝原因标识；允许时为 "Allowed"。</param>
/// <param name="VolumeUnits">合法化后的交易量（基础货币单位）。</param>
/// <param name="PlannedRiskUsd">按该交易量计算的计划风险（美元）。</param>
/// <param name="MarginLevelPercent">按当前权益计算的保证金水平（百分比）。</param>
public sealed record PositionSizingResult(bool IsAllowed, string Reason, double VolumeUnits, double PlannedRiskUsd, double MarginLevelPercent);
