using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证授权设置的格式校验、加密保存、验证缓存写入与失败保留、清除和剩余天数计算，全部使用内存 SQLite 与假验证服务，不连接真实博客。</summary>
public sealed class LicenseSettingsServiceTests
{
    /// <summary>测试用的合法授权码（64 位十六进制，小写）。</summary>
    private const string ValidKey = "5e5cdc07aba42703595d13bff0e19377be7a4b38b0575baffbf4ff6f093c1613";

    /// <summary>授权码校验拒绝空值、长度不对与含非十六进制字符的输入。</summary>
    /// <param name="licenseKey">待校验的非法授权码。</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("5e5cdc07aba42703595d13bff0e19377be7a4b38b0575baffbf4ff6f093c16")]
    [InlineData("5e5cdc07aba42703595d13bff0e19377be7a4b38b0575baffbf4ff6f093c16133")]
    [InlineData("ge5cdc07aba42703595d13bff0e19377be7a4b38b0575baffbf4ff6f093c1613")]
    [InlineData("5e5cdc07-ba42703595d13bff0e19377be7a4b38b0575baffbf4ff6f093c161")]
    public void ValidateLicenseKeyRejectsInvalidValues(string? licenseKey)
    {
        Assert.Throws<ArgumentException>(() => LicenseSettingsService.ValidateLicenseKey(licenseKey));
    }

    /// <summary>授权码校验会去首尾空白并把大写十六进制统一为小写。</summary>
    [Fact]
    public void ValidateLicenseKeyNormalizesCaseAndWhitespace()
    {
        string normalized = LicenseSettingsService.ValidateLicenseKey("  " + ValidKey.ToUpperInvariant() + " ");

        Assert.Equal(ValidKey, normalized);
    }

