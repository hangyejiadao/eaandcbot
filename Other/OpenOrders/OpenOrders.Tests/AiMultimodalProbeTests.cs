using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Controllers;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证多模态探针的强信号分类、两步确认、端点持久化与人工切换开关的确认时间。</summary>
public sealed class AiMultimodalProbeTests
{
    /// <summary>验证只有同时提到图片对象并带明确否定的错误才判不支持，其余错误一律无法判定，避免网关对请求形状的抱怨误伤多模态模型。</summary>
    /// <param name="statusCode">模拟的 HTTP 状态码。</param>
    /// <param name="responseBody">模拟的响应正文。</param>
    /// <param name="expectedOutcome">期望的判定分类名称。</param>
    [Theory]
    [InlineData(200, "{\"choices\":[{\"message\":{\"content\":\"OK\"}}]}", "Supported")]
    [InlineData(200, "", "Supported")]
    [InlineData(400, "{\"error\":{\"message\":\"This model does not support image input.\"}}", "NotSupported")]
    [InlineData(400, "{\"error\":{\"message\":\"该模型不支持图片输入\"}}", "NotSupported")]
    [InlineData(400, "{\"error\":{\"message\":\"image_url is not supported for this model\"}}", "NotSupported")]
    [InlineData(400, "{\"error\":{\"message\":\"Vision input is not supported by this model.\"}}", "NotSupported")]
    [InlineData(400, "{\"error\":{\"message\":\"This is a text-only model and cannot process images.\"}}", "NotSupported")]
    [InlineData(400, "{\"error\":{\"message\":\"Invalid image data.\"}}", "Failed")]
    [InlineData(400, "{\"error\":{\"message\":\"image dimensions are too small\"}}", "Failed")]
    [InlineData(400, "{\"error\":{\"message\":\"Unsupported parameter: 'max_tokens' is not supported with this model. Use 'max_completion_tokens' instead.\"}}", "Failed")]
    [InlineData(400, "{\"error\":{\"message\":\"This model does not support streaming.\"}}", "Failed")]
    [InlineData(400, "{\"error\":{\"message\":\"图片格式不正确\"}}", "Failed")]
    [InlineData(400, "{\"error\":{\"message\":\"Bad request\"}}", "Failed")]
    [InlineData(401, "{\"error\":{\"message\":\"invalid api key\"}}", "Failed")]
    [InlineData(403, "", "Failed")]
    [InlineData(404, "{\"error\":{\"message\":\"model not found\"}}", "Failed")]
    [InlineData(429, "{\"error\":{\"message\":\"rate limited\"}}", "Failed")]
    [InlineData(500, "{\"error\":{\"message\":\"internal\"}}", "Failed")]
    [InlineData(503, "{\"error\":{\"message\":\"service unavailable\"}}", "Failed")]
    public void ClassifiesProbeResponses(int statusCode, string responseBody, string expectedOutcome)
    {
        AiMultimodalProbeResult result = AiModelMultimodalProbeService.ClassifyResponse(statusCode, responseBody);
        Assert.Equal(expectedOutcome, result.Outcome.ToString());
        if (expectedOutcome == "Failed")
        {
            Assert.False(string.IsNullOrWhiteSpace(result.FailureReason));
        }
        else
        {
            Assert.Null(result.FailureReason);
        }
    }

