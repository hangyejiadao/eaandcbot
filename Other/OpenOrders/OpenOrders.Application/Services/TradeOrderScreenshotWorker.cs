using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>从持久化交易日志恢复待上传图片，串行上传并每 30 秒重试失败图片。</summary>
/// <param name="scopes">创建独立数据库和上传服务作用域的工厂。</param>
/// <param name="logger">后台扫描错误日志。</param>
public sealed class TradeOrderScreenshotWorker(
    IServiceScopeFactory scopes,
    ILogger<TradeOrderScreenshotWorker> logger) : BackgroundService
{
    /// <summary>循环扫描新旧交易记录；宿主停止时取消网络及数据库操作。</summary>
    /// <param name="stoppingToken">网站宿主停止标记。</param>
    /// <returns>后台上传生命周期任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await UploadPendingAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError("交易截图扫描失败，错误类型={ErrorType}", exception.GetType().Name);
                }

                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // 正常关闭，待上传路径已保存在交易记录中，下次启动继续。
        }
    }

    /// <summary>按主键分页遍历所有截图记录，避免历史记录数量限制导致遗漏。</summary>
    /// <param name="cancellationToken">后台宿主停止标记。</param>
    /// <returns>一次完整扫描任务。</returns>
    private async Task UploadPendingAsync(CancellationToken cancellationToken)
    {
        long lastId = 0;
        while (true)
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            GitHubImageUploader uploader = scope.ServiceProvider.GetRequiredService<GitHubImageUploader>();
            if (!uploader.IsConfigured)
            {
                return;
            }

            OpenOrdersDbContext database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
            List<TradeOrderRecord> records = await database.TradeOrderRecords.AsNoTracking()
                .Where(item => item.Id > lastId
                    && (item.ScreenshotPath != null || item.ChartScreenshotPathsJson != "{}" || item.EaResponse.Contains("Screenshot")))
                .OrderBy(item => item.Id)
                .Take(50)
                .ToListAsync(cancellationToken);
            if (records.Count == 0)
            {
                return;
            }

            TradeOrderScreenshotService screenshots = scope.ServiceProvider.GetRequiredService<TradeOrderScreenshotService>();
            foreach (TradeOrderRecord record in records)
            {
                await screenshots.UploadMissingAsync(record, cancellationToken);
                lastId = record.Id;
            }
        }
    }
}
