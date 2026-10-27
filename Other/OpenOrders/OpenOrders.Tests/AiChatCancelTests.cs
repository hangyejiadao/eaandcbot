using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Controllers;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证网站对话的用户主动取消：注册表按归属隔离、运行中取消以取消记录收尾、取消接口不影响他人。</summary>
public sealed class AiChatCancelTests
{
    /// <summary>按运行标识取消阻塞中的一轮，返回取消标志且会话只留助手侧取消记录，结束后登记自动注销。</summary>
    /// <returns>取消链路验证任务。</returns>
    [Fact]
    public async Task CancelByRunIdEndsRunAsCancelled()
    {
        await using var fixture = await CancelFixture.CreateAsync();
        var run = fixture.Service.ChatAsync(
            "alice", fixture.ConversationId, fixture.ProviderId, null, "长任务",
            CancellationToken.None, runId: "run-cancel-1");
        await fixture.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.False(run.IsCompleted);
        Assert.True(fixture.Registry.Cancel("alice", 0, "run-cancel-1"));
        var result = await run.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(result.Cancelled);
        Assert.Equal(200, result.StatusCode);
        Assert.Null(result.Error);
        Assert.Null(result.Reply);
        Assert.Equal(fixture.ConversationId, result.ConversationId);
        var last = fixture.Conversation.Messages.Last();
        Assert.Equal("assistant", last.Role);
        Assert.Equal("已取消生成。", last.Content);
        Assert.DoesNotContain(fixture.Conversation.Messages, item => item.Role == "error");
        Assert.False(fixture.Registry.Cancel("alice", fixture.ConversationId, "run-cancel-1"));
    }

    /// <summary>按会话编号取消没有运行标识的一轮，同样以取消记录收尾。</summary>
    /// <returns>取消链路验证任务。</returns>
    [Fact]
    public async Task CancelByConversationIdEndsRunAsCancelled()
    {
        await using var fixture = await CancelFixture.CreateAsync();
        var run = fixture.Service.ChatAsync(
            "alice", fixture.ConversationId, fixture.ProviderId, null, "长任务", CancellationToken.None);
        await fixture.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(fixture.Registry.Cancel("alice", fixture.ConversationId, null));
        var result = await run.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(result.Cancelled);
        Assert.Equal("已取消生成。", fixture.Conversation.Messages.Last().Content);
    }

    /// <summary>他人按相同运行标识或会话编号取消不生效，本人随后取消仍可正常收尾。</summary>
    /// <returns>归属隔离验证任务。</returns>
    [Fact]
    public async Task CancelByAnotherUserHasNoEffect()
    {
        await using var fixture = await CancelFixture.CreateAsync();
        var run = fixture.Service.ChatAsync(
            "alice", fixture.ConversationId, fixture.ProviderId, null, "长任务",
            CancellationToken.None, runId: "run-cancel-3");
        await fixture.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.False(fixture.Registry.Cancel("bob", fixture.ConversationId, "run-cancel-3"));
        Assert.False(run.IsCompleted);
        Assert.True(fixture.Registry.Cancel("alice", fixture.ConversationId, "run-cancel-3"));
        var result = await run.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(result.Cancelled);
    }

    /// <summary>取消接口只触发本人的在途轮次；无在途轮次或目标属于他人时返回未取消且不抛错。</summary>
    /// <returns>取消接口验证任务。</returns>
    [Fact]
    public async Task CancelEndpointScopesToOwner()
    {
        await using var fixture = await CancelFixture.CreateAsync();
        var own = fixture.Registry.BeginRun("alice", "endpoint-run");
        var alice = fixture.CreateController("alice");
        var ownResult = Assert.IsAssignableFrom<ObjectResult>(alice.CancelChat(new ChatCancelInput(0, "endpoint-run")));
        Assert.Equal(200, ownResult.StatusCode);
        Assert.True(ReadCancelled(ownResult));
        Assert.True(own.IsCancellationRequested);
        fixture.Registry.EndRun("alice", 0, "endpoint-run", own);
        own.Dispose();

        var other = fixture.Registry.BeginRun("alice", "endpoint-run-2");
        var bob = fixture.CreateController("bob");
        var otherResult = Assert.IsAssignableFrom<ObjectResult>(bob.CancelChat(new ChatCancelInput(0, "endpoint-run-2")));
        Assert.False(ReadCancelled(otherResult));
        Assert.False(other.IsCancellationRequested);

        var idleResult = Assert.IsAssignableFrom<ObjectResult>(alice.CancelChat(new ChatCancelInput(0, "missing-run")));
        Assert.Equal(200, idleResult.StatusCode);
        Assert.False(ReadCancelled(idleResult));
        fixture.Registry.EndRun("alice", 0, "endpoint-run-2", other);
        other.Dispose();
    }

