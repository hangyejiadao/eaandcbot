using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OpenOrders.Application.Services;

/// <summary>多模态探针的判定分类。</summary>
public enum AiMultimodalProbeOutcome
{
    /// <summary>模型接受了带图片的请求，判定为支持多模态。</summary>
    Supported,

    /// <summary>模型服务明确表示不支持图片输入，判定为不支持多模态。</summary>
    NotSupported,

    /// <summary>超时、网络、鉴权或服务异常导致无法判定。</summary>
    Failed
}

/// <summary>描述一次多模态探针的判定结果。</summary>
/// <param name="Outcome">判定分类。</param>
/// <param name="FailureReason">无法判定时可展示给用户的原因；已判定支持或不支持时为空。</param>
public sealed record AiMultimodalProbeResult(AiMultimodalProbeOutcome Outcome, string? FailureReason);

/// <summary>向模型服务发送一张 1×1 透明测试图，按响应判定模型是否支持多模态输入。</summary>
/// <param name="clients">与聊天共用的 HTTP 客户端工厂。</param>
/// <param name="logger">探针诊断日志。</param>
public sealed class AiModelMultimodalProbeService(
    IHttpClientFactory clients,
    ILogger<AiModelMultimodalProbeService> logger)
{
    /// <summary>探针图片内容块使用的数据地址：一张 1×1 透明 PNG。</summary>
    private const string ProbeImageUrl = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8Xw8AAwMCAO+ip1sAAAAASUVORK5CYII=";

    /// <summary>错误正文中命中任一关键词即认为模型明确不支持图片输入，匹配时不区分大小写。</summary>
    private static readonly string[] ImageUnsupportedKeywords =
    [
        "image",
        "vision",
        "multimodal",
        "multi-modal",
        "image_url",
        "visual",
        "图片",
        "图像",
        "视觉",
        "多模态"
    ];

    /// <summary>发送探针请求并分类响应；网络、超时等异常会记录日志并转换为无法判定结果。</summary>
    /// <param name="endpoint">已经校验并规范化的模型基础地址。</param>
    /// <param name="model">要检测的模型名称。</param>
    /// <param name="apiKey">本次使用的凭证；空值允许检测无需认证的兼容服务。</param>
    /// <param name="cancellationToken">请求取消标记，调用方负责施加三十秒上限。</param>
    /// <returns>支持、不支持或无法判定的分类结果。</returns>
    public async Task<AiMultimodalProbeResult> ProbeAsync(
        Uri endpoint,
        string model,
        string apiKey,
        CancellationToken cancellationToken)
    {
        using var http = clients.CreateClient("AiChat");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "chat/completions"));
        string key = NormalizeApiKey(apiKey);
        if (!string.IsNullOrWhiteSpace(key))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }

        request.Content = new StringContent(BuildProbePayload(model), Encoding.UTF8, "application/json");
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            AiMultimodalProbeResult result = ClassifyResponse((int)response.StatusCode, body, logger);
            if (result.Outcome == AiMultimodalProbeOutcome.Failed)
            {
                logger.LogError(
                    "多模态探针无法判定，模型={Model}，HTTP 状态码={StatusCode}，原因={Reason}",
                    model,
                    (int)response.StatusCode,
                    result.FailureReason);
            }

            return result;
        }
        catch (OperationCanceledException exception)
        {
            logger.LogError(exception, "多模态探针超时或取消，模型={Model}", model);
            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                "检测超时，模型服务未在时限内响应，请稍后重试或手动设置多模态开关。");
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "多模态探针连接失败，模型={Model}", model);
            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                "无法连接模型服务，请检查服务地址和网络后重试。");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "多模态探针执行异常，模型={Model}", model);
            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                "检测请求异常，请稍后重试或手动设置多模态开关。");
        }
    }

    /// <summary>把探针 HTTP 响应分类为支持、不支持或无法判定。</summary>
    /// <param name="statusCode">模型服务返回的 HTTP 状态码。</param>
    /// <param name="responseBody">模型服务返回的响应正文；可能为空或非 JSON。</param>
    /// <param name="logger">可选的诊断日志；正文不是有效 JSON 时记录解析异常。</param>
    /// <returns>分类结果；无法判定时附带可展示的原因。</returns>
    public static AiMultimodalProbeResult ClassifyResponse(int statusCode, string? responseBody, ILogger? logger = null)
    {
        if (statusCode is >= 200 and <= 299)
        {
            if (HasChoices(responseBody, logger))
            {
                return new AiMultimodalProbeResult(AiMultimodalProbeOutcome.Supported, null);
            }

            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                "模型服务返回成功状态，但响应中没有 choices，无法判定是否支持多模态。");
        }

        if (statusCode is 401 or 403)
        {
            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                $"模型服务返回 HTTP {statusCode}，密钥无效或没有访问权限，无法检测。");
        }

        if (statusCode is >= 400 and <= 499)
        {
            if (MentionsImageUnsupported(responseBody))
            {
                return new AiMultimodalProbeResult(AiMultimodalProbeOutcome.NotSupported, null);
            }

            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                $"模型服务返回 HTTP {statusCode}，错误信息未表明图片不受支持，无法判定。");
        }

        return new AiMultimodalProbeResult(
            AiMultimodalProbeOutcome.Failed,
            $"模型服务返回 HTTP {statusCode}，模型服务异常，无法检测。");
    }

    /// <summary>构造探针请求正文：一句固定英文文本加一张 1×1 透明图，输出长度上限尽量小。</summary>
    /// <param name="model">要检测的模型名称。</param>
    /// <returns>可直接作为 chat/completions 请求正文的 JSON。</returns>
    public static string BuildProbePayload(string model)
    {
        var payload = new
        {
            model,
            messages = new[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = "Reply with the single word OK." },
                        new { type = "image_url", image_url = new { url = ProbeImageUrl } }
                    }
                }
            },
            max_tokens = 8
        };
        return JsonSerializer.Serialize(payload);
    }

    /// <summary>检查成功响应正文是否为包含 choices 数组的对话完成 JSON。</summary>
    /// <param name="responseBody">模型服务返回的响应正文。</param>
    /// <param name="logger">可选的诊断日志；正文不是有效 JSON 时记录解析异常。</param>
    /// <returns>正文是 JSON 对象且含 choices 数组时返回真；正文无效时返回假。</returns>
    private static bool HasChoices(string? responseBody, ILogger? logger)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("choices", out JsonElement choices)
                && choices.ValueKind == JsonValueKind.Array;
        }
        catch (JsonException exception)
        {
            logger?.LogError(exception, "多模态探针响应正文不是有效 JSON");
            return false;
        }
    }

    /// <summary>检查错误正文是否包含模型不支持图片输入的关键词。</summary>
    /// <param name="responseBody">模型服务返回的错误正文。</param>
    /// <returns>命中任一关键词时返回真。</returns>
    private static bool MentionsImageUnsupported(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return false;
        }

        foreach (string keyword in ImageUnsupportedKeywords)
        {
            if (responseBody.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>去掉可选的 Bearer 前缀，避免重复生成认证头。</summary>
    /// <param name="apiKey">用户配置或解密后的凭证。</param>
    /// <returns>可直接写入 Bearer 认证头的密钥。</returns>
    private static string NormalizeApiKey(string apiKey)
    {
        return apiKey.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? apiKey[7..].Trim()
            : apiKey.Trim();
    }
}
