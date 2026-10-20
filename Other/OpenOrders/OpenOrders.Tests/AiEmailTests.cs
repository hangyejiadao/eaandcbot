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
using MimeKit;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Api.Controllers;
using OpenOrders.Infrastructure.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用真实 SQLite、BotSharp 和替代 SMTP 验证邮件配置及发送权限，不向外部邮箱发信。</summary>
public sealed class AiEmailTests
{
    /// <summary>测试使用的完整加密 SMTP 参数；发件人与收件人不同以验证固定收件策略。</summary>
    private static AiEmailSettings Settings => new("smtp.qq.com", 465, "ssl", "sender@qq.com",
        "sender@qq.com", "中文日报助手", "953917332@qq.com");

    /// <summary>验证授权码加密、浏览器不回显、AI 仅看到本人启用配置且配置类型不能被转换。</summary>
    /// <returns>配置及权限验证任务。</returns>
    [Fact]
    public async Task ProtectsPasswordAndDoesNotExposeItToBrowserOrModel()
    {
        await using var fixture = await Fixture.CreateAsync();
        var configuration = await fixture.Database.AiConfigurations.SingleAsync(item => item.Kind == "email");
        Assert.NotEqual("private-smtp-password", configuration.Secret);
        Assert.DoesNotContain("private-smtp-password", configuration.Content);
        Assert.Equal("private-smtp-password", fixture.Protection.CreateProtector("OpenOrders.AiSecrets.v1")
            .Unprotect(configuration.Secret));
        await fixture.Email.SaveAsync("bob", new(0, "其他用户的邮箱", Settings, "other-secret", false, true), CancellationToken.None);
        var summary = await fixture.Email.ExecuteToolAsync("alice", 0, "test", "list_email_configurations", "{}", CancellationToken.None);
        using var summaryJson = JsonDocument.Parse(summary);
        Assert.Single(summaryJson.RootElement.GetProperty("configurations").EnumerateArray());
        Assert.DoesNotContain("private-smtp-password", summary);
        Assert.DoesNotContain(configuration.Secret, summary);
        var controller = new AiAssistantController(fixture.Database,
            fixture.Scope.ServiceProvider.GetRequiredService<IHttpClientFactory>(), fixture.Protection,
            NullLogger<AiAssistantController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = fixture.Scope.ServiceProvider,
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
                }
            }
        };
        var state = Assert.IsType<OkObjectResult>(await controller.GetState(CancellationToken.None));
        var browserJson = JsonSerializer.Serialize(state.Value);
        Assert.DoesNotContain("private-smtp-password", browserJson);
        Assert.DoesNotContain(configuration.Secret, browserJson);
        Assert.IsType<NotFoundResult>(await controller.SaveConfiguration(new(configuration.Id, "provider", "http", "绕过测试",
            "https://model.example", "test-model", "", null, false, true), CancellationToken.None));
        var oldSecret = configuration.Secret;
        await fixture.Email.SaveAsync("alice", new(configuration.Id, "更新名称", Settings, "", false, true), CancellationToken.None);
        Assert.Equal(oldSecret, configuration.Secret);
    }

    /// <summary>同轮重复工具调用返回相同回执，实际邮件只发一次且中文正文不变。</summary>
    /// <returns>投递及去重验证任务。</returns>
    [Fact]
    public async Task SendsOnceAndKeepsAnAuditableReceipt()
    {
        await using var fixture = await Fixture.CreateAsync();
        var first = await fixture.Email.SendAsync("alice", fixture.EmailId, "交易日报：黄金与比特币",
            "第一段中文。\n第二段：保留换行。", "source-message-1", 0, CancellationToken.None);
        var second = await fixture.Email.SendAsync("alice", fixture.EmailId, "交易日报：黄金与比特币",
            "第一段中文。\n第二段：保留换行。", "source-message-1", 0, CancellationToken.None);
        Assert.True(first.Success);
        Assert.Equal(first, second);
        Assert.Equal(1, fixture.Transport.Calls);
        Assert.Equal(Settings.ToAddress, fixture.Transport.Recipient);
        Assert.Equal("第一段中文。\n第二段：保留换行。", fixture.Transport.Body);
        Assert.Equal("sent", (await fixture.Database.AiEmailDeliveries.SingleAsync()).Status);
    }

    /// <summary>错误及取消不会虚报成功，也不会重试同一邮件或泄露异常中的密码。</summary>
    /// <param name="cancel">模拟取消，其他情况模拟网络失败。</param>
    /// <returns>失败回执验证任务。</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DoesNotRetryOrLeakSecretsWhenSubmissionIsUnconfirmed(bool cancel)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Transport.Failure = cancel ? new OperationCanceledException() : new IOException("private-smtp-password");
        var result = await fixture.Email.SendAsync("alice", fixture.EmailId, "邮件测试", "正文", "failed-message", 0, CancellationToken.None);
        Assert.False(result.Success);
        Assert.DoesNotContain("private-smtp-password", result.Message);
        Assert.Contains("未获确认", result.Message);
        Assert.Equal(result, await fixture.Email.SendAsync("alice", fixture.EmailId, "邮件测试", "正文",
            "failed-message", 0, CancellationToken.None));
        Assert.Equal(1, fixture.Transport.Calls);
    }

    /// <summary>跨用户、停用、无效参数或头部注入不会触发 SMTP。</summary>
    /// <returns>权限及边界验证任务。</returns>
    [Fact]
    public async Task RejectsForeignDisabledAndInvalidConfigurations()
    {
        await using var fixture = await Fixture.CreateAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Email.SendAsync("bob", fixture.EmailId,
            "主题", "正文", "request", 0, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Email.SaveAsync("bob",
            new(fixture.EmailId, "更改他人邮箱", Settings, "secret", false, true), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Email.SendAsync("alice", fixture.EmailId,
            "主题\r\nBcc: other@example.com", "正文", "request", 0, CancellationToken.None));
        Assert.Throws<ArgumentException>(() => AiEmailService.Validate(Settings with { Security = "none" }));
        Assert.Throws<ArgumentException>(() => AiEmailService.Validate(Settings with { Port = 0 }));
        Assert.Throws<ArgumentException>(() => AiEmailService.Validate(Settings with { Host = "https://smtp.qq.com" }));
        Assert.Throws<ArgumentException>(() => AiEmailService.Validate(Settings with { ToAddress = "a@qq.com,b@qq.com" }));
        Assert.Throws<ArgumentException>(() => AiEmailService.Validate(Settings with { FromName = "名称\r\nBcc: victim@qq.com" }));
        await fixture.Email.SaveAsync("alice", new(fixture.EmailId, "停用邮箱", Settings, "", false, false), CancellationToken.None);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Email.SendAsync("alice", fixture.EmailId,
            "主题", "正文", "request", 0, CancellationToken.None));
        foreach (var arguments in new[] { "[]", "{", "{\"configurationId\":\"invalid\"}", "{}" })
        {
            var output = await fixture.Email.ExecuteToolAsync("alice", 0, "request", "send_email", arguments, CancellationToken.None);
            using var parsed = JsonDocument.Parse(output);
            Assert.False(parsed.RootElement.GetProperty("success").GetBoolean());
        }
        Assert.Equal(0, fixture.Transport.Calls);
        Assert.Empty(await fixture.Database.AiEmailDeliveries.ToListAsync());
    }

    /// <summary>经 MIME 序列化再解析后，中文主题、显示名称及正文仍能完整恢复。</summary>
    /// <returns>UTF-8 编码验证任务。</returns>
    [Fact]
    public async Task RoundTripsChineseMimeHeadersAndBody()
    {
        using var stream = new MemoryStream();
        using var message = AiEmailTransport.CreateMessage(Settings, "每日行情报告：黄金 📈",
            "中文第一行\n第二行：交易计划", "test@openorders.local");
        await message.WriteToAsync(stream);
        stream.Position = 0;
        using var parsed = await MimeMessage.LoadAsync(stream);
        Assert.Equal("每日行情报告：黄金 📈", parsed.Subject);
        Assert.Equal("中文日报助手", parsed.From.Mailboxes.Single().Name);
        Assert.NotNull(parsed.TextBody);
        Assert.NotNull(parsed.Body);
        Assert.Equal("中文第一行\n第二行：交易计划", parsed.TextBody.Replace("\r\n", "\n").TrimEnd('\n'));
        Assert.Equal("utf-8", parsed.Body.ContentType.Charset);
    }

    /// <summary>从空 SQLite 数据库执行真实迁移，邮件回执表及模型快照保持一致。</summary>
    /// <returns>数据库升级验证任务。</returns>
    [Fact]
    public async Task MigrationCreatesDeliveryTableAndMatchesModel()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.MigrateAsync();
        Assert.Equal(0, await database.AiEmailDeliveries.CountAsync());
        Assert.False(database.Database.HasPendingModelChanges());
    }

    /// <summary>真实 BotSharp 对话及后台模式均可读配置、发邮件并对同轮重复发送去重。</summary>
    /// <param name="background">是否模拟定时任务的禁止再次调度模式。</param>
    /// <returns>模型工具链集成验证任务。</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChatAndBackgroundExecutionCanReadAndSendEmail(bool background)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Handler.EmailId = fixture.EmailId;
        var model = new AiConfiguration { UserName = "alice", Kind = "provider", Name = "测试模型", Url = "https://model.example/v1", Model = "test-chat" };
        fixture.Database.AiConfigurations.Add(model);
        await fixture.Database.SaveChangesAsync();
        var chat = fixture.Scope.ServiceProvider.GetRequiredService<BotSharpChatService>();
        var result = await chat.ChatAsync("alice", 0, model.Id, null, "把今天的日报发邮件给我",
            CancellationToken.None, allowScheduling: !background);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(1, fixture.Transport.Calls);
        Assert.Equal(Settings.ToAddress, fixture.Transport.Recipient);
        Assert.Contains(await fixture.Database.AiMessages.ToListAsync(), item => item.Content.Contains("邮件回执"));
        Assert.All(fixture.Handler.Bodies, body => Assert.DoesNotContain("private-smtp-password", body));
        Assert.All(fixture.Handler.Bodies, body => Assert.Contains("send_email", body));
        Assert.Single(await fixture.Database.AiEmailDeliveries.ToListAsync());
    }

    /// <summary>组合可释放的测试 SQLite、真实服务注册及外部服务替身。</summary>
    private sealed class Fixture : IAsyncDisposable
    {
        /// <summary>维持内存数据库生命周期的连接。</summary>
        private SqliteConnection connection = null!;

        /// <summary>持有作用域及服务的根容器。</summary>
        private ServiceProvider provider = null!;

        /// <summary>本次测试独享的服务作用域。</summary>
        public AsyncServiceScope Scope { get; private set; }

        /// <summary>用于校验数据库持久化内容的上下文。</summary>
        public OpenOrdersDbContext Database => Scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();

        /// <summary>实际接受测试调用的邮件服务。</summary>
        public AiEmailService Email => Scope.ServiceProvider.GetRequiredService<AiEmailService>();

        /// <summary>用于验证授权码密文的测试数据保护器。</summary>
        public IDataProtectionProvider Protection { get; } = new EphemeralDataProtectionProvider();

        /// <summary>不连接网络的 SMTP 替身。</summary>
        public TransportFake Transport { get; } = new();

        /// <summary>逐轮生成工具调用的模型替身。</summary>
        public ModelHandler Handler { get; } = new();

        /// <summary>测试用户 alice 的邮件配置编号。</summary>
        public int EmailId { get; private set; }

        /// <summary>创建服务、数据库及加密邮件配置。</summary>
        /// <returns>可用于服务及集成测试的资源集合。</returns>
        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture { connection = new SqliteConnection("Data Source=:memory:") };
            await fixture.connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddSingleton(fixture.Protection);
            services.AddSingleton<IAiEmailTransport>(fixture.Transport);
            services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(fixture.connection));
            services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => fixture.Handler);
            services.AddScoped<McpClientService>();
            services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-email-tests"));
            fixture.provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            fixture.Scope = fixture.provider.CreateAsyncScope();
            await fixture.Database.Database.EnsureCreatedAsync();
            fixture.EmailId = await fixture.Email.SaveAsync("alice", new(0, "我的邮件", Settings,
                "private-smtp-password", false, true), CancellationToken.None);
            return fixture;
        }

        /// <summary>按依赖顺序释放服务和 SQLite 连接。</summary>
        /// <returns>资源释放任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await Scope.DisposeAsync();
            await provider.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    /// <summary>记录投递参数并可模拟提交失败，不连接真实 SMTP。</summary>
    private sealed class TransportFake : IAiEmailTransport
    {
        /// <summary>实际 SMTP 调用次数。</summary>
        public int Calls { get; private set; }

        /// <summary>最近一次使用的固定收件人。</summary>
        public string? Recipient { get; private set; }

        /// <summary>最近一次发送的中文正文。</summary>
        public string? Body { get; private set; }

        /// <summary>可选的模拟外部故障。</summary>
        public Exception? Failure { get; set; }

        /// <inheritdoc/>
        public async Task SendAsync(AiEmailSettings settings, string password, string subject, string body,
            string messageId, CancellationToken cancellationToken)
        {
            await Task.Yield();
            Calls++;
            Recipient = settings.ToAddress;
            Body = body;
            Assert.Equal("private-smtp-password", password);
            if (Failure != null)
            {
                throw Failure;
            }
        }
    }

    /// <summary>模拟先读取配置、再发送相同邮件两次、最后回答的模型。</summary>
    private sealed class ModelHandler : HttpMessageHandler
    {
        /// <summary>模型应使用的真实本人邮件配置编号。</summary>
        public int EmailId { get; set; }

        /// <summary>捕获各轮模型请求，检查不存在 SMTP 授权码。</summary>
        public List<string> Bodies { get; } = [];

        /// <summary>响应真实模型客户端，以验证工具协议转换、发送回调和同轮去重。</summary>
        /// <param name="request">官方客户端生成的 HTTP 请求。</param>
        /// <param name="cancellationToken">模型请求取消标记。</param>
        /// <returns>兼容 Chat Completions 的模拟响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            var round = Bodies.Count;
            var name = round == 1 ? "list_email_configurations" : "send_email";
            var arguments = round == 1 ? "{}" : JsonSerializer.Serialize(new { configurationId = EmailId, subject = "今日交易日报", body = "今日行情与计划。" });
            var message = round <= 3
                ? new { role = "assistant", content = (string?)null, tool_calls = new[] { new { id = $"call-{round}", type = "function", function = new { name, arguments } } } }
                : (object)new { role = "assistant", content = "邮件已提交 SMTP 服务。" };
            var payload = JsonSerializer.Serialize(new
            {
                id = "email-test", @object = "chat.completion", created = 1, model = "test-chat",
                choices = new[] { new { index = 0, message, finish_reason = round <= 3 ? "tool_calls" : "stop" } },
                usage = new { prompt_tokens = 1, completion_tokens = 1, total_tokens = 2 }
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        }
    }
}
