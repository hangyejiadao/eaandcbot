using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Controllers;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证订单管理的 MCP 结果解析别名容错、服务端聚合、入参校验与控制器行为；写操作只走假数据处理器。</summary>
public sealed class Mt5TradeManagementTests
{
    /// <summary>历史持仓实测形状的载荷：字符串票号、open_volume 等原始字段名。</summary>
    private const string PositionsPayload = """
        {"positions":[
          {"position_id":"123456","type":"buy","symbol":"XAUUSDm","magic_number":"10","open_time":"2026-10-26 09:15:30","open_volume":0.10,"open_price":4100.50,"current_price":4105.25,"stop_loss":4090.0,"take_profit":4130.0,"profit":47.50,"comment":"superea"},
          {"position_id":"123457","type":"sell","symbol":"XAUUSDm","magic_number":"10","open_time":"2026-10-26 09:20:00","open_volume":0.30,"open_price":4102.00,"current_price":4105.25,"stop_loss":4115.0,"take_profit":4070.0,"profit":-12.25,"comment":""}
        ],
        "orders":[
          {"ticket":"123458","type":"buy_limit","symbol":"XAUUSDm","magic_number":"0","setup_time":"2026-10-26 10:00:00","open_volume":0.20,"open_price":4080.0,"stop_loss":0,"take_profit":0,"comment":""}
        ]}
        """;

    /// <summary>账户工具实测形状的载荷。</summary>
    private const string AccountPayload = """
        {"account":{"server":"Exness-MT5Real5","login":12345678,"balance":10000.50,"margin":512.30,"margin_free":9523.45,"profit":35.25,"equity":10035.75,"currency":"USD"},"terminal":{"name":"MetaTrader 5"}}
        """;

    [Fact]
    public void ParsePositions_HistoricalShape_MapsAllFields()
    {
        JsonNode payload = WrapAsToolResult(PositionsPayload);

        JsonNode extracted = Mt5TradeManagementService.ExtractPayload(payload);
        IReadOnlyList<TradePositionDto> positions = Mt5TradeManagementService.ParsePositions(extracted);
        IReadOnlyList<TradePendingOrderDto> orders = Mt5TradeManagementService.ParseOrders(extracted);

        Assert.Equal(2, positions.Count);
        TradePositionDto first = positions[0];
        Assert.Equal("123456", first.Ticket);
        Assert.Equal("XAUUSDm", first.Symbol);
        Assert.Equal("buy", first.Type);
        Assert.Equal(0.10, first.Volume);
        Assert.Equal(4100.50, first.OpenPrice);
        Assert.Equal(4105.25, first.CurrentPrice);
        Assert.Equal(4090.0, first.StopLoss);
        Assert.Equal(4130.0, first.TakeProfit);
        Assert.Equal(47.50, first.Profit);
        Assert.Equal("2026-10-26 09:15:30", first.OpenTime);
        Assert.Equal("10", first.Magic);
        Assert.Equal("superea", first.Comment);
        Assert.Single(orders);
        Assert.Equal("123458", orders[0].Ticket);
        Assert.Equal("buy_limit", orders[0].Type);
        Assert.Equal(0.20, orders[0].Volume);
        Assert.Equal(4080.0, orders[0].Price);
        Assert.Equal("2026-10-26 10:00:00", orders[0].SetupTime);
    }

    [Fact]
    public void ParsePositions_AliasVariants_AreTolerated()
    {
        const string payloadJson = """
            {"positions":[
              {"ticket":777001,"type":"sell","symbol":"EURUSDm","volume":"0.25","price_open":1.08543,"current_price":1.086,"sl":1.09,"tp":1.08,"profit":"-6.40","magic":42,"time":1761451200}
            ],"orders":[]}
            """;
        JsonNode payload = JsonNode.Parse(payloadJson)!;

        IReadOnlyList<TradePositionDto> positions = Mt5TradeManagementService.ParsePositions(payload);

        Assert.Single(positions);
        TradePositionDto position = positions[0];
        Assert.Equal("777001", position.Ticket);
        Assert.Equal(0.25, position.Volume);
        Assert.Equal(1.08543, position.OpenPrice);
        Assert.Equal(1.086, position.CurrentPrice);
        Assert.Equal(1.09, position.StopLoss);
        Assert.Equal(1.08, position.TakeProfit);
        Assert.Equal(-6.40, position.Profit);
        Assert.Equal("42", position.Magic);
        string expectedTime = DateTimeOffset.FromUnixTimeSeconds(1761451200).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        Assert.Equal(expectedTime, position.OpenTime);
    }

