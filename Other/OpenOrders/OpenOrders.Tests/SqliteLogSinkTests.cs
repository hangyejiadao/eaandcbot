using Microsoft.Data.Sqlite;
using OpenOrders.Logging;
using Serilog;
using Serilog.Core;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 Serilog 事件同步写入独立 SQLite 数据库时保留消息、属性和完整异常。</summary>
public sealed class SqliteLogSinkTests
{
    /// <summary>写入包含引号、结构化属性和内部异常的事件，并验证参数化存储及重启追加。</summary>
    [Fact]
    public void WritesStructuredEventAndAppendsAfterRestart()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"OpenOrders-SqliteLog-{Guid.NewGuid():N}");
        string databasePath = Path.Combine(directory, "serilog-log.db");
        try
        {
            WriteEvent(databasePath, "Robert'); DROP TABLE SerilogEvents;--");
            WriteEvent(databasePath, "第二次启动");

            using (var connection = new SqliteConnection($"Data Source={databasePath}"))
            {
                connection.Open();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "SELECT Level, Message, Exception, Properties FROM SerilogEvents ORDER BY Id;";
                using SqliteDataReader reader = command.ExecuteReader();
                Assert.True(reader.Read());
                Assert.Equal("Error", reader.GetString(0));
                Assert.Contains("DROP TABLE", reader.GetString(1));
                Assert.Contains(nameof(InvalidOperationException), reader.GetString(2));
                Assert.Contains(nameof(ArgumentException), reader.GetString(2));
                Assert.Contains(nameof(ThrowTestException), reader.GetString(2));
                Assert.Contains("AccountId", reader.GetString(3));
                Assert.Contains("42", reader.GetString(3));
                Assert.True(reader.Read());
                Assert.Contains("第二次启动", reader.GetString(1));
                Assert.False(reader.Read());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    /// <summary>创建真实 Serilog 管道并写入一条包含异常链的错误事件。</summary>
    /// <param name="databasePath">临时 SQLite 日志文件路径。</param>
    /// <param name="input">用于验证参数化 SQL 的消息属性。</param>
    private static void WriteEvent(string databasePath, string input)
    {
        using var sink = new SqliteLogSink(databasePath);
        using Logger logger = new LoggerConfiguration()
            .WriteTo.Sink(sink)
            .CreateLogger();
        try
        {
            ThrowTestException();
        }
        catch (InvalidOperationException exception)
        {
            logger.Error(exception, "处理 {Input}，账户 {AccountId}", input, 42);
        }
    }

    /// <summary>抛出带内部异常的测试错误，使 SQLite 中的异常文本包含真实调用堆栈。</summary>
    /// <exception cref="InvalidOperationException">始终抛出并包装参数异常。</exception>
    private static void ThrowTestException()
    {
        throw new InvalidOperationException("外层异常", new ArgumentException("内部异常"));
    }
}
