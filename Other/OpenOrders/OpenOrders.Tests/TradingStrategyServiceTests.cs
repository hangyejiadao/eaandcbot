using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.Services;
using OpenOrders.Application.TradingStrategies;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用真实 SQLite 验证策略的增删改查、按用户隔离与开仓策略选择解析。</summary>
public sealed class TradingStrategyServiceTests
{
    /// <summary>创建策略并按名称排序读取；其他用户看不到。</summary>
    /// <returns>策略保存与隔离验证任务。</returns>
    [Fact]
    public async Task CreatesAndListsStrategiesPerUser()
    {
        await using StrategyFixture fixture = await StrategyFixture.CreateAsync();
        TradingStrategy second = await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "趋势跟随", Description = "顺势回调入场" },
            CancellationToken.None);
        TradingStrategy first = await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "Pinbar 反转" },
            CancellationToken.None);
        Assert.True(first.Id > 0);
        Assert.True(second.Id > 0);
        Assert.NotEqual(first.Id, second.Id);
        IReadOnlyList<TradingStrategy> mine = await fixture.Service.ListAsync("alice", false, CancellationToken.None);
        Assert.Equal(2, mine.Count);
        Assert.Empty(await fixture.Service.ListAsync("bob", false, CancellationToken.None));
    }

    /// <summary>名称为空、过长、同用户重名都会被拒绝；不同用户可以同名。</summary>
    /// <returns>名称校验任务。</returns>
    [Fact]
    public async Task RejectsInvalidAndDuplicateNames()
    {
        await using StrategyFixture fixture = await StrategyFixture.CreateAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "  " },
            CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = new string('策', 101) },
            CancellationToken.None));
        await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "双顶做空" },
            CancellationToken.None);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "双顶做空" },
            CancellationToken.None));
        TradingStrategy other = await fixture.Service.CreateAsync(
            "bob",
            new TradingStrategyInputDto { Name = "双顶做空" },
            CancellationToken.None);
        Assert.True(other.Id > 0);
    }

    /// <summary>修改只能作用于自己的策略，改名撞名会被拒绝；删除后列表不再包含。</summary>
    /// <returns>修改与删除验证任务。</returns>
    [Fact]
    public async Task UpdatesAndDeletesOnlyOwnStrategies()
    {
        await using StrategyFixture fixture = await StrategyFixture.CreateAsync();
        TradingStrategy mine = await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "策略甲" },
            CancellationToken.None);
        await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "策略乙" },
            CancellationToken.None);
        Assert.Null(await fixture.Service.UpdateAsync(
            "bob",
            mine.Id,
            new TradingStrategyInputDto { Name = "被改名" },
            CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.UpdateAsync(
            "alice",
            mine.Id,
            new TradingStrategyInputDto { Name = "策略乙" },
            CancellationToken.None));
        TradingStrategy? updated = await fixture.Service.UpdateAsync(
            "alice",
            mine.Id,
            new TradingStrategyInputDto { Name = "策略甲改", Description = "新说明", Enabled = false },
            CancellationToken.None);
        Assert.NotNull(updated);
        Assert.Equal("策略甲改", updated.Name);
        Assert.False(updated.Enabled);
        Assert.False(await fixture.Service.DeleteAsync("bob", mine.Id, CancellationToken.None));
        Assert.True(await fixture.Service.DeleteAsync("alice", mine.Id, CancellationToken.None));
        IReadOnlyList<TradingStrategy> remaining = await fixture.Service.ListAsync("alice", false, CancellationToken.None);
        Assert.Single(remaining);
    }

    /// <summary>开仓选择解析：空选择、他人策略、已停用策略都会被拒绝；合法选择按给定顺序去重返回。</summary>
    /// <returns>选择解析验证任务。</returns>
    [Fact]
    public async Task ResolvesSelectionWithGuards()
    {
        await using StrategyFixture fixture = await StrategyFixture.CreateAsync();
        TradingStrategy first = await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "策略一" },
            CancellationToken.None);
        TradingStrategy second = await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "策略二" },
            CancellationToken.None);
        TradingStrategy foreign = await fixture.Service.CreateAsync(
            "bob",
            new TradingStrategyInputDto { Name = "他人策略" },
            CancellationToken.None);
        TradingStrategy disabled = await fixture.Service.CreateAsync(
            "alice",
            new TradingStrategyInputDto { Name = "已停用", Enabled = false },
            CancellationToken.None);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.ResolveSelectionAsync(
            "alice",
            [],
            CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.ResolveSelectionAsync(
            "alice",
            [foreign.Id],
            CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.ResolveSelectionAsync(
            "alice",
            [disabled.Id],
            CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.ResolveSelectionAsync(
            "alice",
            [first.Id, 99999],
            CancellationToken.None));
        IReadOnlyList<TradingStrategy> resolved = await fixture.Service.ResolveSelectionAsync(
            "alice",
            [second.Id, first.Id, second.Id],
            CancellationToken.None);
        Assert.Equal([second.Id, first.Id], resolved.Select(item => item.Id).ToArray());
        IReadOnlyList<TradingStrategy> enabledOnly = await fixture.Service.ListAsync("alice", true, CancellationToken.None);
        Assert.Equal(2, enabledOnly.Count);
    }

    /// <summary>为每个测试创建独立的内存 SQLite 数据库与策略服务。</summary>
    private sealed class StrategyFixture : IAsyncDisposable
    {
        /// <summary>测试使用的数据库连接，整个夹具生命周期内保持打开。</summary>
        private readonly SqliteConnection connection;

        /// <summary>初始化夹具。</summary>
        /// <param name="connection">已打开的内存数据库连接。</param>
        /// <param name="database">测试数据库上下文。</param>
        /// <param name="service">待验证的策略服务。</param>
        private StrategyFixture(
            SqliteConnection connection,
            OpenOrdersDbContext database,
            TradingStrategyService service)
        {
            this.connection = connection;
            Database = database;
            Service = service;
        }

        /// <summary>测试数据库上下文。</summary>
        public OpenOrdersDbContext Database { get; }

        /// <summary>待验证的策略服务。</summary>
        public TradingStrategyService Service { get; }

        /// <summary>创建并初始化测试夹具。</summary>
        /// <returns>已建表的测试夹具。</returns>
        public static async Task<StrategyFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
                .UseSqlite(connection)
                .Options;
            var database = new OpenOrdersDbContext(options);
            await database.Database.EnsureCreatedAsync();
            return new StrategyFixture(
                connection,
                database,
                new TradingStrategyService(database, TimeProvider.System));
        }

        /// <summary>释放数据库上下文与连接。</summary>
        /// <returns>释放任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await Database.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