    [Fact]
    public void ParsePositions_EmptyArrays_ReturnEmptyLists()
    {
        JsonNode payload = JsonNode.Parse("""{"positions":[],"orders":[]}""")!;

        Assert.Empty(Mt5TradeManagementService.ParsePositions(payload));
        Assert.Empty(Mt5TradeManagementService.ParseOrders(payload));
    }

    [Fact]
    public void ParseAccount_NumberLogin_BecomesText()
    {
        JsonNode payload = JsonNode.Parse(AccountPayload)!;

        TradeAccountDto account = Assert.IsType<TradeAccountDto>(Mt5TradeManagementService.ParseAccount(payload));

        Assert.Equal("Exness-MT5Real5", account.Server);
        Assert.Equal("12345678", account.Login);
        Assert.Equal(10000.50, account.Balance);
        Assert.Equal(10035.75, account.Equity);
        Assert.Equal(512.30, account.Margin);
        Assert.Equal(9523.45, account.MarginFree);
        Assert.Equal(35.25, account.Profit);
        Assert.Equal("USD", account.Currency);
    }

    [Fact]
    public void AggregatePositions_MixedDirections_SumsVolumesAndProfit()
    {
        var positions = new List<TradePositionDto>
        {
            new() { Type = "buy", Volume = 0.10, Profit = 12.50 },
            new() { Type = "buy", Volume = 0.25, Profit = -30.25 },
            new() { Type = "sell", Volume = 0.30, Profit = 100.00 }
        };

        TradeSummaryDto summary = Mt5TradeManagementService.AggregatePositions(positions);

        Assert.Equal(0.65, summary.TotalVolume);
        Assert.Equal(0.35, summary.BuyVolume);
        Assert.Equal(0.30, summary.SellVolume);
        Assert.Equal(82.25, summary.PositionsProfit);
    }

    [Theory]
    [InlineData("123456")]
    [InlineData(" 789 ")]
    public void ValidateTicket_DigitsOnly_Passes(string ticket)
    {
        Assert.Equal(ticket.Trim(), Mt5TradeManagementService.ValidateTicket(ticket));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("12a3")]
    [InlineData("12 3")]
    [InlineData(null)]
    public void ValidateTicket_NonDigits_Throws(string? ticket)
    {
        Assert.Throws<ArgumentException>(() => Mt5TradeManagementService.ValidateTicket(ticket));
    }

    [Fact]
    public void ValidateSlTp_BothNullOrNegativeOrNonFinite_Throws()
    {
        Assert.Throws<ArgumentException>(() => Mt5TradeManagementService.ValidateSlTp(null, null));
        Assert.Throws<ArgumentException>(() => Mt5TradeManagementService.ValidateSlTp(-0.5, null));
        Assert.Throws<ArgumentException>(() => Mt5TradeManagementService.ValidateSlTp(null, double.NaN));
        Assert.Throws<ArgumentException>(() => Mt5TradeManagementService.ValidateSlTp(double.PositiveInfinity, null));
    }

    [Fact]
    public void ValidateSlTp_ZeroMeansClear_AndSingleValue_Passes()
    {
        Mt5TradeManagementService.ValidateSlTp(0, null);
        Mt5TradeManagementService.ValidateSlTp(null, 4130.5);
        Mt5TradeManagementService.ValidateSlTp(4090.0, 4130.0);
    }

