using NetMQ;
using NetMQ.Sockets;

namespace OpenOrders.Application.Services;

/// <summary>按 EA 通信设置的当前方式向 SuperEa 发送一条指令并等待其文本响应：方式为 WebSocket 时经 EA 连入的长连接发送，为 NetMQ 时沿用 ZeroMQ 请求-应答通道；设置保存后即时生效。</summary>
/// <param name="eaCommunication">解析当前 EA 通信设置的服务，设置页保存后即时生效。</param>
/// <param name="webSocketHub">EA 的 WebSocket 会话中枢。</param>
/// <param name="logger">EA 通信诊断日志。</param>
public sealed class EaOrderClient(
    EaCommunicationSettingsService eaCommunication,
    EaWebSocketHub webSocketHub,
    ILogger<EaOrderClient> logger)
{
    /// <summary>单次 EA 请求的最长等待时间；超时视为通信失败，避免后台任务被无响应的 EA 长时间占用。</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>按当前设置选定的通道发送一条完整请求（路径加查询字符串）并返回 EA 的原始响应文本。</summary>
    /// <param name="request">要发送的请求文本，例如 /api/Buy?Symbol=XAUUSD&amp;Lot=0.01&amp;Sl=3900。</param>
    /// <param name="cancellationToken">取消标记；NetMQ 的底层阻塞等待无法被打断，超时仍以 RequestTimeout 为准。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="TimeoutException">在等待上限内没有收到 EA 响应时抛出。</exception>
    /// <exception cref="InvalidOperationException">选用 WebSocket 但 EA 尚未连入时抛出。</exception>
    /// <exception cref="NetMQException">ZeroMQ 通信失败时抛出。</exception>
    public async Task<string> SendAsync(string request, CancellationToken cancellationToken)
    {
        EaCommunicationOptions options = await eaCommunication.GetOptionsAsync(cancellationToken);
        try
        {
            if (options.UseWebSocket)
            {
                return await webSocketHub.SendRequestAsync(request, RequestTimeout, cancellationToken);
            }

            return SendViaNetMq(options.NetMqUrl, request);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "EA 请求失败，请求={Request}", request);
            throw;
        }
    }

    /// <summary>不论当前选定的通道是什么，都经 WebSocket 长连接发送一条请求；供设置页在切换前验证 WebSocket 通道是否可用。</summary>
    /// <param name="request">要发送的请求文本。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="TimeoutException">在等待上限内没有收到 EA 响应时抛出。</exception>
    /// <exception cref="InvalidOperationException">EA 尚未连入时抛出。</exception>
    public async Task<string> SendViaWebSocketAsync(string request, CancellationToken cancellationToken)
    {
        try
        {
            return await webSocketHub.SendRequestAsync(request, RequestTimeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "EA WebSocket 测试请求失败，请求={Request}", request);
            throw;
        }
    }

    /// <summary>经 NetMQ 请求-应答通道同步发送一条请求并等待响应。</summary>
    /// <param name="eaUrl">NetMQ 通信地址。</param>
    /// <param name="request">要发送的请求文本。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="TimeoutException">发送或接收超过等待上限时抛出。</exception>
    /// <exception cref="NetMQException">ZeroMQ 通信失败时抛出。</exception>
    private static string SendViaNetMq(string eaUrl, string request)
    {
        using var client = new RequestSocket(eaUrl);
        if (!client.TrySendFrame(RequestTimeout, request))
        {
            throw new TimeoutException("EA 请求发送超时，可能终端未启动或通信地址不可达。");
        }

        if (!client.TryReceiveFrameString(RequestTimeout, out string? response) || response == null)
        {
            throw new TimeoutException("EA 在 30 秒内没有响应，可能终端繁忙或 EA 未运行。");
        }

        return response;
    }
}
