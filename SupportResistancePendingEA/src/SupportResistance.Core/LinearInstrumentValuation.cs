using System;

namespace SupportResistance.Core;

/// <summary>
/// 为离线分析和测试提供基于每手价格价值线性换算的品种估值。
/// </summary>
public sealed class LinearInstrumentValuation : IInstrumentValuation
{
    /// <summary>
    /// 初始化线性估值。
    /// </summary>
    /// <param name="tickSize">最小价格步长。</param>
    /// <param name="pipSize">一个 pip 的价格距离。</param>
    /// <param name="volumeInUnitsMin">最小下单 units。</param>
    /// <param name="volumeInUnitsMax">最大下单 units。</param>
    /// <param name="volumeInUnitsStep">下单 units 步长。</param>
    /// <param name="volumeInUnitsPerLot">每个显示 lot 对应的 units。</param>
    /// <param name="accountValuePerPriceUnitPerLot">每手每 1.0 价格变动对应的账户货币金额。</param>
    /// <param name="commissionPerLot">每手往返佣金。</param>
    /// <param name="swapPerLot">每手隔夜费预留。</param>
    /// <param name="accountBalance">账户余额。</param>
    /// <param name="accountEquity">账户权益。</param>
    /// <param name="freeMargin">可用保证金。</param>
    /// <param name="estimatedMarginPerUnit">每 unit 预估保证金。</param>
    public LinearInstrumentValuation(
        double tickSize,
        double pipSize,
        double volumeInUnitsMin,
        double volumeInUnitsMax,
        double volumeInUnitsStep,
        double volumeInUnitsPerLot,
        double accountValuePerPriceUnitPerLot,
        double commissionPerLot,
        double swapPerLot,
        double accountBalance,
        double accountEquity,
        double freeMargin,
        double estimatedMarginPerUnit = 0)
    {
        TickSize = tickSize;
        PipSize = pipSize;
        VolumeInUnitsMin = volumeInUnitsMin;
        VolumeInUnitsMax = volumeInUnitsMax;
        VolumeInUnitsStep = volumeInUnitsStep;
        VolumeInUnitsPerLot = volumeInUnitsPerLot;
        AccountValuePerPriceUnitPerLot = accountValuePerPriceUnitPerLot;
        CommissionPerLot = commissionPerLot;
        SwapPerLot = swapPerLot;
        AccountBalance = accountBalance;
        AccountEquity = accountEquity;
        FreeMargin = freeMargin;
        EstimatedMarginPerUnit = estimatedMarginPerUnit;
    }

    /// <summary>获取最小价格步长。</summary>
    public double TickSize { get; }

    /// <summary>获取一个 pip 的价格距离。</summary>
    public double PipSize { get; }

    /// <summary>获取最小下单 units。</summary>
    public double VolumeInUnitsMin { get; }

    /// <summary>获取最大下单 units。</summary>
    public double VolumeInUnitsMax { get; }

    /// <summary>获取下单 units 步长。</summary>
    public double VolumeInUnitsStep { get; }

    /// <summary>获取每个显示 lot 对应的 units。</summary>
    public double VolumeInUnitsPerLot { get; }

    /// <summary>获取每手每 1.0 价格变动对应的账户货币金额。</summary>
    public double AccountValuePerPriceUnitPerLot { get; }

    /// <summary>获取每手往返佣金。</summary>
    public double CommissionPerLot { get; }

    /// <summary>获取每手隔夜费预留。</summary>
    public double SwapPerLot { get; }

    /// <summary>获取经纪商最小止损价格距离。</summary>
    public double BrokerMinStopDistancePrice => 0;

    /// <summary>获取经纪商最小止盈价格距离。</summary>
    public double BrokerMinTakeProfitDistancePrice => 0;

    /// <summary>获取账户余额。</summary>
    public double AccountBalance { get; }

    /// <summary>获取账户权益。</summary>
    public double AccountEquity { get; }

    /// <summary>获取可用保证金。</summary>
    public double FreeMargin { get; }

    /// <summary>获取每 unit 预估保证金。</summary>
    public double EstimatedMarginPerUnit { get; }

    /// <summary>
    /// 按线性价格价值估算每手金额。
    /// </summary>
    /// <param name="stopLossDistance">止损价格距离。</param>
    /// <param name="targetProfitDistance">止盈价格距离。</param>
    /// <param name="slippageDistance">滑点价格距离。</param>
    /// <param name="quote">成功时返回金额估值。</param>
    /// <param name="failureReason">失败时返回原因码。</param>
    /// <returns>所有输入和输出均为有限值时返回 true。</returns>
    public bool TryQuote(
        double stopLossDistance,
        double targetProfitDistance,
        double slippageDistance,
        out RiskQuote quote,
        out string failureReason)
    {
        quote = new RiskQuote();
        if (!MarketMath.IsFinite(AccountValuePerPriceUnitPerLot)
            || AccountValuePerPriceUnitPerLot <= 0
            || !MarketMath.IsFinite(stopLossDistance)
            || !MarketMath.IsFinite(targetProfitDistance)
            || !MarketMath.IsFinite(slippageDistance)
            || stopLossDistance <= 0
            || targetProfitDistance <= 0
            || slippageDistance < 0)
        {
            failureReason = ReasonCodes.ValuationUnavailable;
            return false;
        }

        double loss = stopLossDistance * AccountValuePerPriceUnitPerLot;
        double profit = targetProfitDistance * AccountValuePerPriceUnitPerLot;
        double slippage = slippageDistance * AccountValuePerPriceUnitPerLot;
        if (!MarketMath.IsFinite(loss)
            || !MarketMath.IsFinite(profit)
            || !MarketMath.IsFinite(slippage)
            || loss <= 0
            || profit <= 0)
        {
            failureReason = ReasonCodes.ValuationUnavailable;
            return false;
        }

        quote = new RiskQuote
        {
            StopLossPerLot = loss,
            TargetProfitPerLot = profit,
            CommissionPerLot = CommissionPerLot,
            SlippagePerLot = slippage,
            SwapPerLot = SwapPerLot
        };
        failureReason = string.Empty;
        return true;
    }

    /// <summary>
    /// 将显示 lot 换算为 units。
    /// </summary>
    /// <param name="lots">显示手数。</param>
    /// <returns>units。</returns>
    public double QuantityToVolumeInUnits(double lots)
    {
        return lots * VolumeInUnitsPerLot;
    }

    /// <summary>
    /// 按步长向下规范化 units。
    /// </summary>
    /// <param name="units">原始 units。</param>
    /// <returns>合法且不大于原始值的 units。</returns>
    public double NormalizeVolumeInUnitsDown(double units)
    {
        if (!MarketMath.IsFinite(units) || units <= 0 || VolumeInUnitsStep <= 0)
        {
            return 0;
        }

        return Math.Floor((units / VolumeInUnitsStep) + 1e-10) * VolumeInUnitsStep;
    }

    /// <summary>
    /// 按每 unit 固定保证金估算总保证金。
    /// </summary>
    /// <param name="side">买卖方向；线性估值下不区分方向。</param>
    /// <param name="units">下单 units。</param>
    /// <returns>账户货币保证金。</returns>
    public double GetEstimatedMargin(TradeSide side, double units)
    {
        _ = side;
        return units * Math.Max(0, EstimatedMarginPerUnit);
    }
}
