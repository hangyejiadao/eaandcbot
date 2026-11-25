using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Logging;
using Serilog.Events;
using Serilog.Parsing;
using TickerQ.Utilities.Entities;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>
/// 验证每日日志保留任务通过 EF Core 只保留两类日志的最新记录。
/// </summary>
public sealed class LogRetentionTests
{
    /// <summary>
    /// 验证启动时创建唯一的 TickerQ 每日计划，并向页面返回下一次北京时间 03:00 的执行时间。
    /// </summary>
    /// <returns>系统任务持久化和状态摘要验证任务。</returns>
    [Fact]
    public async Task InitializesVisibleDailyTickerAndReturnsNextRun()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"OpenOrders-LogSchedule-{Guid.NewGuid():N}");
        string applicationLogPath = Path.Combine(directory, "logs.db");
        Directory.CreateDirectory(directory);
        try
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var requestOptions = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
            await using var requestDatabase = new OpenOrdersDbContext(requestOptions);
            await requestDatabase.Database.EnsureCreatedAsync();
            var applicationOptions = new DbContextOptionsBuilder<ApplicationLogDbContext>()
                .UseSqlite($"Data Source={applicationLogPath}")
                .Options;
            await using var applicationDatabase = new ApplicationLogDbContext(applicationOptions);
            await applicationDatabase.Database.EnsureCreatedAsync();
            var retention = new LogRetentionService(requestDatabase, applicationDatabase, NullLogger<LogRetentionService>.Instance);
            var scheduler = new LogRetentionScheduler(
                requestDatabase,
                retention,
                applicationDatabase,
                new FixedClock(),
                NullLogger<LogRetentionScheduler>.Instance);

            await scheduler.InitializeAsync(CancellationToken.None);
            await scheduler.InitializeAsync(CancellationToken.None);

            CronTickerEntity schedule = await requestDatabase.Set<CronTickerEntity>().AsNoTracking().SingleAsync();
            Assert.Equal(LogRetentionSchedule.TickerId, schedule.Id);
            Assert.Equal(LogRetentionSchedule.FunctionName, schedule.Function);
            Assert.Equal("0 0 3 * * *", schedule.Expression);
            Assert.True(schedule.IsEnabled);
            SystemScheduledTaskDto status = await scheduler.GetStatusAsync(CancellationToken.None);
            Assert.Equal("日志保留清理", status.Name);
            Assert.Equal("0 3 * * *", status.Schedule);
            Assert.Equal(new DateTime(2026, 10, 22, 19, 0, 0, DateTimeKind.Utc), status.NextRunUtc);
            Assert.True(status.Enabled);
            Assert.Equal(0, status.CurrentApplicationLogCount);
            Assert.Equal(0, status.CurrentRequestLogCount);
            Assert.Equal(LogRetentionService.DefaultKeepLatest, status.KeepLatest);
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
    /// 构造两类日志并确认清理后分别只留下指定数量的最新记录。
    /// </summary>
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
            var requestOptions = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
            await using var requestDatabase = new OpenOrdersDbContext(requestOptions);
            await requestDatabase.Database.EnsureCreatedAsync();
            requestDatabase.RequestLogs.AddRange(Enumerable.Range(1, 5).Select(index => new RequestLog
            {
                CreatedUtc = DateTime.UtcNow.AddSeconds(index),
                Method = "GET",
                Path = $"/log-{index}"
            }));
            await requestDatabase.SaveChangesAsync();

            var applicationOptions = new DbContextOptionsBuilder<ApplicationLogDbContext>()
                .UseSqlite($"Data Source={applicationLogPath}")
                .Options;
            await using var applicationDatabase = new ApplicationLogDbContext(applicationOptions);
            await applicationDatabase.Database.EnsureCreatedAsync();
            applicationDatabase.Events.AddRange(Enumerable.Range(1, 5).Select(index => new ApplicationLogEntry
            {
                TimestampUtc = DateTime.UtcNow.AddSeconds(index),
                Level = LogEventLevel.Information.ToString(),
                MessageTemplate = $"消息 {index}",
                Message = $"消息 {index}",
                Properties = "{}"
            }));
            await applicationDatabase.SaveChangesAsync();

            var retention = new LogRetentionService(requestDatabase, applicationDatabase, NullLogger<LogRetentionService>.Instance);
            LogRetentionResult result = await retention.CleanupAsync(2, CancellationToken.None);
            Assert.Equal(3, result.RequestLogsDeleted);
            Assert.Equal(3, result.ApplicationLogsDeleted);

            string[] remainingPaths = await requestDatabase.RequestLogs.AsNoTracking()
                .OrderBy(item => item.Id)
                .Select(item => item.Path)
                .ToArrayAsync();
            Assert.Equal(["/log-4", "/log-5"], remainingPaths);

            string[] remainingApplicationMessages = await applicationDatabase.Events.AsNoTracking()
                .OrderBy(item => item.Id)
                .Select(item => item.Message)
                .ToArrayAsync();
            Assert.Equal(["消息 4", "消息 5"], remainingApplicationMessages);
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
    /// 提供固定 UTC 时刻，使下一个北京时间 03:00 的断言不依赖运行日期。
    /// </summary>
    private sealed class FixedClock : TimeProvider
    {
        /// <summary>
        /// 返回北京时间 2026-10-22 04:00 对应的 UTC 时刻。
        /// </summary>
        /// <returns>固定的 UTC 时刻。</returns>
        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 10, 21, 20, 0, 0, TimeSpan.Zero);
        }
    }
}