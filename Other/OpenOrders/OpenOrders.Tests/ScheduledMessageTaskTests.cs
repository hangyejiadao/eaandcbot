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
using OpenOrders.Application.Services;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用真实 SQLite 和本地微信协议替身验证定时微信消息任务的创建、修改和到点投递。</summary>
public sealed class ScheduledMessageTaskTests
{
    /// <summary>配置界面创建 Cron 消息任务后，调度记录存在且到点把原文发送到绑定微信私聊。</summary>
    /// <returns>创建、调度注册和微信投递验证任务。</returns>
    [Fact]
    public async Task CreatesMessageTaskFromSettingsAndDeliversTextOnSchedule()
    {
        await using var fixture = await MessageFixture.CreateAsync();
        var task = await fixture.Tasks.CreateMessageTaskAsync(
            "alice", "每日提醒", "记得查看 XAUUSD 持仓", "0 9 * * *", CancellationToken.None);
        Assert.Equal("message", task.Kind);
        Assert.Equal("weixin", task.Delivery);
        Assert.Equal(MessageFixture.BotId, task.WeixinBotId);
        Assert.Equal(MessageFixture.PeerId, task.WeixinPeerId);
        Assert.Equal("0 9 * * *", task.Schedule);
        Assert.Equal(new DateTime(2026, 10, 19, 1, 0, 0, DateTimeKind.Utc), task.NextRunUtc);
        var ticker = await fixture.Database.Set<CronTickerEntity>().FindAsync(task.Id);
        Assert.NotNull(ticker);
        Assert.Equal("0 0 9 * * *", ticker!.Expression);

        var executed = await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        Assert.True(executed);
        Assert.Equal(1, fixture.Handler.SendCalls);
        using var send = JsonDocument.Parse(fixture.Handler.LastSendBody);
        var message = send.RootElement.GetProperty("msg");
        Assert.Equal(MessageFixture.PeerId, message.GetProperty("to_user_id").GetString());
        Assert.Equal(
            "记得查看 XAUUSD 持仓",
            message.GetProperty("item_list")[0].GetProperty("text_item").GetProperty("text").GetString());
        var saved = await fixture.Database.AiScheduledTasks.AsNoTracking().SingleAsync(item => item.Id == task.Id);
        Assert.Equal("记得查看 XAUUSD 持仓", saved.LastResult);
        Assert.Null(saved.LastError);
        Assert.Equal("scheduled", saved.Status);
        Assert.True(saved.Enabled);
    }

    /// <summary>微信会话被确认过期且用户配置了邮箱时，定时消息改发邮件，任务按成功记录并注明改发。</summary>
    /// <returns>邮件兜底投递验证任务。</returns>
    [Fact]
    public async Task MessageTaskFallsBackToEmailWhenWeixinSessionExpired()
    {
        await using var fixture = await MessageFixture.CreateAsync();
        await fixture.SeedEmailConfigurationAsync("owner@example.com");
        fixture.Handler.SendRet = -2;
        fixture.Handler.SendErrMessage = "context token expired";
        var task = await fixture.Tasks.CreateMessageTaskAsync(
            "alice", "每日提醒", "记得查看 XAUUSD 持仓", "0 9 * * *", CancellationToken.None);
        var executed = await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        Assert.True(executed);
        var sent = Assert.Single(fixture.EmailTransport.Sent);
        Assert.Equal("owner@example.com", sent.Settings.ToAddress);
        Assert.Contains("记得查看 XAUUSD 持仓", sent.Body);
        var saved = await fixture.Database.AiScheduledTasks.AsNoTracking().SingleAsync(item => item.Id == task.Id);
        Assert.Null(saved.LastError);
        Assert.Equal("scheduled", saved.Status);
        Assert.Contains("已改发邮件", saved.LastResult);
        var mapping = await fixture.Database.WeixinConversations.AsNoTracking()
            .SingleAsync(item => item.UserName == "alice");
        Assert.Equal("", mapping.ProtectedContextToken);
    }

    /// <summary>微信会话被确认过期且用户未配置邮箱时，定时消息仍按会话过期失败记录，且不发出邮件。</summary>
    /// <returns>无邮箱时保持失败的验证任务。</returns>
    [Fact]
    public async Task MessageTaskFailsWhenWeixinSessionExpiredWithoutEmail()
    {
        await using var fixture = await MessageFixture.CreateAsync();
        fixture.Handler.SendRet = -2;
        fixture.Handler.SendErrMessage = "context token expired";
        var task = await fixture.Tasks.CreateMessageTaskAsync(
            "alice", "每日提醒", "记得查看 XAUUSD 持仓", "0 9 * * *", CancellationToken.None);
        var executed = await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        Assert.True(executed);
        Assert.Empty(fixture.EmailTransport.Sent);
        var saved = await fixture.Database.AiScheduledTasks.AsNoTracking().SingleAsync(item => item.Id == task.Id);
        Assert.Equal("failed", saved.Status);
        Assert.Contains("上下文已失效", saved.LastError);
    }

