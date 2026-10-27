using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>将订单管理页面的请求转发到独立 OpenOrders API。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class TradeManagementModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>读取账户摘要、当前持仓、挂单与服务端聚合字段。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetOverviewAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/trade-management/overview", cancellationToken));
    }

    /// <summary>平仓指定票号的单个持仓。</summary>
    /// <param name="input">包含品种与持仓票号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostCloseAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/trade-management/close", input, cancellationToken));
    }

    /// <summary>删除指定票号的挂单。</summary>
    /// <param name="input">包含品种与挂单票号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostDeleteOrderAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/trade-management/delete-order", input, cancellationToken));
    }

    /// <summary>修改持仓或挂单的止盈止损。</summary>
    /// <param name="input">包含品种、票号、票号类型与止盈止损的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostModifySlTpAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/trade-management/modify-sl-tp", input, cancellationToken));
    }

    /// <summary>设置禁止缓存并转发 API 响应。</summary>
    /// <param name="responseTask">进行中的 API 请求。</param>
    /// <returns>保留状态码和内容类型的响应。</returns>
    private async Task<IActionResult> ProxyAsync(Task<ApiResult> responseTask)
    {
        Response.Headers.CacheControl = "no-store";
        ApiResult result = await responseTask;
        return result.ToContentResult();
    }
}
