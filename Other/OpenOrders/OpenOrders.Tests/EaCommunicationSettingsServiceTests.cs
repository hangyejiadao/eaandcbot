using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 EA WebSocket 通信设置（令牌、主机与端口）的读取、保存、清除与校验，全部使用内存 SQLite，不连接真实 EA。</summary>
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

    /// <summary>没有保存过设置时，生效端点为默认回环地址与默认端口。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task GetWsEndpointReturnsDefaultsWhenNothingSaved()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        (string host, int port) = await service.GetWsEndpointAsync(CancellationToken.None);

        Assert.Equal(EaCommunicationSettingsService.DefaultWsHost, host);
        Assert.Equal(EaCommunicationSettingsService.DefaultWsPort, port);
    }

    /// <summary>保存完整设置后，新实例读到保存的主机、端口与令牌，返回值是生效地址文本，全表仍只保留一行。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveSettingsPersistsEndpointAndToken()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        string address = await service.SaveSettingsAsync(
            "token-abc",
            " 192.168.1.20 ",
            "6000",
            "alice",
            CancellationToken.None);

        Assert.Equal("192.168.1.20:6000", address);
        await using OpenOrdersDbContext freshDatabase = testDatabase.CreateFreshDatabase();
        var freshService = new EaCommunicationSettingsService(
            freshDatabase,
            NullLogger<EaCommunicationSettingsService>.Instance);
        (string host, int port) = await freshService.GetWsEndpointAsync(CancellationToken.None);
        Assert.Equal("192.168.1.20", host);
        Assert.Equal(6000, port);
        string token = await freshService.GetWsTokenAsync(CancellationToken.None);
        Assert.Equal("token-abc", token);
        int rowCount = await freshDatabase.EaCommunicationSettings.CountAsync();
        Assert.Equal(1, rowCount);
    }

    /// <summary>保存时主机与端口留空，生效端点逐项回退到默认值。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveSettingsWithBlankEndpointFallsBackToDefaults()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        string address = await service.SaveSettingsAsync(
            "token-abc",
            " ",
            "",
            "alice",
            CancellationToken.None);

        Assert.Equal("127.0.0.1:5556", address);
        (string host, int port) = await service.GetWsEndpointAsync(CancellationToken.None);
        Assert.Equal("127.0.0.1", host);
        Assert.Equal(5556, port);
    }

    /// <summary>只保存令牌（如生成新令牌）时保留已保存的主机与端口，不把连接地址打回默认。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveTokenPreservesSavedEndpoint()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();
        await service.SaveSettingsAsync("token-one", "10.0.0.9", "6001", "alice", CancellationToken.None);

        await service.SaveTokenAsync("token-two", "bob", CancellationToken.None);

        (string host, int port) = await service.GetWsEndpointAsync(CancellationToken.None);
        Assert.Equal("10.0.0.9", host);
        Assert.Equal(6001, port);
        string token = await service.GetWsTokenAsync(CancellationToken.None);
        Assert.Equal("token-two", token);
    }

    /// <summary>保存完整设置时，非法主机或端口会被拒绝，且不落库。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveSettingsRejectsInvalidEndpoint()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveSettingsAsync("token-abc", "http://1.2.3.4", "5556", "alice", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveSettingsAsync("token-abc", "1.2.3.4", "70000", "alice", CancellationToken.None));
        int rowCount = await testDatabase.Database.EaCommunicationSettings.CountAsync();
        Assert.Equal(0, rowCount);
    }

    /// <summary>主机校验接受 IP 与主机名并去空白，拒绝带协议、空格等非法内容；空串表示使用默认主机。</summary>
    [Fact]
    public void WsHostValidation()
    {
        Assert.Equal("192.168.1.1", EaCommunicationSettingsService.ValidateWsHost(" 192.168.1.1 "));
        Assert.Equal("ea-server.local", EaCommunicationSettingsService.ValidateWsHost("ea-server.local"));
        Assert.Equal("", EaCommunicationSettingsService.ValidateWsHost("  "));
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsHost("bad host"));
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsHost("1.2.3.4:5556"));
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsHost(new string('a', 256)));
    }

    /// <summary>端口校验接受 1–65535 的整数文本，空串解析为 0（使用默认端口），其余一律拒绝。</summary>
    [Fact]
    public void WsPortValidation()
    {
        Assert.Equal(0, EaCommunicationSettingsService.ValidateWsPort(""));
        Assert.Equal(5556, EaCommunicationSettingsService.ValidateWsPort(" 5556 "));
        Assert.Equal(65535, EaCommunicationSettingsService.ValidateWsPort("65535"));
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsPort("0"));
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsPort("65536"));
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateWsPort("abc"));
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
