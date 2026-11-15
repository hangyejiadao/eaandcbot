using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>将 SuperEa 配置页面的请求转发到独立 OpenOrders API；导出下载由页面直接链接 API 的 export 接口，不经本页中转。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class SuperEaConfigModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>读取当前用户指定品种的完整 SuperEa 配置。</summary>
    /// <param name="symbol">交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetStateAsync(string? symbol, CancellationToken cancellationToken)
    {
        string path = "api/superea-config?symbol=" + Uri.EscapeDataString(symbol ?? "");
        return ProxyAsync(api.GetRawAsync(path, cancellationToken));
    }

    /// <summary>保存当前用户指定品种的完整 SuperEa 配置。</summary>
    /// <param name="input">包含品种与完整配置的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/superea-config", input, cancellationToken));
    }

    /// <summary>把当前用户指定品种已保存的配置经 WebSocket 发送到 EA。</summary>
    /// <param name="input">包含品种的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应，含发送结果与 EA 应答。</returns>
    public Task<IActionResult> OnPostPushAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/superea-config/push", input, cancellationToken));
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
