using System;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 冻结的成交成本模型：在中间价基础上施加保守的 Bid/Ask 点差、滑点，并按交易量计算佣金与掉期。
/// 所有价格换算使用 EURUSD 的 0.0001 pip 尺寸。
/// </summary>
public sealed class ExecutionCostModel
{
    /// <summary>EURUSD 的 pip 尺寸（0.0001）。</summary>
    public const double PipSize = 0.0001;

    /// <summary>本次模型使用的成本画像。</summary>
    public CostProfile Profile { get; }

    /// <summary>
    /// 使用指定成本画像创建模型实例。
    /// </summary>
    /// <param name="profile">成本画像；不允许为 null。</param>
    /// <exception cref="ArgumentNullException">profile 为 null 时抛出。</exception>
    public ExecutionCostModel(CostProfile profile) => Profile = profile ?? throw new ArgumentNullException(nameof(profile));

    /// <summary>
    /// 计算入场成交价：多单按 Ask 侧（中间价加半个点差加滑点），空单按 Bid 侧。
    /// </summary>
    /// <param name="mid">当前中间价。</param>
    /// <param name="isLong">是否为多单。</param>
    /// <returns>不利方向的入场价格。</returns>
    public double EntryPrice(double mid, bool isLong) => mid + (isLong ? 1 : -1) * (Profile.SpreadPips / 2 + Profile.SlippagePerSidePips) * PipSize;

    /// <summary>
    /// 计算出场成交价：多单按 Bid 侧，空单按 Ask 侧，与入场方向相反。
    /// </summary>
    /// <param name="mid">当前中间价。</param>
    /// <param name="isLong">是否为多单。</param>
    /// <returns>不利方向的出场价格。</returns>
    public double ExitPrice(double mid, bool isLong) => mid + (isLong ? -1 : 1) * (Profile.SpreadPips / 2 + Profile.SlippagePerSidePips) * PipSize;

    /// <summary>
    /// 计算止损触发成交价：若价格跳空穿越止损，则按开盘价（更不利侧）成交并叠加滑点，否则按止损价成交。
    /// </summary>
    /// <param name="stop">挂设的止损价格。</param>
    /// <param name="isLong">是否为多单。</param>
    /// <param name="sideOpen">跳空后开盘时模型使用的价格。</param>
    /// <returns>止损触发后的实际成交价格。</returns>
    public double StopFill(double stop, bool isLong, double sideOpen)
    {
        var gap = isLong ? sideOpen <= stop : sideOpen >= stop;
        var basePrice = gap ? sideOpen : stop;
        return basePrice + (isLong ? -1 : 1) * Profile.SlippagePerSidePips * PipSize;
    }

    /// <summary>
    /// 按交易量计算往返佣金（美元）。
    /// </summary>
    /// <param name="volumeUnits">交易量（基础货币单位）。</param>
    /// <returns>佣金金额（美元）。</returns>
    public double Commission(double volumeUnits) => Profile.RoundTurnCommissionPer100k * volumeUnits / 100000.0;

    /// <summary>
    /// 按持仓期间跨越的 UTC 22:00 换息点计算掉期；周三跨越按三倍计，周末不额外计。
    /// </summary>
    /// <param name="volumeUnits">交易量（基础货币单位）。</param>
    /// <param name="entryUtc">入场时间（UTC）。</param>
    /// <param name="exitUtc">出场时间（UTC）。</param>
    /// <returns>掉期金额（美元）。</returns>
    public double Swap(double volumeUnits, DateTime entryUtc, DateTime exitUtc)
    {
        var charge=0.0; var cursor=new DateTime(entryUtc.Year,entryUtc.Month,entryUtc.Day,22,0,0,DateTimeKind.Utc); if(cursor<=entryUtc) cursor=cursor.AddDays(1);
        while(cursor<=exitUtc){charge += Profile.OvernightSwapPer100k * volumeUnits / 100000.0 * (cursor.DayOfWeek==DayOfWeek.Wednesday?3:1);cursor=cursor.AddDays(1);}
        return charge;
    }
}
