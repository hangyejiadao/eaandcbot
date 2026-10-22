using System.ClientModel;
using System.ClientModel.Primitives;
using OpenAI;
using OpenAI.Chat;

namespace OpenOrders.Application.Services;

/// <summary>通过与聊天相同的模型客户端执行无工具、无持久化的单次连通性测试。</summary>
/// <param name="clients">聊天请求使用的 HTTP 客户端工厂。</param>
public sealed class AiProviderTestService(IHttpClientFactory clients)
{
    /// <summary>发送简短测试消息，只有模型确实返回文本才认为连接成功，不自动重试。</summary>
    /// <param name="endpoint">已经校验并规范化的模型基础地址。</param>
    /// <param name="model">当前表单中的模型名称。</param>
    /// <param name="apiKey">本次使用的凭证；空值允许连接无需认证的兼容服务。</param>
    /// <param name="cancellationToken">请求取消和测试超时标记。</param>
    /// <returns>等待模型返回有效文本的任务；不向调用方暴露模型正文。</returns>
    /// <exception cref="InvalidOperationException">模型未正常结束或没有返回文本。</exception>
    public async Task TestAsync(
        Uri endpoint,
        string model,
        string apiKey,
        CancellationToken cancellationToken)
    {
        using var http = clients.CreateClient("AiChat");
        var options = new OpenAIClientOptions
        {
            Endpoint = endpoint,
            Transport = new HttpClientPipelineTransport(http),
            RetryPolicy = new ClientRetryPolicy(0)
        };
        string key = apiKey.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? apiKey[7..].Trim()
            : apiKey.Trim();
        var client = new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrWhiteSpace(key) ? "not-required" : key),
            options).GetChatClient(model);
        var result = await client.CompleteChatAsync(
            [new UserChatMessage("连接测试，请只回复 OK。")],
            new ChatCompletionOptions(),
            cancellationToken);
        if (result.Value.FinishReason != ChatFinishReason.Stop
            || !result.Value.Content.Any(part => !string.IsNullOrWhiteSpace(part.Text)))
        {
            throw new InvalidOperationException("模型没有返回有效文本。");
        }
    }
}
