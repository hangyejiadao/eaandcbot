using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Controllers;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Infrastructure.Persistence.Repositories;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 验证交易记录 API 的分页、用户隔离和越权保护。</summary>
public sealed class TradeOrderPagesTests
{
    /// <summary>验证筛选分页、越界页码及详情查询不会暴露其他用户记录。</summary>
    /// <returns>异步数据库和控制器验证任务。</returns>
    [Fact]
    public async Task QueriesRestrictRecordsToCurrentUserAndClampPages()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        for (var index = 0; index < 21; index++)
        {
            database.TradeOrderRecords.Add(new TradeOrderRecord
            {
                UserName = "alice",
                Symbol = "EURUSD",
                Operation = "??",
                CreatedUtc = new DateTime(2026, 1, 1).AddMinutes(index)
            });
        }

        var foreignRecord = new TradeOrderRecord { UserName = "bob", Symbol = "EURUSD" };
        database.TradeOrderRecords.Add(foreignRecord);
        await database.SaveChangesAsync();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        var controller = new TradeOrdersController(
            new TradeOrderQueryService(new TradeOrderRepository(database), database))
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var listResult = Assert.IsType<OkObjectResult>(
            await controller.GetPage(" EURUSD ", int.MaxValue, 20, CancellationToken.None));
        var page = Assert.IsType<PagedResult<TradeOrderRecordDto>>(listResult.Value);
        Assert.Equal(21, page.TotalCount);
        Assert.Equal(2, page.PageNumber);
        Assert.Single(page.Items);
        Assert.All(page.Items, record => Assert.Equal("alice", record.UserName));

        Assert.IsType<NotFoundResult>(
            await controller.GetById(foreignRecord.Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(
            await controller.GetById(long.MaxValue, CancellationToken.None));
        var detailsResult = Assert.IsType<OkObjectResult>(
            await controller.GetById(page.Items[0].Id, CancellationToken.None));
        var details = Assert.IsType<TradeOrderRecordDto>(detailsResult.Value);
        Assert.Equal("alice", details.UserName);

        var emptyResult = Assert.IsType<OkObjectResult>(
            await controller.GetPage("不存在的品种", -2, 20, CancellationToken.None));
        var emptyPage = Assert.IsType<PagedResult<TradeOrderRecordDto>>(emptyResult.Value);
        Assert.Empty(emptyPage.Items);
        Assert.Equal(1, emptyPage.PageNumber);
        Assert.Equal(1, emptyPage.TotalPages);

        httpContext.User = new ClaimsPrincipal();
        Assert.IsType<UnauthorizedResult>(
            await controller.GetPage(null, 1, 20, CancellationToken.None));
        Assert.IsType<UnauthorizedResult>(
            await controller.GetById(1, CancellationToken.None));
    }
}
