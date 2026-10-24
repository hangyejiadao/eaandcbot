using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Logging;
using Serilog.Events;
using Serilog.Parsing;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>
/// 通过真实 EF Core 日志存储验证上海日期边界、TraceId、筛选条件及稳定分页。
/// </summary>
public sealed class SerilogQueryTests
{
    /// <summary>
    /// 验证上海午夜的包含边界、TraceId 精确筛选、等级和异常组合筛选、字面搜索以及越界分页。
    /// </summary>
    /// <returns>数据库查询验证任务。</returns>
    [Fact]
    public async Task FiltersDatesTraceIdLevelsExceptionsAndClampsPages()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"OpenOrders-LogQuery-{Guid.NewGuid():N}");
        string path = Path.Combine(directory, "logs.db");
        Directory.CreateDirectory(directory);
        var options = new DbContextOptionsBuilder<ApplicationLogDbContext>()
            .UseSqlite($"Data Source={path}")
            .Options;
        try
        {
            await using (var database = new ApplicationLogDbContext(options))
            {
                await database.Database.EnsureCreatedAsync();
            }

            var sink = new EfCoreApplicationLogSink(options);
            var parser = new MessageTemplateParser();
            var midnight = new DateTimeOffset(2026, 10, 22, 0, 0, 0, TimeSpan.FromHours(8));
            ActivityTraceId traceId = ActivityTraceId.CreateRandom();
            foreach (int index in new[] { -1, 0, 1, 2, 86400 })
            {
                ActivityTraceId eventTraceId = index == 0 ? ActivityTraceId.CreateRandom() : traceId;
                sink.Emit(new LogEvent(
                    midnight.AddSeconds(index).ToUniversalTime(),
                    index == 1 ? LogEventLevel.Information : LogEventLevel.Error,
                    index == 2 ? new InvalidOperationException("测试异常") : null,
                    parser.Parse("消息 100%_ ' OR 1=1 --"),
                    [],
                    eventTraceId,
                    default));
            }

            await using var queryDatabase = new ApplicationLogDbContext(options);
            var service = new SerilogQueryService(queryDatabase);
            var date = new DateOnly(2026, 10, 22);
            var first = await service.GetPageAsync(date, date, null, null, null, false, 1, 2);
            Assert.Equal(3, first.TotalCount);
            Assert.Equal(2, first.Items.Count);
            Assert.True(first.Items[0].TimestampUtc > first.Items[1].TimestampUtc);
            var last = await service.GetPageAsync(date, date, null, null, null, false, int.MaxValue, 2);
            Assert.Equal(2, last.PageNumber);
            Assert.Single(last.Items);
            Assert.Equal(midnight.ToUniversalTime().UtcDateTime, last.Items[0].TimestampUtc);
            var errors = await service.GetPageAsync(date, date, null, "Error", "100%_ ' OR 1=1 --", true, 1, 25);
            Assert.Single(errors.Items);
            Assert.Contains("测试异常", errors.Items[0].Exception);
            var traced = await service.GetPageAsync(date, date, traceId.ToHexString(), null, null, false, 1, 25);
            Assert.Equal(2, traced.TotalCount);
            Assert.All(traced.Items, item => Assert.Equal(traceId.ToHexString(), item.TraceId));
            var empty = await service.GetPageAsync(null, null, null, null, "不存在", false, -1, 0);
            Assert.Empty(empty.Items);
            Assert.Equal(1, empty.PageNumber);
            Assert.Equal(1, empty.PageSize);
            await Assert.ThrowsAsync<ArgumentException>(async () =>
                await service.GetPageAsync(date.AddDays(1), date, null, null, null, false, 1, 25));
            await Assert.ThrowsAsync<ArgumentException>(async () =>
                await service.GetPageAsync(null, null, null, "invalid", null, false, 1, 25));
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
}