    [Fact]
    public async Task Overview_ThroughFakeMcp_ReturnsAccountPositionsAndAggregates()
    {
        var handler = new FakeTradeMcpHandler();
        var factory = new TestHttpClientFactory(handler);
        await using OpenOrdersDbContext db = await CreateDatabaseAsync();
        TradeManagementController controller = CreateController(db, factory);

        IActionResult result = await controller.Overview(CancellationToken.None);

        var json = JsonSerializer.SerializeToElement(
            Assert.IsAssignableFrom<ObjectResult>(result).Value!,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (json.TryGetProperty("error", out JsonElement error))
        {
            Assert.Fail(error.GetString());
        }
        JsonElement account = json.GetProperty("account");
        Assert.Equal("12345678", account.GetProperty("login").GetString());
        Assert.Equal(10000.50, account.GetProperty("balance").GetDouble());
        Assert.Equal(0.40, json.GetProperty("totalVolume").GetDouble());
        Assert.Equal(0.10, json.GetProperty("buyVolume").GetDouble());
        Assert.Equal(0.30, json.GetProperty("sellVolume").GetDouble());
        Assert.Equal(35.25, json.GetProperty("positionsProfit").GetDouble());
        JsonElement firstPosition = json.GetProperty("positions")[0];
        Assert.Equal("123456", firstPosition.GetProperty("ticket").GetString());
        Assert.Equal("10", firstPosition.GetProperty("magic").GetString());
        Assert.Equal("buy_limit", json.GetProperty("orders")[0].GetProperty("type").GetString());
        Assert.Equal("Bearer unit-test-token", handler.Authorization);
        Assert.Contains("get_trading_account_info", handler.ToolCalls);
        Assert.Contains("get_trading_open_positions", handler.ToolCalls);
    }

    [Fact]
    public async Task ModifySlTp_BothNull_ReturnsBadRequestWithoutCallingMcp()
    {
        var handler = new FakeTradeMcpHandler();
        var factory = new TestHttpClientFactory(handler);
        await using OpenOrdersDbContext db = await CreateDatabaseAsync();
        TradeManagementController controller = CreateController(db, factory);
        var input = new ModifySlTpInput { Symbol = "XAUUSDm", Ticket = "123456", TicketKind = "position", Sl = null, Tp = null };

        IActionResult result = await controller.ModifySlTp(input, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(handler.ToolCalls);
    }

    [Fact]
    public async Task Close_BadTicket_ReturnsBadRequestWithoutCallingMcp()
    {
        var handler = new FakeTradeMcpHandler();
        var factory = new TestHttpClientFactory(handler);
        await using OpenOrdersDbContext db = await CreateDatabaseAsync();
        TradeManagementController controller = CreateController(db, factory);
        var input = new ClosePositionInput { Symbol = "XAUUSDm", PositionTicket = "12a3" };

        IActionResult result = await controller.Close(input, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(handler.ToolCalls);
    }

    /// <summary>把业务载荷包装成 MCP 工具结果的 content 文本结构。</summary>
    /// <param name="payloadJson">业务载荷 JSON 文本。</param>
    /// <returns>工具结果节点。</returns>
    private static JsonNode WrapAsToolResult(string payloadJson)
    {
        var envelope = new
        {
            content = new[] { new { type = "text", text = payloadJson } },
            isError = false
        };
        return JsonNode.Parse(JsonSerializer.Serialize(envelope))!;
    }

    /// <summary>创建带一条已启用 MT5 MCP 配置的内存数据库。</summary>
    /// <returns>已初始化的数据库上下文。</returns>
    private static async Task<OpenOrdersDbContext> CreateDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
            .UseSqlite("Data Source=:memory:").Options;
        var db = new OpenOrdersDbContext(options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        db.AiConfigurations.Add(new AiConfiguration
        {
            UserName = "admin",
            Kind = "mcp",
            Type = "http",
            Name = "mt5",
            Url = "http://127.0.0.1:22346/mcp",
            Secret = "unit-test-token",
            Enabled = true
        });
        await db.SaveChangesAsync();
        return db;
    }

    /// <summary>组装带真实服务与假 MCP 传输的控制器。</summary>
    /// <param name="db">内存数据库。</param>
    /// <param name="factory">返回共享 HttpClient 的工厂替身。</param>
    /// <returns>已设置当前用户的控制器。</returns>
    private static TradeManagementController CreateController(OpenOrdersDbContext db, IHttpClientFactory factory)
    {
        var service = new Mt5TradeManagementService(
            db,
            new McpClientService(factory),
            DataProtectionProvider.Create("OpenOrders.Tests"),
            NullLogger<Mt5TradeManagementService>.Instance);
        var controller = new TradeManagementController(service, NullLogger<TradeManagementController>.Instance);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "admin") }, "test"))
            }
        };
        return controller;
    }

    /// <summary>把假处理器暴露给 McpClientService 的测试工厂；每次创建新客户端且不释放共享处理器，模拟真实工厂行为。</summary>
    /// <param name="handler">假 MCP 处理器。</param>
    private sealed class TestHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        /// <summary>忽略客户端名称，返回绑定同一假处理器的新客户端。</summary>
        /// <param name="name">客户端名称。</param>
        /// <returns>新测试客户端。</returns>
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    /// <summary>模拟 MT5 MCP 的假传输：按方法与工具名返回固定载荷，全程不接触真实账户。</summary>
    private sealed class FakeTradeMcpHandler : HttpMessageHandler
    {
        /// <summary>获取最近一次请求的授权头，用于核对令牌读取路径。</summary>
        public string? Authorization { get; private set; }

        /// <summary>获取已经实际调用过的工具名称列表。</summary>
        public List<string> ToolCalls { get; } = [];

        /// <summary>按 JSON-RPC 方法返回初始化、工具发现与工具调用的固定响应。</summary>
        /// <param name="request">MCP 请求。</param>
        /// <param name="cancellationToken">请求取消标记。</param>
        /// <returns>模拟的 MCP 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorization = request.Headers.Authorization?.ToString();
            using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var method = document.RootElement.GetProperty("method").GetString()!;
            var id = document.RootElement.TryGetProperty("id", out var idElement) ? idElement.GetInt32() : 0;
            object? result = method switch
            {
                "initialize" => new { protocolVersion = "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "fake-mt5", version = "1" } },
                "tools/list" => new
                {
                    tools = new[]
                    {
                        new { name = "get_trading_account_info", description = "Account", inputSchema = new { type = "object" } },
                        new { name = "get_trading_open_positions", description = "Positions", inputSchema = new { type = "object" } },
                        new { name = "trade_close_single_position", description = "Close", inputSchema = new { type = "object" } },
                        new { name = "trade_modify_sl_tp", description = "Modify", inputSchema = new { type = "object" } },
                        new { name = "trade_delete_order", description = "Delete", inputSchema = new { type = "object" } }
                    }
                },
                "tools/call" => BuildToolResult(document.RootElement),
                _ => null
            };
            if (method == "notifications/initialized")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("", Encoding.UTF8, "application/json")
                };
            }

            var envelope = new { jsonrpc = "2.0", id, result };
            var body = $"event: message\ndata: {JsonSerializer.Serialize(envelope)}\n\n";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "text/event-stream")
            };
        }

        /// <summary>按工具名构造工具调用结果，并记录调用过的工具名。</summary>
        /// <param name="root">JSON-RPC 请求根元素。</param>
        /// <returns>工具结果对象。</returns>
        private object BuildToolResult(JsonElement root)
        {
            var name = root.GetProperty("params").GetProperty("name").GetString()!;
            ToolCalls.Add(name);
            var text = name switch
            {
                "get_trading_account_info" => AccountPayload,
                "get_trading_open_positions" => PositionsPayload,
                _ => "{\"success\":true}"
            };
            return new
            {
                content = new[] { new { type = "text", text } },
                isError = false
            };
        }
    }
}
