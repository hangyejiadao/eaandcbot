namespace OpenOrders.Application.Services;

/// <summary>经网站与 EA 之间的 WebSocket 长连接向 SuperEa 发送指令并等待其文本响应；连接由网站侧客户端服务主动连入 EA 的 WebSocket 服务并自动重连。发送会改变交易状态的指令前，先过 MT5 账号对账闸门：当前账号档案对账不一致时直接拦截，避免把单下到错误账号的终端上；只读查询（图表历史、指标数据）不受闸门影响。</summary>
/// <param name="eaClient">网站侧的 EA WebSocket 客户端服务。</param>
/// <param name="logger">EA 通信诊断日志。</param>
/// <param name="accounts">MT5 账号档案服务；为空时不做对账拦截（单元测试等无档案场景）。</param>
public sealed class EaOrderClient(
    EaWebSocketClientService eaClient,
    ILogger<EaOrderClient> logger,
    Mt5AccountService? accounts = null)
{
    /// <summary>单次 EA 请求的最长等待时间；超时视为通信失败，避免后台任务被无响应的 EA 长时间占用。</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>经 WebSocket 长连接发送一条完整请求（路径加查询字符串）并返回 EA 的原始响应文本；会改变交易状态的请求先过账号对账闸门。</summary>
    /// <param name="request">要发送的请求文本，例如 /api/Buy?Symbol=XAUUSD&amp;Lot=0.01&amp;Sl=3900。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="TimeoutException">在等待上限内没有收到 EA 响应时抛出。</exception>
    /// <exception cref="InvalidOperationException">尚未连接 EA、或当前账号对账未通过被闸门拦截时抛出。</exception>
    public async Task<string> SendAsync(string request, CancellationToken cancellationToken)
    {
        if (accounts != null && IsMutatingRequest(request))
        {
            string? blockReason = await accounts.CheckEaTradingBlockAsync(cancellationToken);
            if (blockReason != null)
            {
                throw new InvalidOperationException(blockReason);
            }
        }

        try
        {
            return await eaClient.SendRequestAsync(request, RequestTimeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "EA 请求失败，请求={Request}", request);
            throw;
        }
    }

    /// <summary>判断一条 EA 请求是否会改变交易状态：除图表历史与指标数据两个只读查询外，其余路由（下单、平仓、挂单、改止盈止损、推送策略配置、趋势线开仓等）一律视为会改变状态。</summary>
    /// <param name="request">完整请求文本（路径加查询字符串）。</param>
    /// <returns>会改变交易状态时为 true；只读查询时为 false。</returns>
    private static bool IsMutatingRequest(string request)
    {
        string path = request.Split('?', 2)[0];
        return !path.Equals("/api/GetChartHistory", StringComparison.OrdinalIgnoreCase)
            && !path.Equals("/api/GetIndicatorData", StringComparison.OrdinalIgnoreCase);
    }
}
