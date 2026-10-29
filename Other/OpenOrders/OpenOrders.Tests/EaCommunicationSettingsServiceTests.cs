using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 EA WebSocket 令牌设置的读取、保存、清除与校验，全部使用内存 SQLite，不连接真实 EA。</summary>
public sealed class EaCommunicationSettingsServiceTests
{
    /// <summary>没有保存过设置时，生效令牌为空字符串，WebSocket 端点会拒绝一切连接。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task GetWsTokenReturnsEmptyWhenNothingSaved()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        string token = await service.GetWsTokenAsync(CancellationToken.None);

        Assert.Equal(string.Empty, token);
    }

    /// <summary>保存令牌后，新的服务实例（模拟下一次请求）立即读到新令牌，且全表只保留一行并记录操作者。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveThenGetWsTokenUsesSavedValueAcrossInstances()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        string savedToken = await service.SaveTokenAsync("token-abc_123", "alice", CancellationToken.None);

        Assert.Equal("token-abc_123", savedToken);
        await using OpenOrdersDbContext freshDatabase = testDatabase.CreateFreshDatabase();
        var freshService = new EaCommunicationSettingsService(
            freshDatabase,
            NullLogger<EaCommunicationSettingsService>.Instance);
        string token = await freshService.GetWsTokenAsync(CancellationToken.None);
        Assert.Equal("token-abc_123", token);
        EaCommunicationSetting? saved = await freshService.GetOverrideAsync(CancellationToken.None);
        Assert.NotNull(saved);
        Assert.Equal("alice", saved.UpdatedBy);
        int rowCount = await freshDatabase.EaCommunicationSettings.CountAsync();
        Assert.Equal(1, rowCount);
    }

    /// <summary>保存令牌时会去掉首尾空白。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveTrimsToken()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        string savedToken = await service.SaveTokenAsync("  token-xyz  ", "alice", CancellationToken.None);

        Assert.Equal("token-xyz", savedToken);
    }

    /// <summary>重复保存只更新同一行，不新增记录，生效值以最后一次保存为准。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveUpdatesExistingRowInsteadOfAdding()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        await service.SaveTokenAsync("token-one", "alice", CancellationToken.None);
        await service.SaveTokenAsync("token-two", "bob", CancellationToken.None);

        int rowCount = await testDatabase.Database.EaCommunicationSettings.CountAsync();
        Assert.Equal(1, rowCount);
        string token = await service.GetWsTokenAsync(CancellationToken.None);
        Assert.Equal("token-two", token);
    }

    /// <summary>清除设置后令牌回到未设置状态；再次清除返回 false 表示本来就没有设置行。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task ClearRemovesSavedToken()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();
        await service.SaveTokenAsync("token-abc", "alice", CancellationToken.None);

        bool cleared = await service.ClearAsync("alice", CancellationToken.None);

        Assert.True(cleared);
        string token = await service.GetWsTokenAsync(CancellationToken.None);
        Assert.Equal(string.Empty, token);
        bool clearedAgain = await service.ClearAsync("alice", CancellationToken.None);
        Assert.False(clearedAgain);
    }

    /// <summary>保存空令牌会被拒绝，避免保存后 EA 永远无法连入。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveRejectsEmptyToken()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveTokenAsync("  ", "alice", CancellationToken.None));
    }

    /// <summary>保存时操作者为空会被拒绝，避免留下无法追溯的设置变更。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveRejectsEmptyOperator()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveTokenAsync("token-abc", " ", CancellationToken.None));
    }

    /// <summary>令牌校验拒绝非法字符与超长值（但允许空串表示未设置），生成的新令牌可通过校验且长度为 32。</summary>
    [Fact]
    public void WsTokenValidationAndGeneration()
    {
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsToken("bad token!"));
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsToken(new string('a', 129)));
        Assert.Equal("", EaCommunicationSettingsService.ValidateWsToken("  "));

        string generated = EaCommunicationSettingsService.GenerateWsToken();
        Assert.Equal(32, generated.Length);
        Assert.Equal(generated, EaCommunicationSettingsService.ValidateWsToken(generated));
    }

    /// <summary>为每个测试准备一个独立的内存 SQLite 数据库与服务构造工具。</summary>
    private sealed class TestDatabase : IAsyncDisposable
    {
        /// <summary>内存数据库的保持连接，连接关闭后数据库即销毁。</summary>
        private readonly SqliteConnection connection;

        /// <summary>基于保持连接构建的上下文选项，供本测试的多个上下文实例共享同一内存库。</summary>
        private readonly DbContextOptions<OpenOrdersDbContext> options;

        /// <summary>初始化内存连接与上下文选项。</summary>
        /// <param name="connection">已打开的内存 SQLite 连接。</param>
        /// <param name="options">基于该连接的上下文选项。</param>
        private TestDatabase(SqliteConnection connection, DbContextOptions<OpenOrdersDbContext> options)
        {
            this.connection = connection;
            this.options = options;
            Database = new OpenOrdersDbContext(options);
        }

        /// <summary>测试主上下文，用于保存与计数断言。</summary>
        public OpenOrdersDbContext Database { get; }

        /// <summary>打开内存连接、建好表结构并返回测试数据库封装。</summary>
        /// <returns>已就绪的测试数据库封装。</returns>
        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
            var testDatabase = new TestDatabase(connection, options);
            await testDatabase.Database.Database.EnsureCreatedAsync();
            return testDatabase;
        }

        /// <summary>基于同一内存库新建一个上下文，模拟下一次请求使用的是另一个服务作用域。</summary>
        /// <returns>新的数据库上下文。</returns>
        public OpenOrdersDbContext CreateFreshDatabase()
        {
            return new OpenOrdersDbContext(options);
        }

        /// <summary>用主上下文创建被测服务。</summary>
        /// <returns>被测的 EA 通信设置服务。</returns>
        public EaCommunicationSettingsService CreateService()
        {
            return new EaCommunicationSettingsService(
                Database,
                NullLogger<EaCommunicationSettingsService>.Instance);
        }

        /// <summary>释放主上下文与内存连接。</summary>
        /// <returns>释放完成的任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await Database.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
