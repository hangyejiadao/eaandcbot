using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Pages;

/// <summary>EA 通信设置页：展示当前生效的 EA 通信地址及其来源，保存数据库覆盖值或恢复配置文件默认值，变更即时生效、无需重启网站。</summary>
/// <param name="eaCommunication">读写 EA 通信地址设置的服务。</param>
/// <param name="logger">记录设置页保存异常的日志。</param>
[Authorize]
public sealed class EaCommunicationModel(
    EaCommunicationSettingsService eaCommunication,
    ILogger<EaCommunicationModel> logger) : PageModel
{
    /// <summary>把覆盖值保存时间换算为北京时间展示时使用的时区。</summary>
    private static readonly TimeZoneInfo BeijingTimeZone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");

    /// <summary>表单中待保存的 EA 通信地址。</summary>
    [BindProperty]
    public string EaUrl { get; set; } = "";

    /// <summary>当前生效的 EA 通信地址。</summary>
    public string EffectiveUrl { get; private set; } = "";

    /// <summary>配置文件中的默认 EA 通信地址，供对照展示。</summary>
    public string ConfiguredUrl { get; private set; } = "";

    /// <summary>当前生效地址是否来自页面保存的数据库覆盖值；否则来自配置文件。</summary>
    public bool UsesOverride { get; private set; }

    /// <summary>覆盖值的最近保存说明（操作者与北京时间）；无覆盖值时为空。</summary>
    public string? OverrideUpdatedText { get; private set; }

    /// <summary>保存或恢复默认失败时展示的错误说明。</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>保存或恢复默认成功后展示的确认说明。</summary>
    public string? SuccessMessage { get; private set; }

    /// <summary>加载当前生效地址、来源与覆盖值信息并显示页面。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>设置页面结果。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadStateAsync(cancellationToken);
        EaUrl = EffectiveUrl;
        return Page();
    }

    /// <summary>校验并保存新的 EA 通信地址覆盖值，保存成功后后续 EA 通信立即改用新地址。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含成功或错误提示。</returns>
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            string savedUrl = await eaCommunication.SaveAsync(EaUrl, userName, cancellationToken);
            SuccessMessage = $"EA 通信地址已保存为 {savedUrl}，即时生效，无需重启。";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "保存 EA 通信地址被拒绝，输入={Url}", EaUrl);
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "保存 EA 通信地址失败，输入={Url}", EaUrl);
            ErrorMessage = "保存失败，请稍后重试。";
        }

        await LoadStateAsync(cancellationToken);
        if (SuccessMessage != null)
        {
            EaUrl = EffectiveUrl;
        }

        return Page();
    }

    /// <summary>清除数据库覆盖值，恢复使用配置文件中的 EA 通信地址，清除后即时生效。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含恢复结果提示。</returns>
    public async Task<IActionResult> OnPostResetAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            bool cleared = await eaCommunication.ClearAsync(userName, cancellationToken);
            SuccessMessage = cleared
                ? "已清除页面保存的地址，恢复使用配置文件中的 EA 通信地址，即时生效。"
                : "当前没有页面保存的地址，正在使用配置文件中的 EA 通信地址。";
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "清除 EA 通信地址覆盖值失败。");
            ErrorMessage = "恢复默认失败，请稍后重试。";
        }

        await LoadStateAsync(cancellationToken);
        EaUrl = EffectiveUrl;
        return Page();
    }

    /// <summary>读取覆盖值与配置默认值，组装页面展示所需的当前状态。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>状态加载完成后的任务。</returns>
    private async Task LoadStateAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? overrideSetting = await eaCommunication.GetOverrideAsync(cancellationToken);
        ConfiguredUrl = eaCommunication.GetConfiguredUrl();
        UsesOverride = overrideSetting != null && !string.IsNullOrWhiteSpace(overrideSetting.Url);
        EffectiveUrl = UsesOverride ? overrideSetting!.Url : ConfiguredUrl;
        if (overrideSetting == null)
        {
            OverrideUpdatedText = null;
            return;
        }

        DateTime beijingTime = TimeZoneInfo.ConvertTimeFromUtc(overrideSetting.UpdatedUtc, BeijingTimeZone);
        OverrideUpdatedText = $"最近保存：{overrideSetting.UpdatedBy} · {beijingTime:yyyy-MM-dd HH:mm:ss}（北京时间）";
    }
}
