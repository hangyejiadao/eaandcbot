using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>授权闸门状态：决定程序在当前授权状态下能否运行，由授权到期日与 3 天免费期推导。</summary>
public enum LicenseGateState
{
    /// <summary>没有任何可用授权记录（未绑定、未保存或从未校验成功），程序不可运行。</summary>
    NoLicense,

    /// <summary>授权在有效期内，程序正常运行。</summary>
    Valid,

    /// <summary>授权已过期但仍在 3 天免费期内，程序可运行并提示尽快续期。</summary>
    Grace,

    /// <summary>授权过期且免费期已结束，程序停止运行。</summary>
    Locked
}

/// <summary>授权状态的只读视图：供授权设置页与侧边栏组件展示，剩余天数按北京时间今天计算，负数表示已过期。</summary>
/// <param name="HasLicense">是否已保存授权码。</param>
/// <param name="ApplicationName">最近一次验证确认的授权应用名称；未验证成功时为空。</param>
/// <param name="AppKey">最近一次验证确认的应用标识；未验证成功时为空。</param>
/// <param name="StartDate">最近一次验证确认的授权生效日期；未验证成功时为空。</param>
/// <param name="ExpireDate">最近一次验证确认的授权到期日期；未验证成功时为空。</param>
/// <param name="RemainingDays">按北京时间今天计算的剩余天数（到期日减今天），可为负数；无到期缓存时为空。</param>
/// <param name="IsExpired">授权是否已过期（剩余天数小于零）。</param>
/// <param name="LastVerifiedUtc">最近一次调用验证服务的 UTC 时间；从未验证时为空。</param>
/// <param name="LastVerifySucceeded">最近一次验证是否成功确认授权有效。</param>
/// <param name="LastVerifyMessage">最近一次验证的结果说明；尚未验证时为空。</param>
/// <param name="MaskedLicenseKey">授权码掩码（前 6 位 + … + 后 4 位）；无授权或解密失败时为空。</param>
public sealed record LicenseStatusView(
    bool HasLicense,
    string? ApplicationName,
    string? AppKey,
    DateTime? StartDate,
    DateTime? ExpireDate,
    int? RemainingDays,
    bool IsExpired,
    DateTime? LastVerifiedUtc,
    bool LastVerifySucceeded,
    string? LastVerifyMessage,
    string? MaskedLicenseKey)
{
    /// <summary>是否为永久授权：到期年份达到生效年份加 90 年及以上时视为永久（博客端永久方案按生效日加 100 年落库）。</summary>
    public bool IsPermanent => StartDate.HasValue
        && ExpireDate.HasValue
        && ExpireDate.Value.Year >= StartDate.Value.Year + 90;

    /// <summary>授权过期后的免费运行时长（天）：到期日之后 3 天内仍可运行，第 4 天起停止运行。</summary>
    public const int GracePeriodDays = 3;

    /// <summary>最近一次按账号校验使用的 MT5 交易账号；从未按账号校验时为空。仅作展示与诊断，不参与闸门计算。</summary>
    public string? TradingAccount { get; init; }

    /// <summary>授权闸门状态：无授权记录或无到期缓存为 NoLicense；未过期为 Valid；过期 3 天内为 Grace；过期超过 3 天为 Locked。</summary>
    public LicenseGateState GateState
    {
        get
        {
            if (!HasLicense || RemainingDays == null)
            {
                return LicenseGateState.NoLicense;
            }

            if (RemainingDays.Value >= 0)
            {
                return LicenseGateState.Valid;
            }

            if (RemainingDays.Value >= -GracePeriodDays)
            {
                return LicenseGateState.Grace;
            }

            return LicenseGateState.Locked;
        }
    }

    /// <summary>免费期剩余天数（含今天）：仅在 Grace 状态下有值，0 表示今天是免费期最后一天；其他状态为空。</summary>
    public int? GraceDaysRemaining
    {
        get
        {
            if (GateState != LicenseGateState.Grace || RemainingDays == null)
            {
                return null;
            }

            return RemainingDays.Value + GracePeriodDays;
        }
    }

    /// <summary>无任何授权记录时的空状态，侧边栏组件在读取失败时用作兜底展示。</summary>
    public static LicenseStatusView Empty { get; } = new(
        false,
        null,
        null,
        null,
        null,
        null,
        false,
        null,
        false,
        null,
        null);
}

