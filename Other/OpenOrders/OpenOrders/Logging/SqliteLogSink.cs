using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Formatting.Json;

namespace OpenOrders.Logging;

/// <summary>将每条 Serilog 事件同步写入独立 SQLite 数据库，并保留结构化属性、异常链和活动跟踪标识。</summary>
public sealed class SqliteLogSink : ILogEventSink, IDisposable
{
    /// <summary>把结构化属性值输出为合法 JSON。</summary>
    private static readonly JsonValueFormatter JsonValueFormatter = new();

    /// <summary>串行化同一连接上的建表、写入和释放操作。</summary>
    private readonly object synchronization = new();

    /// <summary>日志数据库的长连接，由 Serilog 关闭时统一释放。</summary>
    private readonly SqliteConnection connection;

    /// <summary>标记接收器是否已经释放，避免宿主关闭阶段继续写入。</summary>
    private bool disposed;

    /// <summary>打开或创建指定日志数据库，并初始化日志表及查询索引。</summary>
    /// <param name="databasePath">独立日志 SQLite 文件的绝对或相对路径。</param>
    /// <exception cref="ArgumentException">数据库路径为空白时抛出。</exception>
    /// <exception cref="SqliteException">数据库无法打开或初始化时抛出。</exception>
    public SqliteLogSink(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("日志数据库路径不能为空。", nameof(databasePath));
        }

        string fullPath = Path.GetFullPath(databasePath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            DefaultTimeout = 5,
            Pooling = false
        };
        connection = new SqliteConnection(connectionString.ToString());
        connection.Open();
        InitializeDatabase();
    }

    /// <summary>同步持久化单条日志；写库失败只输出到 SelfLog，不能影响控制台、文件或业务流程。</summary>
    /// <param name="logEvent">Serilog 生成的完整日志事件。</param>
    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        lock (synchronization)
        {
            if (disposed)
            {
                return;
            }

            try
            {
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO SerilogEvents
                    (Timestamp, Level, MessageTemplate, Message, Exception, Properties, TraceId, SpanId)
                    VALUES
                    ($timestamp, $level, $messageTemplate, $message, $exception, $properties, $traceId, $spanId);
                    """;
                command.Parameters.AddWithValue("$timestamp", logEvent.Timestamp.ToString("O", CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$level", logEvent.Level.ToString());
                command.Parameters.AddWithValue("$messageTemplate", logEvent.MessageTemplate.Text);
                command.Parameters.AddWithValue("$message", logEvent.RenderMessage(CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$exception", (object?)logEvent.Exception?.ToString() ?? DBNull.Value);
                command.Parameters.AddWithValue("$properties", RenderProperties(logEvent.Properties));
                command.Parameters.AddWithValue("$traceId", logEvent.TraceId == default ? DBNull.Value : logEvent.TraceId.ToString());
                command.Parameters.AddWithValue("$spanId", logEvent.SpanId == default ? DBNull.Value : logEvent.SpanId.ToString());
                command.ExecuteNonQuery();
            }
            catch (Exception exception)
            {
                SelfLog.WriteLine("SQLite 日志写入失败：{0}", exception);
            }
        }
    }

    /// <summary>释放 SQLite 连接；后续到达的关闭期日志会被安全忽略。</summary>
    public void Dispose()
    {
        lock (synchronization)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            connection.Dispose();
        }
    }

    /// <summary>配置 WAL、等待上限并创建保存完整事件的表和常用索引。</summary>
    private void InitializeDatabase()
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=NORMAL;
            PRAGMA busy_timeout=5000;
            CREATE TABLE IF NOT EXISTS SerilogEvents
            (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Timestamp TEXT NOT NULL,
                Level TEXT NOT NULL,
                MessageTemplate TEXT NOT NULL,
                Message TEXT NOT NULL,
                Exception TEXT NULL,
                Properties TEXT NOT NULL,
                TraceId TEXT NULL,
                SpanId TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_SerilogEvents_Timestamp ON SerilogEvents (Timestamp);
            CREATE INDEX IF NOT EXISTS IX_SerilogEvents_Level ON SerilogEvents (Level);
            """;
        command.ExecuteNonQuery();
    }

    /// <summary>把 Serilog 属性字典序列化为保持类型和值层级的 JSON 对象。</summary>
    /// <param name="properties">当前事件的结构化属性。</param>
    /// <returns>可由标准 JSON 解析器读取的属性对象文本。</returns>
    private static string RenderProperties(IReadOnlyDictionary<string, LogEventPropertyValue> properties)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        writer.Write('{');
        bool first = true;
        foreach ((string name, LogEventPropertyValue value) in properties)
        {
            if (!first)
            {
                writer.Write(',');
            }

            first = false;
            writer.Write(JsonSerializer.Serialize(name));
            writer.Write(':');
            JsonValueFormatter.Format(value, writer);
        }

        writer.Write('}');
        return writer.ToString();
    }
}