    /// <summary>读取取消接口结果中的 cancelled 标志。</summary>
    /// <param name="result">取消接口返回的对象结果。</param>
    /// <returns>是否触发了取消。</returns>
    private static bool ReadCancelled(ObjectResult result)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        return document.RootElement.GetProperty("cancelled").GetBoolean();
    }

    /// <summary>进入即通知并阻塞到令牌取消的模型处理器替身。</summary>
    private sealed class BlockingHandler : HttpMessageHandler
    {
        /// <summary>处理器被调用后完成的信号，测试据此确认轮次已登记并阻塞在模型调用中。</summary>
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>记录已进入后无限等待，直到对话令牌取消。</summary>
        /// <param name="request">官方客户端生成的请求。</param>
        /// <param name="cancellationToken">对话取消标记。</param>
        /// <returns>不会正常完成的模型响应任务。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    /// <summary>取消测试的共享环境：内存 SQLite、真实 BotSharp 注册与阻塞模型处理器。</summary>
    private sealed class CancelFixture : IAsyncDisposable
    {
        /// <summary>根服务提供程序，作用域结束时统一释放。</summary>
        public required ServiceProvider Provider { get; init; }

        /// <summary>与服务同作用域的数据库上下文。</summary>
        public required OpenOrdersDbContext Db { get; init; }

        /// <summary>待测对话服务。</summary>
        public required BotSharpChatService Service { get; init; }

        /// <summary>与对话服务共享同一单例的取消注册表。</summary>
        public required AiChatRunRegistry Registry { get; init; }

        /// <summary>阻塞模型处理器。</summary>
        public required BlockingHandler Handler { get; init; }

        /// <summary>已保存的会话编号。</summary>
        public required int ConversationId { get; init; }

        /// <summary>已保存的模型配置编号。</summary>
        public required int ProviderId { get; init; }

        /// <summary>已保存的会话实体，用于断言落盘消息。</summary>
        public required AiConversation Conversation { get; init; }

        /// <summary>当前作用域，释放夹具时一并释放。</summary>
        public required AsyncServiceScope Scope { get; init; }

        /// <summary>内存数据库连接，释放夹具时一并关闭。</summary>
        public required SqliteConnection Connection { get; init; }

        /// <summary>构建带阻塞模型的完整对话环境，并保存一个属于 alice 的会话与模型配置。</summary>
        /// <returns>就绪的测试夹具。</returns>
        public static async Task<CancelFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
            var handler = new BlockingHandler();
            services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => handler);
            services.AddHttpClient();
            services.AddScoped<McpClientService>();
            services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-BotSharp-cancel-tests"));
            var provider = services.BuildServiceProvider(
                new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            var scope = provider.CreateAsyncScope();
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
                ProviderModels = [new AiProviderModel { Name = "test-chat" }]
            };
            var conversation = new AiConversation { UserName = "alice" };
            db.AddRange(configuration, conversation);
            await db.SaveChangesAsync();
            return new CancelFixture
            {
                Provider = provider,
                Db = db,
                Service = scope.ServiceProvider.GetRequiredService<BotSharpChatService>(),
                Registry = provider.GetRequiredService<AiChatRunRegistry>(),
                Handler = handler,
                ConversationId = conversation.Id,
                ProviderId = configuration.Id,
                Conversation = conversation,
                Scope = scope,
                Connection = connection
            };
        }

        /// <summary>以指定登录名创建只带请求上下文的控制器，取消接口从请求服务回退解析注册表。</summary>
        /// <param name="userName">模拟登录名。</param>
        /// <returns>已设置请求上下文的控制器。</returns>
        public AiAssistantController CreateController(string userName)
        {
            var context = new DefaultHttpContext
            {
                RequestServices = Scope.ServiceProvider,
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, userName)], "test"))
            };
            return new AiAssistantController(
                Db,
                Scope.ServiceProvider.GetRequiredService<IHttpClientFactory>(),
                Scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>(),
                NullLogger<AiAssistantController>.Instance)
            {
                ControllerContext = new ControllerContext { HttpContext = context }
            };
        }

        /// <summary>释放作用域与根服务提供程序。</summary>
        /// <returns>释放任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await Scope.DisposeAsync();
            await Provider.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }
}
