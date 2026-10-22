using System.Threading.Channels;

namespace OpenOrders.Application.Services;

/// <summary>把直接微信投递请求交给独立后台 Worker 串行发送，并由调用方等待最终结果。</summary>
public sealed class WeixinOutboundQueue
{
    /// <summary>有界队列，防止异常流量无限占用进程内存。</summary>
    private readonly Channel<WeixinOutboundRequest> channel = Channel.CreateBounded<WeixinOutboundRequest>(
        new BoundedChannelOptions(512)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait
        });

    /// <summary>获取后台 Worker 读取投递请求的异步通道。</summary>
    public ChannelReader<WeixinOutboundRequest> Reader => channel.Reader;

    /// <summary>把一条直接投递请求加入队列，并等待后台发送结果。</summary>
    /// <param name="owner">已经认证的网站用户名。</param>
    /// <param name="text">需要发送的文字。</param>
    /// <param name="clientId">可选的幂等标识。</param>
    /// <param name="cancellationToken">调用方等待取消标记。</param>
    /// <returns>微信接口确认接收的文字分段数。</returns>
    public async Task<int> SendAsync(
        string owner,
        string text,
        string? clientId,
        CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new WeixinOutboundRequest(owner, text, clientId, completion);
        await channel.Writer.WriteAsync(request, cancellationToken);
        return await completion.Task.WaitAsync(cancellationToken);
    }
}

/// <summary>后台 Worker 处理的一条直接微信投递任务。</summary>
/// <param name="Owner">网站用户名。</param>
/// <param name="Text">待发送文字。</param>
/// <param name="ClientId">可选幂等标识。</param>
/// <param name="Completion">将发送结果返回原调用方的异步完成源。</param>
public sealed record WeixinOutboundRequest(
    string Owner,
    string Text,
    string? ClientId,
    TaskCompletionSource<int> Completion);

/// <summary>在独立后台生命周期中顺序执行直接微信投递，不占用 Web 请求线程。</summary>
/// <param name="queue">直接投递请求队列。</param>
/// <param name="scopes">为每次发送创建独立数据库和协议服务作用域。</param>
/// <param name="logger">记录无法向调用方回传的后台异常。</param>
public sealed class WeixinOutboundWorker(
    WeixinOutboundQueue queue,
    IServiceScopeFactory scopes,
    ILogger<WeixinOutboundWorker> logger) : BackgroundService
{
    /// <summary>持续读取队列并在独立服务作用域中执行微信发送。</summary>
    /// <param name="stoppingToken">宿主停止标记。</param>
    /// <returns>后台 Worker 生命周期任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (WeixinOutboundRequest request in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                WeixinDirectDeliveryService delivery = scope.ServiceProvider.GetRequiredService<WeixinDirectDeliveryService>();
                int parts = await delivery.SendAsync(request.Owner, request.Text, request.ClientId, stoppingToken);
                request.Completion.TrySetResult(parts);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                request.Completion.TrySetCanceled(stoppingToken);
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "后台直接微信投递失败");
                request.Completion.TrySetException(exception);
            }
        }
    }
}