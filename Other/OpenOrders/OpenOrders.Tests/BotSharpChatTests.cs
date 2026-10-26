using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Controllers;
using OpenOrders.Application.Services;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 BotSharp 注册及官方提供器验证对话集成，不连接外部模型或交易服务。</summary>
public sealed class BotSharpChatTests
{
    /// <summary>聊天参数和上游失败记录安全诊断，不把模型错误正文或密钥写入请求日志。</summary>
    /// <param name="mode">缺少模型、上游认证失败或缺少请求对象。</param>
    /// <returns>页面及真实 SQLite 请求日志验证任务。</returns>
    [Theory]
    [InlineData("missing-provider")]
    [InlineData("error")]
    [InlineData("null-input")]
    public async Task PageRecordsHandledChatErrors(string mode)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        var handler = new ModelHandler("error");
        services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddScoped<McpClientService>();
        services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-BotSharp-error-tests"));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await db.Database.EnsureCreatedAsync();
        var configuration = new AiConfiguration
        {
            UserName = "alice", Kind = "provider", Name = "测试模型",
            Url = "https://model.example/v1", Model = "test-chat", Secret = "test-api-key"
        };
        db.Add(configuration);
        await db.SaveChangesAsync();
        var context = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        context.Request.Method = "POST";
        context.Request.Path = "/AiAssistant";
        var controller = new AiAssistantController(
            db,
            scope.ServiceProvider.GetRequiredService<IHttpClientFactory>(),
            scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>(),
            NullLogger<AiAssistantController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var error = "";
        var middleware = new RequestLogMiddleware(async http =>
        {
            var input = mode == "null-input" ? null : new ChatInput(0,
                mode == "missing-provider" ? 0 : configuration.Id, null, "你好");
            var result = Assert.IsAssignableFrom<ObjectResult>(await controller.Chat(input, CancellationToken.None));
            http.Response.StatusCode = result.StatusCode ?? 200;
            using var body = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
            error = body.RootElement.GetProperty("error").GetString()!;
        }, NullLogger<RequestLogMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        var log = await db.RequestLogs.SingleAsync();
        Assert.Equal(mode == "error" ? 502 : 400, log.StatusCode);
        Assert.Equal(error, log.ExceptionMessage);
        Assert.NotNull(log.ExceptionType);
        Assert.Null(log.ExceptionStackTrace);
        Assert.DoesNotContain("test-api-key", log.ExceptionMessage);
        Assert.Equal(mode == "error" ? 1 : 0, handler.RequestCount);
        if (mode == "error")
        {
            Assert.Contains("401", error);
        }
    }

    /// <summary>验证已有地址格式可以转换为官方模型客户端的基础地址。</summary>
    /// <param name="input">现有配置地址。</param>
    /// <param name="expected">预期基础地址。</param>
    [Theory]
    [InlineData("https://model.example", "https://model.example/v1/")]
    [InlineData("https://model.example/v1/", "https://model.example/v1/")]
    [InlineData("https://model.example/custom/chat/completions", "https://model.example/custom/")]
    public void NormalizesExistingEndpoints(string input, string expected)
    {
        Assert.Equal(expected, BotSharpChatService.NormalizeEndpoint(input).AbsoluteUri);
    }

    /// <summary>验证 BotSharp 的指令渲染、模型请求、旧历史延续、工具调用及用户隔离。</summary>
    /// <param name="mode">模拟正常回复、多工具调用、服务失败或取消。</param>
    /// <returns>测试执行任务。</returns>
    [Theory]
    [InlineData("success")]
    [InlineData("tools")]
    [InlineData("error")]
    [InlineData("cancel")]
    public async Task UsesBotSharpAndPreservesExistingHistory(string mode)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        var handler = new ModelHandler(mode);
        services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddHttpClient();
        services.AddScoped<McpClientService>();
        services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-BotSharp-tests"));
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await db.Database.EnsureCreatedAsync();
        var protector = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("OpenOrders.AiSecrets.v1");
        var configuration = new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "测试模型",
            Url = "https://model.example/v1/chat/completions",
            Model = "test-chat",
            Secret = protector.Protect("test-api-key"),
            ProviderModels = [new AiProviderModel { Name = "test-chat" }, new AiProviderModel { Name = "alternate-chat" }]
        };
        var skill = new AiConfiguration { UserName = "alice", Kind = "skill", Name = "指令", Content = "请用中文回答。" };
        var conversation = new AiConversation
        {
            UserName = "alice",
            Messages = [new AiMessage { Role = "user", Content = "历史问题" }, new AiMessage { Role = "assistant", Content = "历史回答" }]
        };
        db.AddRange(configuration, skill, conversation);
        if (mode == "tools")
        {
            db.Add(new AiConfiguration { UserName = "alice", Kind = "mcp", Name = "模拟工具", Url = "https://mcp.example/mcp" });
        }
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<BotSharpChatService>();
        string selectedModel = mode == "success" ? "alternate-chat" : "test-chat";
        var result = await service.ChatAsync("alice", conversation.Id, configuration.Id, skill.Id, "现在的问题",
            CancellationToken.None, modelName: selectedModel);
        if (mode is "error" or "cancel")
        {
            Assert.Equal(mode == "error" ? 502 : 504, result.StatusCode);
            Assert.NotNull(result.Error);
            Assert.Equal("error", conversation.Messages.Last().Role);
            Assert.DoesNotContain("test-api-key", result.Error);
            Assert.Equal(1, handler.RequestCount);
            return;
        }
        Assert.Null(result.Error);
        Assert.Equal("来自 BotSharp 的测试回复", result.Reply);
        Assert.Equal(conversation.Id, result.ConversationId);
        Assert.Equal(4, await db.AiMessages.CountAsync());
        Assert.Equal("/v1/chat/completions", handler.Path);
        using var request = JsonDocument.Parse(handler.LastBody);
        var messages = request.RootElement.GetProperty("messages");
        Assert.Contains(messages.EnumerateArray(), item => item.GetProperty("content").ToString().Contains("请用中文回答。"));
        Assert.Contains(messages.EnumerateArray(), item => item.GetProperty("content").ToString().Contains("历史问题"));
        Assert.Contains(messages.EnumerateArray(), item => item.GetProperty("content").ToString().Contains("现在的问题"));
        if (mode == "success")
        {
            Assert.Equal("alternate-chat", request.RootElement.GetProperty("model").GetString());
            int callsBeforeInvalidModel = handler.RequestCount;
            var unavailable = await service.ChatAsync("alice", conversation.Id, configuration.Id, null, "无效模型",
                CancellationToken.None, modelName: "missing-model");
            Assert.Equal(400, unavailable.StatusCode);
            Assert.Equal(callsBeforeInvalidModel, handler.RequestCount);
        }
        var forbidden = await service.ChatAsync("bob", conversation.Id, configuration.Id, null, "越权", CancellationToken.None);
        Assert.Equal(400, forbidden.StatusCode);
        Assert.Equal(mode == "tools" ? 2 : 1, handler.RequestCount);
        if (mode == "tools")
        {
            Assert.Equal(new[] { "demo_tool", "demo_tool" }, handler.CalledTools);
            var outputs = messages.EnumerateArray().Where(item => item.GetProperty("role").GetString() == "tool").ToList();
            Assert.Equal(2, outputs.Count);
            Assert.Equal("call-one", outputs[0].GetProperty("tool_call_id").GetString());
            Assert.Equal("call-two", outputs[1].GetProperty("tool_call_id").GetString());
        }
    }

    /// <summary>验证流式文字和进度事件，并确保模型因长度停止时保留已生成内容而不是整轮失败。</summary>
    /// <param name="mode">正常停止或达到输出长度上限的流式响应。</param>
    /// <param name="expectedReply">正常完整文本或长度截断前的部分文本。</param>
    /// <param name="truncated">模型是否以 Length 结束。</param>
    /// <returns>WebSocket 事件底层所需的文字增量和进度验证任务。</returns>
    [Theory]
    [InlineData("stream", "流式回复", false)]
    [InlineData("stream-length", "部分内容", true)]
    public async Task StreamsModelTextAndProgressEvents(string mode, string expectedReply, bool truncated)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        var handler = new ModelHandler(mode);
        services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddHttpClient();
        services.AddScoped<McpClientService>();
        services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-BotSharp-stream-tests"));
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await db.Database.EnsureCreatedAsync();
        var configuration = new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "流式模型",
            Url = "https://model.example/v1",
            Model = "test-chat",
            Secret = "test-api-key"
        };
        db.Add(configuration);
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<BotSharpChatService>();
        var deltas = new List<string>();
        var progress = new List<BotSharpChatProgress>();
        BotSharpChatResult result = await service.ChatAsync(
            "alice",
            0,
            configuration.Id,
            null,
            "请流式回答",
            CancellationToken.None,
            onDelta: (text, _) =>
            {
                deltas.Add(text);
                return ValueTask.CompletedTask;
            },
            onProgress: (item, _) =>
            {
                progress.Add(item);
                return ValueTask.CompletedTask;
            });
        Assert.Equal(200, result.StatusCode);
        Assert.StartsWith(expectedReply, result.Reply);
        Assert.Equal(truncated, result.Reply!.Contains("输出长度上限", StringComparison.Ordinal));
        Assert.Equal(truncated ? new[] { "部分", "内容" } : new[] { "流式", "回复" }, deltas);
        using (JsonDocument request = JsonDocument.Parse(handler.LastBody))
        {
            Assert.Equal(8192, request.RootElement.GetProperty("max_completion_tokens").GetInt32());
        }
        Assert.Contains(progress, item => item.Id == "history" && item.Status == "completed");
        Assert.Contains(progress, item => item.Id == "model-0" && item.Status == "completed");
        Assert.Contains(progress, item => item.Id == "save" && item.Status == "completed");
    }

    /// <param name="mode">创建任务、创建后模型失败、后台正常回复或后台伪造任务调用。</param>
    /// <returns>对话工具隔离及持久化验证任务。</returns>
    [Theory]
    [InlineData("scheduling")]
    [InlineData("scheduling-error")]
    [InlineData("background")]
    [InlineData("background-forged")]
    public async Task UsesScheduledToolsWithPersistentConversationContext(string mode)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        var handler = new ModelHandler(mode);
        services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddHttpClient();
        services.AddScoped<McpClientService>();
        services.AddScoped<IAiScheduledTaskToolService, ScheduledToolFake>();
        services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-BotSharp-scheduling-tests"));
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await db.Database.EnsureCreatedAsync();
        var configuration = new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "测试模型",
            Url = "https://model.example/v1",
            Model = "test-chat"
        };
        var skill = new AiConfiguration { UserName = "alice", Kind = "skill", Name = "测试指令", Content = "请用中文回答。" };
        db.AddRange(configuration, skill);
        await db.SaveChangesAsync();
        var background = mode.StartsWith("background", StringComparison.Ordinal);
        var service = scope.ServiceProvider.GetRequiredService<BotSharpChatService>();
        var result = await service.ChatAsync("alice", 0, configuration.Id, skill.Id, "明天早上分析黄金行情", CancellationToken.None, !background);
        Assert.True(result.ConversationId > 0);
        var fake = Assert.IsType<ScheduledToolFake>(scope.ServiceProvider.GetRequiredService<IAiScheduledTaskToolService>());
        var saved = await db.AiMessages.OrderBy(item => item.Id).ToListAsync();
        Assert.Single(saved, item => item.Role == "user");
        using var request = JsonDocument.Parse(handler.LastBody);
        var messages = request.RootElement.GetProperty("messages");
        Assert.Single(messages.EnumerateArray(), item => item.GetProperty("role").GetString() == "user");
        if (background)
        {
            Assert.Empty(fake.Calls);
            Assert.Equal(mode == "background" ? 200 : 502, result.StatusCode);
            if (request.RootElement.TryGetProperty("tools", out var declaredTools))
            {
                Assert.DoesNotContain(declaredTools.EnumerateArray(), item =>
                    item.GetProperty("function").GetProperty("name").GetString()!.Contains("scheduled_task", StringComparison.Ordinal));
            }
            return;
        }
        Assert.Equal(mode == "scheduling-error" ? 502 : 200, result.StatusCode);
        Assert.Equal(2, fake.Calls.Count);
        Assert.All(fake.Calls, call =>
        {
            Assert.Equal("alice", call.Owner);
            Assert.Equal(result.ConversationId, call.ConversationId);
            Assert.Equal(configuration.Id, call.ProviderId);
            Assert.Equal(skill.Id, call.SkillId);
            Assert.Equal(saved.Single(item => item.Role == "user").Id.ToString(System.Globalization.CultureInfo.InvariantCulture), call.RequestKey);
        });
        Assert.Single(saved, item => item.Content == "定时任务已创建，任务编号：fake-task");
        Assert.Equal(mode == "scheduling-error" ? "error" : "assistant", saved.Last().Role);
        Assert.Contains(messages.EnumerateArray(), item => item.GetProperty("content").ToString().Contains("北京时间"));
        Assert.Contains(request.RootElement.GetProperty("tools").EnumerateArray(), item =>
            item.GetProperty("function").GetProperty("name").GetString() == "cancel_scheduled_task");
    }

    /// <summary>历史中错误的调度能力说明不会移除本轮工具，无 MCP 配置时仍可创建真实的每五分钟任务。</summary>
    /// <returns>真实任务持久化、工具回执及调度唤醒验证任务。</returns>
    [Fact]
    public async Task CreatesFiveMinuteTaskWithoutMcpDespiteStaleHistory()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        var handler = new ModelHandler("five-minute");
        services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddScoped<McpClientService>();
        services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-five-minute-tests"));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ChatTestScheduler>();
        services.AddSingleton<ITickerQHostScheduler>(provider => provider.GetRequiredService<ChatTestScheduler>());
        services.AddScoped<AiScheduledTaskService>();
        services.AddScoped<IAiScheduledTaskToolService>(provider => provider.GetRequiredService<AiScheduledTaskService>());
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await database.Database.EnsureCreatedAsync();
        var configuration = new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "测试模型",
            Url = "https://model.example/v1",
            Model = "test-chat"
        };
        var conversation = new AiConversation
        {
            UserName = "alice",
            Messages = [new AiMessage { Role = "assistant", Content = "当前没有任务调度器，无法创建后台任务。" }]
        };
        database.AddRange(configuration, conversation);
        await database.SaveChangesAsync();
        var chat = scope.ServiceProvider.GetRequiredService<BotSharpChatService>();
        var result = await chat.ChatAsync("alice", conversation.Id, configuration.Id, null,
            "每五分钟分析 XAUUSDm，仅分析，绝不自动下单。", CancellationToken.None);
        Assert.Equal(200, result.StatusCode);
        var task = await database.AiScheduledTasks.SingleAsync();
        var ticker = await database.Set<CronTickerEntity>().SingleAsync();
        Assert.Equal("*/5 * * * *", task.Schedule);
        Assert.Equal("0 */5 * * * *", ticker.Expression);
        Assert.Equal(task.Id, ticker.Id);
        Assert.Equal(conversation.Id, task.ConversationId);
        Assert.Equal("alice", task.UserName);
        Assert.Contains("XAUUSDm", task.Prompt);
        Assert.Contains("绝不自动下单", task.Prompt);
        Assert.True(task.Enabled);
        Assert.Equal(1, provider.GetRequiredService<ChatTestScheduler>().WakeCount);
        using var request = JsonDocument.Parse(handler.LastBody);
        var messages = request.RootElement.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Contains(messages, item => item.GetProperty("role").GetString() == "system"
            && item.GetProperty("content").ToString().Contains("不要根据历史对话中没有调度器的说法拒绝调用"));
        var receipts = messages.Where(item => item.GetProperty("role").GetString() == "tool").ToArray();
        Assert.Equal(2, receipts.Length);
        foreach (var receipt in receipts)
        {
            using var output = JsonDocument.Parse(receipt.GetProperty("content").GetString()!);
            Assert.True(output.RootElement.GetProperty("success").GetBoolean());
            Assert.Equal(task.Id, output.RootElement.GetProperty("task").GetProperty("taskId").GetGuid());
        }
    }

    /// <summary>仅记录创建任务后的唤醒，不启动后台线程或连接外部服务。</summary>
    private sealed class ChatTestScheduler : ITickerQHostScheduler
    {
        /// <summary>测试期间调度器视为可接收唤醒。</summary>
        public bool IsRunning => true;

        /// <summary>已经持久化的创建请求触发的唤醒次数。</summary>
        public int WakeCount { get; private set; }

        /// <summary>完成模拟启动，不产生后台任务。</summary>
        /// <param name="cancellationToken">启动取消标记。</param>
        /// <returns>已经完成的启动任务。</returns>
        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        /// <summary>完成模拟停止，不产生外部操作。</summary>
        /// <param name="cancellationToken">停止取消标记。</param>
        /// <returns>已经完成的停止任务。</returns>
        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        /// <summary>记录带可选时间的调度唤醒。</summary>
        /// <param name="dateTime">调用方提供的可选调度时间。</param>
        public void RestartIfNeeded(DateTime? dateTime)
        {
            Restart();
        }

        /// <summary>累计创建成功后的唤醒次数。</summary>
        public void Restart()
        {
            WakeCount++;
        }
    }

    /// <summary>模拟只管理定时任务的服务，并要求来源会话及消息已持久化后才接受调用。</summary>
    /// <param name="database">与对话共享的测试数据库作用域。</param>
    private sealed class ScheduledToolFake(OpenOrdersDbContext database) : IAiScheduledTaskToolService
    {
        /// <summary>同轮重复调用的稳定结果，模拟真实服务的幂等处理。</summary>
        private readonly Dictionary<string, string> results = [];

        /// <summary>记录模型不能修改的服务端上下文。</summary>
        public List<ScheduledCall> Calls { get; } = [];

        /// <summary>返回真实参数协议以验证 BotSharp 对本地工具的转换。</summary>
        /// <returns>本轮独享的后台任务工具定义。</returns>
        public IReadOnlyList<BotSharp.Abstraction.Functions.Models.FunctionDef> GetToolDefinitions()
        {
            return AiScheduledTaskToolDefinitions.Create();
        }

        /// <summary>验证前置保存、保留成功回执，并对同轮重复创建返回同一结果。</summary>
        /// <param name="owner">由对话服务传入的已认证用户。</param>
        /// <param name="conversationId">已持久化的来源会话编号。</param>
        /// <param name="providerId">当前模型配置编号。</param>
        /// <param name="skillId">当前指令配置编号。</param>
        /// <param name="name">请求的本地工具名称。</param>
        /// <param name="arguments">工具 JSON 参数。</param>
        /// <param name="requestKey">当前已持久化消息的标识。</param>
        /// <param name="cancellationToken">当前对话取消标记。</param>
        /// <returns>固定的模拟任务创建结果。</returns>
        public async Task<string> ExecuteToolAsync(
            string owner,
            int conversationId,
            int providerId,
            int? skillId,
            string name,
            string arguments,
            string requestKey,
            CancellationToken cancellationToken)
        {
            Assert.Equal("create_scheduled_task", name);
            Assert.True(await database.AiConversations.AnyAsync(item => item.Id == conversationId && item.UserName == owner, cancellationToken));
            Assert.True(await database.AiMessages.AnyAsync(item => item.AiConversationId == conversationId
                && item.Id.ToString() == requestKey && item.Role == "user", cancellationToken));
            Calls.Add(new ScheduledCall(owner, conversationId, providerId, skillId, requestKey));
            var key = requestKey + arguments;
            if (results.TryGetValue(key, out var existing))
            {
                return existing;
            }
            database.AiMessages.Add(new AiMessage
            {
                AiConversationId = conversationId,
                Role = "assistant",
                Content = "定时任务已创建，任务编号：fake-task"
            });
            await database.SaveChangesAsync(cancellationToken);
            const string result = "{\"success\":true,\"taskId\":\"fake-task\"}";
            results.Add(key, result);
            return result;
        }
    }

    /// <summary>保存一次定时任务调用中由服务端绑定的上下文。</summary>
    /// <param name="Owner">已认证用户。</param>
    /// <param name="ConversationId">来源会话编号。</param>
    /// <param name="ProviderId">当前模型配置编号。</param>
    /// <param name="SkillId">可选指令配置编号。</param>
    /// <param name="RequestKey">来源用户消息标识。</param>
    private sealed record ScheduledCall(string Owner, int ConversationId, int ProviderId, int? SkillId, string RequestKey);

    /// <summary>返回模型及定时任务工具协议响应，并捕获经过 BotSharp 转换的请求。</summary>
    /// <param name="mode">测试响应模式。</param>
    private sealed class ModelHandler(string mode) : HttpMessageHandler
    {
        /// <summary>最后一次模型请求的序列化内容，仅在内存中用于测试。</summary>
        public string LastBody { get; private set; } = "";
        /// <summary>最后一次模型请求的路径。</summary>
        public string? Path { get; private set; }
        /// <summary>模型请求次数。</summary>
        public int RequestCount { get; private set; }
        /// <summary>真实发送到模拟 MCP 服务的工具名称。</summary>
        public List<string> CalledTools { get; } = [];

        /// <summary>模拟官方客户端的回复及周期任务调用，不产生外部调用。</summary>
        /// <param name="request">官方客户端生成的请求。</param>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>模拟模型响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (request.RequestUri!.Host == "mcp.example")
            {
                using var rpc = JsonDocument.Parse(LastBody);
                var method = rpc.RootElement.GetProperty("method").GetString();
                var id = rpc.RootElement.TryGetProperty("id", out var rpcId) ? rpcId.GetInt32() : 0;
                if (method == "notifications/initialized")
                {
                    return new HttpResponseMessage(HttpStatusCode.Accepted);
                }
                if (method == "tools/call")
                {
                    CalledTools.Add(rpc.RootElement.GetProperty("params").GetProperty("name").GetString()!);
                }
                object rpcResult = method switch
                {
                    "initialize" => new { protocolVersion = "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "fake", version = "1" } },
                    "tools/list" => new { tools = new[] { new { name = "demo_tool", description = "模拟只读工具", inputSchema = new { type = "object", properties = new { } } } } },
                    _ => new { content = new[] { new { type = "text", text = "工具结果" } }, isError = false }
                };
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result = rpcResult }), Encoding.UTF8, "application/json")
                };
            }
            Path = request.RequestUri!.AbsolutePath;
            RequestCount++;
            if (mode is "stream" or "stream-length")
            {
                string first = mode == "stream" ? "流式" : "部分";
                string second = mode == "stream" ? "回复" : "内容";
                string finishReason = mode == "stream" ? "stop" : "length";
                string firstChunk = JsonSerializer.Serialize(new
                {
                    id = "stream-1", @object = "chat.completion.chunk", created = 1700000000, model = "test-chat",
                    choices = new[] { new { index = 0, delta = new { role = "assistant", content = first }, finish_reason = (string?)null } }
                });
                string secondChunk = JsonSerializer.Serialize(new
                {
                    id = "stream-1", @object = "chat.completion.chunk", created = 1700000000, model = "test-chat",
                    choices = new[] { new { index = 0, delta = new { content = second }, finish_reason = (string?)null } }
                });
                string finalChunk = JsonSerializer.Serialize(new
                {
                    id = "stream-1", @object = "chat.completion.chunk", created = 1700000000, model = "test-chat",
                    choices = new[] { new { index = 0, delta = new { }, finish_reason = finishReason } }
                });
                string sse = $"data: {firstChunk}\n\ndata: {secondChunk}\n\ndata: {finalChunk}\n\ndata: [DONE]\n\n";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(sse, Encoding.UTF8, "text/event-stream")
                };
            }            if (mode == "error" || (mode == "scheduling-error" && RequestCount > 1))
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    Content = new StringContent("{\"error\":{\"message\":\"credential test-api-key rejected\",\"type\":\"authentication_error\"}}", Encoding.UTF8, "application/json")
                };
            }
            if (mode == "cancel")
            {
                throw new OperationCanceledException(cancellationToken);
            }
            if ((mode is "tools" or "scheduling" or "scheduling-error" or "background-forged" or "five-minute") && RequestCount == 1)
            {
                using var modelRequest = JsonDocument.Parse(LastBody);
                var toolName = mode == "tools"
                    ? modelRequest.RootElement.GetProperty("tools").EnumerateArray()
                        .Select(item => item.GetProperty("function").GetProperty("name").GetString())
                        .First(name => name!.StartsWith("mcp_", StringComparison.Ordinal))
                    : "create_scheduled_task";
                var arguments = mode == "tools" ? "{}" : "{\"name\":\"分析黄金\",\"kind\":\"ai\",\"prompt\":\"分析黄金行情\",\"cron\":\"0 9 * * *\"}";
                if (mode == "five-minute")
                {
                    arguments = """{"name":"黄金五分钟分析","kind":"ai","prompt":"分析 XAUUSDm，仅分析，绝不自动下单。","cron":"*/5 * * * *"}""";
                }
                var toolReply = new
                {
                    id = "test-tools", @object = "chat.completion", created = 1700000000, model = "test-chat",
                    choices = new[]
                    {
                        new
                        {
                            index = 0, finish_reason = "tool_calls",
                            message = new
                            {
                                role = "assistant", content = (string?)null,
                                tool_calls = new[]
                                {
                                    new { id = "call-one", type = "function", function = new { name = toolName, arguments } },
                                    new { id = "call-two", type = "function", function = new { name = toolName, arguments } }
                                }
                            }
                        }
                    }
                };
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(toolReply), Encoding.UTF8, "application/json")
                };
            }
            var body = JsonSerializer.Serialize(new
            {
                id = "test-reply",
                @object = "chat.completion",
                created = 1700000000,
                model = "test-chat",
                choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = "来自 BotSharp 的测试回复" } } },
                usage = new { prompt_tokens = 5, completion_tokens = 5, total_tokens = 10 }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }
}
