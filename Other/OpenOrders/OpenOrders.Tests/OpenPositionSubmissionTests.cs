using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Controllers;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用进程内 EA 替身及真实 SQLite 验证开仓 API 的记录保存，绝不连接真实交易终端。</summary>
public sealed class OpenPositionSubmissionTests
{
    /// <summary>空白消息面可持久化；复盘写入失败时保留 EA 结果并明确提示不要重复提交。</summary>
    /// <param name="operation">模拟买入或卖出操作。</param>
    /// <param name="news">可选消息面，包含表单绑定后的空值。</param>
    /// <param name="failAudit">是否模拟 EA 已回复后的数据库写入失败。</param>
    /// <returns>模拟提交和真实数据库验证任务。</returns>
    [Theory]
    [InlineData("Buy", null, false)]
    [InlineData("Sell", null, false)]
    [InlineData("Buy", "", false)]
    [InlineData("Sell", "", false)]
    [InlineData("Buy", "已阅读财经日历", false)]
    [InlineData("Sell", "已阅读财经日历", false)]
    [InlineData("Sell", null, true)]
    public async Task SavesOptionalNewsAndPreservesEaResult(string operation, string? news, bool failAudit)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection);
        if (failAudit)
        {
            options.AddInterceptors(new RejectAuditSave());
        }

        await using var database = new OpenOrdersDbContext(options.Options);
        await database.Database.EnsureCreatedAsync();
        var eaClient = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);
        var eaSocket = new FakeEaWebSocket(
            eaClient,
            "测试 EA 已接收请求，订单编号 TEST-1;ScreenshotH1=C:\\missing\\h1.png;ScreenshotH4=C:\\missing\\h4.png;ScreenshotD1=C:\\missing\\d1.png");
        await eaClient.AttachSocketAsync(eaSocket, "in-test", CancellationToken.None);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TradeSettings:Symbols:0"] = "TEST-SYMBOL"
        }).Build();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        var strategies = new TradingStrategyService(database, TimeProvider.System);
        var seedOptions = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection);
        await using var seedDatabase = new OpenOrdersDbContext(seedOptions.Options);
        TradingStrategy strategy = await new TradingStrategyService(seedDatabase, TimeProvider.System).CreateAsync(
            "alice",
            new Application.TradingStrategies.TradingStrategyInputDto { Name = "Pinbar 反转", Description = "针形线反转入场" },
            CancellationToken.None);
        var controller = new OpenPositionsController(
            database,
            configuration,
            new EaOrderClient(
                eaClient,
                NullLogger<EaOrderClient>.Instance),
            CreateCatalog(database),
            strategies,
            NullLogger<OpenPositionsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var response = await controller.PlaceOrder(
            new PlaceOrderRequest
            {
                Operation = operation,
                Symbol = "TEST-SYMBOL",
                Reason = "Pinbar",
                Lot = 0.01,
                StopLossPrice = 4182,
                News = news,
                StrategyIds = [strategy.Id],
                ActiveTab = "normal"
            },
            CancellationToken.None);
        ObjectResult result = Assert.IsAssignableFrom<ObjectResult>(response);
        PlaceOrderResultDto payload = Assert.IsType<PlaceOrderResultDto>(result.Value);
        string request = eaSocket.LastRequest ?? string.Empty;
        Assert.StartsWith("/api/" + operation + "?", request);
        Assert.Contains("TEST-1", payload.Message);
        if (failAudit)
        {
            Assert.Equal(500, result.StatusCode);
            Assert.Contains("TEST-1", payload.Message);
            Assert.NotNull(context.Features.Get<HandledRequestError>());
            Assert.Empty(await database.TradeOrderRecords.AsNoTracking().ToListAsync());
        }
        else
        {
            Assert.True(payload.IsSuccess);
            var record = await database.TradeOrderRecords.AsNoTracking().SingleAsync();
            Assert.Equal(news ?? string.Empty, record.News);
            Assert.Equal("alice", record.UserName);
            Assert.Equal("Pinbar", record.Reason);
            Assert.Equal(operation, record.Operation);
            Assert.Equal(request, record.EaRequest);
            Assert.Equal(3, TradeOrderScreenshots.ReadMap(record.ChartScreenshotPathsJson).Count);
            Assert.Empty(TradeOrderScreenshots.ReadMap(record.ChartScreenshotUrlsJson));
            TradeOrderRecordStrategy link = await database.TradeOrderRecordStrategies.AsNoTracking().SingleAsync();
            Assert.Equal(record.Id, link.TradeOrderRecordId);
            Assert.Equal("Pinbar 反转", link.StrategyName);
        }
    }

    /// <summary>卖出挂单止损低于挂单价时必须在发给 EA 之前被拒绝：不保存复盘记录。</summary>
    /// <returns>模拟提交和数据库验证任务。</returns>
    [Fact]
    public async Task PendingSellWithStopBelowPendingPriceIsRejectedBeforeEa()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection);
        await using var database = new OpenOrdersDbContext(options.Options);
        await database.Database.EnsureCreatedAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TradeSettings:Symbols:0"] = "TEST-SYMBOL"
        }).Build();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        var strategies = new TradingStrategyService(database, TimeProvider.System);
        TradingStrategy strategy = await strategies.CreateAsync(
            "alice",
            new Application.TradingStrategies.TradingStrategyInputDto { Name = "Pinbar 反转" },
            CancellationToken.None);
        var controller = new OpenPositionsController(
            database,
            configuration,
            new EaOrderClient(
                new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance),
                NullLogger<EaOrderClient>.Instance),
            CreateCatalog(database),
            strategies,
            NullLogger<OpenPositionsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var response = await controller.PlaceOrder(
            new PlaceOrderRequest
            {
                Operation = "PendingSell",
                Symbol = "TEST-SYMBOL",
                Reason = "Pinbar",
                Lot = 0.01,
                StopLossPrice = 4050,
                PendingPrice = 4100,
                StrategyIds = [strategy.Id],
                ActiveTab = "pending"
            },
            CancellationToken.None);
        ObjectResult result = Assert.IsAssignableFrom<ObjectResult>(response);
        Assert.Equal(400, result.StatusCode);
        PlaceOrderResultDto payload = Assert.IsType<PlaceOrderResultDto>(result.Value);
        Assert.False(payload.IsSuccess);
        Assert.Contains("卖出挂单止损方向错误", payload.Message);
        Assert.Empty(await database.TradeOrderRecords.AsNoTracking().ToListAsync());
    }

    /// <summary>未选择任何策略时开仓必须在发给 EA 之前被拒绝：不保存复盘记录。</summary>
    /// <returns>模拟提交和数据库验证任务。</returns>
    [Fact]
    public async Task MissingStrategySelectionIsRejectedBeforeEa()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection);
        await using var database = new OpenOrdersDbContext(options.Options);
        await database.Database.EnsureCreatedAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TradeSettings:Symbols:0"] = "TEST-SYMBOL"
        }).Build();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        var controller = new OpenPositionsController(
            database,
            configuration,
            new EaOrderClient(
                new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance),
                NullLogger<EaOrderClient>.Instance),
            CreateCatalog(database),
            new TradingStrategyService(database, TimeProvider.System),
            NullLogger<OpenPositionsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var response = await controller.PlaceOrder(
            new PlaceOrderRequest
            {
                Operation = "Buy",
                Symbol = "TEST-SYMBOL",
                Reason = "Pinbar",
                Lot = 0.01,
                StopLossPrice = 4182,
                ActiveTab = "normal"
            },
            CancellationToken.None);
        ObjectResult result = Assert.IsAssignableFrom<ObjectResult>(response);
        Assert.Equal(400, result.StatusCode);
        PlaceOrderResultDto payload = Assert.IsType<PlaceOrderResultDto>(result.Value);
        Assert.False(payload.IsSuccess);
        Assert.Contains("请至少选择一个策略", payload.Message);
        Assert.Empty(await database.TradeOrderRecords.AsNoTracking().ToListAsync());
    }

    /// <summary>用测试数据库构建品种目录服务；测试库里没有任何 MCP 配置，报价读取会失败并触发下单校验放行。</summary>
    /// <param name="database">与控制器共用的测试数据库。</param>
    /// <returns>绑定测试数据库的品种目录服务。</returns>
    private static Mt5SymbolCatalogService CreateCatalog(OpenOrdersDbContext database)
    {
        return new Mt5SymbolCatalogService(
            database,
            new McpClientService(new StubHttpClientFactory()),
            new EphemeralDataProtectionProvider(),
            NullLogger<Mt5SymbolCatalogService>.Instance);
    }

    /// <summary>仅对异步保存模拟数据库故障，建表及查询仍使用真实 SQLite。</summary>
    private sealed class RejectAuditSave : SaveChangesInterceptor
    {
        /// <summary>在 EA 替身已经回复后拒绝复盘记录保存。</summary>
        /// <param name="eventData">当前数据库保存事件。</param>
        /// <param name="result">原保存拦截结果。</param>
        /// <param name="cancellationToken">保存取消标记。</param>
        /// <returns>此替身始终抛出数据库写入错误，不返回保存结果。</returns>
        /// <exception cref="DbUpdateException">模拟复盘表不可写。</exception>
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            throw new DbUpdateException("模拟复盘表写入失败。");
        }
    }

    /// <summary>为 McpClientService 提供最基本的 HttpClient 工厂替身；测试中不会真正发起 MCP 请求。</summary>
    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        /// <summary>创建默认 HttpClient 实例。</summary>
        /// <param name="name">客户端名称，本替身忽略该参数。</param>
        /// <returns>新的 HttpClient 实例。</returns>
        public HttpClient CreateClient(string name)
        {
            return new HttpClient();
        }
    }

    /// <summary>EA 的 WebSocket 替身：登记进网站侧客户端服务后，收到站点请求即把请求正文记下，并按相同请求编号回一段固定响应。</summary>
    /// <param name="eaClient">网站侧客户端服务，应答经它交还等待中的调用方。</param>
    /// <param name="responseText">每次请求都返回的固定响应文本。</param>
    private sealed class FakeEaWebSocket(EaWebSocketClientService eaClient, string responseText) : WebSocket
    {
        /// <summary>当前连接状态；关闭或中止后不再是 Open。</summary>
        private WebSocketState state = WebSocketState.Open;

        /// <summary>最近一次收到的请求正文（已解帧）；尚未收到请求时为空。</summary>
        public string? LastRequest { get; private set; }

        /// <summary>获取连接状态。</summary>
        public override WebSocketState State => state;

        /// <summary>获取关闭状态码；本替身始终为空。</summary>
        public override WebSocketCloseStatus? CloseStatus => null;

        /// <summary>获取关闭状态说明；本替身始终为空。</summary>
        public override string? CloseStatusDescription => null;

        /// <summary>获取子协议；本替身始终为空。</summary>
        public override string? SubProtocol => null;

        /// <summary>中止连接并把状态置为 Aborted。</summary>
        public override void Abort()
        {
            state = WebSocketState.Aborted;
        }

        /// <summary>释放替身：仅把状态置为 Closed，无非托管资源需要处理。</summary>
        public override void Dispose()
        {
            state = WebSocketState.Closed;
        }

        /// <summary>模拟正常关闭连接。</summary>
        /// <param name="closeStatus">关闭状态码。</param>
        /// <param name="statusDescription">关闭说明。</param>
        /// <param name="cancellationToken">取消标记，本替身忽略。</param>
        /// <returns>已完成任务。</returns>
        public override Task CloseAsync(
            WebSocketCloseStatus closeStatus,
            string? statusDescription,
            CancellationToken cancellationToken)
        {
            state = WebSocketState.Closed;
            return Task.CompletedTask;
        }

        /// <summary>模拟关闭发送方向。</summary>
        /// <param name="closeStatus">关闭状态码。</param>
        /// <param name="statusDescription">关闭说明。</param>
        /// <param name="cancellationToken">取消标记，本替身忽略。</param>
        /// <returns>已完成任务。</returns>
        public override Task CloseOutputAsync(
            WebSocketCloseStatus closeStatus,
            string? statusDescription,
            CancellationToken cancellationToken)
        {
            state = WebSocketState.Closed;
            return Task.CompletedTask;
        }

        /// <summary>本替身不主动产生入站消息：一直等待，直到调用方取消。</summary>
        /// <param name="buffer">接收缓冲区，本替身不写入。</param>
        /// <param name="cancellationToken">取消标记；取消时本方法随之结束。</param>
        /// <returns>不会正常返回的接收任务。</returns>
        public override async Task<WebSocketReceiveResult> ReceiveAsync(
            ArraySegment<byte> buffer,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true);
        }

        /// <summary>接收站点发来的请求帧：解帧后记下正文，并按相同编号经中枢回固定响应。</summary>
        /// <param name="buffer">请求帧的字节内容。</param>
        /// <param name="messageType">消息类型，本替身只处理文本帧。</param>
        /// <param name="endOfMessage">是否完整消息，本替身忽略。</param>
        /// <param name="cancellationToken">取消标记，本替身忽略。</param>
        /// <returns>已完成任务。</returns>
        public override Task SendAsync(
            ArraySegment<byte> buffer,
            WebSocketMessageType messageType,
            bool endOfMessage,
            CancellationToken cancellationToken)
        {
            string text = Encoding.UTF8.GetString(buffer.Array!, buffer.Offset, buffer.Count);
            if (EaWsMessage.TryDecode(text, out string requestId, out string payload))
            {
                LastRequest = payload;
                eaClient.CompleteMessage(this, EaWsMessage.Encode(requestId, responseText));
            }

            return Task.CompletedTask;
        }
    }
}
