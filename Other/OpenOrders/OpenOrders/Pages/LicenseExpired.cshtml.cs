using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>授权过期说明页：授权闸门拦截后的落地页，展示当前授权状态，并说明恢复路径（在博客后台给授权绑定或续期 MT5 交易账号，随后回授权设置页按账号重新校验）。</summary>
/// <param name="licenseSettings">读取授权状态缓存的服务。</param>
/// <param name="logger">记录状态读取异常的日志。</param>
[Authorize]
public sealed class LicenseExpiredModel(
    LicenseSettingsService licenseSettings,
    ILogger<LicenseExpiredModel> logger) : PageModel
{
    /// <summary>当前授权状态视图，来自本地缓存；读取失败时为空状态。</summary>
    public LicenseStatusView Status { get; private set; } = LicenseStatusView.Empty;

    /// <summary>加载授权状态并显示说明页；读取失败时按空状态展示，不阻塞本页打开。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>说明页面结果。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Status = await licenseSettings.GetStatusAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "授权过期说明页读取授权状态失败，按空状态展示。");
            Status = LicenseStatusView.Empty;
        }

        return Page();
    }
}
