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

/// <summary>验证多模态探针的响应分类、请求载荷、端点持久化与人工切换开关的确认时间。</summary>
public sealed class AiMultimodalProbeTests
{
    /// <summary>验证探针响应按状态码和错误语义分类，只有明确结论才允许写回开关。</summary>
    /// <param name="statusCode">模拟的 HTTP 状态码。</param>
    /// <param name="responseBody">模拟的响应正文。</param>
    /// <param name="expectedOutcome">期望的判定分类名称。</param>
    [Theory]
    [InlineData(200, "{\"choices\":[{\"message\":{\"content\":\"OK\"}}]}", "Supported")]
    [InlineData(200, "{\"id\":\"x\"}", "Failed")]
    [InlineData(200, "not-json", "Failed")]
    [InlineData(200, "", "Failed")]
    [InlineData(400, "{\"error\":{\"message\":\"This model does not support image inputs.\"}}", "NotSupported")]
    [InlineData(400, "{\"error\":{\"message\":\"该模型不支持图片输入\"}}", "NotSupported")]
    [InlineData(400, "{\"error\":{\"message\":\"Unknown parameter: foo\"}}", "Failed")]
    [InlineData(401, "{\"error\":{\"message\":\"invalid api key\"}}", "Failed")]
    [InlineData(403, "", "Failed")]
    [InlineData(404, "{\"error\":{\"message\":\"model not found\"}}", "Failed")]
    [InlineData(429, "{\"error\":{\"message\":\"rate limited\"}}", "Failed")]
    [InlineData(500, "{\"error\":{\"message\":\"internal\"}}", "Failed")]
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

    /// <summary>验证探针请求正文只包含一句固定文本、一张 1×1 透明图和很小的输出上限。</summary>
    [Fact]
    public void BuildsMinimalProbePayloadWithImage()
    {
        using var document = JsonDocument.Parse(AiModelMultimodalProbeService.BuildProbePayload("vision-model"));
        JsonElement root = document.RootElement;
        Assert.Equal("vision-model", root.GetProperty("model").GetString());
        Assert.Equal(8, root.GetProperty("max_tokens").GetInt32());
        JsonElement message = Assert.Single(root.GetProperty("messages").EnumerateArray());
        JsonElement content = message.GetProperty("content");
        Assert.Equal("text", content[0].GetProperty("type").GetString());
        Assert.Equal("Reply with the single word OK.", content[0].GetProperty("text").GetString());
        Assert.Equal("image_url", content[1].GetProperty("type").GetString());
        Assert.StartsWith(
            "data:image/png;base64,iVBORw0KGgo",
            content[1].GetProperty("image_url").GetProperty("url").GetString());
    }

    /// <summary>验证检测端点按用户隔离、只在判定明确时写回开关和检测时间，且不泄露上游正文。</summary>
    /// <param name="mode">要模拟的上游响应或归属场景。</param>
    /// <param name="expectedStatus">API 应返回的 HTTP 状态。</param>
    /// <param name="expectedCalls">实际允许的模型调用次数。</param>
    /// <param name="expectedMultimodal">检测后模型行应保存的多模态开关；不写回时与初始值相同。</param>
    /// <param name="expectedChecked">检测后模型行是否应有检测时间。</param>
    /// <returns>数据库、控制器与探针服务的验证任务。</returns>
    [Theory]
    [InlineData("supported", 200, 1, true, true)]
    [InlineData("not-supported", 200, 1, false, true)]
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
            Assert.Equal("Bearer saved-key", handler.Authorization);
            Assert.Equal("/v1/chat/completions", handler.Path);
            using var request = JsonDocument.Parse(handler.Body);
            Assert.Equal("vision-model", request.RootElement.GetProperty("model").GetString());
            JsonElement content = request.RootElement
                .GetProperty("messages")[0]
                .GetProperty("content");
            Assert.Equal("image_url", content[1].GetProperty("type").GetString());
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

    /// <summary>捕获探针请求并模拟支持、不支持和服务异常三种上游响应。</summary>
    /// <param name="mode">本次响应场景。</param>
    private sealed class ProbeHandler(string mode) : HttpMessageHandler
    {
        /// <summary>实际 HTTP 调用次数，用于验证未越权且没有隐式重试。</summary>
        public int Calls { get; private set; }

        /// <summary>最后请求的认证头，仅用于内存断言。</summary>
        public string? Authorization { get; private set; }

        /// <summary>最后请求的绝对路径。</summary>
        public string? Path { get; private set; }

        /// <summary>最后请求正文，仅用于验证协议，不写日志。</summary>
        public string Body { get; private set; } = "";

        /// <summary>记录请求并返回可预测的探针响应，不调用任何真实模型服务。</summary>
        /// <param name="request">探针服务创建的请求。</param>
        /// <param name="cancellationToken">本次调用的取消标记。</param>
        /// <returns>模拟 HTTP 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            Authorization = request.Headers.Authorization?.ToString();
            Path = request.RequestUri!.AbsolutePath;
            Body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            HttpStatusCode status = mode switch
            {
                "not-supported" => HttpStatusCode.BadRequest,
                "failed" => HttpStatusCode.InternalServerError,
                _ => HttpStatusCode.OK
            };
            string body = mode switch
            {
                "not-supported" => """{"error":{"message":"This model does not support image inputs."}}""",
                "failed" => """{"error":{"message":"private-upstream-body"}}""",
                _ => """{"id":"chatcmpl-test","object":"chat.completion","choices":[{"index":0,"message":{"role":"assistant","content":"OK"},"finish_reason":"stop"}]}"""
            };
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }
}