    /// <summary>配置界面修改消息任务后，名称、内容和 Cron 更新，停用时移除调度，重新启用时恢复调度。</summary>
    /// <returns>消息任务修改和启停验证任务。</returns>
    [Fact]
    public async Task UpdatesMessageTaskContentCronAndEnabledState()
    {
        await using var fixture = await MessageFixture.CreateAsync();
        var task = await fixture.Tasks.CreateMessageTaskAsync(
            "alice", "旧名称", "旧内容", "0 9 * * *", CancellationToken.None);
        var disabled = await fixture.Tasks.UpdateMessageTaskAsync(
            "alice", task.Id, "新名称", "新内容", "*/30 * * * *", false, CancellationToken.None);
        Assert.NotNull(disabled);
        Assert.Equal("新名称", disabled!.Name);
        Assert.Equal("新内容", disabled.Prompt);
        Assert.Equal("*/30 * * * *", disabled.Schedule);
        Assert.False(disabled.Enabled);
        Assert.Equal("cancelled", disabled.Status);
        Assert.Null(disabled.NextRunUtc);
        Assert.Null(await fixture.Database.Set<CronTickerEntity>().FindAsync(task.Id));

        var enabled = await fixture.Tasks.UpdateMessageTaskAsync(
            "alice", task.Id, "新名称", "新内容", "*/30 * * * *", true, CancellationToken.None);
        Assert.NotNull(enabled);
        Assert.True(enabled!.Enabled);
        Assert.Equal("scheduled", enabled.Status);
        Assert.Equal(new DateTime(2026, 10, 19, 1, 0, 0, DateTimeKind.Utc), enabled.NextRunUtc);
        var ticker = await fixture.Database.Set<CronTickerEntity>().FindAsync(task.Id);
        Assert.NotNull(ticker);
        Assert.Equal("0 */30 * * * *", ticker!.Expression);

        var foreign = await fixture.Tasks.UpdateMessageTaskAsync(
            "bob", task.Id, "盗用", "盗用内容", "0 9 * * *", true, CancellationToken.None);
        Assert.Null(foreign);
    }

