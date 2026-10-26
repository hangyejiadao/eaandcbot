namespace OpenOrders.Domain.Entities;

/// <summary>保存可登录网站的账户及密码哈希；用户名是业务数据归属标识，明文密码从不落库。</summary>
public sealed class AppUser
{
    /// <summary>账户唯一编号。</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>登录用户名，唯一且大小写敏感，同时作为各业务数据的归属用户。</summary>
    public string UserName { get; set; } = "";

    /// <summary>PBKDF2 密码哈希的 Base64 表示，内含算法、迭代次数、盐和子密钥。</summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>账户创建时间（UTC）。</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>最近一次设置或修改密码的 UTC 时间；初始化账户与创建时间相同。</summary>
    public DateTime PasswordChangedUtc { get; set; } = DateTime.UtcNow;
}
