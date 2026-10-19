using cAlgo.API;

namespace HedgeMartin.Src.Common;

/// <summary>
/// 提供 cBot 异步交易 API 的统一提交和结果转换方法。
/// </summary>
public static class AsyncTradeExecutor
{
    /// <summary>
    /// 异步提交单笔市价单，并通过回调返回统一订单执行结果。
    /// </summary>
    /// <param name="robot">执行下单操作的 cBot 实例。</param>
    /// <param name="tradeType">市价单交易方向。</param>
    /// <param name="symbolName">下单品种名称。</param>
    /// <param name="volume">下单交易量，单位为 cTrader volume in units。</param>
    /// <param name="label">订单标签。</param>
    /// <param name="onCompleted">平台返回交易结果后触发的回调。</param>
    /// <returns>如果异步市价单已成功提交，则返回 true；如果提交阶段发生异常，则返回 false。</returns>
    public static bool ExecuteMarketOrderAsync(
        Robot robot,
        TradeType tradeType,
        string symbolName,
        double volume,
        string label,
        Action<OrderExecutionResult> onCompleted)
    {
        try
        {
            robot.ExecuteMarketOrderAsync(tradeType, symbolName, volume, label, tradeResult =>
            {
                onCompleted(OrderExecutionResult.FromTradeResult(tradeResult));
            });

            return true;
        }
        catch (Exception exception)
        {
            onCompleted(OrderExecutionResult.FromException(exception));
            return false;
        }
    }
}
