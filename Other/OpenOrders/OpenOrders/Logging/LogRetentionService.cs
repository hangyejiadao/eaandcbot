using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Logging;

/// <summary>按固定数量清理请求日志和应用日志，只保留最新记录。</summary>
/// <param name="database">包含请求日志的 OpenOrders 数据库。</param>
/// <param name="applicationLogs">独立应用日志 SQLite 数据库。</param>
public sealed class LogRetentionService(
    OpenOrdersDbContext database,
    SerilogQueryService applicationLogs)
{
    /// <summary>生产环境每次清理后保留的最新日志数量。</summary>
    public const int DefaultKeepLatest = 10000;

    /// <summary>同时清理请求日志和应用日志，删除超过保留数量的最旧记录。</summary>
    /// <param name="keepLatest">每类日志需要保留的最新数量。</param>
    /// <param name="cancellationToken">清理操作取消标记。</param>
    /// <returns>两类日志实际删除数量。</returns>
    /// <exception cref="ArgumentOutOfRangeException">保留数量为负数时抛出。</exception>
    public async Task<LogRetentionResult> CleanupAsync(int keepLatest, CancellationToken cancellationToken)
    {
        if (keepLatest < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(keepLatest));
        }
        long requestCutoffId = await database.RequestLogs
            .AsNoTracking()
            .OrderByDescending(item => item.Id)
            .Skip(keepLatest)
            .Select(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        int requestLogsDeleted = requestCutoffId == 0
            ? 0
            : await database.RequestLogs
                .Where(item => item.Id <= requestCutoffId)
                .ExecuteDeleteAsync(cancellationToken);
        int applicationLogsDeleted = await applicationLogs.DeleteOldEventsAsync(keepLatest, cancellationToken);
        return new LogRetentionResult(requestLogsDeleted, applicationLogsDeleted);
    }
}

/// <summary>记录一次日志清理任务删除的请求日志和应用日志数量。</summary>
/// <param name="RequestLogsDeleted">删除的请求日志条数。</param>
/// <param name="ApplicationLogsDeleted">删除的应用日志条数。</param>
public sealed record LogRetentionResult(int RequestLogsDeleted, int ApplicationLogsDeleted);