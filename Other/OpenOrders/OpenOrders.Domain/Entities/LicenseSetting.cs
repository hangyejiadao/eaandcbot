namespace OpenOrders.Domain.Entities;

/// <summary>保存软件授权（License）的单行设置：加密存放授权码，并缓存最近一次向博客验证服务核对到的应用与有效期，供设置页与侧边栏展示，全表只保留一行。</summary>
public sealed class LicenseSetting
{
    /// <summary>设置的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>经 DataProtection 加密后的授权码，最多 2048 个字符；明文授权码不落库。</summary>
    public string ProtectedLicenseKey { get; set; } = "";

    /// <summary>最近一次按账号校验时使用的 MT5 交易账号（登录名），最多 64 个字符；从未按账号校验时为空。授权现以交易账号绑定为准，本字段记录站点当前交易账号。</summary>
    public string? TradingAccount { get; set; }

    /// <summary>最近一次验证确认的授权应用名称，最多 256 个字符；从未验证成功时为空。</summary>
    public string? ApplicationName { get; set; }

    /// <summary>最近一次验证确认的应用标识，最多 128 个字符；从未验证成功时为空。</summary>
    public string? AppKey { get; set; }

    /// <summary>最近一次验证确认的授权生效日期；从未验证成功时为空。</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>最近一次验证确认的授权到期日期；从未验证成功时为空。</summary>
    public DateTime? ExpireDate { get; set; }

    /// <summary>最近一次调用验证服务的 UTC 时间；从未验证时为空。</summary>
    public DateTime? LastVerifiedUtc { get; set; }

    /// <summary>最近一次验证是否成功确认授权有效；验证失败或尚未验证时为 false。</summary>
    public bool LastVerifySucceeded { get; set; }

    /// <summary>最近一次验证的结果说明（成功说明或失败原因），最多 512 个字符；尚未验证时为空。</summary>
    public string? LastVerifyMessage { get; set; }

    /// <summary>最近一次保存授权码的操作者用户名，最多 256 个字符。</summary>
    public string UpdatedBy { get; set; } = "";

    /// <summary>最近一次保存授权码的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}
