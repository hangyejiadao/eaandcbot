using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Api.Controllers;
using Xunit;

namespace OpenOrders.Tests;

public sealed class McpCallTests
{
    [Fact]
    public async Task TestTerminalMcp_UsesConfigurationJson()
    {
        const string configurationJson = """
            {
              "Id": 2,
              "UserName": "admin",
              "Kind": "mcp",
              "Name": "terminal",
              "Url": "http://127.0.0.1:22346/mcp",
              "Model": "",
              "Secret": "unit-test-token",
              "Content": "直接导入 MT5 MCP：terminal",
              "Enabled": true
            }
            """;
        var configuration = JsonSerializer.Deserialize<AiConfiguration>(configurationJson)
            ?? throw new InvalidOperationException("无法解析 MCP 配置 JSON");

        var handler = new FakeMcpHandler();
        using var http = new HttpClient(handler);
        var factory = new TestHttpClientFactory(http);
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
            .UseSqlite("Data Source=:memory:").Options;
        await using var db = new OpenOrdersDbContext(options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        db.AiConfigurations.Add(configuration);
        await db.SaveChangesAsync();
        var savedConfiguration = await db.AiConfigurations.SingleAsync();

        var controller = CreateController(db, factory);
        var result = await controller.TestMcp(new ItemInput(savedConfiguration.Id, "mcp"), CancellationToken.None);
        var json = JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<ObjectResult>(result).Value!);

        Assert.False(json.TryGetProperty("error", out _), json.ToString());
        Assert.Equal(configuration.Url, handler.RequestUri);
        Assert.Equal("2025-06-18", json.GetProperty("protocolVersion").GetString());
        Assert.Equal("demo_tool", json.GetProperty("tools")[0].GetProperty("name").GetString());
        Assert.Equal("Bearer unit-test-token", handler.Authorization);
        Assert.Equal(new[] { "initialize", "notifications/initialized", "tools/list" }, handler.Methods);
    }

    [Theory]
    [InlineData("metaeditor", "http://127.0.0.1:22345/mcp", "DMUodr6ZV3EfKcf5tlwLx4rpErJ9ZKjqgXfEyKl1eJ")]
    [InlineData("terminal", "http://127.0.0.1:22346/mcp", "DMUodr6ZV3EfKcf5tlwLx4rpErJ9ZKjqgXfEyKl1eJ")]
    [InlineData("marketdata", "https://www.metatrader.com/mcp", "mq-a381ddbe4473ee5e9ea59e38d5308d45")]
    public async Task TestMcp_InitializesNegotiatesProtocolAndListsTools(string name, string url, string token)
    {
        var handler = new FakeMcpHandler();
        using var http = new HttpClient(handler);
        var factory = new TestHttpClientFactory(http);
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
            .UseSqlite("Data Source=:memory:").Options;
        await using var db = new OpenOrdersDbContext(options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        db.AiConfigurations.Add(new AiConfiguration
        {
            UserName = "admin", Kind = "mcp", Name = name, Url = url,
            Secret = token, Enabled = true
        });
        await db.SaveChangesAsync();

        var controller = CreateController(db, factory);

        var result = await controller.TestMcp(new ItemInput(1, "mcp"), CancellationToken.None);
        var json = JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<ObjectResult>(result).Value!);

        Assert.Equal("2025-06-18", json.GetProperty("protocolVersion").GetString());
        Assert.Equal("demo_tool", json.GetProperty("tools")[0].GetProperty("name").GetString());
        Assert.Equal($"Bearer {token}", handler.Authorization);
        Assert.All(handler.ProtocolVersions, value => Assert.Equal("2025-06-18", value));
        Assert.Equal(new[] { "initialize", "notifications/initialized", "tools/list" }, handler.Methods);
    }

    private static AiAssistantController CreateController(OpenOrdersDbContext db, IHttpClientFactory factory)
    {
        var controller = new AiAssistantController(
            db,
            factory,
            DataProtectionProvider.Create("OpenOrders.Tests"),
            NullLogger<AiAssistantController>.Instance);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "admin") }, "test"))
            }
        };
        return controller;
    }

    private sealed class TestHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class FakeMcpHandler : HttpMessageHandler
    {
        public string? Authorization { get; private set; }
        public string? RequestUri { get; private set; }
        public List<string> Methods { get; } = [];
        public List<string> ProtocolVersions { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri?.ToString();
            Authorization = request.Headers.Authorization?.ToString();
            ProtocolVersions.Add(request.Headers.GetValues("MCP-Protocol-Version").Single());
            using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var method = document.RootElement.GetProperty("method").GetString()!;
            Methods.Add(method);
            var id = document.RootElement.TryGetProperty("id", out var idElement) ? idElement.GetInt32() : 0;
            var body = method switch
            {
                "initialize" => $"event: message\ndata: {{\"jsonrpc\":\"2.0\",\"id\":{id},\"result\":{{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{{\"tools\":{{}}}},\"serverInfo\":{{\"name\":\"fake\",\"version\":\"1\"}}}}}}\n\n",
                "tools/list" => $"event: message\ndata: {{\"jsonrpc\":\"2.0\",\"id\":{id},\"result\":{{\"tools\":[{{\"name\":\"demo_tool\",\"description\":\"Demo\",\"inputSchema\":{{\"type\":\"object\"}}}}]}}}}\n\n",
                _ => ""
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, method == "notifications/initialized" ? "application/json" : "text/event-stream")
            };
        }
    }
}
