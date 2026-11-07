using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>授权设置页：按 MT5 交易账号向博客校验授权（主方式），也保留粘贴授权码保存并即时核对（备用方式），展示授权应用、交易账号、有效期、剩余天数与最近一次验证结果。</summary>
/// <param name="licenseSettings">读写授权设置与验证缓存的服务。</param>
/// <param name="licenseAccountCheck">按当前交易账号执行一轮授权校验的编排服务。</param>
/// <param name="logger">记录设置页操作异常的日志；日志中不出现完整授权码。</param>
[Authorize]
public sealed class LicenseSettingsModel(
    LicenseSettingsService licenseSettings,
    LicenseAccountCheckService licenseAccountCheck,
    ILogger<LicenseSettingsModel> logger) : PageModel
{
    /// <summary>把最近验证时间换算为北京时间展示时使用的时区。</summary>
    private static readonly TimeZoneInfo BeijingTimeZone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");

    /// <summary>打开页面时，缓存超过该时长未验证则自动刷新一次。</summary>
    private static readonly TimeSpan RefreshStaleAfter = TimeSpan.FromHours(1);

    /// <summary>表单中待保存的授权码。</summary>
    [BindProperty]
    public string LicenseKey { get; set; } = "";

    /// <summary>当前授权状态视图，来自本地缓存（保存与刷新操作后为最新验证结果）。</summary>
    public LicenseStatusView Status { get; private set; } = LicenseStatusView.Empty;

    /// <summary>最近验证时间的北京时间文本；尚未验证时为空。</summary>
    public string? LastVerifiedText { get; private set; }

    /// <summary>操作失败时展示的错误说明。</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>操作成功后展示的确认说明。</summary>
    public string? SuccessMessage { get; private set; }

    /// <summary>状态徽标的 Bootstrap 颜色类：未授权灰、已过期或 7 天内到期红、8–30 天黄、其余（含永久）绿。</summary>
    public string StatusBadgeClass
    {
        get
        {
            if (!Status.HasLicense)
            {
                return "text-bg-secondary";
            }

            if (Status.RemainingDays == null)
            {
                return "text-bg-secondary";
            }

            if (Status.GateState == LicenseGateState.Grace)
            {
                return "text-bg-warning";
            }

            if (Status.IsExpired || Status.RemainingDays <= 7)
            {
                return "text-bg-danger";
            }

            if (Status.RemainingDays <= 30)
            {
                return "text-bg-warning";
            }

            return "text-bg-success";
        }
    }

    /// <summary>状态徽标文本：未授权、已过期、永久授权或剩余天数。</summary>
    public string StatusBadgeText
    {
        get
        {
            if (!Status.HasLicense)
            {
                return "未授权";
            }

            if (Status.GateState == LicenseGateState.Grace)
            {
                return $"免费期剩 {Status.GraceDaysRemaining} 天";
            }

            if (Status.GateState == LicenseGateState.Locked)
            {
                return "已停用";
            }

            if (Status.IsExpired)
            {
                return "已过期";
            }

            if (Status.IsPermanent)
            {
                return "永久授权";
            }

            if (Status.RemainingDays == null)
            {
                return "待验证";
            }

            return $"剩余 {Status.RemainingDays} 天";
        }
    }

    /// <summary>剩余天数一栏的展示文本：无到期缓存时为占位符，永久授权与已过期有专门文案。</summary>
    public string RemainingText
    {
        get
        {
            if (!Status.HasLicense || Status.RemainingDays == null)
            {
                return "—";
            }

            if (Status.GateState == LicenseGateState.Grace)
            {
                return $"已过期 {-Status.RemainingDays} 天，免费期剩 {Status.GraceDaysRemaining} 天";
            }

            if (Status.IsExpired)
            {
                return $"已过期 {-Status.RemainingDays} 天";
            }

            if (Status.IsPermanent)
            {
                return "永久";
            }

            return $"{Status.RemainingDays} 天";
        }
    }

    /// <summary>加载授权状态并显示页面；缓存超过一小时未验证（或从未验证）时，先自动按交易账号刷新一次，按账号未成功且存有授权码时再按授权码刷新一次（失败不影响页面打开）。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>设置页面结果。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        Status = await licenseSettings.GetStatusAsync(cancellationToken);
        bool isStale = Status.LastVerifiedUtc == null
            || DateTime.UtcNow - Status.LastVerifiedUtc.Value > RefreshStaleAfter;
        if (isStale)
        {
            try
            {
                Status = await licenseAccountCheck.RunAsync(User.Identity?.Name, cancellationToken);
                if (!Status.LastVerifySucceeded && Status.MaskedLicenseKey != null)
                {
                    Status = await licenseSettings.RefreshAsync(cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "打开授权设置页时自动刷新校验失败，继续展示缓存状态。");
            }
        }

        UpdateDisplayTexts();
        return Page();
    }

    /// <summary>按当前 MT5 交易账号重新向博客校验授权：读到账号并校验成功时提示通过；未读到账号或校验未通过时展示具体原因。</summary>
    /// <param name="cancellationToken">取消校验的标记。</param>
    /// <returns>设置页面结果，含校验结果提示。</returns>
    public async Task<IActionResult> OnPostRefreshByAccountAsync(CancellationToken cancellationToken)
    {
        try
        {
            Status = await licenseAccountCheck.RunAsync(User.Identity?.Name, cancellationToken);
            if (Status.LastVerifySucceeded && Status.TradingAccount != null)
            {
                SuccessMessage = $"已按交易账号 {Status.TradingAccount} 重新校验，授权记录已确认。";
            }
            else if (Status.TradingAccount == null)
            {
                ErrorMessage = "未读到当前 MT5 交易账号，请确认 MT5 MCP 配置可用且终端已登录交易账户。";
            }
            else
            {
                ErrorMessage = $"按交易账号校验未通过：{Status.LastVerifyMessage}";
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "按交易账号重新校验失败。");
            ErrorMessage = "按交易账号校验失败，请稍后重试。";
            Status = await licenseSettings.GetStatusAsync(cancellationToken);
        }

        UpdateDisplayTexts();
        return Page();
    }

    /// <summary>校验并保存授权码，随后立即验证：通过时提示成功，未通过时授权码仍保留并展示验证失败原因。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含成功或错误提示。</returns>
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            Status = await licenseSettings.SaveAsync(LicenseKey, userName, cancellationToken);
            if (Status.LastVerifySucceeded)
            {
                SuccessMessage = "授权已保存，验证通过。";
            }
            else
            {
                ErrorMessage = $"授权码已保存，但验证未通过：{Status.LastVerifyMessage}";
            }
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "保存授权码被拒绝。");
            ErrorMessage = exception.Message;
            Status = await licenseSettings.GetStatusAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "保存授权码失败。");
            ErrorMessage = "保存失败，请稍后重试。";
            Status = await licenseSettings.GetStatusAsync(cancellationToken);
        }

        UpdateDisplayTexts();
        return Page();
    }

    /// <summary>重新向验证服务核对当前授权码，刷新应用与有效期缓存。</summary>
    /// <param name="cancellationToken">取消验证的标记。</param>
    /// <returns>设置页面结果，含刷新结果提示。</returns>
    public async Task<IActionResult> OnPostRefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            Status = await licenseSettings.RefreshAsync(cancellationToken);
            if (!Status.HasLicense)
            {
                ErrorMessage = "尚未保存授权码，无需刷新验证。";
            }
            else if (Status.LastVerifySucceeded)
            {
                SuccessMessage = "验证已刷新，授权有效。";
            }
            else
            {
                ErrorMessage = $"验证未通过：{Status.LastVerifyMessage}";
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "刷新授权验证失败。");
            ErrorMessage = "刷新验证失败，请稍后重试。";
            Status = await licenseSettings.GetStatusAsync(cancellationToken);
        }

        UpdateDisplayTexts();
        return Page();
    }

    /// <summary>清除已保存的授权码与验证缓存，清除后侧边栏恢复未授权展示。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含清除结果提示。</returns>
    public async Task<IActionResult> OnPostClearAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            bool cleared = await licenseSettings.ClearAsync(userName, cancellationToken);
            SuccessMessage = cleared
                ? "已清除保存的授权码与验证缓存。"
                : "当前没有保存的授权码。";
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "清除授权设置失败。");
            ErrorMessage = "清除失败，请稍后重试。";
        }

        Status = await licenseSettings.GetStatusAsync(cancellationToken);
        UpdateDisplayTexts();
        return Page();
    }

    /// <summary>根据当前状态组装最近验证时间的北京时间展示文本。</summary>
    private void UpdateDisplayTexts()
    {
        if (Status.LastVerifiedUtc == null)
        {
            LastVerifiedText = null;
            return;
        }

        DateTime beijingTime = TimeZoneInfo.ConvertTimeFromUtc(Status.LastVerifiedUtc.Value, BeijingTimeZone);
        LastVerifiedText = $"{beijingTime:yyyy-MM-dd HH:mm:ss}（北京时间）";
    }
}
