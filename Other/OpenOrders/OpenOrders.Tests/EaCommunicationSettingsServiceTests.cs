using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 EA 通信地址设置的解析顺序、保存规范化、清除回退与地址校验，全部使用内存 SQLite，不连接真实 EA。</summary>
public sealed class EaCommunicationSettingsServiceTests
{
    /// <summary>没有页面覆盖值时，生效地址回退到配置文件中的 Url。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task GetUrlFallsBackToConfigurationWhenNoOverride()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService("tcp://localhost:5556");

        string url = await service.GetUrlAsync(CancellationToken.None);

        Assert.Equal("tcp://localhost:5556", url);
    }

    /// <summary>数据库与配置都没有地址时，生效地址为空字符串，沿用既有的未配置处理。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task GetUrlReturnsEmptyWhenNothingConfigured()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService(null);

        string url = await service.GetUrlAsync(CancellationToken.None);

        Assert.Equal(string.Empty, url);
    }

    /// <summary>保存覆盖值后，新的服务实例（模拟下一次请求）立即读到新地址，且全表只保留一行并记录操作者。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveThenGetUrlUsesOverrideAcrossInstances()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService("tcp://localhost:5556");

        string savedUrl = await service.SaveAsync("tcp://127.0.0.1:6001", "alice", CancellationToken.None);

        Assert.Equal("tcp://127.0.0.1:6001", savedUrl);
        await using OpenOrdersDbContext freshDatabase = testDatabase.CreateFreshDatabase();
        var freshService = new EaCommunicationSettingsService(
            freshDatabase,
            testDatabase.BuildConfiguration("tcp://localhost:5556"),
            NullLogger<EaCommunicationSettingsService>.Instance);
        string url = await freshService.GetUrlAsync(CancellationToken.None);
        Assert.Equal("tcp://127.0.0.1:6001", url);
        EaCommunicationSetting? saved = await freshService.GetOverrideAsync(CancellationToken.None);
        Assert.NotNull(saved);
        Assert.Equal("alice", saved.UpdatedBy);
        int rowCount = await freshDatabase.EaCommunicationSettings.CountAsync();
        Assert.Equal(1, rowCount);
    }

    /// <summary>保存时会去掉首尾空白、末尾斜杠并把主机名规范为小写。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveNormalizesAddress()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService(null);

        string savedUrl = await service.SaveAsync(" tcp://LOCALHOST:5556/ ", "alice", CancellationToken.None);

        Assert.Equal("tcp://localhost:5556", savedUrl);
    }

    /// <summary>重复保存只更新同一行，不新增记录，生效值以最后一次保存为准。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveUpdatesExistingRowInsteadOfAdding()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService(null);

        await service.SaveAsync("tcp://localhost:5556", "alice", CancellationToken.None);
        await service.SaveAsync("tcp://localhost:5557", "bob", CancellationToken.None);

        int rowCount = await testDatabase.Database.EaCommunicationSettings.CountAsync();
        Assert.Equal(1, rowCount);
        string url = await service.GetUrlAsync(CancellationToken.None);
        Assert.Equal("tcp://localhost:5557", url);
    }

    /// <summary>清除覆盖值后恢复配置文件地址；再次清除返回 false 表示本来就没有覆盖值。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task ClearRestoresConfigurationFallback()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService("tcp://localhost:5556");
        await service.SaveAsync("tcp://127.0.0.1:6001", "alice", CancellationToken.None);

        bool cleared = await service.ClearAsync("alice", CancellationToken.None);

        Assert.True(cleared);
        string url = await service.GetUrlAsync(CancellationToken.None);
        Assert.Equal("tcp://localhost:5556", url);
        bool clearedAgain = await service.ClearAsync("alice", CancellationToken.None);
        Assert.False(clearedAgain);
    }

    /// <summary>保存时操作者为空会被拒绝，避免留下无法追溯的设置变更。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveRejectsEmptyOperator()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService(null);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveAsync("tcp://localhost:5556", " ", CancellationToken.None));
    }

    /// <summary>地址校验拒绝空值、缺协议、非 tcp 协议、缺主机、缺端口、非法端口与夹带路径的输入。</summary>
    /// <param name="url">待校验的非法地址。</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("localhost:5556")]
    [InlineData("http://localhost:5556")]
    [InlineData("tcp://localhost")]
    [InlineData("tcp://localhost:0")]
    [InlineData("tcp://localhost:99999")]
    [InlineData("tcp://:5556")]
    [InlineData("tcp://localhost:5556/path")]
    public void ValidateUrlRejectsInvalidValues(string? url)
    {
        Assert.Throws<ArgumentException>(() => EaCommunicationSettingsService.ValidateUrl(url));
    }

    /// <summary>没有覆盖值时，完整选项为默认 NetMQ 通信与配置文件地址，令牌为空。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task GetOptionsDefaultsToNetMqWithConfiguredUrl()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService("tcp://localhost:5556");

        EaCommunicationOptions options = await service.GetOptionsAsync(CancellationToken.None);

        Assert.Equal(EaCommunicationSettingsService.TransportNetMq, options.Transport);
        Assert.False(options.UseWebSocket);
        Assert.Equal("tcp://localhost:5556", options.NetMqUrl);
        Assert.Equal("", options.WsToken);
    }

    /// <summary>保存完整设置后，新服务实例读回相同的通信方式、地址与令牌。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveAllPersistsTransportAndToken()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService(null);

        EaCommunicationOptions saved = await service.SaveAllAsync(
            "tcp://127.0.0.1:6001",
            "WebSocket",
            "token-abc_123",
            "alice",
            CancellationToken.None);
        EaCommunicationSettingsService freshService = testDatabase.CreateService(null);
        EaCommunicationOptions options = await freshService.GetOptionsAsync(CancellationToken.None);

        Assert.True(saved.UseWebSocket);
        Assert.Equal(EaCommunicationSettingsService.TransportWebSocket, options.Transport);
        Assert.Equal("tcp://127.0.0.1:6001", options.NetMqUrl);
        Assert.Equal("token-abc_123", options.WsToken);
    }

    /// <summary>选择 WebSocket 但令牌为空时保存被拒绝，避免切过去后 EA 无法连入。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveAllRejectsWebSocketWithoutToken()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService(null);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveAllAsync(
                "tcp://localhost:5556",
                "websocket",
                " ",
                "alice",
                CancellationToken.None));
    }

    /// <summary>不受支持的通信方式在保存时被拒绝。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveAllRejectsUnknownTransport()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        EaCommunicationSettingsService service = testDatabase.CreateService(null);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveAllAsync(
                "tcp://localhost:5556",
                "carrier-pigeon",
                "",
                "alice",
                CancellationToken.None));
    }

    /// <summary>通信方式规范化只认 websocket（不区分大小写与首尾空白），其余一律回退 NetMQ。</summary>
    /// <param name="raw">原始通信方式文本。</param>
    /// <param name="expected">预期的规范化结果。</param>
    [Theory]
    [InlineData("websocket", "websocket")]
    [InlineData(" WebSocket ", "websocket")]
    [InlineData("netmq", "netmq")]
    [InlineData("", "netmq")]
    [InlineData(null, "netmq")]
    [InlineData("unknown", "netmq")]
    public void NormalizeTransportMapsValues(string? raw, string expected)
    {
        Assert.Equal(expected, EaCommunicationSettingsService.NormalizeTransport(raw));
    }

    /// <summary>令牌校验拒绝非法字符与超长值，生成的新令牌可通过校验且长度为 32。</summary>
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

        /// <summary>用给定的配置文件 Url 值构建配置对象。</summary>
        /// <param name="configuredUrl">写入配置项 Url 的值；为 null 时不写该配置项。</param>
        /// <returns>内存配置对象。</returns>
        public IConfiguration BuildConfiguration(string? configuredUrl)
        {
            var values = new Dictionary<string, string?>();
            if (configuredUrl != null)
            {
                values["Url"] = configuredUrl;
            }

            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
            return configuration;
        }

        /// <summary>用主上下文与给定配置值创建被测服务。</summary>
        /// <param name="configuredUrl">配置文件中的 Url 值；为 null 时不配置。</param>
        /// <returns>被测的 EA 通信设置服务。</returns>
        public EaCommunicationSettingsService CreateService(string? configuredUrl)
        {
            return new EaCommunicationSettingsService(
                Database,
                BuildConfiguration(configuredUrl),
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
