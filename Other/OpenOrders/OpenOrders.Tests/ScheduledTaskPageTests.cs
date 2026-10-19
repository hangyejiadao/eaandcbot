using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Data;
using OpenOrders.Pages;
using OpenOrders.Services;
using TickerQ.Utilities.Interfaces;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 验证定时任务页面的用户隔离、取消行为及 UTC 展示。</summary>
public sealed class ScheduledTaskPageTests
{
    /// <summary>验证列表分页覆盖全部本人历史任务，结果按需读取且不泄露其他用户数据。</summary>
    /// <returns>任务列表、结果及时间转换验证任务。</returns>
    [Fact]
    public async Task PagesOwnTasksAndProtectsResultEndpoints()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var start = new DateTime(2026, 10, 19, 1, 15, 0, DateTimeKind.Utc);
        for (var index = 0; index < 101; index++)
        {
            var historical = CreateTask("alice", start.AddMinutes(index));
            historical.Enabled = false;
            historical.Status = "completed";
            historical.NextRunUtc = null;
            database.AiScheduledTasks.Add(historical);
        }
        var active = CreateTask("alice", start.AddDays(-1));
        database.AiScheduledTasks.Add(active);
        var foreign = CreateTask("bob", start.AddDays(1));
        foreign.LastResult = "其他用户的私密结果";
        database.AiScheduledTasks.Add(foreign);
        await database.SaveChangesAsync();
        database.ChangeTracker.Clear();
        using var services = new ServiceCollection().AddHttpClient().BuildServiceProvider();
        var scheduler = new InactiveScheduler();
        var page = CreatePage(database, services, scheduler, "alice");

        Assert.IsType<PageResult>(await page.OnGetAsync(CancellationToken.None));
        Assert.Equal(20, page.Tasks.Count);
        Assert.Equal(102, page.TotalCount);
        Assert.Equal(6, page.TotalPages);
        Assert.Equal(1, page.PageNumber);
        Assert.NotNull(page.SnapshotUtc);
        Assert.All(page.Tasks, task => Assert.Equal("alice", task.UserName));
        Assert.Equal(start.AddMinutes(100), page.Tasks[0].CreatedUtc);
        Assert.All(page.Tasks, task => Assert.Null(task.LastResult));
        Assert.DoesNotContain(page.Tasks, task => task.Enabled);
        Assert.Equal("no-store", page.Response.Headers.CacheControl);
        page.PageNumber = int.MaxValue;
        Assert.IsType<PageResult>(await page.OnGetAsync(CancellationToken.None));
        Assert.Equal(6, page.PageNumber);
        Assert.Equal(2, page.Tasks.Count);
        Assert.Equal(active.Id, page.Tasks[^1].Id);
        page.PageNumber = -1;
        page.PageSize = int.MaxValue;
        Assert.IsType<PageResult>(await page.OnGetAsync(CancellationToken.None));
        Assert.Equal(1, page.PageNumber);
        Assert.Equal(100, page.PageSize);
        Assert.Equal(2, page.TotalPages);
        page.PageNumber = 2;
        Assert.IsType<PageResult>(await page.OnGetAsync(CancellationToken.None));
        Assert.Equal(active.Id, page.Tasks[^1].Id);
        var own = page.Tasks[^1];
        Assert.Equal(DateTimeKind.Unspecified, own.NextRunUtc!.Value.Kind);
        Assert.Equal("2026-10-19 09:15:00 (Asia/Shanghai)", page.FormatTime(own.NextRunUtc, "Asia/Shanghai"));
        Assert.Equal("2026-10-19 01:15:00 (UTC)", page.FormatTime(own.NextRunUtc, "invalid/task-timezone"));
        Assert.Equal("—", page.FormatTime(null, "Asia/Shanghai"));

