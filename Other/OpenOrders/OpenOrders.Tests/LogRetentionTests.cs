using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Logging;
using Serilog.Events;
using Serilog.Parsing;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证每日日志保留任务只保留两类日志的最新记录。</summary>
public sealed class LogRetentionTests
{
    /// <summary>构造两类日志并确认清理后分别只留下指定数量的最新记录。</summary>
    /// <returns>日志清理数量和剩余顺序验证任务。</returns>
    [Fact]
    public async Task KeepsOnlyTheNewestRequestAndApplicationLogs()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"OpenOrders-LogRetention-{Guid.NewGuid():N}");
        string applicationLogPath = Path.Combine(directory, "logs.db");
        Directory.CreateDirectory(directory);
        try
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
            await using var database = new OpenOrdersDbContext(options);
            await database.Database.EnsureCreatedAsync();
            database.RequestLogs.AddRange(Enumerable.Range(1, 5).Select(index => new RequestLog
            {
                CreatedUtc = DateTime.UtcNow.AddSeconds(index),
                Method = "GET",
                Path = $"/log-{index}"
            }));
            await database.SaveChangesAsync();

            using var sink = new SqliteLogSink(applicationLogPath);
            var parser = new MessageTemplateParser();
            for (var index = 1; index <= 5; index++)
            {
                sink.Emit(new LogEvent(
                    DateTimeOffset.UtcNow.AddSeconds(index),
                    LogEventLevel.Information,
                    null,
                    parser.Parse($"消息 {index}"),
                    []));
            }

            var retention = new LogRetentionService(database, new SerilogQueryService(applicationLogPath));
            LogRetentionResult result = await retention.CleanupAsync(2, CancellationToken.None);
            Assert.Equal(3, result.RequestLogsDeleted);
            Assert.Equal(3, result.ApplicationLogsDeleted);

            string[] remainingPaths = await database.RequestLogs.AsNoTracking()
                .OrderBy(item => item.Id)
                .Select(item => item.Path)
                .ToArrayAsync();
            Assert.Equal(["/log-4", "/log-5"], remainingPaths);

            var applicationLogs = await new SerilogQueryService(applicationLogPath)
                .GetPageAsync(null, null, null, null, null, false, 1, 10, CancellationToken.None);
            Assert.Equal(2, applicationLogs.TotalCount);
            Assert.Equal(["消息 5", "消息 4"], applicationLogs.Items.Select(item => item.Message).ToArray());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }
}