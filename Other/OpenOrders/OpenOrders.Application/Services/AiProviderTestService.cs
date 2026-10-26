using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net.Http.Headers;
using System.Text.Json;
using OpenAI;
using OpenAI.Chat;

namespace OpenOrders.Application.Services;

/// <summary>通过与聊天相同的模型客户端执行连通性测试，并读取兼容服务的可用模型列表。</summary>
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
        string key = NormalizeApiKey(apiKey);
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

    /// <summary>读取兼容 OpenAI 的模型列表接口，返回去重并排序后的模型编号。</summary>
    /// <param name="endpoint">已经校验并规范化的模型基础地址。</param>
    /// <param name="apiKey">本次使用的凭证；空值允许读取无需认证的兼容服务。</param>
    /// <param name="cancellationToken">请求取消和超时标记。</param>
    /// <returns>可用模型编号；至少包含一个非空模型。</returns>
    /// <exception cref="HttpRequestException">模型服务返回非成功 HTTP 状态时抛出。</exception>
    /// <exception cref="InvalidOperationException">响应不包含可解析模型时抛出。</exception>
    /// <exception cref="JsonException">响应不是有效 JSON 时抛出。</exception>
    public async Task<IReadOnlyList<string>> ListModelsAsync(
        Uri endpoint,
        string apiKey,
        CancellationToken cancellationToken)
    {
        using var http = clients.CreateClient("AiChat");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, "models"));
        string key = NormalizeApiKey(apiKey);
        if (!string.IsNullOrWhiteSpace(key))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"模型列表接口返回 HTTP {(int)response.StatusCode}。",
                null,
                response.StatusCode);
        }
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        IReadOnlyList<string> models = ReadModels(document.RootElement);
        if (models.Count == 0)
        {
            throw new InvalidOperationException("模型列表响应中没有可用模型。");
        }
        return models;
    }

    /// <summary>兼容 data、models 数组及字符串或对象形式的常见模型列表响应。</summary>
    /// <param name="root">模型列表接口返回的 JSON 根节点。</param>
    /// <returns>去重、排序且最多 500 个的非空模型编号。</returns>
    private static IReadOnlyList<string> ReadModels(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return [];
        }
        JsonElement candidates = default;
        bool found = (root.TryGetProperty("data", out candidates) || root.TryGetProperty("models", out candidates))
            && candidates.ValueKind == JsonValueKind.Array;
        if (!found)
        {
            return [];
        }
        return candidates.EnumerateArray()
            .Select(ReadModelName)
            .Where(name => !string.IsNullOrWhiteSpace(name) && name.Length <= 200)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Take(500)
            .ToArray();
    }

    /// <summary>从模型数组项中读取编号，兼容字符串、id、name 和 model 字段。</summary>
    /// <param name="item">模型列表数组中的一个元素。</param>
    /// <returns>去除首尾空白的模型编号；无法识别时返回空字符串。</returns>
    private static string ReadModelName(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            return item.GetString()?.Trim() ?? "";
        }
        if (item.ValueKind != JsonValueKind.Object)
        {
            return "";
        }
        foreach (string property in new[] { "id", "name", "model" })
        {
            if (item.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString()?.Trim() ?? "";
            }
        }
        return "";
    }

    /// <summary>去掉可选的 Bearer 前缀，避免重复生成认证头。</summary>
    /// <param name="apiKey">用户表单或解密后的凭证。</param>
    /// <returns>可直接写入 Bearer 认证头的密钥。</returns>
    private static string NormalizeApiKey(string apiKey)
    {
        return apiKey.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? apiKey[7..].Trim()
            : apiKey.Trim();
    }
}