    /// <summary>验证两步确认的合并规则：不支持候选只有在纯文本请求成功时成立，纯文本也失败时降级为无法判定，其余结论不受确认结果影响。</summary>
    /// <param name="candidateOutcome">图片探针的候选分类名称。</param>
    /// <param name="textSucceeded">纯文本确认请求是否成功。</param>
    /// <param name="expectedOutcome">期望的最终分类名称。</param>
    [Theory]
    [InlineData("NotSupported", true, "NotSupported")]
    [InlineData("NotSupported", false, "Failed")]
    [InlineData("Supported", false, "Supported")]
    [InlineData("Failed", true, "Failed")]
    public void ResolvesFinalResultWithTextConfirmation(string candidateOutcome, bool textSucceeded, string expectedOutcome)
    {
        var candidate = new AiMultimodalProbeResult(
            Enum.Parse<AiMultimodalProbeOutcome>(candidateOutcome),
            candidateOutcome == "Failed" ? "第一步失败原因。" : null);
        AiMultimodalProbeResult final = AiModelMultimodalProbeService.ResolveFinalResult(candidate, textSucceeded);
        Assert.Equal(expectedOutcome, final.Outcome.ToString());
        if (expectedOutcome == "Failed")
        {
            Assert.False(string.IsNullOrWhiteSpace(final.FailureReason));
        }
    }

