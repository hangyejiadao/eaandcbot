using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>
/// 黄金因子看板页面：全部计算在服务端完成（因子 z 分数、岭回归信号与 SHAP 归因、IC、体制、回测），
/// 页面只负责经 API 取数与渲染，不在浏览器端重算口径。
/// </summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class GoldMonitorModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>页面初始选择的品种，来自地址参数；为空时前端默认 XAUUSD。</summary>
    [BindProperty(SupportsGet = true)]
    public string Symbol { get; set; } = string.Empty;

    /// <summary>
    /// 调用 API 读取指定品种的黄金看板 JSON。
    /// </summary>
    /// <param name="symbol">需要查询的交易品种。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public async Task<IActionResult> OnGetDashboardAsync(
        string? symbol,
        CancellationToken cancellationToken)
    {
        ApiResult result = await api.GetGoldDashboardAsync(symbol, cancellationToken);
        return result.ToContentResult();
    }
}
