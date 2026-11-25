using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Logging;

/// <summary>
/// 按固定数量清理请求日志和应用日志，只保留各自最新的记录；
/// 清理后对两个 SQLite 数据库执行 WAL 截断检查点，避免 -wal 文件长期占用磁盘。
/// </summary>
/// <param name="database">包含请求日志的主数据库上下文。</param>
/// <param name="applicationLogs">通过 EF Core 访问的应用日志数据库上下文。</param>
/// <param name="logger">记录 WAL 截断失败原因。</param>
public sealed class LogRetentionService(
    OpenOrdersDbContext database,
    ApplicationLogDbContext applicationLogs,
    ILogger<LogRetentionService> logger)
{
    /// <summary>
    /// 每类日志每次清理后保留的最新记录数量。
    /// </summary>
    public const int DefaultKeepLatest = 10000;

    /// <summary>
    /// 同时清理请求日志和应用日志，删除超过保留数量的最旧记录。
    /// </summary>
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

        long applicationCutoffId = await applicationLogs.Events
            .AsNoTracking()
            .OrderByDescending(item => item.Id)
            .Skip(keepLatest)
            .Select(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        int applicationLogsDeleted = applicationCutoffId == 0
            ? 0
            : await applicationLogs.Events
                .Where(item => item.Id <= applicationCutoffId)
                .ExecuteDeleteAsync(cancellationToken);

        await TruncateWalAsync(database, "主数据库", cancellationToken);
        await TruncateWalAsync(applicationLogs, "应用日志数据库", cancellationToken);

        return new LogRetentionResult(requestLogsDeleted, applicationLogsDeleted);
    }

    /// <summary>
    /// 对指定 SQLite 数据库执行截断式 WAL 检查点，把已合并的预写日志文件缩回接近零；
    /// 有读连接阻塞时 SQLite 只截断可截断的部分，失败只记录日志不影响清理结果。
    /// </summary>
    /// <param name="context">目标数据库上下文。</param>
    /// <param name="databaseName">用于日志记录的数据库名称。</param>
    /// <param name="cancellationToken">清理操作取消标记。</param>
    /// <returns>检查点执行任务。</returns>
    private async Task TruncateWalAsync(DbContext context, string databaseName, CancellationToken cancellationToken)
    {
        try
        {
            await context.Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(TRUNCATE);", cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "日志保留清理后截断 {DatabaseName} 的 WAL 文件失败", databaseName);
        }
    }
}

/// <summary>
/// 记录一次日志清理任务删除的请求日志和应用日志数量。
/// </summary>
/// <param name="RequestLogsDeleted">删除的请求日志条数。</param>
/// <param name="ApplicationLogsDeleted">删除的应用日志条数。</param>
public sealed record LogRetentionResult(int RequestLogsDeleted, int ApplicationLogsDeleted);