    /// <summary>没有可用微信绑定时，配置界面创建消息任务会被明确拒绝。</summary>
    /// <returns>缺少微信绑定时的创建校验任务。</returns>
    [Fact]
    public async Task CreateMessageTaskWithoutWeixinBindingFails()
    {
        await using var fixture = await MessageFixture.CreateAsync(seedWeixin: false);
        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Tasks.CreateMessageTaskAsync("alice", "提醒", "内容", "0 9 * * *", CancellationToken.None));
        Assert.Contains("微信绑定", exception.Message);
        Assert.Empty(await fixture.Database.AiScheduledTasks.ToListAsync());
    }

    /// <summary>AI 工具可创建 message 任务并自动投递微信；显式要求写回会话时会被拒绝。</summary>
    /// <returns>工具创建消息任务和投递方式校验任务。</returns>
    [Fact]
    public async Task ToolCreatesMessageTaskAndRejectsConversationDelivery()
    {
        await using var fixture = await MessageFixture.CreateAsync();
        var created = await fixture.Tasks.ExecuteToolAsync("alice", fixture.ConversationId, fixture.ProviderId, null,
            "create_scheduled_task",
            """{"name":"开盘提醒","kind":"message","prompt":"开盘前检查持仓","cron":"0 9 * * *"}""",
            fixture.SourceId.ToString(), CancellationToken.None);
        using (var json = JsonDocument.Parse(created))
        {
            Assert.True(json.RootElement.GetProperty("success").GetBoolean());
        }
        var task = await fixture.Database.AiScheduledTasks.AsNoTracking().SingleAsync(item => item.Kind == "message");
        Assert.Equal("weixin", task.Delivery);
        Assert.Equal("开盘前检查持仓", task.Prompt);

        var executed = await fixture.Jobs.RunAsync(task.Id, Guid.NewGuid(), CancellationToken.None);
        Assert.True(executed);
        Assert.Equal(1, fixture.Handler.SendCalls);
        using (var send = JsonDocument.Parse(fixture.Handler.LastSendBody))
        {
            Assert.Equal(
                "开盘前检查持仓",
                send.RootElement.GetProperty("msg").GetProperty("item_list")[0]
                    .GetProperty("text_item").GetProperty("text").GetString());
        }

        var rejected = await fixture.Tasks.ExecuteToolAsync("alice", fixture.ConversationId, fixture.ProviderId, null,
            "create_scheduled_task",
            """{"name":"错误投递","kind":"message","prompt":"不应创建","cron":"0 10 * * *","delivery":"conversation"}""",
            fixture.SourceId.ToString(), CancellationToken.None);
        using var rejectedJson = JsonDocument.Parse(rejected);
        Assert.False(rejectedJson.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(1, await fixture.Database.AiScheduledTasks.CountAsync(item => item.Kind == "message"));
    }

    /// <summary>按类型筛选任务列表时只返回消息任务，不混入其他类型。</summary>
    /// <returns>类型筛选验证任务。</returns>
    [Fact]
    public async Task ListsOnlyMessageTasksWhenKindFilterIsUsed()
    {
        await using var fixture = await MessageFixture.CreateAsync();
        fixture.Database.AiScheduledTasks.Add(new AiScheduledTask
        {
            Id = Guid.NewGuid(), UserName = "alice", Name = "AI 任务", Kind = "ai",
            CreatedUtc = new DateTime(2026, 10, 19, 0, 0, 0, DateTimeKind.Utc),
            DeduplicationKey = "ai-task"
        });
        await fixture.Database.SaveChangesAsync();
        await fixture.Tasks.CreateMessageTaskAsync("alice", "消息任务", "内容", "0 9 * * *", CancellationToken.None);
        var all = await fixture.Tasks.ListPageAsync("alice", 1, 20, null, CancellationToken.None);
        Assert.Equal(2, all.TotalCount);
        var messages = await fixture.Tasks.ListPageAsync(
            "alice", 1, 20, null, CancellationToken.None, kind: "message");
        Assert.Equal(1, messages.TotalCount);
        Assert.Equal("消息任务", Assert.Single(messages.Tasks).Name);
    }

    /// <summary>隔离的 SQLite、微信绑定和协议替身，不连接真实微信或模型服务。</summary>
    private sealed class MessageFixture : IAsyncDisposable
    {
        /// <summary>测试机器人标识。</summary>
        public const string BotId = "bot-1";
        /// <summary>测试扫码人私聊标识。</summary>
        public const string PeerId = "scanner@im.wechat";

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
        private MessageFixture(SqliteConnection connection, ServiceProvider provider, AsyncServiceScope scope)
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
        /// <summary>模拟微信协议服务。</summary>
        public MessageHandler Handler => provider.GetRequiredService<MessageHandler>();
        /// <summary>记录发送请求的邮件传输替身。</summary>
        public FakeEmailTransport EmailTransport => provider.GetRequiredService<FakeEmailTransport>();
        /// <summary>测试用户的模型配置编号。</summary>
        public int ProviderId { get; private set; }
        /// <summary>任务所属对话编号。</summary>
        public int ConversationId { get; private set; }
        /// <summary>创建任务的来源用户消息编号。</summary>
        public int SourceId { get; private set; }

        /// <summary>建立隔离数据库、用户配置、微信绑定和本地协议替身。</summary>
        /// <param name="seedWeixin">是否预置可用的微信绑定和私聊上下文。</param>
        /// <returns>已经初始化的测试上下文。</returns>
        public static async Task<MessageFixture> CreateAsync(bool seedWeixin = true)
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
            services.AddSingleton<MessageHandler>();
            services.AddSingleton<FakeEmailTransport>();
            services.AddScoped<IAiEmailTransport>(item => item.GetRequiredService<FakeEmailTransport>());
            services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(item => item.GetRequiredService<MessageHandler>());
            services.AddHttpClient("Weixin").ConfigurePrimaryHttpMessageHandler(item => item.GetRequiredService<MessageHandler>());
            services.AddHttpClient();
            services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
            services.AddScoped<McpClientService>();
            services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-ScheduledMessage-tests"));
            services.AddScoped<AiScheduledTaskService>();
            services.AddScoped<IAiScheduledTaskToolService>(item => item.GetRequiredService<AiScheduledTaskService>());
            services.AddScoped<WeixinProtocolClient>();
            services.AddScoped<WeixinScheduledDeliveryService>();
            services.AddScoped<AiScheduledTaskJobs>();
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            var fixture = new MessageFixture(connection, provider, provider.CreateAsyncScope());
            await fixture.Database.Database.EnsureCreatedAsync();
            var model = new AiConfiguration { UserName = "alice", Kind = "provider", Name = "模型", Model = "test-model", Url = "https://fake.example/v1" };
            var conversation = new AiConversation { UserName = "alice" };
            var source = new AiMessage { Role = "user", Content = "安排定时消息" };
            conversation.Messages.Add(source);
            fixture.Database.AddRange(model, conversation);
            if (seedWeixin)
            {
                var protection = provider.GetRequiredService<IDataProtectionProvider>();
                fixture.Database.Add(new WeixinAccount
                {
                    UserName = "alice", BotId = BotId, AllowedUserId = PeerId,
                    ProtectedToken = protection.CreateProtector("OpenOrders.WeixinTokens.v1").Protect("private-weixin-token"),
                    Enabled = true, Status = "connected"
                });
                fixture.Database.Add(new WeixinConversation
                {
                    UserName = "alice", BotId = BotId, PeerId = PeerId,
                    ProtectedContextToken = protection.CreateProtector("OpenOrders.WeixinContextTokens.v1").Protect("private-context-token")
                });
            }
            await fixture.Database.SaveChangesAsync();
            fixture.ProviderId = model.Id;
            fixture.ConversationId = conversation.Id;
            fixture.SourceId = source.Id;
            if (seedWeixin)
            {
                var mapping = await fixture.Database.WeixinConversations.SingleAsync(item => item.UserName == "alice");
                mapping.ConversationId = conversation.Id;
                await fixture.Database.SaveChangesAsync();
            }
            return fixture;
        }

        /// <summary>为测试用户保存一条已启用的邮件配置（授权码按生产用途加密，传输层由替身接管）。</summary>
        /// <param name="toAddress">配置的固定收件邮箱。</param>
        /// <returns>保存完成的任务。</returns>
        public async Task SeedEmailConfigurationAsync(string toAddress)
        {
            var protection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
            var settings = new AiEmailSettings(
                "smtp.example.com", 587, "starttls", "alice@example.com", "alice@example.com", "Alice", toAddress);
            Database.Add(new AiConfiguration
            {
                UserName = "alice",
                Kind = "email",
                Name = "兜底邮箱",
                Type = "smtp",
                Content = JsonSerializer.Serialize(settings),
                Secret = protection.CreateProtector("OpenOrders.AiSecrets.v1").Protect("smtp-auth-code"),
                Enabled = true
            });
            await Database.SaveChangesAsync();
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
        }
    }

    /// <summary>模拟微信发送接口和模型回答，不连接外部服务。</summary>
    /// <summary>记录发送请求的邮件传输替身，不连接真实 SMTP 服务器。</summary>
    private sealed class FakeEmailTransport : IAiEmailTransport
    {
        /// <summary>已发送邮件的配置、主题与正文记录。</summary>
        public List<(AiEmailSettings Settings, string Subject, string Body)> Sent { get; } = [];

        /// <summary>记录一次发送并立即成功返回。</summary>
        /// <param name="settings">本次发送使用的邮件配置。</param>
        /// <param name="password">SMTP 授权码（替身不使用）。</param>
        /// <param name="subject">邮件主题。</param>
        /// <param name="body">邮件正文。</param>
        /// <param name="messageId">邮件消息标识（替身不使用）。</param>
        /// <param name="cancellationToken">取消标记（替身不使用）。</param>
        /// <returns>立即完成的任务。</returns>
        public Task SendAsync(AiEmailSettings settings, string password, string subject, string body,
            string messageId, CancellationToken cancellationToken)
        {
            Sent.Add((settings, subject, body));
            return Task.CompletedTask;
        }
    }

    private sealed class MessageHandler : HttpMessageHandler
    {
        /// <summary>微信发送接口调用次数。</summary>
        public int SendCalls { get; private set; }
        /// <summary>最近一次微信发送请求正文。</summary>
        public string LastSendBody { get; private set; } = "";
        /// <summary>微信发送接口返回的业务错误码；0 表示成功，非 0 时模拟发送失败。</summary>
        public int SendRet { get; set; }
        /// <summary>微信发送接口返回的错误说明（用于区分上下文失效与限流）。</summary>
        public string SendErrMessage { get; set; } = "";

        /// <summary>处理隔离的微信发送和模型请求。</summary>
        /// <param name="request">客户端生成的请求。</param>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>本地模拟协议响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            if (request.RequestUri!.AbsolutePath.EndsWith("sendmessage", StringComparison.Ordinal))
            {
                SendCalls++;
                LastSendBody = body;
                if (SendRet != 0)
                {
                    return JsonResponse(new { ret = SendRet, errmsg = SendErrMessage });
                }
                return JsonResponse(new { ret = 0 });
            }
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
