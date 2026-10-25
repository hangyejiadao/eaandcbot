using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>将端口转发配置页面的请求转发到独立 OpenOrders API。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class PortForwardsModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>读取当前用户的全部转发规则及实时监听状态。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetStateAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/port-forwards", cancellationToken));
    }

    /// <summary>保存转发规则：带编号时更新已有规则，否则新增。</summary>
    /// <param name="input">原始规则 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return id > 0
            ? ProxyAsync(api.PutJsonRawAsync($"api/port-forwards/{id}", input, cancellationToken))
            : ProxyAsync(api.PostJsonRawAsync("api/port-forwards", input, cancellationToken));
    }

    /// <summary>删除转发规则并停止对应监听。</summary>
    /// <param name="input">包含规则编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostDeleteAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return ProxyAsync(api.DeleteRawAsync($"api/port-forwards/{id}", cancellationToken));
    }

    /// <summary>从原始 JSON 中读取规则编号；缺失或非法时按 0 处理。</summary>
    /// <param name="input">表单提交的原始 JSON。</param>
    /// <returns>规则编号。</returns>
    private static int ReadId(JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        if (!input.TryGetProperty("id", out JsonElement idElement))
        {
            return 0;
        }

        return idElement.ValueKind == JsonValueKind.Number && idElement.TryGetInt32(out int id) ? id : 0;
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
