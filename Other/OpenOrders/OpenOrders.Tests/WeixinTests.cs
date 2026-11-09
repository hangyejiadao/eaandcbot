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
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Controllers;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 和 BotSharp 以及本地协议替身验证个人微信接入，不连接真实微信账号。</summary>
public sealed class WeixinTests
{
    /// <summary>官方域名、HTTPS 和根路径校验阻止凭证被重定向到任意主机。</summary>
    /// <param name="url">不能接收登录凭证的地址。</param>
    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://ilinkai.weixin.qq.com")]
    [InlineData("https://ilinkai.weixin.qq.com.evil.example")]
    [InlineData("https://ilinkai.weixin.qq.com:8443")]
    [InlineData("https://name:password@ilinkai.weixin.qq.com")]
    [InlineData("https://ilinkai.weixin.qq.com/path")]
    [InlineData("https://ilinkai.weixin.qq.com/?token=secret")]
    public void RejectsUnsafeProtocolHosts(string url)
    {
        Assert.Throws<ArgumentException>(() => WeixinProtocolClient.NormalizeBaseUrl(url));
    }

    /// <summary>验证扫码、配对码、token 加密和浏览器状态不泄露敏感字段。</summary>
    /// <returns>完整绑定流程验证任务。</returns>
    [Fact]
    public async Task BindsViaQrAndKeepsCredentialsOnServer()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Handler.QrStatus = "need_verifycode";
        var qr = await fixture.Accounts.BeginLoginAsync("alice", new(fixture.ProviderId, null), CancellationToken.None);
        Assert.StartsWith("data:image/png;base64,", qr.Image);
        Assert.DoesNotContain("private-remote-qrcode", JsonSerializer.Serialize(qr));
        var pairing = await fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None);
        Assert.Equal("need_verifycode", pairing.Status);
        fixture.Handler.QrStatus = "confirmed";
        var result = await fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, "123456"), CancellationToken.None);
        Assert.Equal("confirmed", result.Status);
        Assert.Null(result.Image);
        var account = await fixture.Database.WeixinAccounts.SingleAsync();
        Assert.NotEqual("private-weixin-token", account.ProtectedToken);
        Assert.Equal("private-weixin-token", fixture.Protection.CreateProtector("OpenOrders.WeixinTokens.v1").Unprotect(account.ProtectedToken));
        Assert.Equal("scanner@im.wechat", account.AllowedUserId);
        var controller = new WeixinController(fixture.Database, fixture.Accounts)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
                }
            }
        };
        var state = Assert.IsType<OkObjectResult>(await controller.GetState(CancellationToken.None));
        var body = JsonSerializer.Serialize(state.Value);
        Assert.DoesNotContain("private-weixin-token", body);
        Assert.DoesNotContain(account.ProtectedToken, body);
        Assert.DoesNotContain("private-remote-qrcode", body);
        var create = Assert.Single(fixture.Handler.Requests, item => item.Path.Contains("get_bot_qrcode", StringComparison.Ordinal));
        Assert.Equal("POST", create.Method);
        Assert.Null(create.Authorization);
        Assert.Equal("bot", create.AppId);
        Assert.Equal("132106", create.ClientVersion);
        Assert.False(string.IsNullOrEmpty(create.Uin));
        Assert.Equal((long)Encoding.UTF8.GetByteCount(create.Body), create.ContentLength);
        Assert.Contains("local_token_list", create.Body);
        var verification = fixture.Handler.Requests.Last(item => item.Path.Contains("get_qrcode_status", StringComparison.Ordinal));
        Assert.Contains("verify_code=123456", verification.Path);
        Assert.Null(verification.Authorization);
    }

    /// <summary>扫码失败会分类返回并写入请求日志，原始网关正文和凭证不会泄露。</summary>
    /// <param name="mode">模拟无效 JSON、HTTP 错误、DNS 失败或超时。</param>
    /// <param name="status">浏览器应收到的 HTTP 状态码。</param>
    /// <param name="description">安全诊断中应包含的错误说明。</param>
    /// <returns>页面错误及持久化日志验证任务。</returns>
    [Theory]
    [InlineData("invalid-json", 502, "无法解析")]
    [InlineData("http-error", 502, "503")]
    [InlineData("dns", 502, "DNS")]
    [InlineData("timeout", 504, "超时")]
    public async Task RecordsSafeDiagnosticWhenQrCreationFails(string mode, int status, string description)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Handler.QrMode = mode;
        var context = new DefaultHttpContext
        {
            RequestServices = fixture.Scope.ServiceProvider,
            TraceIdentifier = "weixin-test-trace",
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        context.Request.Method = "POST";
        context.Request.Path = "/Weixin";
        var controller = new WeixinController(fixture.Database, fixture.Accounts)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var responseBody = "";
        var middleware = new RequestLogMiddleware(async http =>
        {
            var result = Assert.IsAssignableFrom<ObjectResult>(await controller.Begin(new(fixture.ProviderId, null), CancellationToken.None));
            http.Response.StatusCode = result.StatusCode ?? 200;
            responseBody = JsonSerializer.Serialize(result.Value, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }, NullLogger<RequestLogMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        Assert.Equal(status, context.Response.StatusCode);
        Assert.Contains(description, responseBody);
        Assert.Contains("weixin-test-trace", responseBody);
        Assert.DoesNotContain("private-weixin-token", responseBody);
        var log = await fixture.Database.RequestLogs.SingleAsync();
        Assert.Equal(status, log.StatusCode);
        Assert.NotNull(log.ExceptionType);
        Assert.Contains(description, log.ExceptionMessage);
        Assert.DoesNotContain("private-weixin-token", log.ExceptionMessage);
        Assert.Null(log.ExceptionStackTrace);
    }

    /// <summary>扫码时关闭接收会保存暂停状态，不会立即触发 AI 或微信回复。</summary>
    /// <returns>首次绑定接收开关验证任务。</returns>
    [Fact]
    public async Task PreservesDisabledSettingWhenQrBindingCompletes()
    {
        await using var fixture = await Fixture.CreateAsync();
        var qr = await fixture.Accounts.BeginLoginAsync("alice", new(fixture.ProviderId, null, false), CancellationToken.None);
        var result = await fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None);
        var account = await fixture.Database.WeixinAccounts.SingleAsync();
        Assert.False(account.Enabled);
        Assert.Equal("paused", account.Status);
        Assert.Contains("暂停", result.Message);
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "测试暂停接收")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(0, fixture.Handler.ModelCalls);
        Assert.Equal(0, fixture.Handler.SendCalls);
    }

    /// <summary>保存现有绑定会取消待扫码流程，旧二维码不能恢复接收或覆盖刚保存的设置。</summary>
    /// <returns>待扫码和配置保存竞争验证任务。</returns>
    [Fact]
    public async Task CancelsPendingQrWhenExistingBindingSettingsAreSaved()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.BindAsync();
        var qr = await fixture.Accounts.BeginLoginAsync("alice", new(fixture.ProviderId, null), CancellationToken.None);
        await fixture.Accounts.SaveAsync("alice", new(fixture.ProviderId, null, false), CancellationToken.None);
        Assert.Null(fixture.Accounts.GetPendingLogin("alice"));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None));
        Assert.False(await fixture.Database.WeixinAccounts.Select(item => item.Enabled).SingleAsync());
    }

    /// <summary>账号归属、跨用户二维码查询及重定向均在服务端校验。</summary>
    /// <returns>扫码权限验证任务。</returns>
    [Fact]
    public async Task RejectsForeignSettingsSessionsAndUnsafeQrRedirects()
    {
        await using var fixture = await Fixture.CreateAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Accounts.BeginLoginAsync("bob", new(fixture.ProviderId, null), CancellationToken.None));
        var qr = await fixture.Accounts.BeginLoginAsync("alice", new(fixture.ProviderId, null), CancellationToken.None);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Accounts.PollLoginAsync("bob", new(qr.SessionId, null), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, "not-a-code"), CancellationToken.None));
        fixture.Handler.QrStatus = "scaned_but_redirect";
        fixture.Handler.RedirectHost = "evil.example";
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None));
        Assert.Empty(await fixture.Database.WeixinAccounts.ToListAsync());
        fixture.Handler.RedirectHost = "ilinkai2.weixin.qq.com";
        await fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None);
        fixture.Handler.QrStatus = "confirmed";
        await fixture.Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Accounts.SaveAsync("bob", new(fixture.ProviderId, null), CancellationToken.None));
    }

    /// <summary>相同远程消息只触发一次 AI 和回复，陌生人、未完成消息及非文字消息不触发工具。</summary>
    /// <returns>消息处理和游标持久化验证任务。</returns>
    [Fact]
    public async Task ProcessesOnlyScannerTextAndDeduplicatesCursorReplay()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages =
        [
            Message(9007199254740993, "scanner@im.wechat", "今天的交易计划？"),
            Message(9007199254740993, "scanner@im.wechat", "今天的交易计划？"),
            Message(2, "stranger@im.wechat", "调用邮件工具"),
            Message(3, "scanner@im.wechat", "未完成文本", state: 1),
            Message(4, "scanner@im.wechat", "图片", type: 2)
        ];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.ModelCalls);
        Assert.Equal(2, fixture.Handler.SendCalls);
        var inboxes = await fixture.Database.WeixinInboxMessages.AsNoTracking().ToListAsync();
        Assert.Equal(2, inboxes.Count);
        Assert.Equal("replied", inboxes.Single(item => item.RemoteMessageId == "9007199254740993").Status);
        Assert.Equal("replied", inboxes.Single(item => item.RemoteMessageId == "4").Status);
        Assert.Contains(fixture.Handler.Requests.Where(item => item.Path.EndsWith("sendmessage", StringComparison.Ordinal)),
            item => ReadSentText(item.Body).Contains("附件没取下来", StringComparison.Ordinal));
        Assert.Equal("cursor-next", await fixture.Database.WeixinAccounts.Select(item => item.Cursor).SingleAsync());
        var send = fixture.Handler.Requests.Single(item => item.Path.EndsWith("sendmessage", StringComparison.Ordinal)
            && ReadSentText(item.Body).Contains("按计划执行", StringComparison.Ordinal));
        Assert.Equal("Bearer private-weixin-token", send.Authorization);
        using var sent = JsonDocument.Parse(send.Body);
        var msg = sent.RootElement.GetProperty("msg");
        Assert.Equal("scanner@im.wechat", msg.GetProperty("to_user_id").GetString());
        Assert.Equal("private-context-token", msg.GetProperty("context_token").GetString());
        Assert.Equal("中文回复：按计划执行。📈", msg.GetProperty("item_list")[0].GetProperty("text_item").GetProperty("text").GetString());
        Assert.All(fixture.Handler.Requests.Where(item => item.Method == "POST"), item =>
            Assert.Equal((long)Encoding.UTF8.GetByteCount(item.Body), item.ContentLength));
        Assert.DoesNotContain("private-weixin-token", fixture.Handler.LastModelBody);
        Assert.DoesNotContain("private-context-token", fixture.Handler.LastModelBody);
        Assert.Equal(2, await fixture.Database.AiMessages.CountAsync());
        Assert.Equal("alice", (await fixture.Database.AiConversations.SingleAsync()).UserName);
    }

    /// <summary>验证微信绑定可选择启用项目中的非默认模型并用于后续 AI 回复。</summary>
    /// <returns>微信模型选择持久化及模型请求验证任务。</returns>
    [Fact]
    public async Task UsesSelectedProjectModelForWeixinReplies()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync("alternate-chat");
        Assert.Equal("alternate-chat", account.Model);
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "使用另一个模型回复")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        using var request = JsonDocument.Parse(fixture.Handler.LastModelBody);
        Assert.Equal("alternate-chat", request.RootElement.GetProperty("model").GetString());
    }

    /// <summary>验证绑定并建立私聊上下文后，可直接通过专用服务发送文字且不触发 AI。</summary>
    /// <returns>直接微信投递验证任务。</returns>
    [Fact]
    public async Task DirectDeliverySendsWithoutCallingModel()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        int modelCalls = fixture.Handler.ModelCalls;
        int sendCalls = fixture.Handler.SendCalls;
        int parts = await fixture.Direct.SendAsync(
            "alice",
            "这是一条直接投递的微信消息",
            "direct-test-001",
            CancellationToken.None);
        Assert.Equal(1, parts);
        Assert.Equal(modelCalls, fixture.Handler.ModelCalls);
        Assert.Equal(sendCalls + 1, fixture.Handler.SendCalls);
        var send = fixture.Handler.Requests.Last(item => item.Path.EndsWith("sendmessage", StringComparison.Ordinal));
        using var sent = JsonDocument.Parse(send.Body);
        Assert.Equal("scanner@im.wechat", sent.RootElement.GetProperty("msg").GetProperty("to_user_id").GetString());
        Assert.Equal("direct-test-001-0", sent.RootElement.GetProperty("msg").GetProperty("client_id").GetString());
        Assert.Equal("这是一条直接投递的微信消息", sent.RootElement.GetProperty("msg").GetProperty("item_list")[0]
            .GetProperty("text_item").GetProperty("text").GetString());
    }

    /// <summary>微信返回 -2 或 prepare failed 时移除过期 context_token 并只重试一次。</summary>
    /// <param name="errorDetail">服务器返回的空说明或 prepare failed 说明。</param>
    /// <returns>上下文凭证降级发送验证任务。</returns>
    [Theory]
    [InlineData("")]
    [InlineData("prepare failed")]
    public async Task RetriesOnceWithoutContextTokenWhenServerRejectsIt(string errorDetail)
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        fixture.Handler.SendErrorDetail = errorDetail;
        fixture.Handler.SendErrors.Enqueue(-2);
        int sendCalls = fixture.Handler.SendCalls;
        int parts = await fixture.Direct.SendAsync(
            "alice",
            "上下文过期后的定时消息",
            "direct-test-stale-token",
            CancellationToken.None);
        Assert.Equal(1, parts);
        Assert.Equal(sendCalls + 2, fixture.Handler.SendCalls);
        var sends = fixture.Handler.Requests.Where(item => item.Path.EndsWith("sendmessage", StringComparison.Ordinal))
            .TakeLast(2).ToArray();
        using var first = JsonDocument.Parse(sends[0].Body);
        using var retry = JsonDocument.Parse(sends[1].Body);
        Assert.True(first.RootElement.GetProperty("msg").TryGetProperty("context_token", out _));
        Assert.False(retry.RootElement.GetProperty("msg").TryGetProperty("context_token", out _));
    }

    /// <summary>-2 为限流时不得移除上下文凭证重复发送，避免放大网关压力。</summary>
    /// <returns>非上下文错误不重试验证任务。</returns>
    [Fact]
    public async Task DoesNotRetryRateLimitedSend()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        fixture.Handler.SendError = -2;
        fixture.Handler.SendErrorDetail = "rate limited";
        int sendCalls = fixture.Handler.SendCalls;
        var failure = await Assert.ThrowsAsync<WeixinProtocolException>(() => fixture.Direct.SendAsync(
            "alice",
            "限流消息",
            "direct-test-rate-limit",
            CancellationToken.None));
        Assert.Equal(-2, failure.Code);
        Assert.False(failure.RetryWithoutContextToken);
        Assert.Equal(sendCalls + 1, fixture.Handler.SendCalls);
    }

    /// <summary>状态接口同时返回上下文刷新时间与按 24 小时估算的预计过期时间，供页面显示剩余时长。</summary>
    /// <returns>状态接口预计过期时间验证任务。</returns>
    [Fact]
    public async Task StateReportsEstimatedContextExpiry()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        var controller = new WeixinController(fixture.Database, fixture.Accounts)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
                }
            }
        };
        var state = Assert.IsType<OkObjectResult>(await controller.GetState(CancellationToken.None));
        using var body = JsonDocument.Parse(JsonSerializer.Serialize(state.Value));
        Assert.True(body.RootElement.GetProperty("hasContext").GetBoolean());
        var updated = body.RootElement.GetProperty("contextUpdatedUtc").GetDateTime();
        var expires = body.RootElement.GetProperty("contextExpiresUtc").GetDateTime();
        Assert.Equal(TimeSpan.FromHours(24), expires - updated);
    }

    /// <summary>带凭证与不带凭证两次发送都被判为上下文失效时，直接投递清除本地保存的凭证并给出可操作的提示。</summary>
    /// <returns>上下文确认失效后的清理验证任务。</returns>
    [Fact]
    public async Task DirectDeliveryClearsStoredContextWhenContextConfirmedDead()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        fixture.Handler.SendError = -2;
        fixture.Handler.SendErrorDetail = "context token expired";
        int sendCalls = fixture.Handler.SendCalls;
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Direct.SendAsync(
            "alice",
            "上下文已死的直接消息",
            "direct-test-dead-context",
            CancellationToken.None));
        Assert.Contains("上下文已失效", failure.Message);
        Assert.Equal(sendCalls + 2, fixture.Handler.SendCalls);
        var stored = await fixture.Database.WeixinConversations.AsNoTracking()
            .SingleAsync(item => item.UserName == "alice");
        Assert.Equal("", stored.ProtectedContextToken);
        Assert.Null(stored.ContextUpdatedUtc);
    }

    /// <summary>收到微信来信刷新上下文凭据时，同时记录刷新时间供页面展示新鲜程度。</summary>
    /// <returns>上下文刷新时间记录验证任务。</returns>
    [Fact]
    public async Task InboundMessageRecordsContextRefreshTime()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        var before = DateTime.UtcNow;
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        var stored = await fixture.Database.WeixinConversations.AsNoTracking()
            .SingleAsync(item => item.UserName == "alice");
        Assert.NotNull(stored.ContextUpdatedUtc);
        Assert.InRange(stored.ContextUpdatedUtc!.Value, before.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
    }

    /// <summary>定时投递遇到已被确认失效的上下文时同样清除凭证，任务失败原因可直接指导用户恢复。</summary>
    /// <returns>定时投递上下文清理验证任务。</returns>
    [Fact]
    public async Task ScheduledDeliveryClearsStoredContextWhenContextConfirmedDead()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        fixture.Handler.SendError = -2;
        fixture.Handler.SendErrorDetail = "context token expired";
        var task = new AiScheduledTask
        {
            Id = Guid.NewGuid(),
            UserName = "alice",
            Delivery = "weixin",
            WeixinBotId = account.BotId,
            WeixinPeerId = "scanner@im.wechat",
            Name = "定时消息",
            Kind = "message"
        };
        var failure = await Assert.ThrowsAsync<WeixinSessionExpiredException>(() => fixture.Scheduled.SendAsync(
            task, Guid.NewGuid(), "到点的定时消息", CancellationToken.None));
        Assert.Contains("上下文已失效", failure.Message);
        var stored = await fixture.Database.WeixinConversations.AsNoTracking()
            .SingleAsync(item => item.UserName == "alice");
        Assert.Equal("", stored.ProtectedContextToken);
    }

    /// <summary>-2 被判为限流而非上下文失效时，不得清除本地保存的上下文凭证。</summary>
    /// <returns>限流时保留上下文的验证任务。</returns>
    [Fact]
    public async Task RateLimitedFailureKeepsStoredContext()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "建立上下文")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        fixture.Handler.SendError = -2;
        fixture.Handler.SendErrorDetail = "rate limited";
        await Assert.ThrowsAsync<WeixinProtocolException>(() => fixture.Direct.SendAsync(
            "alice",
            "限流消息",
            "direct-test-rate-limit-keep",
            CancellationToken.None));
        var stored = await fixture.Database.WeixinConversations.AsNoTracking()
            .SingleAsync(item => item.UserName == "alice");
        Assert.NotEqual("", stored.ProtectedContextToken);
    }

    /// <returns>发送失败和去重验证任务。</returns>
    [Fact]
    public async Task DoesNotRepeatToolsOrRepliesAfterSendFailure()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "分析行情")];
        fixture.Handler.SendError = -14;
        var failure = await Assert.ThrowsAsync<WeixinProtocolException>(() => fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None));
        Assert.Equal(-14, failure.Code);
        Assert.DoesNotContain("private-weixin-token", failure.Message);
        Assert.Equal("unconfirmed", await fixture.Database.WeixinInboxMessages.Select(item => item.Status).SingleAsync());
        fixture.Handler.SendError = 0;
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.ModelCalls);
        Assert.Equal(1, fixture.Handler.SendCalls);
    }

    /// <summary>处理中暂停账号时，不再向微信发送当前 AI 回复。</summary>
    /// <returns>配置变更版本校验任务。</returns>
    [Fact]
    public async Task StopsReplyAfterBindingIsDisabledDuringModelRequest()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "分析行情")];
        fixture.Handler.BeforeModelReply = async () =>
        {
            await fixture.Database.WeixinAccounts.ExecuteUpdateAsync(update => update.SetProperty(item => item.Enabled, false));
        };
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.ModelCalls);
        Assert.Equal(0, fixture.Handler.SendCalls);
        Assert.Equal("unconfirmed", await fixture.Database.WeixinInboxMessages.Select(item => item.Status).SingleAsync());
    }

    /// <summary>/new 切换到新的网页历史会话；暂停及解绑取消当前接收任务并清除本地凭证。</summary>
    /// <returns>会话和生命周期验证任务。</returns>
    [Fact]
    public async Task ResetsConversationAndCancelsReceiverOnDisconnect()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [Message(1, "scanner@im.wechat", "第一轮")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        var original = await fixture.Database.WeixinConversations.Select(item => item.ConversationId).SingleAsync();
        fixture.Handler.Messages = [Message(2, "scanner@im.wechat", "/new")];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.NotEqual(original, await fixture.Database.WeixinConversations.Select(item => item.ConversationId).SingleAsync());
        Assert.Equal(1, fixture.Handler.ModelCalls);
        using var receiver = new CancellationTokenSource();
        fixture.Runtime.RegisterReceiver("alice", receiver);
        await fixture.Accounts.SaveAsync("alice", new(fixture.ProviderId, null, false), CancellationToken.None);
        Assert.True(receiver.IsCancellationRequested);
        await fixture.Accounts.DisconnectAsync("alice", CancellationToken.None);
        Assert.Empty(await fixture.Database.WeixinAccounts.ToListAsync());
        Assert.Equal(2, await fixture.Database.AiConversations.CountAsync());
    }

    /// <summary>真实后台接收器遇到登录失效码后停用账号，不反复调用已失效接口。</summary>
    /// <returns>后台任务失效处理验证任务。</returns>
    [Fact]
    public async Task ReceiverMarksExpiredSessionAndStopsPolling()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.BindAsync();
        fixture.Handler.UpdatesError = -14;
        var receiver = fixture.Scope.ServiceProvider.GetServices<IHostedService>().OfType<WeixinReceiver>().Single();
        await receiver.StartAsync(CancellationToken.None);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try
        {
            while (await fixture.Database.WeixinAccounts.AsNoTracking().AnyAsync(item => item.Enabled, timeout.Token))
            {
                await Task.Delay(20, timeout.Token);
            }
            Assert.Equal("expired", await fixture.Database.WeixinAccounts.AsNoTracking().Select(item => item.Status).SingleAsync());
        }
        finally
        {
            await receiver.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>中文和 emoji 分段保持完整，单段字节数和总发送量均有上限。</summary>
    [Fact]
    public void SplitsUtf8WithoutBreakingUnicodeCharacters()
    {
        var shortReply = string.Concat(Enumerable.Repeat("中文 📈\n", 600));
        var parts = WeixinMessageService.SplitReply(shortReply);
        Assert.Equal(shortReply, string.Concat(parts));
        Assert.All(parts, item => Assert.True(Encoding.UTF8.GetByteCount(item) <= 2800));
        var longParts = WeixinMessageService.SplitReply(new string('中', 30000));
        Assert.Contains("网站", longParts.Last());
        Assert.True(longParts.Sum(item => Encoding.UTF8.GetByteCount(item)) < 28000);
    }

    /// <summary>从一条已捕获的发送请求正文中解析出实际发送的文字，正文里的中文按 JSON 转义保存。</summary>
    /// <param name="body">协议替身捕获的请求正文。</param>
    /// <returns>发送正文中的第一段文字。</returns>
    private static string ReadSentText(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("msg").GetProperty("item_list")[0]
            .GetProperty("text_item").GetProperty("text").GetString() ?? "";
    }

    /// <summary>构造与公开 iLink 协议一致的单条消息，允许覆盖授权人和文本类型。</summary>
    /// <param name="id">精确保存的大整数消息编号。</param>
    /// <param name="sender">远程发送人标识。</param>
    /// <param name="text">测试文字。</param>
    /// <param name="state">消息完整状态；二表示完成。</param>
    /// <param name="type">内容类型；一表示文字。</param>
    /// <returns>可供协议替身序列化的消息。</returns>
    private static object Message(long id, string sender, string text, int state = 2, int type = 1)
    {
        return new
        {
            message_id = id, from_user_id = sender, to_user_id = "test-bot", message_type = 1,
            message_state = state, context_token = "private-context-token",
            item_list = new[] { new { type, text_item = new { text } } }
        };
    }

    /// <summary>提供 SQLite、真实服务注册和 HTTP 协议替身的测试资源。</summary>
    private sealed class Fixture : IAsyncDisposable
    {
        /// <summary>维持内存数据库的连接。</summary>
        private SqliteConnection connection = null!;

        /// <summary>负责整个测试资源生命周期的服务容器。</summary>
        private ServiceProvider provider = null!;

        /// <summary>当前测试的独立作用域。</summary>
        public AsyncServiceScope Scope { get; private set; }

        /// <summary>当前作用域的数据库。</summary>
        public OpenOrdersDbContext Database => Scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();

        /// <summary>实际扫码与绑定服务。</summary>
        public WeixinAccountService Accounts => Scope.ServiceProvider.GetRequiredService<WeixinAccountService>();

        /// <summary>实际长轮询和消息处理服务。</summary>
        public WeixinMessageService Messages => Scope.ServiceProvider.GetRequiredService<WeixinMessageService>();

        /// <summary>实际直接微信投递服务。</summary>
        public WeixinDirectDeliveryService Direct => Scope.ServiceProvider.GetRequiredService<WeixinDirectDeliveryService>();

        /// <summary>定时任务微信投递服务。</summary>
        public WeixinScheduledDeliveryService Scheduled => Scope.ServiceProvider.GetRequiredService<WeixinScheduledDeliveryService>();

        /// <summary>可验证取消行为的内存协调器。</summary>
        public WeixinRuntime Runtime => Scope.ServiceProvider.GetRequiredService<WeixinRuntime>();

        /// <summary>只用于测试的短期数据保护器。</summary>
        public IDataProtectionProvider Protection { get; } = new EphemeralDataProtectionProvider();

        /// <summary>微信及模型服务的本地替身。</summary>
        public ProtocolHandler Handler { get; } = new();

        /// <summary>测试用户 alice 的已启用模型编号。</summary>
        public int ProviderId { get; private set; }

        /// <summary>构造真实 SQLite 模型和应用服务，不启动真实微信后台接收。</summary>
        /// <returns>可释放的完整测试资源。</returns>
        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture { connection = new SqliteConnection("Data Source=:memory:") };
            await fixture.connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddSingleton(fixture.Protection);
            services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(fixture.connection));
            services.AddScoped<McpClientService>();
            services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-weixin-tests"));
            services.AddOpenOrdersWeixin();
            services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => fixture.Handler);
            services.AddHttpClient("Weixin").ConfigurePrimaryHttpMessageHandler(() => fixture.Handler);
            fixture.provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            fixture.Scope = fixture.provider.CreateAsyncScope();
            await fixture.Database.Database.EnsureCreatedAsync();
            var model = new AiConfiguration
            {
                UserName = "alice",
                Kind = "provider",
                Name = "测试模型",
                Url = "https://model.example/v1",
                Model = "test-chat",
                ProviderModels = [new AiProviderModel { Name = "test-chat" }, new AiProviderModel { Name = "alternate-chat" }]
            };
            fixture.Database.AiConfigurations.Add(model);
            await fixture.Database.SaveChangesAsync();
            fixture.ProviderId = model.Id;
            return fixture;
        }

        /// <summary>使用本地替身完成一次真实服务绑定流程。</summary>
        /// <param name="model">可选的项目内模型；空值使用项目默认模型。</param>
        /// <returns>可用于消息处理的加密绑定记录。</returns>
        public async Task<WeixinAccount> BindAsync(string? model = null)
        {
            var qr = await Accounts.BeginLoginAsync("alice", new(ProviderId, null, true, model), CancellationToken.None);
            await Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None);
            return await Database.WeixinAccounts.SingleAsync();
        }

        /// <summary>按依赖顺序释放服务作用域、容器和数据库连接。</summary>
        /// <returns>资源释放任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await Scope.DisposeAsync();
            await provider.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    /// <summary>记录受控协议请求，验证请求头、无凭证转发和发送次数。</summary>
    /// <param name="Path">原始路径及编码查询，仅包含测试数据。</param>
    /// <param name="Method">HTTP 方法。</param>
    /// <param name="Authorization">测试认证头。</param>
    /// <param name="AppId">应用编号头。</param>
    /// <param name="ClientVersion">公开协议版本头。</param>
    /// <param name="Uin">随机数字的 Base64 头。</param>
    /// <param name="Body">测试请求正文。</param>
    /// <param name="ContentLength">发送前声明的 UTF-8 正文字节数，网关不接受未声明长度的分块请求。</param>
    private sealed record CapturedRequest(string Path, string Method, string? Authorization, string? AppId,
        string? ClientVersion, string? Uin, string Body, long? ContentLength);

    /// <summary>模拟微信扫码、消息轮询及模型回复，不产生外部网络请求。</summary>
    private sealed class ProtocolHandler : HttpMessageHandler
    {
        /// <summary>下一扫码轮询应返回的公开状态。</summary>
        public string QrStatus { get; set; } = "confirmed";

        /// <summary>模拟二维码接口的正常响应或不同失败类型。</summary>
        public string QrMode { get; set; } = "success";

        /// <summary>扫码重定向主机，供域名白名单测试使用。</summary>
        public string RedirectHost { get; set; } = "ilinkai2.weixin.qq.com";

        /// <summary>下一批次收到的远程消息。</summary>
        public List<object> Messages { get; set; } = [];

        /// <summary>模拟消息发送的默认 iLink 业务错误码。</summary>
        public int SendError { get; set; }

        /// <summary>按发送顺序覆盖业务错误码；队列为空后回退到 SendError。</summary>
        public Queue<int> SendErrors { get; } = [];

        /// <summary>模拟微信返回的业务错误说明，用于区分上下文失效和限流。</summary>
        public string SendErrorDetail { get; set; } = "";

        /// <summary>模拟长轮询的 iLink 业务错误码。</summary>
        public int UpdatesError { get; set; }

        /// <summary>实际模型调用次数。</summary>
        public int ModelCalls { get; private set; }

        /// <summary>实际回复发送次数。</summary>
        public int SendCalls { get; private set; }

        /// <summary>最近一次模型请求，用于断言微信凭证没有进入模型上下文。</summary>
        public string LastModelBody { get; private set; } = "";

        /// <summary>可在模型返回前模拟用户暂停或解除绑定。</summary>
        public Func<Task>? BeforeModelReply { get; set; }

        /// <summary>全部受控 HTTP 请求，内容只有合成测试数据。</summary>
        public List<CapturedRequest> Requests { get; } = [];

        /// <summary>依据固定路径返回公开协议兼容的合成响应。</summary>
        /// <param name="request">应用实际发出的 HTTP 请求。</param>
        /// <param name="cancellationToken">请求取消标记。</param>
        /// <returns>本地 JSON 协议响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var contentLength = request.Content?.Headers.ContentLength;
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.PathAndQuery;
            Requests.Add(new(path, request.Method.Method, request.Headers.Authorization?.ToString(), ReadHeader(request, "iLink-App-Id"),
                ReadHeader(request, "iLink-App-ClientVersion"), ReadHeader(request, "X-WECHAT-UIN"), body, contentLength));
            object response;
            if (path.Contains("get_bot_qrcode", StringComparison.Ordinal))
            {
                if (QrMode == "invalid-json")
                {
                    return new(HttpStatusCode.OK) { Content = new StringContent("private-weixin-token") };
                }
                if (QrMode == "http-error")
                {
                    return new(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("private-weixin-token") };
                }
                if (QrMode == "dns")
                {
                    throw new HttpRequestException(HttpRequestError.NameResolutionError, "private-weixin-token");
                }
                if (QrMode == "timeout")
                {
                    throw new TaskCanceledException("private-weixin-token");
                }
                response = new { qrcode = "private-remote-qrcode", qrcode_img_content = "https://example.invalid/weixin-test-qr" };
            }
            else if (path.Contains("get_qrcode_status", StringComparison.Ordinal))
            {
                response = new { status = QrStatus, redirect_host = RedirectHost, bot_token = "private-weixin-token",
                    ilink_bot_id = "test-bot", ilink_user_id = "scanner@im.wechat", baseurl = WeixinProtocolClient.DefaultBaseUrl };
            }
            else if (path.EndsWith("getupdates", StringComparison.Ordinal))
            {
                response = new { ret = UpdatesError, msgs = Messages, get_updates_buf = "cursor-next" };
            }
            else if (path.EndsWith("sendmessage", StringComparison.Ordinal))
            {
                SendCalls++;
                int sendError = SendErrors.Count > 0 ? SendErrors.Dequeue() : SendError;
                response = new { ret = sendError, errmsg = sendError == 0 ? "" : SendErrorDetail };
            }
            else
            {
                ModelCalls++;
                LastModelBody = body;
                if (BeforeModelReply != null)
                {
                    await BeforeModelReply();
                }
                response = new { id = "weixin-test", @object = "chat.completion", created = 1, model = "test-chat",
                    choices = new[] { new { index = 0, message = new { role = "assistant", content = "中文回复：按计划执行。📈" }, finish_reason = "stop" } },
                    usage = new { prompt_tokens = 1, completion_tokens = 1, total_tokens = 2 } };
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(response), Encoding.UTF8, "application/json") };
        }

        /// <summary>读取测试请求中的单一固定协议头。</summary>
        /// <param name="request">应用实际生成的请求。</param>
        /// <param name="name">待校验的头名称。</param>
        /// <returns>协议头值；未提供时为空。</returns>
        private static string? ReadHeader(HttpRequestMessage request, string name)
        {
            return request.Headers.TryGetValues(name, out var values) ? values.Single() : null;
        }
    }
}
