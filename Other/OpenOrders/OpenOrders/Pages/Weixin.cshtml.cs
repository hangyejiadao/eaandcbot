using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>将微信扫码、绑定和保存操作转发到独立 OpenOrders API。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class WeixinModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>读取当前用户的微信绑定和扫码状态。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetStateAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/weixin/state", cancellationToken));
    }

    /// <summary>请求 API 创建当前用户独享的扫码会话。</summary>
    /// <param name="input">原始模型和 Skill 设置 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostBeginAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/weixin/begin", input, cancellationToken));
    }

    /// <summary>请求 API 查询扫码结果或提交配对码。</summary>
    /// <param name="input">原始扫码会话 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostPollAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/weixin/poll", input, cancellationToken));
    }

    /// <summary>请求 API 保存当前用户的微信绑定设置。</summary>
    /// <param name="input">原始绑定设置 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/weixin/save", input, cancellationToken));
    }

    /// <summary>请求 API 向当前用户最近授权的微信私聊发送一条测试消息；页面填写了内容时发送该内容，留空时发送带时间的默认文本。</summary>
    /// <param name="input">包含可选测试文本的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>微信接口确认接收后的分段数量。</returns>
    public Task<IActionResult> OnPostTestMessageAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        string customText = string.Empty;
        if (input.ValueKind == JsonValueKind.Object
            && input.TryGetProperty("text", out JsonElement textElement)
            && textElement.ValueKind == JsonValueKind.String)
        {
            customText = textElement.GetString()?.Trim() ?? string.Empty;
        }

        string text = customText;
        if (text.Length == 0)
        {
            DateTimeOffset sentAt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
            text = $"OpenOrders 微信消息投递测试\n\n发送时间：{sentAt:yyyy-MM-dd HH:mm:ss}（北京时间）\n如果你收到这条消息，说明微信消息投递正常。";
        }

        return ProxyAsync(api.PostJsonRawAsync("api/weixin/messages", new
        {
            text,
            clientId = $"openorders-weixin-test-{Guid.NewGuid():N}"
        }, cancellationToken));
    }

    /// <summary>请求 API 删除当前用户的本地微信绑定。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostDisconnectAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostRawAsync("api/weixin/disconnect", cancellationToken));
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
