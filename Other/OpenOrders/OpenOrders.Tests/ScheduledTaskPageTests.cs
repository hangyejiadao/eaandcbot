using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Controllers;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Logging;
using OpenOrders.Application.Services;
using OpenOrders.Pages;
using TickerQ.Utilities.Interfaces;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 验证定时任务 API 的用户隔离、取消行为及 UTC 展示。</summary>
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
        await using var applicationConnection = new SqliteConnection("Data Source=:memory:");
        await applicationConnection.OpenAsync();
        var applicationOptions = new DbContextOptionsBuilder<ApplicationLogDbContext>().UseSqlite(applicationConnection).Options;
        await using var applicationDatabase = new ApplicationLogDbContext(applicationOptions);
        await applicationDatabase.Database.EnsureCreatedAsync();
        var start = new DateTime(2026, 10, 19, 1, 15, 0, DateTimeKind.Utc);
        AiScheduledTask? newestHistorical = null;
        for (var index = 0; index < 101; index++)
        {
            var historical = CreateTask("alice", start.AddMinutes(index));
            historical.Enabled = false;
            historical.Status = "completed";
            historical.NextRunUtc = null;
            database.AiScheduledTasks.Add(historical);
            newestHistorical = historical;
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
        ScheduledTasksController controller = CreateController(database, applicationDatabase, services, scheduler, "alice");

        var firstResult = Assert.IsType<OkObjectResult>(
            await controller.GetPage(1, 20, null, CancellationToken.None));
        var firstPage = Assert.IsType<ScheduledTaskPageDto>(firstResult.Value);
        Assert.Equal(20, firstPage.Tasks.Count);
        Assert.Equal(102, firstPage.TotalCount);
        Assert.Equal(6, firstPage.TotalPages);
        Assert.Equal(1, firstPage.PageNumber);
        Assert.Equal(newestHistorical!.Id, firstPage.Tasks[0].Id);
        Assert.DoesNotContain(firstPage.Tasks, task => task.Id == foreign.Id);
        Assert.All(firstPage.Tasks, task => Assert.False(task.Enabled));
        SystemScheduledTaskDto systemTask = Assert.Single(firstPage.SystemTasks);
        Assert.Equal("日志保留清理", systemTask.Name);
        Assert.Equal("0 3 * * *", systemTask.Schedule);        Assert.Equal("no-store", controller.Response.Headers.CacheControl);

        var lastPageResult = Assert.IsType<OkObjectResult>(
            await controller.GetPage(int.MaxValue, 20, firstPage.SnapshotUtc, CancellationToken.None));
        var lastPage = Assert.IsType<ScheduledTaskPageDto>(lastPageResult.Value);
        Assert.Equal(6, lastPage.PageNumber);
        Assert.Equal(2, lastPage.Tasks.Count);
        Assert.Equal(active.Id, lastPage.Tasks[^1].Id);

        var largePageResult = Assert.IsType<OkObjectResult>(
            await controller.GetPage(-1, int.MaxValue, firstPage.SnapshotUtc, CancellationToken.None));
        var largePage = Assert.IsType<ScheduledTaskPageDto>(largePageResult.Value);
        Assert.Equal(1, largePage.PageNumber);
        Assert.Equal(100, largePage.PageSize);
        Assert.Equal(2, largePage.TotalPages);

        var secondPageResult = Assert.IsType<OkObjectResult>(
            await controller.GetPage(2, int.MaxValue, firstPage.SnapshotUtc, CancellationToken.None));
        var secondPage = Assert.IsType<ScheduledTaskPageDto>(secondPageResult.Value);
        Assert.Equal(active.Id, secondPage.Tasks[^1].Id);
        var own = secondPage.Tasks[^1];
        Assert.Equal(DateTimeKind.Unspecified, own.NextRunUtc!.Value.Kind);
        var page = new ScheduledTasksModel(null!);
        Assert.Equal("2026-10-19 09:15:00 (Asia/Shanghai)", page.FormatTime(own.NextRunUtc, "Asia/Shanghai"));
        Assert.Equal("2026-10-19 01:15:00 (UTC)", page.FormatTime(own.NextRunUtc, "invalid/task-timezone"));
        Assert.Equal("—", page.FormatTime(null, "Asia/Shanghai"));

        var result = Assert.IsType<OkObjectResult>(
            await controller.GetResult(own.Id, CancellationToken.None));
        var json = JsonSerializer.SerializeToElement(result.Value);
        Assert.Equal("本人完整结果", json.GetProperty("result").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("error").ValueKind);
        Assert.IsType<NotFoundResult>(await controller.GetResult(foreign.Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.GetResult(Guid.NewGuid(), CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.GetResult(Guid.Empty, CancellationToken.None));
        Assert.Equal(0, scheduler.RestartCount);

        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<UnauthorizedResult>(await controller.GetPage(1, 20, null, CancellationToken.None));
        Assert.IsType<UnauthorizedResult>(await controller.GetResult(own.Id, CancellationToken.None));
        Assert.IsType<UnauthorizedResult>(await controller.Cancel(own.Id, CancellationToken.None));
    }

    /// <summary>验证取消只影响本人任务，重复取消不重复写回执，并说明已开始操作不会强行中断。</summary>
    /// <returns>取消、用户隔离及持久化验证任务。</returns>
    [Fact]
    public async Task CancelsOnlyOwnedTasksAndPreservesOtherUsers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        await using var applicationConnection = new SqliteConnection("Data Source=:memory:");
        await applicationConnection.OpenAsync();
        var applicationOptions = new DbContextOptionsBuilder<ApplicationLogDbContext>().UseSqlite(applicationConnection).Options;
        await using var applicationDatabase = new ApplicationLogDbContext(applicationOptions);
        await applicationDatabase.Database.EnsureCreatedAsync();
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
        ScheduledTasksController controller = CreateController(database, applicationDatabase, services, scheduler, "alice");

        Assert.IsType<BadRequestResult>(await controller.Cancel(Guid.Empty, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.Cancel(Guid.NewGuid(), CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.Cancel(foreign.Id, CancellationToken.None));
        Assert.True(foreign.Enabled);
        Assert.Equal("scheduled", foreign.Status);
        Assert.Equal(0, scheduler.RestartCount);

        var cancelResult = Assert.IsType<OkObjectResult>(
            await controller.Cancel(own.Id, CancellationToken.None));
        var operation = Assert.IsType<ScheduledTaskOperationDto>(cancelResult.Value);
        Assert.True(operation.Success);
        Assert.Contains("不会被强行中断", operation.Message);
        Assert.False(own.Enabled);
        Assert.Equal("cancelled", own.Status);
        Assert.Null(own.NextRunUtc);
        Assert.Equal(1, scheduler.RestartCount);
        var receipt = Assert.Single(await database.AiMessages.ToListAsync());
        Assert.Equal(conversation.Id, receipt.AiConversationId);
        Assert.Contains("已取消", receipt.Content);

        var secondCancel = Assert.IsType<OkObjectResult>(
            await controller.Cancel(own.Id, CancellationToken.None));
        var secondOperation = Assert.IsType<ScheduledTaskOperationDto>(secondCancel.Value);
        Assert.True(secondOperation.Success);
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

    /// <summary>绑定真实调度服务和已认证控制器上下文，不启动后台调度器。</summary>
    /// <param name="database">使用独立内存 SQLite 的任务数据库。</param>
    /// <param name="applicationDatabase">使用独立内存 SQLite 的应用日志数据库。</param>
    /// <param name="services">只注册 HTTP 客户端工厂的本地容器，不发起连接。</param>
    /// <param name="scheduler">仅记录唤醒次数的调度器替身。</param>
    /// <param name="owner">当前已认证用户名。</param>
    /// <returns>可直接调用任务管理动作的 API 控制器。</returns>
    private static ScheduledTasksController CreateController(
        OpenOrdersDbContext database,
        ApplicationLogDbContext applicationDatabase,
        IServiceProvider services,
        InactiveScheduler scheduler,
        string owner)
    {
        var service = new AiScheduledTaskService(
            database,
            scheduler,
            new McpClientService(services.GetRequiredService<IHttpClientFactory>()),
            new EphemeralDataProtectionProvider(),
            new FixedClock(),
            NullLogger<AiScheduledTaskService>.Instance);
        var logRetention = new LogRetentionScheduler(
            database,
            new LogRetentionService(database, applicationDatabase, NullLogger<LogRetentionService>.Instance),
            applicationDatabase,
            new FixedClock(),
            NullLogger<LogRetentionScheduler>.Instance);
        var controller = new ScheduledTasksController(service, null!, logRetention)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, owner)], "test"))
                }
            }
        };
        return controller;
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

    /// <summary>不启动线程或网络连接的调度器替身，仅统计取消后的唤醒请求。</summary>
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