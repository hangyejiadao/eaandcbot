using System;
using StoVictory.Core.Patterns;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 一笔成交的退出原因。均线穿越与时间退出可能在同一根 K 线同时成立。
/// </summary>
public enum BacktestExitReason
{
    /// <summary>硬止损触发。</summary>
    Stop,
    /// <summary>均线收盘穿越触发。</summary>
    EmaCross,
    /// <summary>最大持仓时间触发。</summary>
    Time,
    /// <summary>均线穿越与时间退出在同一根 K 线同时成立。</summary>
    EmaAndTime,
    /// <summary>回测数据结束时的强制平仓。</summary>
    EndOfData
}

/// <summary>
/// 回测引擎产出的单笔成交记录，覆盖入场、出场、成本与 R 倍数统计。
/// </summary>
/// <param name="SignalId">触发该成交的信号稳定标识，用于去重和跨运行追溯。</param>
/// <param name="Direction">策略方向，即形态识别的多空方向。</param>
/// <param name="EntryTimeUtc">入场时间（UTC）。</param>
/// <param name="EntryPrice">入场成交价格。</param>
/// <param name="StopPrice">成交时挂设的硬止损价格。</param>
/// <param name="VolumeUnits">成交交易量（基础货币单位）。</param>
/// <param name="ExitTimeUtc">出场时间（UTC）。</param>
/// <param name="ExitPrice">出场成交价格。</param>
/// <param name="ExitReason">出场原因，见 <see cref="BacktestExitReason"/>。</param>
/// <param name="GrossProfitUsd">未扣成本前的盈亏（美元）。</param>
/// <param name="CommissionUsd">佣金成本（美元）。</param>
/// <param name="SwapUsd">持仓期间掉期成本（美元）。</param>
/// <param name="NetProfitUsd">扣除全部成本后的净盈亏（美元）。</param>
/// <param name="NetR">净盈亏换算为 R 倍数的值。</param>
/// <param name="HoldingBars">持仓跨越的 K 线数量。</param>
public sealed record BacktestTrade(string SignalId, TrendDirection Direction, DateTime EntryTimeUtc, double EntryPrice, double StopPrice, double VolumeUnits, DateTime ExitTimeUtc, double ExitPrice, BacktestExitReason ExitReason, double GrossProfitUsd, double CommissionUsd, double SwapUsd, double NetProfitUsd, double NetR, int HoldingBars);
