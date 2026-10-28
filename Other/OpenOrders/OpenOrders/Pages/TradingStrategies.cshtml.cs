using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>将策略管理页面的请求转发到独立 OpenOrders API。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class TradingStrategiesModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>读取当前用户的全部策略。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetStateAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/trading-strategies", cancellationToken));
    }

    /// <summary>保存策略：带编号时更新已有策略，否则新增。</summary>
    /// <param name="input">原始策略 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return id > 0
            ? ProxyAsync(api.PutJsonRawAsync($"api/trading-strategies/{id}", input, cancellationToken))
            : ProxyAsync(api.PostJsonRawAsync("api/trading-strategies", input, cancellationToken));
    }

    /// <summary>删除策略；历史订单记录保留名称快照，不受影响。</summary>
    /// <param name="input">包含策略编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostDeleteAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return ProxyAsync(api.DeleteRawAsync($"api/trading-strategies/{id}", cancellationToken));
    }

    /// <summary>从原始 JSON 中读取策略编号；缺失或非法时按 0 处理。</summary>
    /// <param name="input">表单提交的原始 JSON。</param>
    /// <returns>策略编号。</returns>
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
