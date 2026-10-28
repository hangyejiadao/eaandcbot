using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>将自动交易页面的请求转发到独立 OpenOrders API。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class AutoTradeModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>读取当前用户的全部自动交易配置。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetStateAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/auto-trade", cancellationToken));
    }

    /// <summary>读取配置表单所需的候选项。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetOptionsAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/auto-trade/options", cancellationToken));
    }

    /// <summary>保存配置：带编号时更新已有配置，否则新增。</summary>
    /// <param name="input">原始配置 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return id > 0
            ? ProxyAsync(api.PutJsonRawAsync($"api/auto-trade/{id}", input, cancellationToken))
            : ProxyAsync(api.PostJsonRawAsync("api/auto-trade", input, cancellationToken));
    }

    /// <summary>删除配置及其调度记录；历史运行记录保留。</summary>
    /// <param name="input">包含配置编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostDeleteAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return ProxyAsync(api.DeleteRawAsync($"api/auto-trade/{id}", cancellationToken));
    }

    /// <summary>恢复被自动暂停的配置。</summary>
    /// <param name="input">包含配置编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostResumeAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return ProxyAsync(api.PostRawAsync($"api/auto-trade/{id}/resume", cancellationToken));
    }

    /// <summary>立即手动执行一轮决策并返回本轮结果摘要。</summary>
    /// <param name="input">包含配置编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostRunNowAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        return ProxyAsync(api.PostRawAsync($"api/auto-trade/{id}/run-now", cancellationToken));
    }

    /// <summary>分页读取某条配置的运行记录。</summary>
    /// <param name="input">包含配置编号、页码与每页条数的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostLogsAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        int id = ReadId(input);
        int page = ReadInt(input, "page", 1);
        int pageSize = ReadInt(input, "pageSize", 20);
        return ProxyAsync(api.GetRawAsync($"api/auto-trade/{id}/logs?page={page}&pageSize={pageSize}", cancellationToken));
    }

    /// <summary>从原始 JSON 中读取配置编号；缺失或非法时按 0 处理。</summary>
    /// <param name="input">表单提交的原始 JSON。</param>
    /// <returns>配置编号。</returns>
    private static int ReadId(JsonElement input)
    {
        return ReadInt(input, "id", 0);
    }

    /// <summary>从原始 JSON 中读取一个整数属性。</summary>
    /// <param name="input">表单提交的原始 JSON。</param>
    /// <param name="name">属性名。</param>
    /// <param name="fallback">缺失或非法时的默认値。</param>
    /// <returns>属性值或默认値。</returns>
    private static int ReadInt(JsonElement input, string name, int fallback)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return fallback;
        }

        if (!input.TryGetProperty(name, out JsonElement element))
        {
            return fallback;
        }

        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value) ? value : fallback;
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
