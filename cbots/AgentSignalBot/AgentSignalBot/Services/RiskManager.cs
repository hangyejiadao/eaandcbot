using System;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots.AgentSignalBot;

/// <summary>
/// 风控相关参数集合，由 cBot 的公开参数填充。
/// </summary>
public sealed class RiskSettings
{
    /// <summary>
    /// 允许开单的最低置信度，取值 0 到 1。
    /// </summary>
    public double MinConfidence { get; set; }

    /// <summary>
    /// 该策略允许的最大同时持仓数。
    /// </summary>
    public int MaxPositions { get; set; }

    /// <summary>
    /// 是否优先采用智能体给出的止损止盈价。
    /// </summary>
    public bool UseAiStopLossTakeProfit { get; set; }

    /// <summary>
    /// 智能体未给出合理止损时的回退止损距离（pip）。
    /// </summary>
    public double FallbackStopLossPips { get; set; }

    /// <summary>
    /// 智能体未给出合理止盈时的回退止盈距离（pip）。
    /// </summary>
    public double FallbackTakeProfitPips { get; set; }

    /// <summary>
    /// 允许的最小止损距离（pip）。
    /// </summary>
    public double MinStopPips { get; set; }
}

/// <summary>
/// 风控校验结果，包含是否允许、拒绝原因以及确定的止损止盈价格与距离。
/// </summary>
public sealed class RiskResult
{
    /// <summary>
    /// 是否允许开单。
    /// </summary>
    public bool Allowed { get; set; }

    /// <summary>
    /// 拒绝原因；允许时为空字符串。
    /// </summary>
    public string Reason { get; set; }

    /// <summary>
    /// 交易方向。
    /// </summary>
    public TradeType TradeType { get; set; }

    /// <summary>
    /// 开单价（BUY 取 Ask，SELL 取 Bid）。
    /// </summary>
    public double EntryPrice { get; set; }

    /// <summary>
    /// 最终止损价。
    /// </summary>
    public double StopLossPrice { get; set; }

    /// <summary>
    /// 最终止盈价。
    /// </summary>
    public double TakeProfitPrice { get; set; }

    /// <summary>
    /// 止损距离（pip）。
    /// </summary>
    public double StopLossPips { get; set; }

    /// <summary>
    /// 止盈距离（pip）。
    /// </summary>
    public double TakeProfitPips { get; set; }
}

/// <summary>
/// 交易信号风控门禁：校验方向、置信度、持仓数、止损止盈合法性。
/// </summary>
public sealed class RiskManager
{
    /// <summary>
    /// 校验信号并确定可用于下单的止损止盈价格与距离。
    /// </summary>
    /// <param name="signal">智能体返回的信号。</param>
    /// <param name="symbol">当前品种，用于获取点值大小。</param>
    /// <param name="ask">当前卖价。</param>
    /// <param name="bid">当前买价。</param>
    /// <param name="settings">风控参数。</param>
    /// <param name="openPositionCount">该策略当前已开持仓数。</param>
    /// <returns>风控校验结果。</returns>
    public RiskResult Validate(
        TradingSignal signal,
        Symbol symbol,
        double ask,
        double bid,
        RiskSettings settings,
        int openPositionCount)
    {
        var result = new RiskResult { Allowed = false, Reason = string.Empty };

        if (signal is null || !signal.HasTradableDirection())
        {
            result.Reason = "智能体未给出可交易方向（NONE 或空）。";
            return result;
        }

        if (signal.Confidence < settings.MinConfidence)
        {
            result.Reason = "置信度低于门槛。Confidence=" + signal.Confidence.ToString("F3");
            return result;
        }

        if (openPositionCount >= settings.MaxPositions)
        {
            result.Reason = "已达到最大持仓数。";
            return result;
        }

        var isBuy = string.Equals(signal.Direction, "BUY", StringComparison.Ordinal);
        result.TradeType = isBuy ? TradeType.Buy : TradeType.Sell;
        result.EntryPrice = isBuy ? ask : bid;

        if (!ResolveStopTakeProfit(signal, settings, isBuy, symbol, result))
        {
            return result;
        }

        if (result.StopLossPips < settings.MinStopPips)
        {
            result.Reason = "止损距离过小（" + result.StopLossPips.ToString("F1") + " pips）。";
            return result;
        }

        if (result.TakeProfitPips <= 0)
        {
            result.Reason = "止盈距离无效。";
            return result;
        }

        result.Allowed = true;
        return result;
    }

