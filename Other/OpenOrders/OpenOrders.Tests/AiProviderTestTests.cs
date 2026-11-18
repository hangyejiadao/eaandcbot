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
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Controllers;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Pages;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用真实 SQLite 和模型 SDK 配合替代 HTTP 验证模型测试，不调用外部模型。</summary>
public sealed class AiProviderTestTests
{
    /// <summary>验证表单测试、凭证规则、用户隔离、安全错误以及无持久化副作用。</summary>
    /// <param name="mode">要模拟的表单或上游响应场景。</param>
    /// <param name="expectedStatus">API 应返回的 HTTP 状态。</param>
    /// <param name="expectedCalls">实际允许的模型调用次数。</param>
    /// <param name="expectedKey">模型请求应使用的认证值，未调用时为空。</param>
    /// <returns>数据库、控制器与真实 SDK 的验证任务。</returns>
    [Theory]
    [InlineData("new", 200, 1, "draft-key")]
    [InlineData("saved", 200, 1, "saved-key")]
    [InlineData("override", 200, 1, "draft-key")]
    [InlineData("clear", 200, 1, "not-required")]
    [InlineData("clear-with-new", 200, 1, "draft-key")]
    [InlineData("anonymous", 200, 1, "not-required")]
    [InlineData("disabled", 200, 1, "saved-key")]
    [InlineData("foreign", 404, 0, "")]
    [InlineData("wrong-kind", 404, 0, "")]
    [InlineData("missing", 404, 0, "")]
    [InlineData("invalid-url", 400, 0, "")]
    [InlineData("invalid-model", 400, 0, "")]
    [InlineData("invalid-key", 400, 0, "")]
    [InlineData("invalid-secret", 400, 0, "")]
    [InlineData("unauthorized", 502, 1, "saved-key")]
    [InlineData("limited", 502, 1, "saved-key")]
    [InlineData("empty", 502, 1, "saved-key")]
    [InlineData("malformed", 502, 1, "saved-key")]
    [InlineData("cancel", 504, 1, "saved-key")]
    [InlineData("network", 502, 1, "saved-key")]
    public async Task TestsDraftWithoutSavingOrLeakingSecrets(
        string mode,
        int expectedStatus,
        int expectedCalls,
        string expectedKey)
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
            Kind = mode == "wrong-kind" ? "mcp" : "provider",
            Name = "已保存模型",
            Url = "https://saved.example/v1",
            Model = "saved-model",
            Secret = mode == "invalid-secret"
                ? "CfDJ8-invalid-ciphertext"
                : protection.CreateProtector("OpenOrders.AiSecrets.v1").Protect("saved-key"),
            Enabled = mode != "disabled"
        };
        database.Add(saved);
        await database.SaveChangesAsync();
        string originalSecret = saved.Secret;
        using var handler = new ModelHandler(mode);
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
        int id = mode is "new" or "anonymous" ? 0 : saved.Id;
        if (mode == "missing")
        {
            id = int.MaxValue;
        }

        string url = mode == "invalid-url"
            ? "https://draft.example/v1?api_key=private"
            : "https://draft.example/custom/chat/completions";
        string model = mode == "invalid-model" ? " " : "draft-model";
        string? key = mode is "new" or "override" or "clear-with-new" ? "Bearer draft-key" : "";
        if (mode == "invalid-key")
        {
            key = new string('x', 4001);
        }

        IActionResult action = await controller.TestProvider(
            new ProviderTestInput(id, url, model, key, mode is "clear" or "clear-with-new"),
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
        Assert.DoesNotContain("draft-key", response);
        Assert.DoesNotContain("private-upstream-body", response);
        if (expectedStatus == 200)
        {
            using var result = JsonDocument.Parse(response);
            Assert.True(result.RootElement.GetProperty("success").GetBoolean());
            Assert.True(result.RootElement.GetProperty("elapsedMilliseconds").GetInt64() >= 0);
        }

        if (expectedCalls > 0)
        {
            Assert.Equal("Bearer " + expectedKey, handler.Authorization);
            Assert.Equal("/custom/chat/completions", handler.Path);
            using var request = JsonDocument.Parse(handler.Body);
            Assert.Equal("draft-model", request.RootElement.GetProperty("model").GetString());
            Assert.Single(request.RootElement.GetProperty("messages").EnumerateArray());
            Assert.False(request.RootElement.TryGetProperty("tools", out _));
        }

        database.ChangeTracker.Clear();
        var unchanged = await database.AiConfigurations.SingleAsync();
        Assert.Equal("saved-model", unchanged.Model);
        Assert.Equal("https://saved.example/v1", unchanged.Url);
        Assert.Equal(originalSecret, unchanged.Secret);
        Assert.Empty(await database.AiConversations.ToListAsync());
        Assert.Empty(await database.AiMessages.ToListAsync());
    }

    /// <summary>验证多选模型保存到同一个地址项目，并允许相同地址建多个项目、同时启用多个项目。</summary>
    /// <returns>一对多模型写入及同址多项目验证任务。</returns>
    [Fact]
    public async Task SavesSelectedModelsAsProjectChildrenAndAllowsSameUrlAndMultipleEnabled()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var protection = new EphemeralDataProtectionProvider();
        database.AiConfigurations.Add(new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "旧项目",
            Url = "https://old.example/v1",
            Model = "old-model",
            Enabled = true
        });
        await database.SaveChangesAsync();
        using var handler = new ModelHandler("new");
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

        IActionResult action = await controller.SaveConfiguration(
            new ConfigurationInput(0, "provider", null, "批量模型", "https://models.example/v1",
                null, null, "private-key", false, true, ["model-b", "model-a", "model-b"], "model-a"),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(action);
        database.ChangeTracker.Clear();
        var project = await database.AiConfigurations
            .Include(item => item.ProviderModels)
            .SingleAsync(item => item.Name == "批量模型");
        Assert.Equal("model-a", project.Model);
        Assert.Equal(["model-a", "model-b"], project.ProviderModels
            .OrderBy(item => item.Name).Select(item => item.Name).ToArray());
        Assert.Equal("https://models.example/v1", project.Url);
        Assert.True(project.Enabled);
        Assert.DoesNotContain("private-key", project.Secret);
        Assert.True((await database.AiConfigurations.SingleAsync(item => item.Name == "旧项目")).Enabled);
        Assert.Equal(2, await database.AiConfigurations.CountAsync(item =>
            item.UserName == "alice" && item.Kind == "provider" && item.Enabled));

        database.ChangeTracker.Clear();
        IActionResult sameUrl = await controller.SaveConfiguration(
            new ConfigurationInput(0, "provider", null, "同地址项目", "https://models.example/v1",
                null, null, null, false, false, ["model-c"], "model-c"),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(sameUrl);
        Assert.Equal(2, await database.AiConfigurations.CountAsync(item =>
            item.UserName == "alice" && item.Kind == "provider" && item.Url == "https://models.example/v1"));

        database.ChangeTracker.Clear();
        var oldProject = await database.AiConfigurations.SingleAsync(item => item.Name == "旧项目");
        IActionResult reactivate = await controller.SaveConfiguration(
            new ConfigurationInput(oldProject.Id, "provider", null, oldProject.Name, oldProject.Url,
                null, null, null, false, true, ["old-model"], "old-model"),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(reactivate);
        database.ChangeTracker.Clear();
        Assert.True((await database.AiConfigurations.SingleAsync(item => item.Name == "旧项目")).Enabled);
        Assert.True((await database.AiConfigurations.SingleAsync(item => item.Name == "批量模型")).Enabled);
        Assert.Equal(2, await database.AiConfigurations.CountAsync(item =>
            item.UserName == "alice" && item.Kind == "provider" && item.Enabled));
    }

    /// <summary>验证页面测试处理器转发原表单和认证 Cookie，并保留 API 错误状态。</summary>
    /// <returns>页面代理的异步协议验证任务。</returns>
    [Fact]
    public async Task PageForwardsDraftAndPreservesApiStatus()
    {
        using var handler = new ModelHandler("proxy");
        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.example/")
        };
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "auth=test-cookie";
        var api = new OpenOrdersApiClient(http, new HttpContextAccessor { HttpContext = context });
        var page = new AiAssistantModel(api)
        {
            PageContext = new PageContext { HttpContext = context }
        };
        using var input = JsonDocument.Parse("""{"id":0,"url":"https://draft.example/v1","model":"draft-model","apiKey":"draft-key","clearSecret":false}""");
        var result = Assert.IsType<ContentResult>(
            await page.OnPostTestProviderAsync(input.RootElement, CancellationToken.None));
        Assert.Equal(502, result.StatusCode);
        Assert.Equal("/api/ai-assistant/provider/test", handler.Path);
        Assert.Equal("auth=test-cookie", handler.Cookie);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        using var request = JsonDocument.Parse(handler.Body);
        Assert.Equal("draft-model", request.RootElement.GetProperty("model").GetString());
        Assert.Contains("proxy-error", result.Content);
    }

    /// <summary>验证页面模型列表处理器转发表单内容、认证 Cookie 和 API 路径。</summary>
    /// <returns>页面模型列表代理验证任务。</returns>
    [Fact]
    public async Task PageForwardsModelListRequest()
    {
        using var handler = new ModelListHandler();
        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.example/")
        };
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "auth=test-cookie";
        var api = new OpenOrdersApiClient(http, new HttpContextAccessor { HttpContext = context });
        var page = new AiAssistantModel(api)
        {
            PageContext = new PageContext { HttpContext = context }
        };
        using var input = JsonDocument.Parse("""{"id":0,"url":"https://draft.example/v1","apiKey":"draft-key","clearSecret":false}""");
        var result = Assert.IsType<ContentResult>(
            await page.OnPostLoadModelsAsync(input.RootElement, CancellationToken.None));
        Assert.Equal("/api/ai-assistant/provider/models", handler.Path);
        Assert.Equal("auth=test-cookie", handler.Cookie);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        using var request = JsonDocument.Parse(handler.Body);
        Assert.Equal("https://draft.example/v1", request.RootElement.GetProperty("url").GetString());
        Assert.Contains("model-a", result.Content);
    }

    /// <summary>验证模型列表按已保存地址和密钥读取，并兼容对象响应、去重和排序。</summary>
    /// <returns>模型列表、请求地址和认证头验证任务。</returns>
    [Fact]
    public async Task LoadsModelsFromSavedProviderAddress()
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
            Secret = protection.CreateProtector("OpenOrders.AiSecrets.v1").Protect("saved-key"),
            Enabled = true
        };
        database.Add(saved);
        await database.SaveChangesAsync();
        using var handler = new ModelListHandler();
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

        IActionResult action = await controller.ListProviderModels(
            new ProviderModelsInput(saved.Id, saved.Url + "/models", null, false),
            CancellationToken.None);
        var result = Assert.IsType<OkObjectResult>(action);
        using var response = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        string[] models = response.RootElement.GetProperty("models")
            .EnumerateArray().Select(item => item.GetString()!).ToArray();
        Assert.Equal(["model-a", "model-b", "model-c"], models);
        Assert.Equal(HttpMethod.Get, handler.Method);
        Assert.Equal("/v1/models", handler.Path);
        Assert.Equal("Bearer saved-key", handler.Authorization);
    }

    /// <summary>为真实模型 SDK 提供不连接外网的同名客户端。</summary>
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

    /// <summary>捕获 SDK 请求并模拟成功、协议错误、认证失败、取消和网络故障。</summary>
    /// <param name="mode">本次响应场景。</param>
    private sealed class ModelHandler(string mode) : HttpMessageHandler
    {
        /// <summary>实际 HTTP 调用次数，用于验证未越权且没有隐式重试。</summary>
        public int Calls { get; private set; }

        /// <summary>最后请求的认证头，仅用于内存断言。</summary>
        public string? Authorization { get; private set; }

        /// <summary>最后请求的绝对路径。</summary>
        public string? Path { get; private set; }

        /// <summary>最后请求正文，仅用于验证协议，不写日志。</summary>
        public string Body { get; private set; } = "";

        /// <summary>页面转发的认证 Cookie。</summary>
        public string? Cookie { get; private set; }

        /// <summary>提供可预测模型响应并记录请求，不调用任何真实模型服务。</summary>
        /// <param name="request">SDK 或页面代理创建的请求。</param>
        /// <param name="cancellationToken">本次调用的取消标记。</param>
        /// <returns>模拟 HTTP 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            Authorization = request.Headers.Authorization?.ToString();
            Path = request.RequestUri!.AbsolutePath;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Cookie = request.Headers.TryGetValues("Cookie", out var cookies) ? string.Join(";", cookies) : null;
            if (mode == "cancel")
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (mode == "network")
            {
                throw new HttpRequestException("private-upstream-body saved-key");
            }

            HttpStatusCode status = mode switch
            {
                "unauthorized" => HttpStatusCode.Unauthorized,
                "limited" => HttpStatusCode.TooManyRequests,
                "proxy" => HttpStatusCode.BadGateway,
                _ => HttpStatusCode.OK
            };
            string body = mode switch
            {
                "unauthorized" or "limited" => """{"error":{"message":"private-upstream-body saved-key","type":"authentication_error"}}""",
                "proxy" => """{"error":"proxy-error"}""",
                "malformed" => "not-json private-upstream-body saved-key",
                _ => JsonSerializer.Serialize(new
                {
                    id = "test-connection",
                    @object = "chat.completion",
                    created = 1700000000,
                    model = "draft-model",
                    choices = new[]
                    {
                        new
                        {
                            index = 0,
                            finish_reason = "stop",
                            message = new { role = "assistant", content = mode == "empty" ? "" : "OK" }
                        }
                    }
                })
            };
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }

    /// <summary>返回多种常见模型数组形态并捕获请求地址和认证头。</summary>
    private sealed class ModelListHandler : HttpMessageHandler
    {
        /// <summary>获取实际 HTTP 方法。</summary>
        public HttpMethod? Method { get; private set; }

        /// <summary>获取实际请求路径。</summary>
        public string? Path { get; private set; }

        /// <summary>获取实际认证头。</summary>
        public string? Authorization { get; private set; }

        /// <summary>获取认证 Cookie。</summary>
        public string? Cookie { get; private set; }

        /// <summary>获取请求正文。</summary>
        public string Body { get; private set; } = "";

        /// <summary>返回包含对象、字符串和重复项的模型列表。</summary>
        /// <param name="request">模型列表请求。</param>
        /// <param name="cancellationToken">取消标记。</param>
        /// <returns>固定 JSON 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Method = request.Method;
            Path = request.RequestUri?.AbsolutePath;
            Authorization = request.Headers.Authorization?.ToString();
            Cookie = request.Headers.TryGetValues("Cookie", out var cookies)
                ? string.Join(";", cookies)
                : null;
            Body = request.Content == null
                ? ""
                : await request.Content.ReadAsStringAsync(cancellationToken);
            const string responseBody = """{"data":[{"id":"model-b"},{"id":"model-a"},{"name":"model-c"},"model-a"]}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            };
        }
    }
}