    /// <summary>验证检测端点按用户隔离、只在判定明确时写回开关和检测时间，且不泄露上游正文；不支持结论必须经过纯文本确认才落库。</summary>
    /// <param name="mode">要模拟的上游响应或归属场景。</param>
    /// <param name="expectedStatus">API 应返回的 HTTP 状态。</param>
    /// <param name="expectedCalls">实际允许的模型调用次数。</param>
    /// <param name="expectedMultimodal">检测后模型行应保存的多模态开关；不写回时与初始值相同。</param>
    /// <param name="expectedChecked">检测后模型行是否应有检测时间。</param>
    /// <returns>数据库、控制器与探针服务的验证任务。</returns>
    [Theory]
    [InlineData("supported", 200, 1, true, true)]
    [InlineData("not-supported", 200, 2, false, true)]
    [InlineData("weak-error", 400, 1, false, false)]
    [InlineData("endpoint-broken", 400, 2, false, false)]
    [InlineData("failed", 400, 1, false, false)]
    [InlineData("foreign", 404, 0, false, false)]
    [InlineData("unknown-model", 400, 0, false, false)]
    public async Task ProbeEndpointPersistsOnlyConclusiveResults(
        string mode,
        int expectedStatus,
        int expectedCalls,
        bool expectedMultimodal,
        bool expectedChecked)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var protection = new EphemeralDataProtectionProvider();
        var saved = new AiConfiguration
        {
            UserName = mode == "foreign" ? "bob" : "alice",
            Kind = "provider",
            Name = "模型服务",
            Url = "https://models.example/v1",
            Model = "vision-model",
            Secret = protection.CreateProtector("OpenOrders.AiSecrets.v1").Protect("saved-key"),
            Enabled = true,
            ProviderModels =
            [
                new AiProviderModel { Name = "vision-model", Multimodal = false },
                new AiProviderModel { Name = "text-model", Multimodal = false }
            ]
        };
        database.Add(saved);
        await database.SaveChangesAsync();
        using var handler = new ProbeHandler(mode);
        var probe = new AiModelMultimodalProbeService(
            new ClientFactory(handler),
            NullLogger<AiModelMultimodalProbeService>.Instance);
        var controller = new AiAssistantController(
            database,
            new ClientFactory(handler),
            protection,
            NullLogger<AiAssistantController>.Instance,
            multimodalProbe: probe)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.Name, "alice")], "test"))
                }
            }
        };
        string model = mode == "unknown-model" ? "ghost-model" : "vision-model";
        IActionResult action = await controller.ProbeMultimodal(
            new MultimodalProbeInput(saved.Id, model),
            CancellationToken.None);
        int status = action switch
        {
            ObjectResult result => result.StatusCode ?? 200,
            StatusCodeResult result => result.StatusCode,
            _ => throw new InvalidOperationException("非预期的控制器响应。")
        };
        Assert.Equal(expectedStatus, status);
        Assert.Equal(expectedCalls, handler.Calls);
        string response = action is ObjectResult body ? JsonSerializer.Serialize(body.Value) : "";
        Assert.DoesNotContain("saved-key", response);
        Assert.DoesNotContain("private-upstream-body", response);
        if (expectedStatus == 200)
        {
            using var result = JsonDocument.Parse(response);
            Assert.Equal(expectedMultimodal, result.RootElement.GetProperty("supported").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(result.RootElement.GetProperty("checkedUtc").GetString()));
        }

        if (expectedCalls > 0)
        {
            CapturedRequest first = handler.Requests[0];
            Assert.Equal("Bearer saved-key", first.Authorization);
            Assert.Equal("/v1/chat/completions", first.Path);
            Assert.DoesNotContain("max_tokens", first.Body);
            using var request = JsonDocument.Parse(first.Body);
            Assert.Equal("vision-model", request.RootElement.GetProperty("model").GetString());
            JsonElement content = request.RootElement
                .GetProperty("messages")[0]
                .GetProperty("content");
            Assert.Equal("text", content[0].GetProperty("type").GetString());
            Assert.Equal("Reply with the single word OK.", content[0].GetProperty("text").GetString());
            Assert.Equal("image_url", content[1].GetProperty("type").GetString());
            string imageUrl = content[1].GetProperty("image_url").GetProperty("url").GetString()!;
            Assert.StartsWith("data:image/png;base64,iVBORw0KGgo", imageUrl);
            byte[] png = Convert.FromBase64String(imageUrl["data:image/png;base64,".Length..]);
            Assert.Equal(64, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)));
            Assert.Equal(64, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
        }

        if (expectedCalls == 2)
        {
            Assert.DoesNotContain("image_url", handler.Requests[1].Body);
        }

        database.ChangeTracker.Clear();
        AiProviderModel row = await database.AiProviderModels
            .SingleAsync(item => item.AiConfigurationId == saved.Id && item.Name == "vision-model");
        Assert.Equal(expectedMultimodal, row.Multimodal);
        Assert.Equal(expectedChecked, row.MultimodalCheckedUtc.HasValue);
    }

    /// <summary>验证保存配置时只有被人工切换的多模态开关会写入确认时间，未变化的开关不刷新时间。</summary>
    /// <returns>保存打戳规则的验证任务。</returns>
    [Fact]
    public async Task SavingConfigurationStampsOnlyManuallyToggledModels()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var protection = new EphemeralDataProtectionProvider();
        var saved = new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "模型服务",
            Url = "https://models.example/v1",
            Model = "model-a",
            Enabled = true,
            ProviderModels =
            [
                new AiProviderModel { Name = "model-a", Multimodal = false },
                new AiProviderModel { Name = "model-b", Multimodal = true }
            ]
        };
        database.Add(saved);
        await database.SaveChangesAsync();
        using var handler = new ProbeHandler("supported");
        var controller = new AiAssistantController(
            database,
            new ClientFactory(handler),
            protection,
            NullLogger<AiAssistantController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.Name, "alice")], "test"))
                }
            }
        };
        var input = new ConfigurationInput(
            saved.Id, "provider", null, "模型服务", "https://models.example/v1",
            null, null, null, false, true, ["model-a", "model-b"], "model-a", ["model-a"]);
        IActionResult first = await controller.SaveConfiguration(input, CancellationToken.None);
        Assert.IsType<OkObjectResult>(first);
        database.ChangeTracker.Clear();
        AiProviderModel[] rows = await database.AiProviderModels
            .Where(item => item.AiConfigurationId == saved.Id)
            .OrderBy(item => item.Name)
            .ToArrayAsync();
        Assert.True(rows[0].Multimodal);
        Assert.NotNull(rows[0].MultimodalCheckedUtc);
        Assert.False(rows[1].Multimodal);
        Assert.NotNull(rows[1].MultimodalCheckedUtc);
        DateTime? firstStampA = rows[0].MultimodalCheckedUtc;
        DateTime? firstStampB = rows[1].MultimodalCheckedUtc;

        IActionResult second = await controller.SaveConfiguration(input, CancellationToken.None);
        Assert.IsType<OkObjectResult>(second);
        database.ChangeTracker.Clear();
        AiProviderModel[] savedRows = await database.AiProviderModels
            .Where(item => item.AiConfigurationId == saved.Id)
            .OrderBy(item => item.Name)
            .ToArrayAsync();
        Assert.Equal(firstStampA, savedRows[0].MultimodalCheckedUtc);
        Assert.Equal(firstStampB, savedRows[1].MultimodalCheckedUtc);
    }

    /// <summary>记录一次被捕获的模型请求，供断言协议形状。</summary>
    /// <param name="Authorization">请求携带的认证头。</param>
    /// <param name="Path">请求的绝对路径。</param>
    /// <param name="Body">请求正文。</param>
    private sealed record CapturedRequest(string? Authorization, string? Path, string Body);

    /// <summary>为探针服务提供不连接外网的同名客户端。</summary>
    /// <param name="handler">捕获请求及提供响应的替代处理器。</param>
    private sealed class ClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        /// <summary>返回共享替代处理器的新客户端，服务释放客户端不会释放测试处理器。</summary>
        /// <param name="name">应为 AiChat 的客户端名称。</param>
        /// <returns>不连接外网的 HTTP 客户端。</returns>
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("AiChat", name);
            return new HttpClient(handler, disposeHandler: false);
        }
    }

    /// <summary>捕获模型请求并按场景模拟支持、强信号不支持、弱错误和端点异常等上游响应；带图请求与纯文本确认请求分别作答。</summary>
    /// <param name="mode">本次响应场景。</param>
    private sealed class ProbeHandler(string mode) : HttpMessageHandler
    {
        /// <summary>模拟的正常完成响应正文。</summary>
        private const string CompletionBody = """{"id":"chatcmpl-test","object":"chat.completion","model":"vision-model","choices":[{"index":0,"message":{"role":"assistant","content":"OK"},"finish_reason":"stop"}]}""";

        /// <summary>模拟的强信号不支持响应正文。</summary>
        private const string StrongUnsupportedBody = """{"error":{"message":"This model does not support image inputs."}}""";

        /// <summary>模拟的弱信号错误响应正文，只抱怨图片数据本身。</summary>
        private const string WeakErrorBody = """{"error":{"message":"Invalid image data."}}""";

        /// <summary>模拟的服务异常响应正文，含不应泄露到界面的标记文本。</summary>
        private const string PrivateBody = """{"error":{"message":"private-upstream-body"}}""";

        /// <summary>已捕获的全部请求，按到达顺序保存。</summary>
        public List<CapturedRequest> Requests { get; } = [];

        /// <summary>实际 HTTP 调用次数，用于验证确认步数和没有隐式重试。</summary>
        public int Calls => Requests.Count;

        /// <summary>记录请求并按场景返回可预测的响应，不调用任何真实模型服务。</summary>
        /// <param name="request">探针服务创建的请求。</param>
        /// <param name="cancellationToken">本次调用的取消标记。</param>
        /// <returns>模拟 HTTP 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new CapturedRequest(
                request.Headers.Authorization?.ToString(),
                request.RequestUri!.AbsolutePath,
                body));
            bool hasImage = body.Contains("image_url", StringComparison.Ordinal);
            (HttpStatusCode status, string responseBody) = mode switch
            {
                "not-supported" => hasImage
                    ? (HttpStatusCode.BadRequest, StrongUnsupportedBody)
                    : (HttpStatusCode.OK, CompletionBody),
                "endpoint-broken" => hasImage
                    ? (HttpStatusCode.BadRequest, StrongUnsupportedBody)
                    : (HttpStatusCode.InternalServerError, PrivateBody),
                "weak-error" => (HttpStatusCode.BadRequest, WeakErrorBody),
                "failed" => (HttpStatusCode.InternalServerError, PrivateBody),
                _ => (HttpStatusCode.OK, CompletionBody)
            };
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            };
        }
    }
}
