using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Services;

namespace OpenOrders.ViewComponents;

/// <summary>侧边栏左下角的授权状态组件：只读本地验证缓存展示到期日与剩余天数，绝不在渲染时发起验证请求；读取失败时按未授权兜底，保证整站布局渲染不受影响。</summary>
/// <param name="licenseSettings">读取授权状态缓存的服务。</param>
/// <param name="logger">记录状态读取异常的日志。</param>
public sealed class LicenseStatusViewComponent(
    LicenseSettingsService licenseSettings,
    ILogger<LicenseStatusViewComponent> logger) : ViewComponent
{
    /// <summary>读取当前授权状态并渲染侧边栏授权小块，点击跳转授权设置页。</summary>
    /// <returns>授权状态组件视图结果。</returns>
    public async Task<IViewComponentResult> InvokeAsync()
    {
        LicenseStatusView status;
        try
        {
            status = await licenseSettings.GetStatusAsync(HttpContext.RequestAborted);
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "侧边栏读取授权状态失败，按未授权展示。");
            status = LicenseStatusView.Empty;
        }

        return View(status);
    }
}
