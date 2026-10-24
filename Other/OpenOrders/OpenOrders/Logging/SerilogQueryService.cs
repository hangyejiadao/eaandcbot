using System.Globalization;
using Microsoft.Data.Sqlite;
using OpenOrders.Domain.Common;
using Serilog.Events;

namespace OpenOrders.Logging;

/// <summary>直接查询独立日志数据库，以只读连接提供日期筛选和一致的分页快照。</summary>
/// <param name="databasePath">与日志接收器共用的 SQLite 文件路径。</param>
public sealed class SerilogQueryService(string databasePath)
{
    /// <summary>按上海日期、精确 TraceId、精确等级、文本和异常状态查询日志，时间倒序且同刻按编号倒序。</summary>
    /// <param name="startDate">上海起始日期，包含当日。</param>
    /// <param name="endDate">上海结束日期，包含当日。</param>
    /// <param name="traceId">可选的精确分布式跟踪标识。</param>
    /// <param name="level">精确等级；空白表示全部。</param>
    /// <param name="search">消息、异常、属性及跟踪标识中的字面文本。</param>
    /// <param name="exceptionsOnly">是否仅查看有异常的事件。</param>
    /// <param name="pageNumber">从 1 开始的页码，超界时自动归一。</param>
    /// <param name="pageSize">每页条数，限制在 1 至 100。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>同一数据库快照中的总数与当前页。</returns>
    /// <exception cref="ArgumentException">日期范围或等级无效。</exception>
    public async Task<PagedResult<SerilogEntry>> GetPageAsync(
        DateOnly? startDate, DateOnly? endDate, string? traceId, string? level, string? search,
        bool exceptionsOnly, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (startDate > endDate)
        {
            throw new ArgumentException("开始日期不能晚于结束日期。");
        }
        if (!string.IsNullOrWhiteSpace(level)
            && (!Enum.TryParse(level, out LogEventLevel parsed) || !Enum.IsDefined(parsed) || parsed.ToString() != level))
        {
            throw new ArgumentException("日志等级无效。", nameof(level));
        }
        pageSize = Math.Clamp(pageSize, 1, 100);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            DefaultTimeout = 5,
            Pooling = false
        };
        await using var connection = new SqliteConnection(connectionString.ToString());
        await connection.OpenAsync(cancellationToken);
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        var conditions = new List<string>();
        if (startDate.HasValue)
        {
            conditions.Add("julianday(Timestamp) >= julianday($start)");
            command.Parameters.AddWithValue("$start", startDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00+08:00");
        }
        if (endDate.HasValue)
        {
            conditions.Add("julianday(Timestamp) < julianday($end, '+1 day')");
            command.Parameters.AddWithValue("$end", endDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00+08:00");
        }
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            conditions.Add("TraceId = $traceId");
            command.Parameters.AddWithValue("$traceId", traceId.Trim());
        }
        if (!string.IsNullOrWhiteSpace(level))
        {
            conditions.Add("Level = $level");
            command.Parameters.AddWithValue("$level", level);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            conditions.Add("(instr(Message, $search) > 0 OR instr(Exception, $search) > 0 OR instr(Properties, $search) > 0 OR instr(TraceId, $search) > 0)");
            command.Parameters.AddWithValue("$search", search.Trim());
        }
        if (exceptionsOnly)
        {
            conditions.Add("Exception IS NOT NULL AND Exception <> ''");
        }
        string where = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);
        command.CommandText = "SELECT COUNT(*) FROM SerilogEvents" + where;
        int total = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        int pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        pageNumber = Math.Clamp(pageNumber, 1, pages);
        command.CommandText = "SELECT Id, Timestamp, Level, MessageTemplate, Message, Exception, Properties, TraceId, SpanId FROM SerilogEvents"
            + where + " ORDER BY julianday(Timestamp) DESC, Id DESC LIMIT $limit OFFSET $offset";
        command.Parameters.AddWithValue("$limit", pageSize);
        command.Parameters.AddWithValue("$offset", (long)(pageNumber - 1) * pageSize);
        var items = new List<SerilogEntry>();
        await using (SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new SerilogEntry
                {
                    Id = reader.GetInt64(0),
                    Timestamp = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture),
                    Level = reader.GetString(2),
                    MessageTemplate = reader.GetString(3),
                    Message = reader.GetString(4),
                    Exception = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Properties = reader.GetString(6),
                    TraceId = reader.IsDBNull(7) ? null : reader.GetString(7),
                    SpanId = reader.IsDBNull(8) ? null : reader.GetString(8)
                });
            }
        }
        transaction.Commit();
        return new PagedResult<SerilogEntry>(items, pageNumber, pageSize, total);
    }

    /// <summary>删除应用日志数据库中除最近指定数量之外的全部事件。</summary>
    /// <param name="keepLatest">需要保留的最新事件数量；零表示删除全部事件。</param>
    /// <param name="cancellationToken">删除操作取消标记。</param>
    /// <returns>实际删除的事件数量。</returns>
    /// <exception cref="ArgumentOutOfRangeException">保留数量为负数时抛出。</exception>
    public async Task<int> DeleteOldEventsAsync(int keepLatest, CancellationToken cancellationToken)
    {
        if (keepLatest < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(keepLatest));
        }
        if (!File.Exists(databasePath))
        {
            return 0;
        }
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            DefaultTimeout = 10,
            Pooling = false
        };
        await using var connection = new SqliteConnection(connectionString.ToString());
        await connection.OpenAsync(cancellationToken);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandTimeout = 30;
        command.CommandText = """
            DELETE FROM SerilogEvents
            WHERE Id <= COALESCE(
                (
                    SELECT Id
                    FROM SerilogEvents
                    ORDER BY Id DESC
                    LIMIT 1 OFFSET $offset
                ),
                -1
            );
            """;
        command.Parameters.AddWithValue("$offset", keepLatest);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
