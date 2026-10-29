namespace OpenOrders.Application.Services;

/// <summary>经 EA 主动连入站点的 WebSocket 长连接向 SuperEa 发送指令并等待其文本响应；连接由 EA 侧发起并自动重连，站点不直连 EA。</summary>
/// <param name="webSocketHub">EA 的 WebSocket 会话中枢。</param>
/// <param name="logger">EA 通信诊断日志。</param>
public sealed class EaOrderClient(
    EaWebSocketHub webSocketHub,
    ILogger<EaOrderClient> logger)
{
    /// <summary>单次 EA 请求的最长等待时间；超时视为通信失败，避免后台任务被无响应的 EA 长时间占用。</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>经 WebSocket 长连接发送一条完整请求（路径加查询字符串）并返回 EA 的原始响应文本。</summary>
    /// <param name="request">要发送的请求文本，例如 /api/Buy?Symbol=XAUUSD&amp;Lot=0.01&amp;Sl=3900。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="TimeoutException">在等待上限内没有收到 EA 响应时抛出。</exception>
    /// <exception cref="InvalidOperationException">EA 尚未连入时抛出。</exception>
    public async Task<string> SendAsync(string request, CancellationToken cancellationToken)
    {
        try
        {
            return await webSocketHub.SendRequestAsync(request, RequestTimeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "EA 请求失败，请求={Request}", request);
            throw;
        }
    }
}
