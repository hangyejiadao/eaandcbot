using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Security;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 验证用户表种子初始化、登录凭据校验与修改密码规则。</summary>
public sealed class UserAccountTests
{
    /// <summary>验证空用户表按迁移建表后可用配置账户初始化，且密码以哈希保存并可校验。</summary>
    /// <returns>种子初始化与凭据校验的异步验证任务。</returns>
    [Fact]
    public async Task SeedCreatesUserFromConfigurationAndValidatesCredentials()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"openorders-users-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
                .UseSqlite($"Data Source={databasePath}")
                .Options;
            await using var database = new OpenOrdersDbContext(options);
            await database.Database.MigrateAsync();
            UserAccountService service = CreateService(database, "admin", "secret-123");

            Assert.False(await service.HasAnyUserAsync(CancellationToken.None));
            Assert.True(await service.EnsureSeedUserAsync(CancellationToken.None));
            Assert.True(await service.HasAnyUserAsync(CancellationToken.None));
            Assert.False(await service.EnsureSeedUserAsync(CancellationToken.None));

            var user = Assert.Single(await database.Users.ToListAsync());
            Assert.Equal("admin", user.UserName);
            Assert.NotEqual("secret-123", user.PasswordHash);
            Assert.DoesNotContain("secret-123", user.PasswordHash);
            Assert.Equal(user.CreatedUtc, user.PasswordChangedUtc);

            Assert.Equal("admin", await service.ValidateCredentialsAsync("admin", "secret-123", CancellationToken.None));
            Assert.Null(await service.ValidateCredentialsAsync("admin", "wrong-password", CancellationToken.None));
            Assert.Null(await service.ValidateCredentialsAsync("Admin", "secret-123", CancellationToken.None));
            Assert.Null(await service.ValidateCredentialsAsync("nobody", "secret-123", CancellationToken.None));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    /// <summary>验证配置未提供凭据时不创建种子账户，登录接口可据此区分尚未初始化。</summary>
    /// <returns>无配置种子跳过的异步验证任务。</returns>
    [Fact]
    public async Task SeedSkippedWhenConfigurationMissing()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        UserAccountService service = CreateService(database, null, null);

        Assert.False(await service.EnsureSeedUserAsync(CancellationToken.None));
        Assert.False(await service.HasAnyUserAsync(CancellationToken.None));
        Assert.Empty(await database.Users.ToListAsync());
    }

    /// <summary>验证修改密码要求当前密码正确、新密码长度合规且与旧密码不同，成功后旧密码失效。</summary>
    /// <returns>修改密码规则的异步验证任务。</returns>
    [Fact]
    public async Task ChangePasswordEnforcesRulesAndReplacesCredential()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        UserAccountService service = CreateService(database, "admin", "secret-123");
        Assert.True(await service.EnsureSeedUserAsync(CancellationToken.None));

        ArgumentException wrongCurrent = await Assert.ThrowsAsync<ArgumentException>(
            () => service.ChangePasswordAsync("admin", "not-current", "new-secret-1", CancellationToken.None));
        Assert.Equal("当前密码不正确。", wrongCurrent.Message);
        ArgumentException tooShort = await Assert.ThrowsAsync<ArgumentException>(
            () => service.ChangePasswordAsync("admin", "secret-123", "12345", CancellationToken.None));
        Assert.Contains("至少", tooShort.Message);
        ArgumentException sameAsCurrent = await Assert.ThrowsAsync<ArgumentException>(
            () => service.ChangePasswordAsync("admin", "secret-123", "secret-123", CancellationToken.None));
        Assert.Equal("新密码不能与当前密码相同。", sameAsCurrent.Message);

        await service.ChangePasswordAsync("admin", "secret-123", "new-secret-1", CancellationToken.None);
        Assert.Null(await service.ValidateCredentialsAsync("admin", "secret-123", CancellationToken.None));
        Assert.Equal("admin", await service.ValidateCredentialsAsync("admin", "new-secret-1", CancellationToken.None));
        var user = Assert.Single(await database.Users.ToListAsync());
        Assert.True(user.PasswordChangedUtc >= user.CreatedUtc);
    }

    /// <summary>验证密码哈希可往返校验，且损坏的哈希串一律判定为不匹配。</summary>
    [Fact]
    public void PasswordHasherRoundTripsAndRejectsMalformedHashes()
    {
        string hash = PasswordHasher.HashPassword("p@ssw0rd");
        Assert.True(PasswordHasher.VerifyPassword("p@ssw0rd", hash));
        Assert.False(PasswordHasher.VerifyPassword("p@ssw0rd!", hash));
        Assert.False(PasswordHasher.VerifyPassword("p@ssw0rd", "not-a-hash"));
        Assert.False(PasswordHasher.VerifyPassword("p@ssw0rd", "PBKDF2-SHA256.abc.!!.??"));
        Assert.NotEqual(hash, PasswordHasher.HashPassword("p@ssw0rd"));
    }

    /// <summary>验证重置接口把已存在管理员账户（用户名大小写不同）的密码换成应急密码，且不新建账户、旧密码失效。</summary>
    /// <returns>重置已存在管理员账户的异步验证任务。</returns>
    [Fact]
    public async Task ResetAdminPasswordReplacesExistingAdminCredential()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        UserAccountService service = CreateService(database, "Admin", "secret-123");
        Assert.True(await service.EnsureSeedUserAsync(CancellationToken.None));

        (bool created, string userName) = await service.ResetAdminPasswordAsync(CancellationToken.None);

        Assert.False(created);
        Assert.Equal("Admin", userName);
        Assert.Single(await database.Users.ToListAsync());
        Assert.Null(await service.ValidateCredentialsAsync("Admin", "secret-123", CancellationToken.None));
        Assert.Equal("Admin", await service.ValidateCredentialsAsync("Admin", "Change-me", CancellationToken.None));
    }

    /// <summary>验证管理员账户不存在时，重置接口新建 admin 账户并设置应急密码，可直接登录。</summary>
    /// <returns>重置时新建管理员账户的异步验证任务。</returns>
    [Fact]
    public async Task ResetAdminPasswordCreatesAdminWhenMissing()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        UserAccountService service = CreateService(database, null, null);

        (bool created, string userName) = await service.ResetAdminPasswordAsync(CancellationToken.None);

        Assert.True(created);
        Assert.Equal("admin", userName);
        Assert.Equal("admin", await service.ValidateCredentialsAsync("admin", "Change-me", CancellationToken.None));
    }

    /// <summary>使用内存 SQLite 与指定配置凭据创建账户服务。</summary>
    /// <param name="database">已建表的数据库上下文。</param>
    /// <param name="userName">配置中的种子用户名；为空表示未配置。</param>
    /// <param name="password">配置中的种子密码；为空表示未配置。</param>
    /// <returns>可直接调用的账户服务。</returns>
    private static UserAccountService CreateService(OpenOrdersDbContext database, string? userName, string? password)
    {
        var values = new Dictionary<string, string?>();
        if (userName is not null)
        {
            values["Authentication:UserName"] = userName;
        }

        if (password is not null)
        {
            values["Authentication:Password"] = password;
        }

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new UserAccountService(database, configuration, TimeProvider.System, NullLogger<UserAccountService>.Instance);
    }
}
