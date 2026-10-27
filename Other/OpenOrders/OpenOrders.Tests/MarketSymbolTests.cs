using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 MT5 品种目录的分组解析（按 sector 分类、去重、排序）与用户收藏品种的增删幂等和按用户隔离。</summary>
public sealed class MarketSymbolTests
{
    /// <summary>实测形状的品种载荷：含重复品种、空 sector 与空品种名。</summary>
    private const string CatalogPayload = """
        {"symbols":[
          {"symbol":"EURUSD","sector":"Currency","selected":true},
          {"symbol":"XAUUSD","sector":"Commodities","selected":true},
          {"symbol":"AUDUSD","sector":"Currency","selected":false},
          {"symbol":"xauusd","sector":"Commodities","selected":false},
          {"symbol":"BTCUSD","sector":"Crypto Currency","selected":false},
          {"symbol":"MYSTERY","sector":"","selected":false},
          {"symbol":"  ","sector":"Currency","selected":false},
          {"symbol":"XAUEUR","selected":false}
        ]}
        """;

    /// <summary>目录解析应按 sector 分组、品种去重（不区分大小写）、组内与组间都按名称排序，空 sector 归入 Undefined。</summary>
    [Fact]
    public void ParseCatalog_GroupsBySectorDedupesAndSorts()
    {
        JsonNode payload = JsonNode.Parse(CatalogPayload)!;

        SymbolCatalogDto catalog = Mt5SymbolCatalogService.ParseCatalog(payload);

        Assert.Equal(
            new[] { "Commodities", "Crypto Currency", "Currency", "Undefined" },
            catalog.Categories.Select(item => item.Category).ToArray());
        SymbolCategoryDto commodities = catalog.Categories[0];
        Assert.Equal(new[] { "XAUUSD" }, commodities.Symbols.ToArray());
        SymbolCategoryDto currency = catalog.Categories[2];
        Assert.Equal(new[] { "AUDUSD", "EURUSD" }, currency.Symbols.ToArray());
        SymbolCategoryDto undefined = catalog.Categories[3];
        Assert.Equal(new[] { "MYSTERY", "XAUEUR" }, undefined.Symbols.ToArray());
    }

    /// <summary>载荷没有 symbols 数组时目录为空，不抛异常。</summary>
    [Fact]
    public void ParseCatalog_EmptyPayload_ReturnsNoCategories()
    {
        JsonNode payload = JsonNode.Parse("{}")!;

        SymbolCatalogDto catalog = Mt5SymbolCatalogService.ParseCatalog(payload);

        Assert.Empty(catalog.Categories);
    }

    /// <summary>从空 SQLite 数据库执行真实迁移应建出收藏表，且模型与快照一致。</summary>
    /// <returns>数据库升级验证任务。</returns>
    [Fact]
    public async Task MigrationCreatesFavoritesTableAndMatchesModel()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.MigrateAsync();
        Assert.Equal(0, await database.UserSymbolFavorites.CountAsync());
        Assert.False(database.Database.HasPendingModelChanges());
    }

    /// <summary>收藏后可读回，再次收藏同名品种（大小写不同）不重复，取消收藏后列表为空，重复取消不报错。</summary>
    /// <returns>收藏增删验证任务。</returns>
    [Fact]
    public async Task Favorites_AddIsIdempotentAndRemoveIsSafe()
    {
        await using FavoriteFixture fixture = await FavoriteFixture.CreateAsync();

        IReadOnlyList<string> afterAdd = await fixture.Service.AddAsync("alice", "XAUUSD", CancellationToken.None);
        Assert.Equal(new[] { "XAUUSD" }, afterAdd.ToArray());

        IReadOnlyList<string> afterDuplicate = await fixture.Service.AddAsync("alice", "xauusd", CancellationToken.None);
        Assert.Equal(new[] { "XAUUSD" }, afterDuplicate.ToArray());

        IReadOnlyList<string> afterRemove = await fixture.Service.RemoveAsync("alice", "XAUUSD", CancellationToken.None);
        Assert.Empty(afterRemove);

        IReadOnlyList<string> afterSecondRemove = await fixture.Service.RemoveAsync("alice", "XAUUSD", CancellationToken.None);
        Assert.Empty(afterSecondRemove);
    }

    /// <summary>收藏按用户隔离：一个用户的收藏不出现在另一个用户的列表里，添加顺序即返回顺序。</summary>
    /// <returns>用户隔离验证任务。</returns>
    [Fact]
    public async Task Favorites_AreIsolatedPerUserAndKeepAddOrder()
    {
        await using FavoriteFixture fixture = await FavoriteFixture.CreateAsync();

        await fixture.Service.AddAsync("alice", "EURUSD", CancellationToken.None);
        await fixture.Service.AddAsync("alice", "XAUUSD", CancellationToken.None);
        await fixture.Service.AddAsync("bob", "BTCUSD", CancellationToken.None);

        IReadOnlyList<string> alice = await fixture.Service.ListAsync("alice", CancellationToken.None);
        Assert.Equal(new[] { "EURUSD", "XAUUSD" }, alice.ToArray());
        IReadOnlyList<string> bob = await fixture.Service.ListAsync("bob", CancellationToken.None);
        Assert.Equal(new[] { "BTCUSD" }, bob.ToArray());
    }

    /// <summary>收藏空品种名应被拒绝。</summary>
    /// <returns>参数校验验证任务。</returns>
    [Fact]
    public async Task Favorites_AddBlankSymbol_Throws()
    {
        await using FavoriteFixture fixture = await FavoriteFixture.CreateAsync();

        await Assert.ThrowsAsync<ArgumentException>(
            () => fixture.Service.AddAsync("alice", "  ", CancellationToken.None));
    }

    /// <summary>收藏服务测试夹具：内存 SQLite 真实迁移建库。</summary>
    /// <param name="connection">底层数据库连接，夹具释放时一并关闭。</param>
    /// <param name="database">数据库上下文，夹具释放时一并释放。</param>
    /// <param name="service">收藏服务实例。</param>
    private sealed class FavoriteFixture(
        SqliteConnection connection,
        OpenOrdersDbContext database,
        UserSymbolFavoriteService service) : IAsyncDisposable
    {
        /// <summary>获取收藏服务实例。</summary>
        public UserSymbolFavoriteService Service => service;

        /// <summary>创建夹具：打开内存数据库、执行迁移并构造服务。</summary>
        /// <returns>就绪的夹具。</returns>
        public static async Task<FavoriteFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
            var database = new OpenOrdersDbContext(options);
            await database.Database.MigrateAsync();
            var service = new UserSymbolFavoriteService(database, NullLogger<UserSymbolFavoriteService>.Instance);
            return new FavoriteFixture(connection, database, service);
        }

        /// <summary>释放上下文与连接。</summary>
        /// <returns>释放任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await database.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
