using System;
using cAlgo.API;
using cAlgo.API.Internals;
using SupportResistance.Core;

namespace cAlgo.Robots;

/// <summary>
/// 使用 cTrader Symbol 与 AssetConverter 为纯核心算法提供品种规格和金额估值。
/// </summary>
internal sealed class CtraderInstrumentValuation : IInstrumentValuation
{
    /// <summary>所属 cBot，用于访问账户、资产换算和保证金估算。</summary>
    private readonly Robot owner;

    /// <summary>目标交易品种。</summary>
    private readonly Symbol symbol;

    /// <summary>每手往返佣金配置。</summary>
    private readonly double commissionPerLot;

    /// <summary>每手隔夜费预留。</summary>
    private readonly double swapPerLot;

    /// <summary>允许的参考估值相对误差百分比。</summary>
    private readonly double valuationTolerancePercent;

    /// <summary>
    /// 初始化 cTrader 估值适配器。
    /// </summary>
    /// <param name="owner">所属 cBot。</param>
    /// <param name="symbol">目标交易品种。</param>
    /// <param name="commissionPerLot">每手往返佣金。</param>
    /// <param name="swapPerLot">每手隔夜费预留。</param>
    /// <param name="valuationTolerancePercent">参考与动态估值的最大相对误差百分比。</param>
    public CtraderInstrumentValuation(
        Robot owner,
        Symbol symbol,
        double commissionPerLot,
        double swapPerLot,
        double valuationTolerancePercent)
    {
        this.owner = owner;
        this.symbol = symbol;
        this.commissionPerLot = commissionPerLot;
        this.swapPerLot = swapPerLot;
        this.valuationTolerancePercent = valuationTolerancePercent;
    }

    /// <summary>获取最小价格步长。</summary>
    public double TickSize => symbol.TickSize;

    /// <summary>获取一个 pip 的价格距离。</summary>
    public double PipSize => symbol.PipSize;

    /// <summary>获取最小下单 units。</summary>
    public double VolumeInUnitsMin => symbol.VolumeInUnitsMin;

    /// <summary>获取最大下单 units。</summary>
    public double VolumeInUnitsMax => symbol.VolumeInUnitsMax;

    /// <summary>获取下单 units 步长。</summary>
    public double VolumeInUnitsStep => symbol.VolumeInUnitsStep;

    /// <summary>获取每个显示 lot 对应的 units。</summary>
    public double VolumeInUnitsPerLot => symbol.QuantityToVolumeInUnits(1);

    /// <summary>获取经纪商最小止损价格距离。</summary>
    public double BrokerMinStopDistancePrice => ConvertDistanceToPrice(symbol.MinStopLossDistance);

    /// <summary>获取经纪商最小止盈价格距离。</summary>
    public double BrokerMinTakeProfitDistancePrice => ConvertDistanceToPrice(symbol.MinTakeProfitDistance);

    /// <summary>获取账户余额。</summary>
    public double AccountBalance => owner.Account.Balance;

    /// <summary>获取账户权益。</summary>
    public double AccountEquity => owner.Account.Equity;

    /// <summary>获取账户可用保证金。</summary>
    public double FreeMargin => owner.Account.FreeMargin;

    /// <summary>
    /// 使用 AmountRisked 与 AssetConverter 动态换算进行保守估值。
    /// </summary>
    /// <param name="stopLossDistance">止损绝对价格距离。</param>
    /// <param name="targetProfitDistance">止盈绝对价格距离。</param>
    /// <param name="slippageDistance">滑点绝对价格距离。</param>
    /// <param name="quote">成功时返回每手金额。</param>
    /// <param name="failureReason">失败时返回原因码。</param>
    /// <returns>两种估值均可用且误差在容忍范围内时返回 true。</returns>
    public bool TryQuote(
        double stopLossDistance,
        double targetProfitDistance,
        double slippageDistance,
        out RiskQuote quote,
        out string failureReason)
    {
        quote = new RiskQuote();
        if (commissionPerLot < 0)
        {
            failureReason = ReasonCodes.CostUnconfigured;
            return false;
        }

        if (!IsPositive(stopLossDistance)
            || !IsPositive(targetProfitDistance)
            || !IsNonNegative(slippageDistance)
            || !IsPositive(PipSize)
            || !MarketMath.IsFinite(commissionPerLot))
        {
            failureReason = ReasonCodes.ValuationUnavailable;
            return false;
        }

        double referenceUnits = symbol.NormalizeVolumeInUnits(
            symbol.QuantityToVolumeInUnits(1),
            RoundingMode.Down);
        if (referenceUnits < symbol.VolumeInUnitsMin)
        {
            referenceUnits = symbol.VolumeInUnitsMin;
        }

        double referenceLots = symbol.VolumeInUnitsToQuantity(referenceUnits);
        if (!IsPositive(referenceLots))
        {
            failureReason = ReasonCodes.ValuationUnavailable;
            return false;
        }

        double stopPips = stopLossDistance / PipSize;
        double targetPips = targetProfitDistance / PipSize;
        double slippagePips = slippageDistance / PipSize;
        double referenceLoss = symbol.AmountRisked(referenceUnits, stopPips) / referenceLots;
        double referenceProfit = symbol.AmountRisked(referenceUnits, targetPips) / referenceLots;
        double referenceSlippage = symbol.AmountRisked(referenceUnits, slippagePips) / referenceLots;
        if (!IsPositive(referenceLoss) || !IsPositive(referenceProfit))
        {
            failureReason = ReasonCodes.ValuationUnavailable;
            return false;
        }

        if (!TryConvertPriceValue(referenceUnits, stopLossDistance, out double dynamicLoss)
            || !TryConvertPriceValue(referenceUnits, targetProfitDistance, out double dynamicProfit)
            || !TryConvertPriceValue(referenceUnits, slippageDistance, out double dynamicSlippage))
        {
            failureReason = ReasonCodes.ValuationUnavailable;
            return false;
        }

        if (!WithinTolerance(referenceLoss, dynamicLoss)
            || !WithinTolerance(referenceProfit, dynamicProfit)
            || !WithinTolerance(referenceSlippage, dynamicSlippage))
        {
            failureReason = ReasonCodes.ValuationUnavailable;
            return false;
        }

        quote = new RiskQuote
        {
            StopLossPerLot = Math.Max(referenceLoss, dynamicLoss),
            TargetProfitPerLot = Math.Min(referenceProfit, dynamicProfit),
            CommissionPerLot = commissionPerLot,
            SlippagePerLot = Math.Max(referenceSlippage, dynamicSlippage),
            SwapPerLot = swapPerLot
        };
        failureReason = string.Empty;
        return true;
    }

