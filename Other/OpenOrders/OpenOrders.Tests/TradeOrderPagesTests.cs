using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;
using OpenOrders.Pages;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 查询验证交易记录分页和用户隔离。</summary>
public sealed class TradeOrderPagesTests
{
    /// <summary>验证筛选分页、越界页码及详情查询不会暴露其他用户的记录。</summary>
    /// <returns>异步数据库验证任务。</returns>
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
                Operation = "开多",
                CreatedUtc = new DateTime(2026, 1, 1).AddMinutes(index)
            });
        }

        var foreignRecord = new TradeOrderRecord { UserName = "bob", Symbol = "EURUSD" };
        database.TradeOrderRecords.Add(foreignRecord);
        await database.SaveChangesAsync();
        var context = new PageContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
            }
        };
        var list = new TradeOrderRecordsModel(database)
        {
            PageContext = context,
            Search = " EURUSD ",
            PageNumber = int.MaxValue
        };
        Assert.IsType<PageResult>(await list.OnGetAsync(CancellationToken.None));
        Assert.Equal(21, list.TotalCount);
        Assert.Equal(2, list.PageNumber);
        Assert.Single(list.Records);
        Assert.All(list.Records, record => Assert.Equal("alice", record.UserName));

        var details = new TradeOrderRecordDetailsModel(database) { PageContext = context };
        Assert.IsType<NotFoundResult>(await details.OnGetAsync(foreignRecord.Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await details.OnGetAsync(long.MaxValue, CancellationToken.None));
        Assert.IsType<PageResult>(await details.OnGetAsync(list.Records[0].Id, CancellationToken.None));
        Assert.Equal("alice", details.Record.UserName);

        list.Search = "不存在的品种";
        list.PageNumber = -2;
        await list.OnGetAsync(CancellationToken.None);
        Assert.Empty(list.Records);
        Assert.Equal(1, list.PageNumber);
        Assert.Equal(1, list.TotalPages);

        context.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<ChallengeResult>(await list.OnGetAsync(CancellationToken.None));
        Assert.IsType<ChallengeResult>(await details.OnGetAsync(1, CancellationToken.None));
    }
}
