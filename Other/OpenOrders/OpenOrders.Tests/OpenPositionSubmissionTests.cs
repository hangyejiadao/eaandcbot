using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NetMQ;
using NetMQ.Sockets;
using OpenOrders.Controllers;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用进程内 EA 替身及真实 SQLite 验证开仓 API 的记录保存，绝不连接真实交易终端。</summary></summary>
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
        var address = "inproc://openorders-order-test-" + Guid.NewGuid().ToString("N");
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ea = Task.Run(() =>
        {
            using var server = new ResponseSocket();
            server.Options.Linger = TimeSpan.Zero;
            server.Bind(address);
            ready.SetResult();
            Assert.True(server.TryReceiveFrameString(TimeSpan.FromSeconds(10), out var request));
            server.SendFrame("测试 EA 已接收请求，订单编号 TEST-1;ScreenshotH1=C:\\missing\\h1.png;ScreenshotH4=C:\\missing\\h4.png;ScreenshotD1=C:\\missing\\d1.png");
            return request;
        });
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Url"] = address,
            ["TradeSettings:Symbols:0"] = "TEST-SYMBOL"
        }).Build();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        var controller = new OpenPositionsController(
            database,
            configuration,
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
                ActiveTab = "normal"
            },
            CancellationToken.None);
        ObjectResult result = Assert.IsAssignableFrom<ObjectResult>(response);
        PlaceOrderResultDto payload = Assert.IsType<PlaceOrderResultDto>(result.Value);
        var request = await ea.WaitAsync(TimeSpan.FromSeconds(10));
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
        }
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
}
