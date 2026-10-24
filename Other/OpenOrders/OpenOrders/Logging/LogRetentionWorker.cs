namespace OpenOrders.Logging;

/// <summary>服务启动后立即执行一次日志清理，之后每二十四小时执行一次。</summary>
/// <param name="scopes">为每轮清理创建独立的数据库作用域。</param>
/// <param name="logger">记录清理数量和失败异常。</param>
public sealed class LogRetentionWorker(
    IServiceScopeFactory scopes,
    ILogger<LogRetentionWorker> logger) : BackgroundService
{
    /// <summary>两次日志清理之间的固定间隔。</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    /// <summary>持续执行每日日志保留策略，单轮失败不会终止后续清理。</summary>
    /// <param name="stoppingToken">宿主停止标记。</param>
    /// <returns>后台清理任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                LogRetentionService retention = scope.ServiceProvider.GetRequiredService<LogRetentionService>();
                LogRetentionResult result = await retention.CleanupAsync(
                    LogRetentionService.DefaultKeepLatest,
                    stoppingToken);
                logger.LogInformation(
                    "日志保留清理完成，请求日志删除={RequestLogsDeleted}，应用日志删除={ApplicationLogsDeleted}",
                    result.RequestLogsDeleted,
                    result.ApplicationLogsDeleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "日志保留清理失败，将在下次每日任务中重试");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}