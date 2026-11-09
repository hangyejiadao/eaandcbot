using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OpenOrders.Application.Security;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>管理用户表账户：首次启动时从部署配置初始化种子账户，并提供登录校验与修改密码。</summary>
/// <param name="database">保存账户记录的数据库上下文。</param>
/// <param name="configuration">包含种子账户用户名和密码的部署配置。</param>
/// <param name="timeProvider">提供当前 UTC 时间的时间源。</param>
/// <param name="logger">记录种子初始化结果与凭据异常的诊断日志。</param>
public sealed class UserAccountService(
    OpenOrdersDbContext database,
    IConfiguration configuration,
    TimeProvider timeProvider,
    ILogger<UserAccountService> logger)
{
    /// <summary>新密码允许的最小长度。</summary>
    public const int MinimumPasswordLength = 6;

    /// <summary>新密码允许的最大长度，与登录表单的输入上限保持一致。</summary>
    public const int MaximumPasswordLength = 128;

    /// <summary>管理员账户的用户名：重置接口按此名称定位账户（不区分大小写），不存在时以此名称新建。</summary>
    public const string AdminUserName = "admin";

    /// <summary>重置接口为管理员账户设置的固定应急密码；仅供服务器本机应急恢复，登录后应立即修改。</summary>
    public const string AdminResetPassword = "Change-me";

    /// <summary>当用户表为空时，用部署配置中的账户密码创建唯一初始账户；已有账户时不做任何修改。</summary>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>本次创建了种子账户时为 true；已有账户或配置未提供凭据时为 false。</returns>
    public async Task<bool> EnsureSeedUserAsync(CancellationToken cancellationToken)
    {
        if (await database.Users.AnyAsync(cancellationToken))
        {
            return false;
        }

        string userName = configuration["Authentication:UserName"] ?? string.Empty;
        string password = configuration["Authentication:Password"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
        {
            logger.LogWarning("用户表为空且部署配置未提供 Authentication 凭据，跳过种子账户初始化。");
            return false;
        }

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        database.Users.Add(new AppUser
        {
            UserName = userName.Trim(),
            PasswordHash = PasswordHasher.HashPassword(password),
            CreatedUtc = now,
            PasswordChangedUtc = now
        });
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("已根据部署配置初始化账户 {UserName}。", userName.Trim());
        return true;
    }

    /// <summary>判断用户表中是否已有任何账户，供登录接口区分“尚未初始化”与“凭据错误”。</summary>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>存在至少一个账户时为 true。</returns>
    public Task<bool> HasAnyUserAsync(CancellationToken cancellationToken)
    {
        return database.Users.AnyAsync(cancellationToken);
    }

    /// <summary>校验登录凭据并返回账户保存的标准用户名，用户名或密码不匹配时返回 null。</summary>
    /// <param name="userName">提交的用户名，按大小写敏感匹配。</param>
    /// <param name="password">提交的明文密码，仅在内存中与哈希比对。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>校验通过时为账户用户名，否则为 null。</returns>
    public async Task<string?> ValidateCredentialsAsync(string userName, string password, CancellationToken cancellationToken)
    {
        AppUser? user = await database.Users.FirstOrDefaultAsync(item => item.UserName == userName, cancellationToken);
        if (user is null || !PasswordHasher.VerifyPassword(password, user.PasswordHash))
        {
            return null;
        }

        return user.UserName;
    }

    /// <summary>校验当前密码后为账户设置新密码，并更新密码修改时间。</summary>
    /// <param name="userName">当前已登录账户的用户名。</param>
    /// <param name="currentPassword">账户当前密码。</param>
    /// <param name="newPassword">希望设置的新密码，长度需在允许范围内且不能与当前密码相同。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <exception cref="ArgumentException">账户不存在、当前密码不正确或新密码不符合规则时抛出。</exception>
    public async Task ChangePasswordAsync(string userName, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        AppUser user = await database.Users.FirstOrDefaultAsync(item => item.UserName == userName, cancellationToken)
            ?? throw new ArgumentException("当前账户不存在。");
        if (!PasswordHasher.VerifyPassword(currentPassword, user.PasswordHash))
        {
            throw new ArgumentException("当前密码不正确。");
        }

        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < MinimumPasswordLength)
        {
            throw new ArgumentException($"新密码至少需要 {MinimumPasswordLength} 个字符。");
        }

        if (newPassword.Length > MaximumPasswordLength)
        {
            throw new ArgumentException($"新密码不能超过 {MaximumPasswordLength} 个字符。");
        }

        if (string.Equals(newPassword, currentPassword, StringComparison.Ordinal))
        {
            throw new ArgumentException("新密码不能与当前密码相同。");
        }

        user.PasswordHash = PasswordHasher.HashPassword(newPassword);
        user.PasswordChangedUtc = timeProvider.GetUtcNow().UtcDateTime;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("账户 {UserName} 已修改密码。", user.UserName);
    }

    /// <summary>把管理员账户的密码直接重置为固定应急密码；管理员账户不存在时按管理员用户名新建。仅供服务器本机应急恢复，调用入口由控制器限制为回环地址。</summary>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>Created 表示本次是否新建了账户；UserName 为实际被重置或新建的账户名（已存在时保留库中原有大小写）。</returns>
    public async Task<(bool Created, string UserName)> ResetAdminPasswordAsync(CancellationToken cancellationToken)
    {
        List<AppUser> users = await database.Users.ToListAsync(cancellationToken);
        AppUser? admin = users.FirstOrDefault(
            item => string.Equals(item.UserName, AdminUserName, StringComparison.OrdinalIgnoreCase));
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        if (admin is null)
        {
            admin = new AppUser
            {
                UserName = AdminUserName,
                PasswordHash = PasswordHasher.HashPassword(AdminResetPassword),
                CreatedUtc = now,
                PasswordChangedUtc = now
            };
            database.Users.Add(admin);
            await database.SaveChangesAsync(cancellationToken);
            logger.LogInformation("已新建管理员账户 {UserName} 并设置应急重置密码。", admin.UserName);
            return (true, admin.UserName);
        }

        admin.PasswordHash = PasswordHasher.HashPassword(AdminResetPassword);
        admin.PasswordChangedUtc = now;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("管理员账户 {UserName} 的密码已通过重置接口重置。", admin.UserName);
        return (false, admin.UserName);
    }
}
