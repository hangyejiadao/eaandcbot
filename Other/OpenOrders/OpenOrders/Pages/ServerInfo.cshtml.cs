using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OpenOrders.Pages;

/// <summary>服务器信息页：展示运行本网站的服务器的 CPU、内存、磁盘与系统状态，数据由页面脚本每 5 秒调用服务器信息接口自动刷新。</summary>
[Authorize]
public sealed class ServerInfoModel : PageModel
{
    /// <summary>显示服务器信息页面。</summary>
    public void OnGet()
    {
    }
}
