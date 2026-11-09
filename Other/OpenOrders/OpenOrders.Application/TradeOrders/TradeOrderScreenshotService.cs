using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;

namespace OpenOrders.Application.TradeOrders;

/// <summary>为已保存的交易记录补传全部缺失截图，每张成功后立即保存公开地址。</summary>
/// <param name="database">交易日志数据库。</param>
/// <param name="uploader">按配置选定的图床上传客户端（GitHub 或 Gitee）。</param>
/// <param name="logger">不含凭据及图片内容的上传诊断日志。</param>
public sealed class TradeOrderScreenshotService(
    OpenOrdersDbContext database,
    IImageUploader uploader,
    ILogger<TradeOrderScreenshotService> logger)
{
    /// <summary>逐张补传指定记录，单张失败仍继续其余截图，已上传地址保持不变。</summary>
    /// <param name="record">从数据库读取的已持久化交易记录。</param>
    /// <param name="cancellationToken">后台宿主停止标记。</param>
    /// <returns>本次新上传并保存的截图数。</returns>
    public async Task<int> UploadMissingAsync(TradeOrderRecord record, CancellationToken cancellationToken)
    {
        Dictionary<string, string> paths = TradeOrderScreenshots.GetPaths(
            record.ChartScreenshotPathsJson, record.ScreenshotPath, record.EaResponse);
        string legacyTimeframe = paths.FirstOrDefault(item =>
            string.Equals(item.Value, record.ScreenshotPath, StringComparison.OrdinalIgnoreCase)).Key
            ?? paths.Keys.FirstOrDefault() ?? "H1";
        Dictionary<string, string> urls = TradeOrderScreenshots.GetUrls(
            record.ChartScreenshotUrlsJson, record.ScreenshotUrl, legacyTimeframe);
        int uploaded = 0;
        foreach ((string timeframe, string path) in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (urls.ContainsKey(timeframe))
            {
                continue;
            }

            string? url;
            try
            {
                string fileName = $"trade-charts/{record.CreatedUtc:yyyyMMdd}/{record.Id}/{Guid.NewGuid():N}.png";
                url = await uploader.UploadAsync(path, fileName, cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException
                || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "交易截图上传失败，记录={RecordId}，周期={Timeframe}",
                    record.Id,
                    timeframe);
                continue;
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                logger.LogWarning("交易截图尚未上传，记录={RecordId}，周期={Timeframe}，请检查本地文件及图床配置",
                    record.Id, timeframe);
                continue;
            }

            urls[timeframe] = url;
            string urlsJson = JsonSerializer.Serialize(urls);
            string pathsJson = JsonSerializer.Serialize(paths);
            string? firstUrl = urls.GetValueOrDefault(legacyTimeframe);
            await database.TradeOrderRecords.Where(item => item.Id == record.Id)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.ChartScreenshotUrlsJson, urlsJson)
                    .SetProperty(item => item.ChartScreenshotPathsJson, pathsJson)
                    .SetProperty(item => item.ScreenshotUrl, firstUrl), cancellationToken);
            record.ChartScreenshotUrlsJson = urlsJson;
            record.ChartScreenshotPathsJson = pathsJson;
            record.ScreenshotUrl = firstUrl;
            uploaded++;
        }

        return uploaded;
    }
}