        var result = Assert.IsType<JsonResult>(await page.OnGetResultAsync(own.Id, CancellationToken.None));
        var json = JsonSerializer.SerializeToElement(result.Value);
        Assert.Equal("本人完整结果", json.GetProperty("result").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("error").ValueKind);
        Assert.IsType<NotFoundResult>(await page.OnGetResultAsync(foreign.Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await page.OnGetResultAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.IsType<BadRequestResult>(await page.OnGetResultAsync(Guid.Empty, CancellationToken.None));
        Assert.Equal(0, scheduler.RestartCount);

        page.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<ChallengeResult>(await page.OnGetAsync(CancellationToken.None));
        Assert.IsType<ChallengeResult>(await page.OnGetResultAsync(own.Id, CancellationToken.None));
        Assert.IsType<ChallengeResult>(await page.OnPostCancelAsync(own.Id, CancellationToken.None));
    }

    /// <summary>验证取消只影响本人任务，重复取消不重复写回执，并说明已开始操作不会强行中断。</summary>
    /// <returns>表单取消、用户隔离及持久化验证任务。</returns>
    [Fact]
    public async Task CancelsOnlyOwnedTasksAndPreservesOtherUsers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var conversation = new AiConversation { UserName = "alice", Title = "任务来源对话" };
        database.AiConversations.Add(conversation);
        await database.SaveChangesAsync();
        var own = CreateTask("alice", new DateTime(2026, 10, 19, 1, 15, 0, DateTimeKind.Utc));
        own.ConversationId = conversation.Id;
        own.Status = "running";
        var foreign = CreateTask("bob", own.CreatedUtc);
        database.AiScheduledTasks.AddRange(own, foreign);
        await database.SaveChangesAsync();
        using var services = new ServiceCollection().AddHttpClient().BuildServiceProvider();
        var scheduler = new InactiveScheduler();
        var page = CreatePage(database, services, scheduler, "alice");
        page.PageNumber = 3;
        page.PageSize = 50;
        page.SnapshotUtc = new DateTimeOffset(2026, 10, 20, 0, 0, 0, TimeSpan.Zero);

        Assert.IsType<BadRequestResult>(await page.OnPostCancelAsync(Guid.Empty, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await page.OnPostCancelAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.IsType<NotFoundResult>(await page.OnPostCancelAsync(foreign.Id, CancellationToken.None));
        Assert.True(foreign.Enabled);
        Assert.Equal("scheduled", foreign.Status);
        Assert.Equal(0, scheduler.RestartCount);

        var redirect = Assert.IsType<RedirectToPageResult>(await page.OnPostCancelAsync(own.Id, CancellationToken.None));
        Assert.Equal(3, redirect.RouteValues!["pageNumber"]);
        Assert.Equal(50, redirect.RouteValues["pageSize"]);
        Assert.Equal(page.SnapshotParameter, redirect.RouteValues["snapshotUtc"]);
        Assert.False(own.Enabled);
        Assert.Equal("cancelled", own.Status);
        Assert.Null(own.NextRunUtc);
        Assert.Contains("不会被强行中断", page.Notice);
        Assert.Equal(1, scheduler.RestartCount);
        var receipt = Assert.Single(await database.AiMessages.ToListAsync());
        Assert.Equal(conversation.Id, receipt.AiConversationId);
        Assert.Contains("已取消", receipt.Content);
        Assert.IsType<RedirectToPageResult>(await page.OnPostCancelAsync(own.Id, CancellationToken.None));
        Assert.Equal(1, await database.AiMessages.CountAsync());
        Assert.Equal(1, scheduler.RestartCount);
        Assert.True((await database.AiScheduledTasks.AsNoTracking().SingleAsync(task => task.Id == foreign.Id)).Enabled);
    }

    /// <summary>生成带独立幂等键的任务，所有执行时间固定为 UTC 以验证 SQLite 的时间类型行为。</summary>
    /// <param name="owner">任务所属用户名。</param>
    /// <param name="createdUtc">决定列表排序的创建时间。</param>
    /// <returns>不依赖外部模型或 MCP 服务的任务实体。</returns>
    private static AiScheduledTask CreateTask(string owner, DateTime createdUtc)
    {
        return new AiScheduledTask
        {
            Id = Guid.NewGuid(),
            UserName = owner,
            Name = "页面测试任务",
            CreatedUtc = createdUtc,
            NextRunUtc = new DateTime(2026, 10, 19, 1, 15, 0, DateTimeKind.Utc),
            DeduplicationKey = Guid.NewGuid().ToString("N"),
            LastResult = "本人完整结果"
        };
    }

    /// <summary>绑定真实调度服务和已认证页面上下文，不启动后台调度器。</summary>
    /// <param name="database">使用独立内存 SQLite 的数据库。</param>
    /// <param name="services">只注册 HTTP 客户端工厂的本地容器，不发起连接。</param>
    /// <param name="scheduler">仅记录唤醒次数的调度器替身。</param>
    /// <param name="owner">页面当前已认证用户名。</param>
    /// <returns>可直接调用处理方法的任务管理页面。</returns>
    private static ScheduledTasksModel CreatePage(
        OpenOrdersDbContext database, IServiceProvider services, InactiveScheduler scheduler, string owner)
    {
        var service = new AiScheduledTaskService(
            database,
            scheduler,
            new McpClientService(services.GetRequiredService<IHttpClientFactory>()),
            new EphemeralDataProtectionProvider(),
            new FixedClock(),
            NullLogger<AiScheduledTaskService>.Instance);
        return new ScheduledTasksModel(service)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, owner)], "test"))
                }
            }
        };
    }

    /// <summary>提供晚于测试任务创建时间的固定 UTC 时刻，避免测试依赖执行机器日期。</summary>
    private sealed class FixedClock : TimeProvider
    {
        /// <summary>返回固定的查询快照时刻。</summary>
        /// <returns>测试任务均已创建完成的 UTC 时间。</returns>
        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 10, 22, 0, 0, 0, TimeSpan.Zero);
        }
    }

    /// <summary>不启动线程或网络连接的调度器替身，仅统计页面取消后的唤醒请求。</summary>
    private sealed class InactiveScheduler : ITickerQHostScheduler
    {
        /// <summary>累计唤醒次数，用于验证越权和重复取消不会产生副作用。</summary>
        public int RestartCount { get; private set; }

        /// <summary>测试中始终保持未运行状态。</summary>
        public bool IsRunning => false;

        /// <summary>测试禁止真正启动调度器。</summary>
        /// <param name="cancellationToken">接口要求的取消标记。</param>
        /// <returns>已完成任务；不启动任何后台任务。</returns>
        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        /// <summary>测试调度器没有需要停止的资源。</summary>
        /// <param name="cancellationToken">接口要求的取消标记。</param>
        /// <returns>已完成的资源停止任务。</returns>
        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        /// <summary>记录立即唤醒请求，不执行任务。</summary>
        public void Restart()
        {
            RestartCount++;
        }

        /// <summary>记录按时间唤醒请求，不创建定时器。</summary>
        /// <param name="dateTime">接口传入的候选执行时间。</param>
        public void RestartIfNeeded(DateTime? dateTime)
        {
            RestartCount++;
        }
    }
}