    /// <summary>保存时操作者为空会被拒绝，避免留下无法追溯的设置变更。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveRejectsEmptyOperator()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        LicenseSettingsService service = testDatabase.CreateService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveAsync(ValidKey, " ", CancellationToken.None));
    }

    /// <summary>授权码格式非法时保存直接抛错且不写任何记录。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveWithInvalidFormatWritesNothing()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        LicenseSettingsService service = testDatabase.CreateService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveAsync("not-a-license-key", "alice", CancellationToken.None));

        int rowCount = await testDatabase.Database.LicenseSettings.CountAsync();
        Assert.Equal(0, rowCount);
    }

    /// <summary>保存合法授权码后立即验证成功：应用与有效期写入缓存，授权码以密文落库、掩码可从新作用域读回，请求体带的是规范化小写授权码。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveAndVerifySuccessCachesApplicationAndExpiry()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        testDatabase.VerifyHandler.Responder = _ => JsonResponse(SuccessEnvelopeJson(
            new DateTime(2026, 10, 26),
            new DateTime(2027, 10, 26)));
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.SaveAsync(ValidKey.ToUpperInvariant(), "alice", CancellationToken.None);

        Assert.True(status.HasLicense);
        Assert.True(status.LastVerifySucceeded);
        Assert.Equal("OpenOrders 桌面端", status.ApplicationName);
        Assert.Equal("openorders", status.AppKey);
        Assert.Equal(new DateTime(2026, 10, 26), status.StartDate);
        Assert.Equal(new DateTime(2027, 10, 26), status.ExpireDate);
        Assert.NotNull(status.LastVerifiedUtc);
        Assert.Equal("5e5cdc…1613", status.MaskedLicenseKey);
        Assert.NotNull(testDatabase.VerifyHandler.LastRequestBody);
        Assert.Contains($"\"licenseKey\":\"{ValidKey}\"", testDatabase.VerifyHandler.LastRequestBody);
        var saved = await testDatabase.Database.LicenseSettings.SingleAsync();
        Assert.NotEqual(ValidKey, saved.ProtectedLicenseKey);
        Assert.DoesNotContain(ValidKey, saved.ProtectedLicenseKey);
        Assert.Equal("alice", saved.UpdatedBy);
        await using OpenOrdersDbContext freshDatabase = testDatabase.CreateFreshDatabase();
        var freshService = new LicenseSettingsService(
            freshDatabase,
            new FakeDataProtectionProvider(),
            new StubHttpClientFactory(testDatabase.VerifyHandler),
            testDatabase.BuildConfiguration(),
            NullLogger<LicenseSettingsService>.Instance);
        LicenseStatusView freshStatus = await freshService.GetStatusAsync(CancellationToken.None);
        Assert.Equal("5e5cdc…1613", freshStatus.MaskedLicenseKey);
        Assert.Equal(new DateTime(2027, 10, 26), freshStatus.ExpireDate);
    }

    /// <summary>验证返回无效时：失败与原因被记录，授权码仍保存，但不把应用与有效期写进缓存（同时验证 PascalCase 信封可被大小写不敏感解析）。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SaveWithInvalidKeyRecordsFailureWithoutCachingApplication()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        testDatabase.VerifyHandler.Responder = _ => JsonResponse(
            "{\"Success\":false,\"Message\":\"授权码无效或已停用\",\"Data\":null}");
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.SaveAsync(ValidKey, "alice", CancellationToken.None);

        Assert.True(status.HasLicense);
        Assert.False(status.LastVerifySucceeded);
        Assert.Equal("授权码无效或已停用", status.LastVerifyMessage);
        Assert.Null(status.ApplicationName);
        Assert.Null(status.AppKey);
        Assert.Null(status.StartDate);
        Assert.Null(status.ExpireDate);
        Assert.Null(status.RemainingDays);
        int rowCount = await testDatabase.Database.LicenseSettings.CountAsync();
        Assert.Equal(1, rowCount);
    }

    /// <summary>没有保存授权码时刷新验证直接返回未授权状态，且不向验证服务发出请求。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RefreshWithoutLicenseDoesNotCallService()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.RefreshAsync(CancellationToken.None);

        Assert.False(status.HasLicense);
        Assert.Equal(0, testDatabase.VerifyHandler.CallCount);
    }

    /// <summary>刷新时验证服务返回 500：只记录失败，原有应用与到期缓存保持不变。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RefreshHttpErrorKeepsPreviousCache()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        LicenseSettingsService service = testDatabase.CreateService();
        await service.SaveAsync(ValidKey, "alice", CancellationToken.None);
        testDatabase.VerifyHandler.Responder = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        LicenseStatusView status = await service.RefreshAsync(CancellationToken.None);

        Assert.False(status.LastVerifySucceeded);
        Assert.Contains("500", status.LastVerifyMessage);
        Assert.Equal("OpenOrders 桌面端", status.ApplicationName);
        Assert.Equal(new DateTime(2027, 10, 26), status.ExpireDate);
    }

    /// <summary>刷新时网络异常：只记录失败，原有应用与到期缓存保持不变。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RefreshNetworkExceptionKeepsPreviousCache()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        LicenseSettingsService service = testDatabase.CreateService();
        await service.SaveAsync(ValidKey, "alice", CancellationToken.None);
        testDatabase.VerifyHandler.Responder = _ => throw new HttpRequestException("网络不可达");

        LicenseStatusView status = await service.RefreshAsync(CancellationToken.None);

        Assert.False(status.LastVerifySucceeded);
        Assert.Equal("暂时无法连接授权验证服务，请稍后重试。", status.LastVerifyMessage);
        Assert.Equal("OpenOrders 桌面端", status.ApplicationName);
        Assert.Equal(new DateTime(2027, 10, 26), status.ExpireDate);
    }

    /// <summary>切换到未绑定的新交易账号：旧账号的应用与到期缓存被清除，闸门状态变为无授权，且请求不再带旧账号的应用标识。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RefreshByAccountAfterSwitchToUnboundAccountClearsPreviousCache()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        testDatabase.Database.LicenseSettings.Add(new LicenseSetting
        {
            TradingAccount = "60038884",
            ApplicationName = "旧应用",
            AppKey = "13",
            StartDate = new DateTime(2026, 10, 26),
            ExpireDate = GetBeijingToday().AddDays(30),
            LastVerifySucceeded = true
        });
        await testDatabase.Database.SaveChangesAsync();
        testDatabase.VerifyHandler.Responder = _ => JsonResponse(
            "{\"success\":false,\"message\":\"该交易账号未绑定有效授权\",\"data\":null}");
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.RefreshByAccountAsync("70000001", CancellationToken.None);

        Assert.Equal("70000001", status.TradingAccount);
        Assert.False(status.LastVerifySucceeded);
        Assert.Null(status.ExpireDate);
        Assert.Equal(LicenseGateState.NoLicense, status.GateState);
        Assert.Contains("\"account\":\"70000001\"", testDatabase.VerifyHandler.LastRequestBody);
        Assert.Contains("\"appKey\":null", testDatabase.VerifyHandler.LastRequestBody);
        LicenseSetting saved = await testDatabase.Database.LicenseSettings.SingleAsync();
        Assert.Null(saved.ExpireDate);
        Assert.Null(saved.ApplicationName);
    }

    /// <summary>同一交易账号被博客明确答复未绑定时同样清除到期缓存，闸门立即按无授权锁定（区别于临时故障的保留缓存）。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RefreshByAccountSameAccountDefinitiveFailureClearsCache()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        testDatabase.Database.LicenseSettings.Add(new LicenseSetting
        {
            TradingAccount = "60038884",
            ApplicationName = "应用",
            AppKey = "13",
            StartDate = new DateTime(2026, 10, 26),
            ExpireDate = GetBeijingToday().AddDays(30),
            LastVerifySucceeded = true
        });
        await testDatabase.Database.SaveChangesAsync();
        testDatabase.VerifyHandler.Responder = _ => JsonResponse(
            "{\"success\":false,\"message\":\"该交易账号未绑定有效授权\",\"data\":null}");
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.RefreshByAccountAsync("60038884", CancellationToken.None);

        Assert.False(status.LastVerifySucceeded);
        Assert.Null(status.ExpireDate);
        Assert.Equal(LicenseGateState.NoLicense, status.GateState);
    }

    /// <summary>同一交易账号校验遇到服务 500 时属临时失败：只记录失败，原有应用与到期缓存保持不变。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RefreshByAccountSameAccountHttpErrorKeepsCache()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        DateTime expireDate = GetBeijingToday().AddDays(30);
        testDatabase.Database.LicenseSettings.Add(new LicenseSetting
        {
            TradingAccount = "60038884",
            ApplicationName = "应用",
            AppKey = "13",
            StartDate = new DateTime(2026, 10, 26),
            ExpireDate = expireDate,
            LastVerifySucceeded = true
        });
        await testDatabase.Database.SaveChangesAsync();
        testDatabase.VerifyHandler.Responder = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.RefreshByAccountAsync("60038884", CancellationToken.None);

        Assert.False(status.LastVerifySucceeded);
        Assert.Equal("应用", status.ApplicationName);
        Assert.Equal(expireDate, status.ExpireDate);
        Assert.Equal(LicenseGateState.Valid, status.GateState);
    }

    /// <summary>清除后授权不复存在；再次清除返回 false 表示本来就没有。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task ClearRemovesLicense()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        LicenseSettingsService service = testDatabase.CreateService();
        await service.SaveAsync(ValidKey, "alice", CancellationToken.None);

        bool cleared = await service.ClearAsync("alice", CancellationToken.None);

        Assert.True(cleared);
        LicenseStatusView status = await service.GetStatusAsync(CancellationToken.None);
        Assert.False(status.HasLicense);
        bool clearedAgain = await service.ClearAsync("alice", CancellationToken.None);
        Assert.False(clearedAgain);
    }

    /// <summary>剩余天数按北京时间今天计算：到期日在 363 天后时剩余 363 天且未过期。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RemainingDaysCountsFromBeijingToday()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        DateTime beijingToday = GetBeijingToday();
        testDatabase.VerifyHandler.Responder = _ => JsonResponse(SuccessEnvelopeJson(
            beijingToday.AddDays(-30),
            beijingToday.AddDays(363)));
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.SaveAsync(ValidKey, "alice", CancellationToken.None);

        Assert.Equal(363, status.RemainingDays);
        Assert.False(status.IsExpired);
    }

    /// <summary>今天到期时剩余 0 天且不算过期（到期日当天仍有效）。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RemainingDaysZeroWhenExpiringToday()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        DateTime beijingToday = GetBeijingToday();
        testDatabase.VerifyHandler.Responder = _ => JsonResponse(SuccessEnvelopeJson(
            beijingToday.AddDays(-364),
            beijingToday));
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.SaveAsync(ValidKey, "alice", CancellationToken.None);

        Assert.Equal(0, status.RemainingDays);
        Assert.False(status.IsExpired);
    }

    /// <summary>到期日在昨天时剩余天数为 -1 并标记已过期。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RemainingDaysNegativeWhenExpired()
    {
        await using TestDatabase testDatabase = await TestDatabase.CreateAsync();
        DateTime beijingToday = GetBeijingToday();
        testDatabase.VerifyHandler.Responder = _ => JsonResponse(SuccessEnvelopeJson(
            beijingToday.AddDays(-365),
            beijingToday.AddDays(-1)));
        LicenseSettingsService service = testDatabase.CreateService();

        LicenseStatusView status = await service.SaveAsync(ValidKey, "alice", CancellationToken.None);

        Assert.Equal(-1, status.RemainingDays);
        Assert.True(status.IsExpired);
    }

    /// <summary>掩码只保留授权码前 6 位与后 4 位。</summary>
    [Fact]
    public void MaskLicenseKeyKeepsEdgesOnly()
    {
        string masked = LicenseSettingsService.MaskLicenseKey(ValidKey);

        Assert.Equal("5e5cdc…1613", masked);
    }

    /// <summary>与服务一致地取北京时间今天日期，组装相对到期日的测试用例。</summary>
    /// <returns>北京时间今天的日期。</returns>
    private static DateTime GetBeijingToday()
    {
        TimeZoneInfo beijingTimeZone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, beijingTimeZone).Date;
    }

    /// <summary>组装验证成功信封 JSON（camelCase 属性名，与博客 ResultData 契约示例一致）。</summary>
    /// <param name="startDate">授权生效日期。</param>
    /// <param name="expireDate">授权到期日期。</param>
    /// <returns>可直接作为响应正文的 JSON 文本。</returns>
    private static string SuccessEnvelopeJson(DateTime startDate, DateTime expireDate)
    {
        return "{\"success\":true,\"message\":\"授权有效\",\"data\":{"
            + "\"applicationName\":\"OpenOrders 桌面端\",\"appKey\":\"openorders\","
            + $"\"startDate\":\"{startDate:yyyy-MM-dd}T00:00:00\","
            + $"\"expireDate\":\"{expireDate:yyyy-MM-dd}T00:00:00\"}}}}";
    }

    /// <summary>把 JSON 文本包装为 200 响应。</summary>
    /// <param name="json">响应正文 JSON。</param>
    /// <returns>带 JSON 内容的成功响应。</returns>
    private static HttpResponseMessage JsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    /// <summary>假验证服务处理器：记录调用次数与最近请求体，响应由测试通过 Responder 指定。</summary>
    private sealed class StubVerifyHandler : HttpMessageHandler
    {
        /// <summary>生成响应的委托，默认返回固定有效期的成功信封。</summary>
        public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } = _ => JsonResponse(
            SuccessEnvelopeJson(new DateTime(2026, 10, 26), new DateTime(2027, 10, 26)));

        /// <summary>累计收到的请求次数。</summary>
        public int CallCount { get; private set; }

        /// <summary>最近一次请求的正文文本。</summary>
        public string? LastRequestBody { get; private set; }

        /// <summary>记录请求并按 Responder 返回响应。</summary>
        /// <param name="request">被测服务发出的请求。</param>
        /// <param name="cancellationToken">请求取消标记。</param>
        /// <returns>Responder 指定的响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequestBody = request.Content == null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return Responder(request);
        }
    }

    /// <summary>把固定处理器包装成 HttpClient 的工厂替身，忽略客户端名称。</summary>
    /// <param name="handler">所有创建出的客户端共用的假处理器。</param>
    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        /// <summary>用共享处理器创建客户端，且不随客户端释放而释放处理器。</summary>
        /// <param name="name">客户端名称，本替身忽略。</param>
        /// <returns>挂载假处理器的客户端。</returns>
        public HttpClient CreateClient(string name)
        {
            return new HttpClient(handler, disposeHandler: false);
        }
    }

    /// <summary>可逆的假数据保护：密文只是加了固定前缀，用于验证服务确实走加密存储且不保存明文。</summary>
    private sealed class FakeDataProtectionProvider : IDataProtectionProvider
    {
        /// <summary>创建假保护器，忽略用途字符串。</summary>
        /// <param name="purpose">保护用途，本替身忽略。</param>
        /// <returns>假保护器。</returns>
        public IDataProtector CreateProtector(string purpose)
        {
            return new FakeProtector();
        }

        /// <summary>以固定字节前缀实现可逆的假加密解密。</summary>
        private sealed class FakeProtector : IDataProtector
        {
            /// <summary>假密文的固定前缀。</summary>
            private static readonly byte[] Marker = Encoding.UTF8.GetBytes("fake-protected:");

            /// <summary>嵌套创建时返回自身。</summary>
            /// <param name="purpose">保护用途，本替身忽略。</param>
            /// <returns>当前保护器。</returns>
            public IDataProtector CreateProtector(string purpose)
            {
                return this;
            }

            /// <summary>给明文字节加上前缀作为假密文。</summary>
            /// <param name="plaintext">明文字节。</param>
            /// <returns>带前缀的假密文字节。</returns>
            public byte[] Protect(byte[] plaintext)
            {
                return Marker.Concat(plaintext).ToArray();
            }

            /// <summary>校验并去掉前缀还原明文；前缀不对时按解密失败抛错。</summary>
            /// <param name="protectedData">假密文字节。</param>
            /// <returns>还原的明文字节。</returns>
            /// <exception cref="CryptographicException">密文缺少假前缀时抛出。</exception>
            public byte[] Unprotect(byte[] protectedData)
            {
                if (!protectedData.AsSpan().StartsWith(Marker))
                {
                    throw new CryptographicException("Invalid protected data.");
                }

                return protectedData[Marker.Length..];
            }
        }
    }

    /// <summary>为每个测试准备一个独立的内存 SQLite 数据库、假验证处理器与服务构造工具。</summary>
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

        /// <summary>本测试共用的假验证服务处理器。</summary>
        public StubVerifyHandler VerifyHandler { get; } = new();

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

        /// <summary>构建带测试验证地址的配置对象。</summary>
        /// <returns>内存配置对象。</returns>
        public IConfiguration BuildConfiguration()
        {
            var values = new Dictionary<string, string?>
            {
                ["License:VerifyUrl"] = "https://example.test/License/Verify"
            };
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
            return configuration;
        }

        /// <summary>用主上下文、假保护与假验证处理器创建被测服务。</summary>
        /// <returns>被测的授权设置服务。</returns>
        public LicenseSettingsService CreateService()
        {
            return new LicenseSettingsService(
                Database,
                new FakeDataProtectionProvider(),
                new StubHttpClientFactory(VerifyHandler),
                BuildConfiguration(),
                NullLogger<LicenseSettingsService>.Instance);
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
