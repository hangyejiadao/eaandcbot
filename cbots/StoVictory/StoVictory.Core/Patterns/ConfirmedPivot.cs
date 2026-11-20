using System;

namespace StoVictory.Core.Patterns;

/// <summary>
/// 摆动点类型：局部高点或局部低点。
/// </summary>
public enum PivotType
{
    /// <summary>局部高点。</summary>
    High,
    /// <summary>局部低点。</summary>
    Low
}

/// <summary>
/// 已确认的摆动点：以候选 K 线为锚，在其后两根 K 线收盘后确认。
/// </summary>
/// <param name="Type">摆动点类型。</param>
/// <param name="PivotIndex">摆动点候选 K 线索引。</param>
/// <param name="ConfirmedIndex">摆动点获得确认的 K 线索引。</param>
/// <param name="PivotTimeUtc">摆动点 K 线的开盘时间（UTC）。</param>
/// <param name="Price">摆动点价格（高点或低点）。</param>
public readonly record struct ConfirmedPivot(PivotType Type, int PivotIndex, int ConfirmedIndex, DateTime PivotTimeUtc, double Price);
