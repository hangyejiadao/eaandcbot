using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenOrders.Data;
using OpenOrders.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 BotSharp 注册及官方提供器验证对话集成，不连接外部模型或交易服务。</summary>
public sealed class BotSharpChatTests
{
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
            Secret = protector.Protect("test-api-key")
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
        var result = await service.ChatAsync("alice", conversation.Id, configuration.Id, skill.Id, "现在的问题", CancellationToken.None);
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

    /// <summary>返回模型协议响应，并捕获经过 BotSharp 转换的请求。</summary>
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

        /// <summary>模拟官方客户端需要的模型响应，不产生外部调用。</summary>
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
            if (mode == "error")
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
            if (mode == "tools" && RequestCount == 1)
            {
                using var modelRequest = JsonDocument.Parse(LastBody);
                var toolName = modelRequest.RootElement.GetProperty("tools")[0].GetProperty("function").GetProperty("name").GetString();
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
                                    new { id = "call-one", type = "function", function = new { name = toolName, arguments = "{}" } },
                                    new { id = "call-two", type = "function", function = new { name = toolName, arguments = "{}" } }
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
