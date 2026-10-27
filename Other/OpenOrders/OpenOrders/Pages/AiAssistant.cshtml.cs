using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>将 AI 配置、会话和对话请求转发到独立 OpenOrders API。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class AiAssistantModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>读取当前用户的 AI 配置和会话状态。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetStateAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/ai-assistant/state", cancellationToken));
    }

    /// <summary>读取当前用户指定会话的消息。</summary>
    /// <param name="id">会话标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetMessagesAsync(int id, CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync($"api/ai-assistant/messages/{id}", cancellationToken));
    }

    /// <summary>保存模型、MCP 或 Skill 配置。</summary>
    /// <param name="input">原始配置 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/config", input, cancellationToken));
    }

    /// <summary>保存 SMTP 配置。</summary>
    /// <param name="input">原始 SMTP 配置 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveEmailAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/email", input, cancellationToken));
    }

    /// <summary>发送测试邮件。</summary>
    /// <param name="input">包含邮件配置编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostTestEmailAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/email/test", input, cancellationToken));
    }

    /// <summary>删除配置或会话。</summary>
    /// <param name="input">包含项目编号和类型的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostDeleteAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/delete", input, cancellationToken));
    }

    /// <summary>测试当前用户已启用的 MCP 配置。</summary>
    /// <param name="input">包含 MCP 配置编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostTestMcpAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/mcp/test", input, cancellationToken));
    }

    /// <summary>转发当前模型表单的连接测试，不保存配置或创建聊天。</summary>
    /// <param name="input">当前模型地址、名称、可选新凭证及配置编号。</param>
    /// <param name="cancellationToken">传递到 API 的请求取消标记。</param>
    /// <returns>包含测试结果和耗时的 API 原始 JSON 响应。</returns>
    public async Task<IActionResult> OnPostTestProviderAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return await ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/provider/test", input, cancellationToken));
    }

    /// <summary>转发当前模型表单的服务地址和密钥，读取可用模型列表。</summary>
    /// <param name="input">模型服务地址、可选配置编号和表单密钥。</param>
    /// <param name="cancellationToken">传递到 API 的请求取消标记。</param>
    /// <returns>包含模型编号列表的 API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostLoadModelsAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/provider/models", input, cancellationToken));
    }

    /// <summary>转发多模态自动检测请求，判定结果由 API 持久化到模型配置。</summary>
    /// <param name="input">已保存配置编号和模型名称。</param>
    /// <param name="cancellationToken">传递到 API 的请求取消标记。</param>
    /// <returns>包含支持判定和检测时间的 API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostProbeMultimodalAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/provider/probe-multimodal", input, cancellationToken));
    }

    /// <summary>执行 BotSharp 对话。</summary>
    /// <param name="input">原始聊天请求 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostChatAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/ai-assistant/chat", input, cancellationToken));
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
