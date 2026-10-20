using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Infrastructure.Services;

/// <summary>为每个启用绑定维护独立接收循环，账号变更时取消旧循环，故障采用有限退避。</summary>
/// <param name="scopes">为每个长轮询批次创建独立数据库及 BotSharp 作用域。</param>
/// <param name="runtime">账号任务即时取消协调器。</param>
/// <param name="logger">不包含凭证和消息正文的后台诊断日志。</param>
public sealed class WeixinReceiver(IServiceScopeFactory scopes, WeixinRuntime runtime, ILogger<WeixinReceiver> logger) : BackgroundService
{
    /// <summary>单个账号接收任务的版本及释放资源。</summary>
    /// <param name="Generation">账号配置版本。</param>
    /// <param name="Source">该任务的取消源。</param>
    /// <param name="Task">需要在退出或变更时等待的实际接收任务。</param>
    private sealed record Receiver(Guid Generation, CancellationTokenSource Source, Task Task);

    /// <summary>持续同步启用账号和接收任务，宿主停止时取消并等待所有任务。</summary>
    /// <param name="stoppingToken">网站宿主停止标记。</param>
    /// <returns>后台接收协调任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var receivers = new Dictionary<string, Receiver>(StringComparer.Ordinal);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
                    var accounts = await database.WeixinAccounts.AsNoTracking().Where(item => item.Enabled)
                        .Select(item => new { item.UserName, item.Generation }).ToListAsync(stoppingToken);
                    foreach (var receiver in receivers.ToArray())
                    {
                        if (receiver.Value.Task.IsCompleted || !accounts.Any(item => item.UserName == receiver.Key
                            && item.Generation == receiver.Value.Generation))
                        {
                            receiver.Value.Source.Cancel();
                            await receiver.Value.Task;
                            runtime.RemoveReceiver(receiver.Key, receiver.Value.Source);
                            receiver.Value.Source.Dispose();
                            receivers.Remove(receiver.Key);
                        }
                    }
                    foreach (var account in accounts)
                    {
                        if (!receivers.ContainsKey(account.UserName))
                        {
                            var source = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                            runtime.RegisterReceiver(account.UserName, source);
                            var task = ReceiveAsync(account.UserName, account.Generation, source.Token);
                            receivers.Add(account.UserName, new(account.Generation, source, task));
                        }
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError("微信接收任务同步失败，错误类型={ErrorType}", exception.GetType().Name);
                }
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // 宿主正常停止。
        }
        finally
        {
            foreach (var receiver in receivers)
            {
                receiver.Value.Source.Cancel();
            }
            await Task.WhenAll(receivers.Values.Select(item => item.Task));
            foreach (var receiver in receivers)
            {
                runtime.RemoveReceiver(receiver.Key, receiver.Value.Source);
                receiver.Value.Source.Dispose();
            }
        }
    }

    /// <summary>独立接收一个账号，登录失效后停用并等待用户重新扫码，网络故障不影响其他账号。</summary>
    /// <param name="owner">绑定所属网站用户。</param>
    /// <param name="generation">当前任务版本。</param>
    /// <param name="cancellationToken">宿主或账号变更取消标记。</param>
    /// <returns>该账号的完整接收生命周期任务。</returns>
    private async Task ReceiveAsync(string owner, Guid generation, CancellationToken cancellationToken)
    {
        var failures = 0;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
                    if (!await database.WeixinAccounts.AnyAsync(item => item.UserName == owner
                        && item.Generation == generation && item.Enabled, cancellationToken))
                    {
                        return;
                    }
                    await scope.ServiceProvider.GetRequiredService<WeixinMessageService>().PollOnceAsync(owner, generation, cancellationToken);
                    failures = 0;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
                    or WeixinProtocolException or CryptographicException or InvalidOperationException or ArgumentException or OperationCanceledException)
                {
                    var expired = exception is WeixinProtocolException { Code: -14 or 401 or 403 } or CryptographicException;
                    logger.LogError("微信接收暂不可用，错误类型={ErrorType}，需重新扫码={Expired}", exception.GetType().Name, expired);
                    await using var scope = scopes.CreateAsyncScope();
                    var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
                    await database.WeixinAccounts.Where(item => item.UserName == owner && item.Generation == generation)
                        .ExecuteUpdateAsync(update => update
                            .SetProperty(item => item.Status, expired ? "expired" : "retrying")
                            .SetProperty(item => item.Enabled, item => expired ? false : item.Enabled)
                            .SetProperty(item => item.LastError, expired ? "登录已失效或本地凭证无法读取，请重新扫码。" : "连接暂时失败，正在自动重连。"), cancellationToken);
                    if (expired)
                    {
                        return;
                    }
                    failures = Math.Min(failures + 1, 5);
                }
                await Task.Delay(TimeSpan.FromSeconds(failures == 0 ? 0.5 : Math.Min(30, Math.Pow(2, failures))), cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 账号暂停或宿主停止，不重试已认领消息。
        }
        catch (Exception exception)
        {
            logger.LogError("微信接收循环已结束，错误类型={ErrorType}", exception.GetType().Name);
        }
    }
}