    /// <summary>
    /// 将显示 lot 换算为 units。
    /// </summary>
    /// <param name="lots">显示手数。</param>
    /// <returns>平台 units。</returns>
    public double QuantityToVolumeInUnits(double lots)
    {
        return symbol.QuantityToVolumeInUnits(lots);
    }

    /// <summary>
    /// 按品种步长向下规范化 units。
    /// </summary>
    /// <param name="units">原始 units。</param>
    /// <returns>不大于输入值的合法 units。</returns>
    public double NormalizeVolumeInUnitsDown(double units)
    {
        return symbol.NormalizeVolumeInUnits(units, RoundingMode.Down);
    }

    /// <summary>
    /// 通过 cTrader Symbol 估算指定方向和 units 的保证金。
    /// </summary>
    /// <param name="side">买卖方向。</param>
    /// <param name="units">下单 units。</param>
    /// <returns>账户货币保证金。</returns>
    public double GetEstimatedMargin(TradeSide side, double units)
    {
        return symbol.GetEstimatedMargin(
            side == TradeSide.Buy ? TradeType.Buy : TradeType.Sell,
            units);
    }

    /// <summary>
    /// 将 AssetConverter 的报价资产金额换算到账户资产。
    /// </summary>
    /// <param name="referenceUnits">参考 units。</param>
    /// <param name="priceDistance">绝对价格距离。</param>
    /// <param name="convertedValue">成功时返回账户货币金额。</param>
    /// <returns>换算结果有限时返回 true。</returns>
    private bool TryConvertPriceValue(double referenceUnits, double priceDistance, out double convertedValue)
    {
        convertedValue = 0;
        try
        {
            double quoteValue = Math.Abs(priceDistance) * referenceUnits;
            double value = owner.AssetConverter.Convert(
                quoteValue,
                symbol.QuoteAsset,
                owner.Account.Asset);
            if (!MarketMath.IsFinite(value) || value < 0)
            {
                return false;
            }

            convertedValue = value;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// 判断两种估值相对误差是否不超过配置上限。
    /// </summary>
    /// <param name="referenceValue">cTrader AmountRisked 估值。</param>
    /// <param name="dynamicValue">资产换算估值。</param>
    /// <returns>误差在容忍范围内时返回 true。</returns>
    private bool WithinTolerance(double referenceValue, double dynamicValue)
    {
        double denominator = Math.Max(Math.Abs(referenceValue), Math.Abs(dynamicValue));
        if (denominator <= 0)
        {
            return Math.Abs(referenceValue - dynamicValue) <= 1e-12;
        }

        double relativeError = Math.Abs(referenceValue - dynamicValue) / denominator;
        return relativeError <= valuationTolerancePercent / 100.0;
    }

    /// <summary>
    /// 将符号距离配置换算为价格距离。
    /// </summary>
    /// <param name="configuredDistance">经纪商配置距离。</param>
    /// <returns>绝对价格距离。</returns>
    private double ConvertDistanceToPrice(double configuredDistance)
    {
        if (symbol.MinDistanceType == SymbolMinDistanceType.Pips)
        {
            return configuredDistance * symbol.PipSize;
        }

        if (symbol.MinDistanceType == SymbolMinDistanceType.Percentage)
        {
            double referencePrice = symbol.Bid > 0 ? symbol.Bid : symbol.Ask;
            return referencePrice * configuredDistance / 100.0;
        }

        return configuredDistance;
    }

    /// <summary>
    /// 判断数值为正有限值。
    /// </summary>
    /// <param name="value">待判断值。</param>
    /// <returns>大于 0 且有限时返回 true。</returns>
    private static bool IsPositive(double value)
    {
        return MarketMath.IsFinite(value) && value > 0;
    }

    /// <summary>
    /// 判断数值为非负有限值。
    /// </summary>
    /// <param name="value">待判断值。</param>
    /// <returns>不小于 0 且有限时返回 true。</returns>
    private static bool IsNonNegative(double value)
    {
        return MarketMath.IsFinite(value) && value >= 0;
    }
}
