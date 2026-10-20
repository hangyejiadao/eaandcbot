using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Infrastructure.Services;
using TickerQ.Utilities;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用真实 SQLite 和模拟模型、MCP 服务验证任务持久化、所有权及执行副作用。</summary>
public sealed class ScheduledTaskServiceTests
{
    /// <summary>超过一百条历史任务仍可逐页完整读取，创建新任务及变更状态不会使同一快照重复或遗漏任务。</summary>
    /// <returns>真实 SQLite 分页、稳定排序和查询摘要验证任务。</returns>
    [Fact]
    public async Task PagesAllHistoryWithoutDuplicatesWhenTasksChange()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        var start = new DateTime(2026, 10, 18, 0, 0, 0, DateTimeKind.Utc);
        var expected = new HashSet<Guid>();
        for (var index = 0; index < 123; index++)
        {
            var task = new AiScheduledTask
            {
                Id = Guid.NewGuid(),
                UserName = "alice",
                Name = $"历史任务 {index}",
                CreatedUtc = start.AddMinutes(index / 3),
                Enabled = index % 2 == 0,
                DeduplicationKey = Guid.NewGuid().ToString("N"),
                Prompt = "列表不应读取的完整指令",
                LastResult = "列表不应读取的完整结果"
            };
            expected.Add(task.Id);
            fixture.Database.AiScheduledTasks.Add(task);
        }
        fixture.Database.AiScheduledTasks.Add(new AiScheduledTask
        {
            Id = Guid.NewGuid(),
            UserName = "bob",
            CreatedUtc = start,
            DeduplicationKey = "foreign"
        });
        await fixture.Database.SaveChangesAsync();
        var first = await fixture.Tasks.ListPageAsync("alice", 1, 20, null, CancellationToken.None);
        Assert.Equal(123, first.TotalCount);
        Assert.Equal(7, first.TotalPages);
        Assert.False(first.HasPrevious);
        Assert.True(first.HasNext);
        Assert.All(first.Tasks, task => Assert.Null(task.LastResult));
        Assert.All(first.Tasks, task => Assert.Empty(task.Prompt));
        var changed = await fixture.Database.AiScheduledTasks.FindAsync(first.Tasks[0].Id);
        changed!.Enabled = !changed.Enabled;
        changed.Status = "completed";
        var added = new AiScheduledTask
        {
            Id = Guid.NewGuid(),
            UserName = "alice",
            CreatedUtc = first.SnapshotUtc.UtcDateTime.AddTicks(1),
            DeduplicationKey = "created-after-snapshot"
        };
        fixture.Database.AiScheduledTasks.Add(added);
        await fixture.Database.SaveChangesAsync();
        var actual = first.Tasks.Select(task => task.Id).ToList();
        for (var pageNumber = 2; pageNumber <= first.TotalPages; pageNumber++)
        {
            var next = await fixture.Tasks.ListPageAsync("alice", pageNumber, 20, first.SnapshotUtc, CancellationToken.None);
            Assert.Equal(first.TotalCount, next.TotalCount);
            Assert.Equal(first.SnapshotUtc, next.SnapshotUtc);
            Assert.True(next.HasPrevious);
            Assert.Equal(pageNumber < first.TotalPages, next.HasNext);
            actual.AddRange(next.Tasks.Select(task => task.Id));
        }
        Assert.Equal(123, actual.Count);
        Assert.Equal(123, actual.Distinct().Count());
        Assert.True(expected.SetEquals(actual));
        Assert.DoesNotContain(added.Id, actual);
        var empty = await fixture.Tasks.ListPageAsync("nobody", int.MaxValue, 20, null, CancellationToken.None);
        Assert.Equal(1, empty.PageNumber);
        Assert.Equal(1, empty.TotalPages);
        Assert.Empty(empty.Tasks);
        var smallest = await fixture.Tasks.ListPageAsync("alice", -5, 0, first.SnapshotUtc, CancellationToken.None);
        Assert.Equal(1, smallest.PageNumber);
        Assert.Equal(1, smallest.PageSize);
        Assert.Single(smallest.Tasks);
        var largest = await fixture.Tasks.ListPageAsync("alice", int.MaxValue, int.MaxValue, first.SnapshotUtc, CancellationToken.None);
        Assert.Equal(2, largest.PageNumber);
        Assert.Equal(100, largest.PageSize);
        Assert.Equal(23, largest.Tasks.Count);
    }

    /// <summary>AI 查询工具返回可继续翻页的元数据，校验分页字段并沿用完整精度的快照时间。</summary>
    /// <returns>工具协议分页和参数验证任务。</returns>
    [Fact]
    public async Task ListsScheduledTasksWithPaginationMetadata()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        for (var index = 0; index < 23; index++)
        {
            fixture.Database.AiScheduledTasks.Add(new AiScheduledTask
            {
                Id = Guid.NewGuid(),
                UserName = "alice",
                Name = $"任务 {index}",
                CreatedUtc = new DateTime(2026, 10, 18, 0, index, 0, DateTimeKind.Utc),
                DeduplicationKey = Guid.NewGuid().ToString("N")
            });
        }
        await fixture.Database.SaveChangesAsync();
        var firstJson = await fixture.Tasks.ExecuteToolAsync("alice", fixture.ConversationId, fixture.ProviderId, null,
            "list_scheduled_tasks", "{}", "list", CancellationToken.None);
        using var first = JsonDocument.Parse(firstJson);
        var root = first.RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(23, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(20, root.GetProperty("tasks").GetArrayLength());
        Assert.True(root.GetProperty("hasNext").GetBoolean());
        var secondInput = JsonSerializer.Serialize(new
        {
            pageNumber = 2,
            snapshotUtc = root.GetProperty("snapshotUtc").GetString()
        });
        var secondJson = await fixture.Tasks.ExecuteToolAsync("alice", fixture.ConversationId, fixture.ProviderId, null,
            "list_scheduled_tasks", secondInput, "list", CancellationToken.None);
        using var second = JsonDocument.Parse(secondJson);
        Assert.Equal(2, second.RootElement.GetProperty("pageNumber").GetInt32());
        Assert.Equal(3, second.RootElement.GetProperty("tasks").GetArrayLength());
        Assert.False(second.RootElement.GetProperty("hasNext").GetBoolean());
        Assert.Equal(root.GetProperty("snapshotUtc").GetString(), second.RootElement.GetProperty("snapshotUtc").GetString());
        foreach (var invalid in new[] { "{\"pageNumber\":0}", "{\"pageSize\":101}", "{\"pageSize\":\"20\"}", "{\"snapshotUtc\":\"invalid\"}" })
        {
            var invalidJson = await fixture.Tasks.ExecuteToolAsync("alice", fixture.ConversationId, fixture.ProviderId, null,
                "list_scheduled_tasks", invalid, "list", CancellationToken.None);
            using var error = JsonDocument.Parse(invalidJson);
            Assert.False(error.RootElement.GetProperty("success").GetBoolean());
        }
    }

    /// <summary>同轮相同任务仅创建一次，业务记录、调度请求和成功回执同时保存。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task CreatesOneOffAtomicallyAndDeduplicates()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        var input = """{"name":"每日检查","kind":"ai","prompt":"分析行情","runAt":"2026-10-20T09:00:00+08:00"}""";
        Assert.True(await fixture.CreateTaskAsync(input));
        Assert.True(await fixture.CreateTaskAsync(input));
        var task = await fixture.Database.AiScheduledTasks.SingleAsync();
        var ticker = await fixture.Database.Set<TimeTickerEntity>().SingleAsync();
        Assert.Equal(task.Id, ticker.Id);
        Assert.Equal(task.Id, TickerHelper.ReadTickerRequest<AiScheduledTaskRequest>(ticker.Request).TaskId);
        Assert.Equal(new DateTime(2026, 10, 20, 1, 0, 0), ticker.ExecutionTime);
        Assert.Equal(0, ticker.Retries);
        Assert.Equal(1, await fixture.Database.AiMessages.CountAsync(item => item.Role == "assistant"));
        Assert.Equal(1, fixture.Scheduler.WakeCount);
    }

    /// <summary>循环任务存为六段 TickerQ 表达式，展示及计算统一使用北京时间。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task CreatesCronUsingBeijingTime()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        Assert.True(await fixture.CreateTaskAsync("""{"name":"早报","kind":"ai","prompt":"分析行情","cron":"0 9 * * *"}"""));
        var task = await fixture.Database.AiScheduledTasks.SingleAsync();
        var cron = await fixture.Database.Set<CronTickerEntity>().SingleAsync();
        Assert.Equal("0 0 9 * * *", cron.Expression);
        Assert.Equal("Asia/Shanghai", task.TimeZoneId);
        Assert.Equal(new DateTime(2026, 10, 19, 1, 0, 0), task.NextRunUtc);
        Assert.True(cron.IsEnabled);
    }

    /// <summary>参数无效时不给数据库留下业务记录、调度记录或成功回执。</summary>
    /// <param name="schedule">无效的计划或类型字段。</param>
    /// <returns>测试执行任务。</returns>
    [Theory]
    [InlineData("\"runAt\":\"2020-01-01T09:00:00+08:00\"")]
    [InlineData("\"runAt\":\"2026-10-20T09:00:00\"")]
    [InlineData("\"runAt\":\"2026-10-20T09:00:00+08:00\",\"cron\":\"0 9 * * *\"")]
    [InlineData("\"cron\":\"* * * * * *\"")]
    [InlineData("\"cron\":\"60 9 * * *\"")]
    [InlineData("\"cron\":\"%private-config%\"")]
    [InlineData("\"cron\":\"0 9 * * *\",\"timeZoneId\":\"America/New_York\"")]
    [InlineData("\"runAt\":{}")]
    public async Task RejectsInvalidParametersWithoutPartialRecords(string schedule)
    {
        await using var fixture = await TaskFixture.CreateAsync();
        Assert.False(await fixture.CreateTaskAsync("{\"name\":\"测试\",\"kind\":\"ai\",\"prompt\":\"测试\"," + schedule + "}"));
        Assert.Empty(await fixture.Database.AiScheduledTasks.ToListAsync());
        Assert.Empty(await fixture.Database.Set<TimeTickerEntity>().ToListAsync());
        Assert.Empty(await fixture.Database.Set<CronTickerEntity>().ToListAsync());
    }

    /// <summary>非本人对话、模型、MCP 配置和任务均不可通过伪造编号访问。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task EnforcesOwnerAndCancellation()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        var input = fixture.McpInput();
        Assert.True(await fixture.CreateTaskAsync(input));
        var task = await fixture.Database.AiScheduledTasks.SingleAsync();
        Assert.Empty(await fixture.Tasks.ListAsync("bob", CancellationToken.None));
        Assert.Null(await fixture.Tasks.GetAsync("bob", task.Id, CancellationToken.None));
        Assert.False(await fixture.Tasks.CancelAsync("bob", task.Id, CancellationToken.None));
        var forbidden = await fixture.Tasks.ExecuteToolAsync("bob", fixture.ConversationId, fixture.ProviderId, null,
            "create_scheduled_task", input, fixture.SourceId.ToString(), CancellationToken.None);
        Assert.False(JsonDocument.Parse(forbidden).RootElement.GetProperty("success").GetBoolean());
        Assert.True(await fixture.Tasks.CancelAsync("alice", task.Id, CancellationToken.None));
        fixture.Database.ChangeTracker.Clear();
        task = await fixture.Database.AiScheduledTasks.SingleAsync();
        Assert.Equal("cancelled", task.Status);
        Assert.False(task.Enabled);
        Assert.Empty(await fixture.Database.Set<TimeTickerEntity>().ToListAsync());
        await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        Assert.Equal(0, fixture.Handler.McpCalls);
    }

    /// <summary>直接工具任务到点执行并写回原对话，重复同一执行编号不重复调用。</summary>
    /// <param name="toolFails">工具是否明确返回失败。</param>
    /// <returns>测试执行任务。</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecutesMcpAndDoesNotRetry(bool toolFails)
    {
        await using var fixture = await TaskFixture.CreateAsync();
        fixture.Handler.ToolFails = toolFails;
        Assert.True(await fixture.CreateTaskAsync(fixture.McpInput()));
        Assert.Equal(0, fixture.Handler.McpCalls);
        var task = await fixture.Database.AiScheduledTasks.SingleAsync();
        var executionId = Guid.NewGuid();
        await fixture.Jobs.RunAsync(task.Id, executionId, CancellationToken.None);
        await fixture.Jobs.RunAsync(task.Id, executionId, CancellationToken.None);
        fixture.Database.ChangeTracker.Clear();
        task = await fixture.Database.AiScheduledTasks.SingleAsync();
        Assert.Equal(1, fixture.Handler.McpCalls);
        Assert.False(task.Enabled);
        Assert.Equal(toolFails ? "failed" : "completed", task.Status);
        Assert.NotNull(toolFails ? task.LastError : task.LastResult);
        Assert.DoesNotContain("private-mcp-token", task.LastError ?? "");
        Assert.Contains(await fixture.Database.AiMessages.ToListAsync(), item => item.Content.Contains(task.Id.ToString())
            && item.Role == (toolFails ? "error" : "assistant"));
    }

    /// <summary>AI 任务使用创建时模型执行最长允许指令，结果持久化且不暴露二次调度工具。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task ExecutesAiWithSchedulingDisabled()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        var input = JsonSerializer.Serialize(new
        {
            name = "AI 分析", kind = "ai", prompt = new string('中', 16000), runAt = "2026-10-20T09:00:00+08:00"
        });
        Assert.True(await fixture.CreateTaskAsync(input));
        var task = await fixture.Database.AiScheduledTasks.SingleAsync();
        await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        fixture.Database.ChangeTracker.Clear();
        task = await fixture.Database.AiScheduledTasks.SingleAsync();
        Assert.Equal("completed", task.Status);
        Assert.Equal("后台分析完成", task.LastResult);
        Assert.DoesNotContain("create_scheduled_task", fixture.Handler.LastModelBody);
        Assert.Contains(await fixture.Database.AiMessages.ToListAsync(), item => item.Role == "assistant" && item.Content == "后台分析完成");
    }

    /// <summary>删除原对话后任务被取消，禁用 MCP 配置后执行失败且不发送工具调用。</summary>
    /// <param name="deleteConversation">是否删除原对话；否则禁用 MCP 服务。</param>
    /// <returns>测试执行任务。</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StopsWhenConversationOrConfigurationIsUnavailable(bool deleteConversation)
    {
        await using var fixture = await TaskFixture.CreateAsync();
        Assert.True(await fixture.CreateTaskAsync(fixture.McpInput()));
        var task = await fixture.Database.AiScheduledTasks.SingleAsync();
        if (deleteConversation)
        {
            fixture.Database.Remove(await fixture.Database.AiConversations.SingleAsync());
        }
        else
        {
            (await fixture.Database.AiConfigurations.SingleAsync(item => item.Id == fixture.McpId)).Enabled = false;
        }
        await fixture.Database.SaveChangesAsync();
        await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        fixture.Database.ChangeTracker.Clear();
        task = await fixture.Database.AiScheduledTasks.SingleAsync();
        Assert.Equal(deleteConversation ? "cancelled" : "failed", task.Status);
        Assert.False(task.Enabled);
        Assert.Equal(0, fixture.Handler.McpCalls);
    }

    /// <summary>无效 MCP 参数类型和未知工具以可修正错误返回，不安排后台调用。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task RejectsInvalidMcpConfigurationAndTool()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        Assert.False(await fixture.CreateTaskAsync(fixture.McpInput().Replace($"\"mcpConfigurationId\":{fixture.McpId}", "\"mcpConfigurationId\":\"bad\"")));
        Assert.False(await fixture.CreateTaskAsync(fixture.McpInput().Replace("demo_tool", "unknown_tool")));
        Assert.Empty(await fixture.Database.AiScheduledTasks.ToListAsync());
        Assert.Equal(0, fixture.Handler.McpCalls);
    }

    /// <summary>删除会话前同时禁用循环任务和单次任务，不影响其他用户记录。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task CancelsAllTasksWhenDeletingTheirConversation()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        Assert.True(await fixture.CreateTaskAsync(fixture.McpInput()));
        Assert.True(await fixture.CreateTaskAsync("""{"name":"循环","kind":"ai","prompt":"检查","cron":"* * * * *"}"""));
        await fixture.Tasks.CancelConversationAsync("bob", fixture.ConversationId, CancellationToken.None);
        Assert.Equal(2, await fixture.Database.AiScheduledTasks.CountAsync(item => item.Enabled));
        await fixture.Tasks.CancelConversationAsync("alice", fixture.ConversationId, CancellationToken.None);
        Assert.Equal(0, await fixture.Database.AiScheduledTasks.CountAsync(item => item.Enabled));
        Assert.Empty(await fixture.Database.Set<TimeTickerEntity>().ToListAsync());
        Assert.False((await fixture.Database.Set<CronTickerEntity>().SingleAsync()).IsEnabled);
    }

    /// <summary>服务中断后一次性任务不重试，循环任务保留后续计划，页面不会永久停在执行中。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task RecoversInterruptedRunsWithoutRepeatingSideEffects()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        Assert.True(await fixture.CreateTaskAsync(fixture.McpInput()));
        Assert.True(await fixture.CreateTaskAsync("""{"name":"循环","kind":"ai","prompt":"检查","cron":"* * * * *"}"""));
        var tasks = await fixture.Database.AiScheduledTasks.ToListAsync();
        foreach (var task in tasks)
        {
            task.Status = "running";
            task.LastRunUtc = new DateTime(2026, 10, 19, 0, 29, 0, DateTimeKind.Utc);
            task.LastExecutionId = Guid.NewGuid();
        }
        await fixture.Database.SaveChangesAsync();
        await fixture.Tasks.RecoverInterruptedAsync(CancellationToken.None);
        fixture.Database.ChangeTracker.Clear();
        tasks = await fixture.Database.AiScheduledTasks.ToListAsync();
        Assert.All(tasks, task => Assert.Equal("failed", task.Status));
        Assert.All(tasks, task => Assert.Contains("结果未知", task.LastError));
        Assert.False(tasks.Single(item => item.Schedule == null).Enabled);
        Assert.Null(tasks.Single(item => item.Schedule == null).NextRunUtc);
        Assert.True(tasks.Single(item => item.Schedule != null).Enabled);
        Assert.NotNull(tasks.Single(item => item.Schedule != null).NextRunUtc);
        Assert.Equal(0, fixture.Handler.McpCalls);
    }

    /// <summary>取消发生在外部操作已开始时不覆盖取消状态，也不会再执行下一次循环。</summary>
    /// <returns>测试执行任务。</returns>
    [Fact]
    public async Task PreservesCancellationWhenAnInFlightOperationFinishes()
    {
        await using var fixture = await TaskFixture.CreateAsync();
        Assert.True(await fixture.CreateTaskAsync(fixture.McpInput()));
        var task = await fixture.Database.AiScheduledTasks.SingleAsync();
        fixture.Handler.DuringCall = async () =>
        {
            await fixture.Tasks.CancelAsync("alice", task.Id, CancellationToken.None);
        };
        await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        fixture.Database.ChangeTracker.Clear();
        task = await fixture.Database.AiScheduledTasks.SingleAsync();
        Assert.Equal("cancelled", task.Status);
        Assert.False(task.Enabled);
        Assert.NotNull(task.LastResult);
        Assert.Null(task.NextRunUtc);
        await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        Assert.Equal(1, fixture.Handler.McpCalls);
    }

    /// <summary>隔离的 SQLite、配置和服务容器，不读取真实凭证或连接外部服务。</summary>
    private sealed class TaskFixture : IAsyncDisposable
    {
        /// <summary>测试期间保持打开的内存数据库连接。</summary>
        private readonly SqliteConnection connection;
        /// <summary>测试服务根容器。</summary>
        private readonly ServiceProvider provider;
        /// <summary>单次测试的依赖注入作用域。</summary>
        private readonly AsyncServiceScope scope;

        /// <summary>保存测试数据库和作用域生命周期。</summary>
        /// <param name="connection">已打开的内存数据库。</param>
        /// <param name="provider">根服务容器。</param>
        /// <param name="scope">测试范围。</param>
        private TaskFixture(SqliteConnection connection, ServiceProvider provider, AsyncServiceScope scope)
        {
            this.connection = connection;
            this.provider = provider;
            this.scope = scope;
        }

        /// <summary>当前测试数据库。</summary>
        public OpenOrdersDbContext Database => scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        /// <summary>真实业务任务管理器。</summary>
        public AiScheduledTaskService Tasks => scope.ServiceProvider.GetRequiredService<AiScheduledTaskService>();
        /// <summary>真实后台执行函数。</summary>
        public AiScheduledTaskJobs Jobs => scope.ServiceProvider.GetRequiredService<AiScheduledTaskJobs>();
        /// <summary>模拟调度唤醒器。</summary>
        public TestScheduler Scheduler => provider.GetRequiredService<TestScheduler>();
        /// <summary>模拟外部模型和 MCP 服务。</summary>
        public TaskHandler Handler => provider.GetRequiredService<TaskHandler>();
        /// <summary>测试用户的模型配置编号。</summary>
        public int ProviderId { get; private set; }
        /// <summary>测试用户的 MCP 配置编号。</summary>
        public int McpId { get; private set; }
        /// <summary>任务所属对话编号。</summary>
        public int ConversationId { get; private set; }
        /// <summary>创建任务的来源用户消息编号。</summary>
        public int SourceId { get; private set; }

        /// <summary>建立隔离数据库、用户配置和本地协议模拟服务。</summary>
        /// <returns>已经初始化的测试上下文。</returns>
        public static async Task<TaskFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.AddSingleton<TimeProvider>(new FixedClock());
            services.AddSingleton<TestScheduler>();
            services.AddSingleton<ITickerQHostScheduler>(item => item.GetRequiredService<TestScheduler>());
            services.AddSingleton<TaskHandler>();
            services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(item => item.GetRequiredService<TaskHandler>());
            services.AddHttpClient();
            services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
            services.AddScoped<McpClientService>();
            services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-ScheduledTask-tests"));
            services.AddScoped<AiScheduledTaskService>();
            services.AddScoped<IAiScheduledTaskToolService>(item => item.GetRequiredService<AiScheduledTaskService>());
            services.AddScoped<AiScheduledTaskJobs>();
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            var fixture = new TaskFixture(connection, provider, provider.CreateAsyncScope());
            await fixture.Database.Database.EnsureCreatedAsync();
            var model = new AiConfiguration { UserName = "alice", Kind = "provider", Name = "模型", Model = "test-model", Url = "https://fake.example/v1" };
            var mcp = new AiConfiguration { UserName = "alice", Kind = "mcp", Name = "工具", Url = "https://fake.example/mcp", Secret = "private-mcp-token" };
            var conversation = new AiConversation { UserName = "alice" };
            var source = new AiMessage { Role = "user", Content = "安排定时任务" };
            conversation.Messages.Add(source);
            fixture.Database.AddRange(model, mcp, conversation);
            await fixture.Database.SaveChangesAsync();
            fixture.ProviderId = model.Id;
            fixture.McpId = mcp.Id;
            fixture.ConversationId = conversation.Id;
            fixture.SourceId = source.Id;
            return fixture;
        }

        /// <summary>通过真实本地工具协议创建任务。</summary>
        /// <param name="input">JSON 创建参数。</param>
        /// <returns>工具返回的 success 字段。</returns>
        public async Task<bool> CreateTaskAsync(string input)
        {
            var output = await Tasks.ExecuteToolAsync("alice", ConversationId, ProviderId, null,
                "create_scheduled_task", input, SourceId.ToString(), CancellationToken.None);
            using var json = JsonDocument.Parse(output);
            return json.RootElement.GetProperty("success").GetBoolean();
        }

        /// <summary>生成使用本人 MCP 配置的一次性工具任务参数。</summary>
        /// <returns>创建参数 JSON。</returns>
        public string McpInput()
        {
            return JsonSerializer.Serialize(new
            {
                name = "工具检查", kind = "mcp", mcpConfigurationId = McpId,
                mcpTool = "demo_tool", mcpArguments = new { symbol = "XAUUSDm" }, runAt = "2026-10-20T09:00:00+08:00"
            });
        }

        /// <summary>释放测试范围、容器和内存数据库。</summary>
        /// <returns>异步释放任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    /// <summary>固定 UTC 时间，避免调度校验受运行日期影响。</summary>
    private sealed class FixedClock : TimeProvider
    {
        /// <summary>返回 2026 年 10 月 19 日北京时间 8 点 30 分。</summary>
        /// <returns>固定 UTC 时间。</returns>
        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 10, 19, 0, 30, 0, TimeSpan.Zero);
        }
    }

    /// <summary>记录持久化后调度唤醒，不启动真实后台线程。</summary>
    private sealed class TestScheduler : ITickerQHostScheduler
    {
        /// <summary>测试中调度器视为就绪。</summary>
        public bool IsRunning => true;
        /// <summary>提交后的唤醒次数。</summary>
        public int WakeCount { get; private set; }
        /// <summary>异步模拟启动。</summary>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>启动任务。</returns>
        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
        /// <summary>异步模拟停止。</summary>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>停止任务。</returns>
        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
        /// <summary>记录指定时间的唤醒请求。</summary>
        /// <param name="dateTime">可选的下一次调度时间。</param>
        public void RestartIfNeeded(DateTime? dateTime)
        {
            Restart();
        }
        /// <summary>记录业务保存后的调度重扫请求。</summary>
        public void Restart()
        {
            WakeCount++;
        }
    }

    /// <summary>模拟 MCP 初始化、发现、调用及模型回答，不连接外部服务。</summary>
    private sealed class TaskHandler : HttpMessageHandler
    {
        /// <summary>直接工具调用次数。</summary>
        public int McpCalls { get; private set; }
        /// <summary>是否让工具返回明确失败。</summary>
        public bool ToolFails { get; set; }
        /// <summary>模拟外部调用进行期间发生用户取消。</summary>
        public Func<Task>? DuringCall { get; set; }
        /// <summary>最近一次模型请求，供验证后台禁用调度工具。</summary>
        public string LastModelBody { get; private set; } = "";

        /// <summary>处理隔离的 JSON RPC 和模型请求。</summary>
        /// <param name="request">客户端生成的请求。</param>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>本地模拟协议响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (request.RequestUri!.AbsolutePath == "/mcp")
            {
                using var rpc = JsonDocument.Parse(body);
                var method = rpc.RootElement.GetProperty("method").GetString();
                var id = rpc.RootElement.TryGetProperty("id", out var value) ? value.GetInt32() : 0;
                if (method == "notifications/initialized")
                {
                    return new HttpResponseMessage(HttpStatusCode.Accepted);
                }
                if (method == "tools/call")
                {
                    McpCalls++;
                    if (DuringCall != null)
                    {
                        await DuringCall();
                    }
                }
                object result = method switch
                {
                    "initialize" => new { protocolVersion = "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "fake", version = "1" } },
                    "tools/list" => new { tools = new[] { new { name = "demo_tool", inputSchema = new { type = "object", properties = new { } } } } },
                    _ => new { content = new[] { new { type = "text", text = "工具执行完成" } }, isError = ToolFails }
                };
                return JsonResponse(new { jsonrpc = "2.0", id, result });
            }
            LastModelBody = body;
            return JsonResponse(new
            {
                id = "test", @object = "chat.completion", created = 1700000000, model = "test-model",
                choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = "后台分析完成" } } }
            });
        }

        /// <summary>创建 UTF-8 JSON 成功响应。</summary>
        /// <param name="value">需要序列化的协议对象。</param>
        /// <returns>成功 HTTP 响应。</returns>
        private static HttpResponseMessage JsonResponse(object value)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json")
            };
        }
    }
}