/// <summary>管理软件授权：授权码经 DataProtection 加密后存入单行设置，保存与刷新时调用博客的授权验证服务核对应用与有效期，并缓存结果供页面与侧边栏展示。</summary>
/// <param name="database">网站共用的数据库。</param>
/// <param name="protection">用于加密授权码的数据保护服务。</param>
/// <param name="httpClientFactory">创建授权验证请求客户端的工厂。</param>
/// <param name="configuration">提供验证服务地址的配置。</param>
/// <param name="logger">记录授权保存与验证上下文的日志；日志中绝不出现完整授权码。</param>
public sealed class LicenseSettingsService(
    OpenOrdersDbContext database,
    IDataProtectionProvider protection,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<LicenseSettingsService> logger)
{
    /// <summary>授权验证专用 HttpClient 的注册名称；Program.cs 用它注册带 10 秒超时、且摘除了请求日志处理器的客户端，避免完整授权码被写进请求日志。</summary>
    public const string VerifyHttpClientName = "LicenseVerify";

    /// <summary>配置中缺失验证地址时使用的博客授权验证服务默认地址。</summary>
    private const string DefaultVerifyUrl = "https://hangyejiadao.vip/License/Verify";

    /// <summary>配置中缺失按账号校验地址时使用的博客按账号校验服务默认地址。</summary>
    private const string DefaultVerifyByAccountUrl = "https://hangyejiadao.vip/License/VerifyByAccount";

    /// <summary>单次授权验证请求的最长等待时间。</summary>
    private static readonly TimeSpan VerifyTimeout = TimeSpan.FromSeconds(10);

    /// <summary>计算剩余天数时使用的北京时间时区。</summary>
    private static readonly TimeZoneInfo BeijingTimeZone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");

    /// <summary>解析验证服务响应信封的 JSON 设置：属性名大小写不敏感，兼容博客 ResultData 信封的实际大小写。</summary>
    private static readonly JsonSerializerOptions VerifyJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>本服务专用的授权码数据保护器。</summary>
    private IDataProtector Protector => protection.CreateProtector("OpenOrders.License.v1");

    /// <summary>读取当前授权状态：只读本地缓存，不调用验证服务。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>由缓存组装的授权状态视图；未保存授权码时 HasLicense 为 false。</returns>
    public async Task<LicenseStatusView> GetStatusAsync(CancellationToken cancellationToken)
    {
        LicenseSetting? setting = await database.LicenseSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
        return BuildStatus(setting);
    }

    /// <summary>保存授权码：校验格式后加密写入单行设置，并立即调用验证服务核对，验证结果（成功或失败原因）一并落库。</summary>
    /// <param name="licenseKey">待保存的授权码，必须是 64 位十六进制串，大小写不限。</param>
    /// <param name="updatedBy">执行保存的已认证用户名。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>保存并完成一次验证后的授权状态视图；验证未通过时 LastVerifySucceeded 为 false 并带原因，授权码本身仍已保存。</returns>
    /// <exception cref="ArgumentException">操作者为空，或授权码为空、长度不是 64 位或含非十六进制字符时抛出。</exception>
    public async Task<LicenseStatusView> SaveAsync(string? licenseKey, string updatedBy, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("保存授权设置时操作者不能为空。", nameof(updatedBy));
        }

        string normalizedKey = ValidateLicenseKey(licenseKey);
        LicenseSetting? setting = await database.LicenseSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            setting = new LicenseSetting();
            database.LicenseSettings.Add(setting);
        }

        setting.ProtectedLicenseKey = Protector.Protect(normalizedKey);
        setting.UpdatedBy = updatedBy;
        setting.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "授权码已保存（掩码 {MaskedLicenseKey}），操作者={UserName}，开始验证",
            MaskLicenseKey(normalizedKey),
            updatedBy);
        await VerifyAndCacheAsync(setting, normalizedKey, cancellationToken);
        return BuildStatus(setting);
    }

    /// <summary>重新调用验证服务核对当前授权码：成功时刷新应用与有效期缓存；博客明确返回无授权时清除到期缓存使闸门锁定；临时失败时只记录失败结果并保留原有到期缓存。</summary>
    /// <param name="cancellationToken">本次验证取消标记。</param>
    /// <returns>验证后的授权状态视图；未保存授权码时直接返回当前状态、不发出请求。</returns>
    public async Task<LicenseStatusView> RefreshAsync(CancellationToken cancellationToken)
    {
        LicenseSetting? setting = await database.LicenseSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null || string.IsNullOrWhiteSpace(setting.ProtectedLicenseKey))
        {
            return BuildStatus(setting);
        }

        string licenseKey;
        try
        {
            licenseKey = Protector.Unprotect(setting.ProtectedLicenseKey);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "已保存的授权码解密失败，需要重新保存授权码。");
            setting.LastVerifiedUtc = DateTime.UtcNow;
            setting.LastVerifySucceeded = false;
            setting.LastVerifyMessage = "本地保存的授权码无法解密，请重新保存授权码。";
            await database.SaveChangesAsync(cancellationToken);
            return BuildStatus(setting);
        }

        await VerifyAndCacheAsync(setting, licenseKey, cancellationToken);
        return BuildStatus(setting);
    }

    /// <summary>清除已保存的授权码与全部验证缓存。</summary>
    /// <param name="updatedBy">执行清除的已认证用户名，仅用于日志记录。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>原本存在授权设置并已清除时为 true；本来就没有时为 false。</returns>
    /// <exception cref="ArgumentException">操作者为空时抛出。</exception>
    public async Task<bool> ClearAsync(string updatedBy, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("清除授权设置时操作者不能为空。", nameof(updatedBy));
        }

        LicenseSetting? setting = await database.LicenseSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            return false;
        }

        database.LicenseSettings.Remove(setting);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "授权设置已清除，操作者={UserName}",
            updatedBy);
        return true;
    }

    /// <summary>校验并规范化授权码：去掉首尾空白并转小写，必须是 64 位十六进制串。</summary>
    /// <param name="licenseKey">待校验的授权码文本。</param>
    /// <returns>规范化后的小写授权码。</returns>
    /// <exception cref="ArgumentException">授权码为空、长度不是 64 位或含非十六进制字符时抛出。</exception>
    public static string ValidateLicenseKey(string? licenseKey)
    {
        string candidate = (licenseKey ?? string.Empty).Trim().ToLowerInvariant();
        if (candidate.Length == 0)
        {
            throw new ArgumentException("授权码不能为空。", nameof(licenseKey));
        }

        if (candidate.Length != 64)
        {
            throw new ArgumentException("授权码长度不正确，应为 64 位十六进制字符。", nameof(licenseKey));
        }

        foreach (char character in candidate)
        {
            bool isHexDigit = character is >= '0' and <= '9' or >= 'a' and <= 'f';
            if (!isHexDigit)
            {
                throw new ArgumentException("授权码只能包含十六进制字符（0-9、a-f）。", nameof(licenseKey));
            }
        }

        return candidate;
    }

    /// <summary>生成授权码掩码：保留前 6 位与后 4 位，中间用省略号代替，供页面与日志安全展示。</summary>
    /// <param name="licenseKey">完整的规范化授权码。</param>
    /// <returns>形如 abc123…wxyz 的掩码文本。</returns>
    public static string MaskLicenseKey(string licenseKey)
    {
        return licenseKey[..6] + "…" + licenseKey[^4..];
    }

    /// <summary>调用博客授权验证服务并把结果写回设置行：成功时更新应用与有效期缓存；博客明确返回无授权时清除有效期缓存；临时失败时仅更新验证时间、结果与原因，保留原有到期缓存。</summary>
    /// <param name="setting">已跟踪的授权设置行，验证结果直接写入该行并保存。</param>
    /// <param name="licenseKey">待核对的明文授权码，仅用于本次请求，不写日志。</param>
    /// <param name="cancellationToken">本次验证取消标记；调用方主动取消时异常继续向外抛。</param>
    /// <returns>验证结果落库完成后的任务。</returns>
    private async Task VerifyAndCacheAsync(LicenseSetting setting, string licenseKey, CancellationToken cancellationToken)
    {
        await VerifyCoreAsync(setting, new { licenseKey }, GetVerifyUrl(), cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>按 MT5 交易账号向博客校验授权：把当前交易账号（及已知的应用标识）发给按账号校验接口，博客按绑定关系返回授权起止日期并写入缓存；博客明确返回无授权（账号未绑定等）时清除原有到期缓存，闸门随即锁定；临时失败（网络或服务异常）时保留原有到期缓存。交易账号与上次记录不一致时，先清除旧账号的应用与有效期缓存再校验，避免旧账号的授权被带到新账号上。设置行不存在时自动创建，授权可完全不依赖粘贴的授权码。</summary>
    /// <param name="account">当前 MT5 交易账号（登录名），不能为空。</param>
    /// <param name="cancellationToken">本次验证取消标记；调用方主动取消时异常继续向外抛。</param>
    /// <returns>校验完成并落库后的授权状态视图。</returns>
    /// <exception cref="ArgumentException">交易账号为空时抛出。</exception>
    public async Task<LicenseStatusView> RefreshByAccountAsync(string? account, CancellationToken cancellationToken)
    {
        string normalizedAccount = (account ?? string.Empty).Trim();
        if (normalizedAccount.Length == 0)
        {
            throw new ArgumentException("按交易账号校验时账号不能为空。", nameof(account));
        }

        LicenseSetting? setting = await database.LicenseSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            setting = new LicenseSetting();
            database.LicenseSettings.Add(setting);
        }

        if (!string.Equals(setting.TradingAccount, normalizedAccount, StringComparison.Ordinal))
        {
            // 交易账号已切换：旧账号的应用与有效期缓存对新账号一律无效，先清掉再校验；
            // 本轮校验成功时写入新账号的授权信息，未绑定或临时失败时保持无缓存，闸门按无授权锁定。
            setting.ApplicationName = null;
            setting.AppKey = null;
            setting.StartDate = null;
            setting.ExpireDate = null;
        }

        object payload = new
        {
            account = normalizedAccount,
            appKey = setting.AppKey
        };
        await VerifyCoreAsync(setting, payload, GetVerifyByAccountUrl(), cancellationToken);
        setting.TradingAccount = normalizedAccount;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "已按交易账号刷新授权校验，账号={TradingAccount}，校验成功={Succeeded}",
            normalizedAccount,
            setting.LastVerifySucceeded);
        return BuildStatus(setting);
    }

    /// <summary>向指定的博客校验接口发送一次校验请求并把信封结果应用到设置行（不落库，落库由调用方负责）：成功时更新应用与有效期缓存；博客明确返回无授权时清除有效期缓存；临时失败（状态码异常、网络异常）时仅更新验证时间、结果与原因，保留原有到期缓存。</summary>
    /// <param name="setting">已跟踪的授权设置行，校验结果直接写入该行。</param>
    /// <param name="payload">请求体：按授权码校验时为 licenseKey，按账号校验时为 account 与 appKey；仅用于本次请求，不写日志。</param>
    /// <param name="verifyUrl">本次调用的校验接口完整地址，仅用于失败日志定位。</param>
    /// <param name="cancellationToken">本次验证取消标记；调用方主动取消时异常继续向外抛。</param>
    /// <returns>校验结果写入设置行后的任务。</returns>
    private async Task VerifyCoreAsync(LicenseSetting setting, object payload, string verifyUrl, CancellationToken cancellationToken)
    {
        setting.LastVerifiedUtc = DateTime.UtcNow;
        try
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(VerifyTimeout);
            HttpClient client = httpClientFactory.CreateClient(VerifyHttpClientName);
            using JsonContent requestContent = JsonContent.Create(payload);
            using HttpResponseMessage response = await client.PostAsync(verifyUrl, requestContent, timeoutSource.Token);
            if (!response.IsSuccessStatusCode)
            {
                setting.LastVerifySucceeded = false;
                setting.LastVerifyMessage = $"验证服务返回状态码 {(int)response.StatusCode}，请稍后重试。";
            }
            else
            {
                VerifyEnvelope? envelope = await response.Content
                    .ReadFromJsonAsync<VerifyEnvelope>(VerifyJsonOptions, timeoutSource.Token);
                ApplyEnvelope(setting, envelope);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "调用授权验证服务失败，地址={VerifyUrl}", verifyUrl);
            setting.LastVerifySucceeded = false;
            setting.LastVerifyMessage = "暂时无法连接授权验证服务，请稍后重试。";
        }
    }

    /// <summary>把验证服务响应信封应用到设置行：信封成功且带完整有效期时更新应用缓存；信封明确表示无授权时清除应用与有效期缓存（闸门随即锁定）；响应为空或数据不完整时只记录失败原因、保留原有缓存。</summary>
    /// <param name="setting">待更新的授权设置行。</param>
    /// <param name="envelope">验证服务返回的 ResultData 信封；为空表示响应不可解析。</param>
    private static void ApplyEnvelope(LicenseSetting setting, VerifyEnvelope? envelope)
    {
        if (envelope == null)
        {
            setting.LastVerifySucceeded = false;
            setting.LastVerifyMessage = "验证服务返回为空，请稍后重试。";
            return;
        }

        if (!envelope.Success)
        {
            // 博客已明确答复无授权（账号未绑定、授权码无效或已停用）：这是确定结论而非临时故障，
            // 清除有效期缓存使闸门立即按无授权锁定，不能再沿用上一次成功校验的到期日。
            setting.LastVerifySucceeded = false;
            setting.LastVerifyMessage = NormalizeMessage(envelope.Message) ?? "授权码无效或已停用。";
            setting.ApplicationName = null;
            setting.StartDate = null;
            setting.ExpireDate = null;
            return;
        }

        if (envelope.Data == null || envelope.Data.ExpireDate == null)
        {
            setting.LastVerifySucceeded = false;
            setting.LastVerifyMessage = "验证服务返回的数据不完整，请稍后重试。";
            return;
        }

        setting.ApplicationName = FitToLength(envelope.Data.ApplicationName, 256);
        setting.AppKey = FitToLength(envelope.Data.AppKey, 128);
        setting.StartDate = envelope.Data.StartDate;
        setting.ExpireDate = envelope.Data.ExpireDate;
        setting.LastVerifySucceeded = true;
        setting.LastVerifyMessage = NormalizeMessage(envelope.Message) ?? "授权有效。";
    }

    /// <summary>由设置行组装授权状态视图：计算授权码掩码与按北京时间今天得出的剩余天数。</summary>
    /// <param name="setting">授权设置行；为空表示从未保存过授权。</param>
    /// <returns>可直接供页面展示的授权状态视图。</returns>
    private LicenseStatusView BuildStatus(LicenseSetting? setting)
    {
        if (setting == null)
        {
            return LicenseStatusView.Empty;
        }

        bool hasKey = !string.IsNullOrWhiteSpace(setting.ProtectedLicenseKey);
        bool hasRecord = hasKey
            || !string.IsNullOrWhiteSpace(setting.TradingAccount)
            || setting.ExpireDate.HasValue;
        if (!hasRecord)
        {
            return LicenseStatusView.Empty;
        }

        string? maskedLicenseKey = null;
        if (hasKey)
        {
            try
            {
                string licenseKey = Protector.Unprotect(setting.ProtectedLicenseKey);
                maskedLicenseKey = MaskLicenseKey(licenseKey);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "已保存的授权码解密失败，状态视图不展示掩码。");
            }
        }

        int? remainingDays = null;
        bool isExpired = false;
        if (setting.ExpireDate.HasValue)
        {
            remainingDays = (setting.ExpireDate.Value.Date - GetBeijingToday()).Days;
            isExpired = remainingDays.Value < 0;
        }

        return new LicenseStatusView(
            true,
            setting.ApplicationName,
            setting.AppKey,
            setting.StartDate,
            setting.ExpireDate,
            remainingDays,
            isExpired,
            setting.LastVerifiedUtc,
            setting.LastVerifySucceeded,
            setting.LastVerifyMessage,
            maskedLicenseKey)
        {
            TradingAccount = setting.TradingAccount
        };
    }

    /// <summary>取北京时间（Asia/Shanghai）的今天日期，用于计算授权剩余天数。</summary>
    /// <returns>北京时间今天的日期（时间为零点）。</returns>
    private static DateTime GetBeijingToday()
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BeijingTimeZone).Date;
    }

    /// <summary>读取验证服务地址：优先配置项 License:VerifyUrl，未配置时回退到博客默认地址。</summary>
    /// <returns>授权验证服务的完整地址。</returns>
    private string GetVerifyUrl()
    {
        string? configuredUrl = configuration["License:VerifyUrl"];
        if (string.IsNullOrWhiteSpace(configuredUrl))
        {
            return DefaultVerifyUrl;
        }

        return configuredUrl.Trim();
    }

    /// <summary>读取按账号校验服务地址：优先配置项 License:VerifyByAccountUrl，未配置时回退到博客默认地址。</summary>
    /// <returns>按账号校验服务的完整地址。</returns>
    private string GetVerifyByAccountUrl()
    {
        string? configuredUrl = configuration["License:VerifyByAccountUrl"];
        if (string.IsNullOrWhiteSpace(configuredUrl))
        {
            return DefaultVerifyByAccountUrl;
        }

        return configuredUrl.Trim();
    }

    /// <summary>规范化验证结果说明：去首尾空白并截断到数据库字段上限 512 字。</summary>
    /// <param name="message">验证服务返回的原始说明。</param>
    /// <returns>规范化后的说明；为空白时返回 null。</returns>
    private static string? NormalizeMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        string trimmed = message.Trim();
        if (trimmed.Length > 512)
        {
            return trimmed[..512];
        }

        return trimmed;
    }

    /// <summary>把验证服务返回的文本收进数据库字段长度上限，超长时截断。</summary>
    /// <param name="value">验证服务返回的原始文本。</param>
    /// <param name="maxLength">目标字段的最大长度。</param>
    /// <returns>截断后的文本；原值为空白时返回 null。</returns>
    private static string? FitToLength(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            return trimmed[..maxLength];
        }

        return trimmed;
    }

    /// <summary>博客授权验证服务的 ResultData 响应信封，属性按大小写不敏感解析。</summary>
    private sealed class VerifyEnvelope
    {
        /// <summary>授权码是否有效（无效或已停用时为 false）。</summary>
        public bool Success { get; set; }

        /// <summary>验证结果说明或失败原因。</summary>
        public string? Message { get; set; }

        /// <summary>授权详情；无效时为空。</summary>
        public VerifyData? Data { get; set; }
    }

    /// <summary>验证成功时信封内携带的授权详情。</summary>
    private sealed class VerifyData
    {
        /// <summary>授权应用名称。</summary>
        public string? ApplicationName { get; set; }

        /// <summary>应用标识。</summary>
        public string? AppKey { get; set; }

        /// <summary>授权生效日期。</summary>
        public DateTime? StartDate { get; set; }

        /// <summary>授权到期日期。</summary>
        public DateTime? ExpireDate { get; set; }
    }
}