    /// <summary>
    /// 计算并校验止损止盈，优先采用智能体给出的价格，必要时回退到固定 pip 距离。
    /// </summary>
    /// <param name="signal">智能体信号。</param>
    /// <param name="settings">风控参数。</param>
    /// <param name="isBuy">是否 BUY。</param>
    /// <param name="symbol">当前品种，用于获取点值大小。</param>
    /// <param name="result">风控结果，用于回写价格与距离。</param>
    /// <returns>止损止盈确定后返回 true。</returns>
    private bool ResolveStopTakeProfit(
        TradingSignal signal,
        RiskSettings settings,
        bool isBuy,
        Symbol symbol,
        RiskResult result)
    {
        var pipSize = symbol.PipSize;

        if (settings.UseAiStopLossTakeProfit && signal.StopLoss.HasValue && signal.TakeProfit.HasValue)
        {
            var stopPrice = signal.StopLoss.Value;
            var takePrice = signal.TakeProfit.Value;
            var valid = isBuy
                ? (stopPrice < result.EntryPrice && takePrice > result.EntryPrice)
                : (stopPrice > result.EntryPrice && takePrice < result.EntryPrice);

            if (valid && IsReasonablePrice(stopPrice) && IsReasonablePrice(takePrice))
            {
                result.StopLossPrice = stopPrice;
                result.TakeProfitPrice = takePrice;
                result.StopLossPips = Math.Abs(result.EntryPrice - stopPrice) / pipSize;
                result.TakeProfitPips = Math.Abs(takePrice - result.EntryPrice) / pipSize;
                return true;
            }
        }

        ApplyFallbackPips(isBuy, settings, pipSize, result);
        return true;
    }

    /// <summary>
    /// 应用固定 pip 距离作为止损止盈。
    /// </summary>
    /// <param name="isBuy">是否 BUY。</param>
    /// <param name="settings">风控参数。</param>
    /// <param name="pipSize">当前品种的点值大小。</param>
    /// <param name="result">风控结果，用于回写价格与距离。</param>
    private static void ApplyFallbackPips(bool isBuy, RiskSettings settings, double pipSize, RiskResult result)
    {
        result.StopLossPrice = isBuy
            ? result.EntryPrice - settings.FallbackStopLossPips * pipSize
            : result.EntryPrice + settings.FallbackStopLossPips * pipSize;
        result.TakeProfitPrice = isBuy
            ? result.EntryPrice + settings.FallbackTakeProfitPips * pipSize
            : result.EntryPrice - settings.FallbackTakeProfitPips * pipSize;
        result.StopLossPips = settings.FallbackStopLossPips;
        result.TakeProfitPips = settings.FallbackTakeProfitPips;
    }

    /// <summary>
    /// 判断价格是否为可用于交易的正有限值。
    /// </summary>
    /// <param name="price">待判断价格。</param>
    /// <returns>价格大于零且非 NaN/无穷时返回 true。</returns>
    private static bool IsReasonablePrice(double price)
    {
        return price > 0 && !double.IsNaN(price) && !double.IsInfinity(price);
    }
}

/// <summary>
/// 依据账户权益、风险百分比与止损距离计算交易量。
/// </summary>
public static class PositionSizer
{
    /// <summary>
    /// 计算并向下合法化交易量；无法满足最小交易量时返回 0。
    /// </summary>
    /// <param name="symbol">当前品种。</param>
    /// <param name="equity">当前账户权益。</param>
    /// <param name="riskPercent">每单风险百分比。</param>
    /// <param name="stopLossPips">止损距离（pip）。</param>
    /// <returns>合法化后的交易单位数；无有效值时返回 0。</returns>
    public static double CalculateVolumeInUnits(Symbol symbol, double equity, double riskPercent, double stopLossPips)
    {
        if (stopLossPips <= 0 || equity <= 0 || riskPercent <= 0)
        {
            return 0;
        }

        var riskAmount = equity * riskPercent / 100.0;
        var volume = symbol.VolumeForFixedRisk(riskAmount, stopLossPips, RoundingMode.Down);

        if (volume <= 0 || volume < symbol.VolumeInUnitsMin)
        {
            return 0;
        }

        return Math.Min(volume, symbol.VolumeInUnitsMax);
    }

    /// <summary>
    /// 估算指定交易量与止损距离对应的风险金额。
    /// </summary>
    /// <param name="symbol">当前品种。</param>
    /// <param name="volume">交易单位数。</param>
    /// <param name="stopLossPips">止损距离（pip）。</param>
    /// <returns>账户货币计价的估算风险金额。</returns>
    public static double EstimateRiskAmount(Symbol symbol, double volume, double stopLossPips)
    {
        return symbol.AmountRisked(volume, stopLossPips);
    }
}