using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Security;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 验证用户表种子初始化、登录凭据校验与修改密码规则。</summary>
public sealed class UserAccountTests
{
    /// <summary>验证空用户表按迁移建表后可用内置账户初始化，且密码以哈希保存并可校验。</summary>
    /// <returns>种子初始化与凭据校验的异步验证任务。</returns>
    [Fact]
    public async Task SeedCreatesBuiltInUserAndValidatesCredentials()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"openorders-users-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
                .UseSqlite($"Data Source={databasePath};Pooling=False")
                .Options;
            await using var database = new OpenOrdersDbContext(options);
            await database.Database.MigrateAsync();
            UserAccountService service = CreateService(database);

            Assert.False(await service.HasAnyUserAsync(CancellationToken.None));
            Assert.True(await service.EnsureSeedUserAsync(CancellationToken.None));
            Assert.True(await service.HasAnyUserAsync(CancellationToken.None));
            Assert.False(await service.EnsureSeedUserAsync(CancellationToken.None));

            var user = Assert.Single(await database.Users.ToListAsync());
            Assert.Equal("admin", user.UserName);
            Assert.NotEqual("change-me", user.PasswordHash);
            Assert.DoesNotContain("change-me", user.PasswordHash);
            Assert.Equal(user.CreatedUtc, user.PasswordChangedUtc);

            Assert.Equal("admin", await service.ValidateCredentialsAsync("admin", "change-me", CancellationToken.None));
            Assert.Null(await service.ValidateCredentialsAsync("admin", "wrong-password", CancellationToken.None));
            Assert.Null(await service.ValidateCredentialsAsync("Admin", "change-me", CancellationToken.None));
            Assert.Null(await service.ValidateCredentialsAsync("nobody", "change-me", CancellationToken.None));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    /// <summary>验证修改密码后重新初始化不会覆盖已有账户或恢复内置密码。</summary>
    /// <returns>已有账户和修改后密码保持不变的异步验证任务。</returns>
    [Fact]
    public async Task SeedPreservesExistingUserAndChangedPassword()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
        await using var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        UserAccountService service = CreateService(database);
        Assert.True(await service.EnsureSeedUserAsync(CancellationToken.None));
        await service.ChangePasswordAsync("admin", "change-me", "new-secret-1", CancellationToken.None);
        var originalUser = Assert.Single(await database.Users.AsNoTracking().ToListAsync());
        database.ChangeTracker.Clear();

        UserAccountService restartedService = CreateService(database);
        Assert.False(await restartedService.EnsureSeedUserAsync(CancellationToken.None));
        Assert.True(await restartedService.HasAnyUserAsync(CancellationToken.None));
        var user = Assert.Single(await database.Users.AsNoTracking().ToListAsync());
        Assert.Equal(originalUser.PasswordHash, user.PasswordHash);
        Assert.Equal(originalUser.PasswordChangedUtc, user.PasswordChangedUtc);
        Assert.Null(await restartedService.ValidateCredentialsAsync("admin", "change-me", CancellationToken.None));
        Assert.Equal("admin", await restartedService.ValidateCredentialsAsync("admin", "new-secret-1", CancellationToken.None));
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
        UserAccountService service = CreateService(database);
        Assert.True(await service.EnsureSeedUserAsync(CancellationToken.None));

        ArgumentException wrongCurrent = await Assert.ThrowsAsync<ArgumentException>(
            () => service.ChangePasswordAsync("admin", "not-current", "new-secret-1", CancellationToken.None));
        Assert.Equal("当前密码不正确。", wrongCurrent.Message);
        ArgumentException tooShort = await Assert.ThrowsAsync<ArgumentException>(
            () => service.ChangePasswordAsync("admin", "change-me", "12345", CancellationToken.None));
        Assert.Contains("至少", tooShort.Message);
        ArgumentException sameAsCurrent = await Assert.ThrowsAsync<ArgumentException>(
            () => service.ChangePasswordAsync("admin", "change-me", "change-me", CancellationToken.None));
        Assert.Equal("新密码不能与当前密码相同。", sameAsCurrent.Message);

        await service.ChangePasswordAsync("admin", "change-me", "new-secret-1", CancellationToken.None);
        Assert.Null(await service.ValidateCredentialsAsync("admin", "change-me", CancellationToken.None));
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

    /// <summary>使用已建表的 SQLite 数据库创建采用内置初始凭据的账户服务。</summary>
    /// <param name="database">已建表的数据库上下文。</param>
    /// <returns>可直接调用的账户服务。</returns>
    private static UserAccountService CreateService(OpenOrdersDbContext database)
    {
        return new UserAccountService(database, TimeProvider.System, NullLogger<UserAccountService>.Instance);
    }
}
