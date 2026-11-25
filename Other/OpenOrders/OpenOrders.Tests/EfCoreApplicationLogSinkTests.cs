using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>
/// 验证 Serilog 事件通过 EF Core 写入应用日志存储时保留消息、结构化属性、TraceId 和 JSON 异常链。
/// </summary>
public sealed class EfCoreApplicationLogSinkTests
{
    /// <summary>
    /// 写入包含引号、结构化属性、TraceId 和内部异常的事件，并验证 EF Core 存储及重启后追加。
    /// </summary>
    /// <returns>应用日志写入验证任务。</returns>
    [Fact]
    public async Task WritesStructuredEventAndAppendsAfterRestart()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"OpenOrders-EfLog-{Guid.NewGuid():N}");
        string databasePath = Path.Combine(directory, "serilog-log.db");
        Directory.CreateDirectory(directory);
        var options = new DbContextOptionsBuilder<ApplicationLogDbContext>()
            .UseSqlite($"Data Source={databasePath}")
            .Options;
        try
        {
            await using (var database = new ApplicationLogDbContext(options))
            {
                await database.Database.EnsureCreatedAsync();
            }

            WriteEvent(options, "Robert'); DROP TABLE SerilogEvents;--");
            WriteEvent(options, "第二次启动");

            await using var verify = new ApplicationLogDbContext(options);
            List<OpenOrders.Domain.Entities.ApplicationLogEntry> entries = await verify.Events
                .OrderBy(item => item.Id)
                .ToListAsync();
            Assert.Equal(2, entries.Count);
            Assert.Equal("Error", entries[0].Level);
            Assert.Contains("DROP TABLE", entries[0].Message);
            using (JsonDocument exception = JsonDocument.Parse(entries[0].Exception!))
            {
                Assert.Equal(typeof(InvalidOperationException).FullName, exception.RootElement.GetProperty("type").GetString());
                Assert.Equal("外层异常", exception.RootElement.GetProperty("message").GetString());
                JsonElement inner = Assert.Single(exception.RootElement.GetProperty("innerExceptions").EnumerateArray());
                Assert.Equal(typeof(ArgumentException).FullName, inner.GetProperty("type").GetString());
                Assert.Equal("内部异常", inner.GetProperty("message").GetString());
                Assert.Equal("[已脱敏]", exception.RootElement.GetProperty("data").GetProperty("ApiToken").GetString());
            }

            Assert.Contains("AccountId", entries[0].Properties);
            Assert.Contains("42", entries[0].Properties);
            Assert.Equal("request-trace-001", entries[0].TraceId);
            Assert.Contains("第二次启动", entries[1].Message);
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

    /// <summary>
    /// 验证一批日志事件能在一次批量调用中全部落库。
    /// </summary>
    /// <returns>批量写入验证任务。</returns>
    [Fact]
    public async Task EmitBatchAsyncWritesAllEventsInOneBatch()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"OpenOrders-EfLogBatch-{Guid.NewGuid():N}");
        string databasePath = Path.Combine(directory, "serilog-log.db");
        Directory.CreateDirectory(directory);
        var options = new DbContextOptionsBuilder<ApplicationLogDbContext>()
            .UseSqlite($"Data Source={databasePath}")
            .Options;
        try
        {
            await using (var database = new ApplicationLogDbContext(options))
            {
                await database.Database.EnsureCreatedAsync();
            }

            var sink = new EfCoreApplicationLogSink(options);
            var parser = new MessageTemplateParser();
            var timestamp = new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
            var batch = new List<LogEvent>();
            foreach (int index in new[] { 1, 2, 3 })
            {
                batch.Add(new LogEvent(
                    timestamp.AddSeconds(index),
                    LogEventLevel.Information,
                    null,
                    parser.Parse($"批量事件 {{Index}}"),
                    [new LogEventProperty("Index", new ScalarValue(index))]));
            }

            await sink.EmitBatchAsync(batch);

            await using var verify = new ApplicationLogDbContext(options);
            List<OpenOrders.Domain.Entities.ApplicationLogEntry> entries = await verify.Events
                .OrderBy(item => item.Id)
                .ToListAsync();
            Assert.Equal(3, entries.Count);
            Assert.Contains("批量事件 1", entries[0].Message);
            Assert.Contains("批量事件 3", entries[2].Message);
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

    /// <summary>
    /// 创建真实 Serilog 管道并写入一条包含异常链、敏感异常数据和显式 TraceId 的错误事件。
    /// </summary>
    /// <param name="options">应用日志数据库上下文选项。</param>
    /// <param name="input">用于验证结构化存储的消息属性。</param>
    private static void WriteEvent(DbContextOptions<ApplicationLogDbContext> options, string input)
    {
        var sink = new EfCoreApplicationLogSink(options);
        using Logger logger = new LoggerConfiguration()
            .Enrich.WithProperty("TraceId", "request-trace-001")
            .WriteTo.Sink(sink)
            .CreateLogger();
        try
        {
            ThrowTestException();
        }
        catch (InvalidOperationException exception)
        {
            exception.Data["ApiToken"] = "private-token-value";
            logger.Error(exception, "处理 {Input}，账户 {AccountId}", input, 42);
        }
    }

    /// <summary>
    /// 抛出带内部异常的测试错误，使日志中的 JSON 异常包含真实调用堆栈。
    /// </summary>
    /// <exception cref="InvalidOperationException">始终抛出并包装参数异常。</exception>
    private static void ThrowTestException()
    {
        throw new InvalidOperationException("外层异常", new ArgumentException("内部异常"));
    }
}
