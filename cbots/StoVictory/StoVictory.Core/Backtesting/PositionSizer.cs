using System;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 固定风险交易量计算器：按账户权益的 0.10% 计划风险与止损距离计算交易量，
/// 向下合法化到 1000 单位步进，并在合法化后复核实际风险、点差占比与保证金水平。
/// </summary>
public static class PositionSizer
{
    /// <summary>
    /// 计算并校验一笔交易的计划交易量。
    /// </summary>
    /// <param name="equity">当前账户权益。</param>
    /// <param name="entryPrice">计划入场价格。</param>
    /// <param name="stopPrice">计划硬止损价格。</param>
    /// <param name="spreadPips">当前点差（pip）。</param>
    /// <returns>包含是否允许、拒绝原因、交易量、计划风险与保证金水平的计算结果。</returns>
    public static PositionSizingResult Calculate(double equity, double entryPrice, double stopPrice, double spreadPips)
    {
        var riskAmount=equity*0.001; var distance=Math.Abs(entryPrice-stopPrice);
        if (!Finite(equity)||!Finite(entryPrice)||!Finite(stopPrice)||equity<=0||distance<=0) return new(false,"InvalidInput",0,0,0);
        var volume=Math.Min(1000000,Math.Floor((riskAmount/distance)/1000)*1000);
        if(volume<1000)return new(false,"BelowMinimumVolume",volume,volume*distance,0);
        var plannedRisk=volume*distance; if(plannedRisk>riskAmount*1.01)return new(false,"RiskExceeded",volume,plannedRisk,0);
        if(spreadPips*ExecutionCostModel.PipSize/distance>0.15)return new(false,"SpreadRatioExceeded",volume,plannedRisk,0);
        var margin=volume*entryPrice/30.0;var marginLevel=margin>0?equity/margin*100:0;if(marginLevel<300)return new(false,"MarginLevelTooLow",volume,plannedRisk,marginLevel);
        return new(true,"Allowed",volume,plannedRisk,marginLevel);
    }

    /// <summary>
    /// 判断数值是否为有限值（非 NaN、非无穷）。
    /// </summary>
    /// <param name="value">待检查的数值。</param>
    /// <returns>有限时返回 true。</returns>
    private static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
}
