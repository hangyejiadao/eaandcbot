namespace OpenOrders.Application.Services;

/// <summary>授权后台监控：站点启动后自动按当前 MT5 交易账号向博客校验授权到期时间，成功后每 1 小时复查一次（切换交易账号后最迟 1 小时内按新账号重新校验）；失败（读不到账号或校验未通过）时缩短为 5 分钟后重试，使绑定或续期完成后无需重启即可恢复。</summary>
/// <param name="scopes">为每轮校验创建独立作用域（数据库与各服务均为作用域服务）的工厂。</param>
/// <param name="logger">后台监控诊断日志。</param>
public sealed class LicenseMonitorService(
    IServiceScopeFactory scopes,
    ILogger<LicenseMonitorService> logger) : BackgroundService
{
    /// <summary>站点启动后首次校验的等待时间，给 EA 连接与 MCP 配置就绪留出余量。</summary>
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(30);

    /// <summary>校验成功后的复查间隔（每小时同步一次）。</summary>
    private static readonly TimeSpan SuccessInterval = TimeSpan.FromHours(1);

    /// <summary>校验未成功时的重试间隔。</summary>
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(5);

    /// <summary>循环执行按账号校验；单轮失败只记录日志并按失败间隔重试，宿主停止时退出。</summary>
    /// <param name="stoppingToken">网站宿主停止标记。</param>
    /// <returns>后台监控生命周期任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                bool succeeded = false;
                try
                {
                    succeeded = await CheckOnceAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "授权后台校验本轮执行失败");
                }

                TimeSpan delay = succeeded ? SuccessInterval : RetryInterval;
                await Task.Delay(delay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // 正常关闭，授权缓存保留在数据库中，下次启动继续监控。
        }
    }

    /// <summary>执行一轮按账号校验并报告是否校验成功（博客确认了授权记录，含已过期的确认）。</summary>
    /// <param name="cancellationToken">宿主停止标记。</param>
    /// <returns>本轮校验成功时为 true。</returns>
    private async Task<bool> CheckOnceAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        LicenseAccountCheckService checkService = scope.ServiceProvider.GetRequiredService<LicenseAccountCheckService>();
        LicenseStatusView status = await checkService.RunAsync(null, cancellationToken);
        logger.LogInformation(
            "授权后台校验完成，交易账号={TradingAccount}，校验成功={Succeeded}，闸门状态={GateState}",
            status.TradingAccount ?? "（未读到）",
            status.LastVerifySucceeded,
            status.GateState);
        return status.LastVerifySucceeded;
    }
}
