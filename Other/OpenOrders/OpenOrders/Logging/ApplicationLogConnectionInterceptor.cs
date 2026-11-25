using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace OpenOrders.Logging;

/// <summary>
/// 在应用日志数据库的每个连接打开时设置 SQLite 参数：限制 WAL 文件在检查点后的最大保留大小，
/// 并使用 WAL 模式下推荐的同步等级，降低高频写日志时的刷盘开销。
/// </summary>
public sealed class ApplicationLogConnectionInterceptor : DbConnectionInterceptor
{
    /// <summary>
    /// 限制 WAL 文件大小的参数语句，检查点完成后 WAL 文件最多保留 64 MB。
    /// </summary>
    private const string JournalSizeLimitCommandText = "PRAGMA journal_size_limit = 67108864;";

    /// <summary>
    /// 同步等级参数语句，WAL 模式下 NORMAL 是官方推荐等级。
    /// </summary>
    private const string SynchronousCommandText = "PRAGMA synchronous = NORMAL;";

    /// <summary>
    /// 同步打开连接后立即应用日志库参数。
    /// </summary>
    /// <param name="connection">刚打开的数据库连接。</param>
    /// <param name="eventData">连接事件数据。</param>
    public override void ConnectionOpened(
        DbConnection connection,
        ConnectionEndEventData eventData)
    {
        using DbCommand command = connection.CreateCommand();
        command.CommandText = JournalSizeLimitCommandText;
        command.ExecuteNonQuery();
        command.CommandText = SynchronousCommandText;
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// 异步打开连接后立即应用日志库参数。
    /// </summary>
    /// <param name="connection">刚打开的数据库连接。</param>
    /// <param name="eventData">连接事件数据。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>参数应用任务。</returns>
    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        using DbCommand command = connection.CreateCommand();
        command.CommandText = JournalSizeLimitCommandText;
        await command.ExecuteNonQueryAsync(cancellationToken);
        command.CommandText = SynchronousCommandText;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
