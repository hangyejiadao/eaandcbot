using System.Globalization;

namespace OpenOrders.Application.OpenPositions;

/// <summary>在订单发给 EA 之前校验止损与止盈价格相对于交易方向是否成立，避免止损落在止盈一侧、被交易服务器以无效止损（retcode 10016）拒绝。</summary>
public static class OrderDirectionValidator
{
    /// <summary>校验市价单的止损与止盈方向：买单止损必须低于当前买价、止盈必须高于当前卖价；卖单止损必须高于当前卖价、止盈必须低于当前买价。</summary>
    /// <param name="isBuy">是否为买入方向；卖出方向传 false。</param>
    /// <param name="symbol">交易品种名称，用于拼装提示文案。</param>
    /// <param name="stopLossPrice">止损价格；小于或等于 0 表示不设置止损，跳过止损校验。</param>
    /// <param name="takeProfitPrice">止盈价格；小于或等于 0 表示不设置止盈，跳过止盈校验。</param>
    /// <param name="bid">该品种当前买价（bid）。</param>
    /// <param name="ask">该品种当前卖价（ask）。</param>
    /// <returns>方向不成立时返回中文拒绝原因；全部成立或无需校验时返回空。</returns>
    public static string? ValidateMarketOrder(
        bool isBuy,
        string symbol,
        double stopLossPrice,
        double takeProfitPrice,
        double bid,
        double ask)
    {
        if (isBuy)
        {
            if (stopLossPrice > 0 && stopLossPrice >= bid)
            {
                return $"买单止损方向错误：{symbol} 买单止损 {Format(stopLossPrice)} 必须低于当前买价 {Format(bid)}（卖价 {Format(ask)}），已拒绝下单。";
            }

            if (takeProfitPrice > 0 && takeProfitPrice <= ask)
            {
                return $"买单止盈方向错误：{symbol} 买单止盈 {Format(takeProfitPrice)} 必须高于当前卖价 {Format(ask)}（买价 {Format(bid)}），已拒绝下单。";
            }

            return null;
        }

        if (stopLossPrice > 0 && stopLossPrice <= ask)
        {
            return $"卖单止损方向错误：{symbol} 卖单止损 {Format(stopLossPrice)} 必须高于当前卖价 {Format(ask)}（买价 {Format(bid)}），已拒绝下单。";
        }

        if (takeProfitPrice > 0 && takeProfitPrice >= bid)
        {
            return $"卖单止盈方向错误：{symbol} 卖单止盈 {Format(takeProfitPrice)} 必须低于当前买价 {Format(bid)}（卖价 {Format(ask)}），已拒绝下单。";
        }

        return null;
    }

    /// <summary>校验挂单的止损方向：止损按挂单价比较，买入挂单止损必须低于挂单价，卖出挂单止损必须高于挂单价；该校验不需要实时报价。</summary>
    /// <param name="isBuy">是否为买入挂单；卖出挂单传 false。</param>
    /// <param name="symbol">交易品种名称，用于拼装提示文案。</param>
    /// <param name="stopLossPrice">止损价格；小于或等于 0 表示不设置止损，跳过校验。</param>
    /// <param name="pendingPrice">挂单价格。</param>
    /// <returns>方向不成立时返回中文拒绝原因；成立或无需校验时返回空。</returns>
    public static string? ValidatePendingOrder(bool isBuy, string symbol, double stopLossPrice, double pendingPrice)
    {
        if (stopLossPrice <= 0)
        {
            return null;
        }

        if (isBuy && stopLossPrice >= pendingPrice)
        {
            return $"买入挂单止损方向错误：{symbol} 挂单价 {Format(pendingPrice)}，止损 {Format(stopLossPrice)} 必须低于挂单价，已拒绝下单。";
        }

        if (!isBuy && stopLossPrice <= pendingPrice)
        {
            return $"卖出挂单止损方向错误：{symbol} 挂单价 {Format(pendingPrice)}，止损 {Format(stopLossPrice)} 必须高于挂单价，已拒绝下单。";
        }

        return null;
    }

    /// <summary>把价格格式化为不变区域性的最短往返文本，保证提示中的数值与用户输入和 MT5 报价一致。</summary>
    /// <param name="value">待格式化的价格。</param>
    /// <returns>格式化后的价格文本。</returns>
    private static string Format(double value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
