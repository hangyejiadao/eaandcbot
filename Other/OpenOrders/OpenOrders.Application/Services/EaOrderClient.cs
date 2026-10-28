using NetMQ;
using NetMQ.Sockets;

namespace OpenOrders.Application.Services;

/// <summary>通过 NetMQ（ZeroMQ）请求-应答通道向 SuperEa 发送一条指令并等待其文本响应，地址取 EA 通信设置的当前值。</summary>
/// <param name="eaCommunication">解析当前 EA 通信地址的服务，设置页保存后即时生效。</param>
/// <param name="logger">EA 通信诊断日志。</param>
public sealed class EaOrderClient(
    EaCommunicationSettingsService eaCommunication,
    ILogger<EaOrderClient> logger)
{
    /// <summary>单次 EA 请求的最长等待时间；超时视为通信失败，避免后台任务被无响应的 EA 长时间占用。</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>发送一条完整请求（路径加查询字符串）并返回 EA 的原始响应文本。</summary>
    /// <param name="request">要发送的请求文本，例如 /api/Buy?Symbol=XAUUSD&amp;Lot=0.01&amp;Sl=3900。</param>
    /// <param name="cancellationToken">取消标记；底层阻塞等待无法被打断，超时仍以 RequestTimeout 为准。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="TimeoutException">在等待上限内没有收到 EA 响应时抛出。</exception>
    /// <exception cref="NetMQException">ZeroMQ 通信失败时抛出。</exception>
    public async Task<string> SendAsync(string request, CancellationToken cancellationToken)
    {
        string eaUrl = await eaCommunication.GetUrlAsync(cancellationToken);
        using var client = new RequestSocket(eaUrl);
        try
        {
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
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "EA 请求失败，请求={Request}", request);
            throw;
        }
    }
}
