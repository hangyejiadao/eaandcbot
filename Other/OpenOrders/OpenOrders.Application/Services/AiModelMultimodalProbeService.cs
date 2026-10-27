using System.ClientModel;
using System.ClientModel.Primitives;
using OpenAI;
using OpenAI.Chat;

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

/// <summary>通过与连通性测试相同的 OpenAI 客户端向模型发送一张 64×64 纯色测试图，按响应判定模型是否支持多模态输入。</summary>
/// <param name="clients">与聊天共用的 HTTP 客户端工厂。</param>
/// <param name="logger">探针诊断日志。</param>
public sealed class AiModelMultimodalProbeService(
    IHttpClientFactory clients,
    ILogger<AiModelMultimodalProbeService> logger)
{
    /// <summary>探针测试图的 Base64 内容：一张 64×64 不透明纯色 PNG（手工按 PNG 格式编码生成，共 136 字节），避免过小或透明图片被部分模型服务以格式理由拒绝。</summary>
    private const string ProbeImageBase64 = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAIAAAAlC+aJAAAAT0lEQVR42u3PQQkAAAgEsOtkJ9Maygi+hcEKLNXzWgQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQELgsr4FFLLcKZHQAAAABJRU5ErkJggg==";

    /// <summary>探针图片的原始字节，由 Base64 常量解码得到。</summary>
    private static readonly BinaryData ProbeImage = BinaryData.FromBytes(Convert.FromBase64String(ProbeImageBase64));

    /// <summary>探针图片部件使用的 MIME 类型。</summary>
    private const string ProbeImageMimeType = "image/png";

    /// <summary>判定不支持图片时，错误文本必须命中的图片类对象关键词，匹配时不区分大小写。</summary>
    private static readonly string[] ImageMentionKeywords =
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

    /// <summary>判定不支持图片时，错误文本必须同时命中的明确否定表述，匹配时不区分大小写。</summary>
    private static readonly string[] ImageNegationPhrases =
    [
        "not supported",
        "unsupported",
        "does not support",
        "doesn't support",
        "is not supported",
        "not capable",
        "cannot",
        "can't",
        "text-only",
        "text only",
        "不支持",
        "不具备",
        "无法处理",
        "不能处理"
    ];

    /// <summary>日志中保留的上游错误文本最大长度，避免整段响应进入日志。</summary>
    private const int MaxLoggedErrorLength = 500;

    /// <summary>发送带图探针请求并分类响应；得到不支持候选结论时再用纯文本请求确认端点本身可用，避免端点故障误判为不支持。</summary>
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
        var options = new OpenAIClientOptions
        {
            Endpoint = endpoint,
            Transport = new HttpClientPipelineTransport(http),
            RetryPolicy = new ClientRetryPolicy(0)
        };
        string key = NormalizeApiKey(apiKey);
        ChatClient client = new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrWhiteSpace(key) ? "not-required" : key),
            options).GetChatClient(model);
        ProbeAttempt attempt = await TryImageRequestAsync(client, model, cancellationToken);
        if (attempt.Result.Outcome != AiMultimodalProbeOutcome.NotSupported)
        {
            return attempt.Result;
        }

        bool textSucceeded = await TryTextRequestAsync(client, model, cancellationToken);
        AiMultimodalProbeResult final = ResolveFinalResult(attempt.Result, textSucceeded);
        if (final.Outcome == AiMultimodalProbeOutcome.NotSupported)
        {
            logger.LogError(
                "多模态探针判定模型不支持图片输入，模型={Model}，上游错误={UpstreamError}",
                model,
                Truncate(attempt.ErrorText));
        }
        else
        {
            logger.LogError(
                "多模态探针无法判定：图片请求被拒且纯文本确认也失败，模型={Model}，上游错误={UpstreamError}",
                model,
                Truncate(attempt.ErrorText));
        }

        return final;
    }

    /// <summary>把上游状态码和错误文本分类为支持、不支持或无法判定；成功状态直接视为支持，鉴权失败和服务异常一律无法判定。</summary>
    /// <param name="statusCode">模型服务返回的 HTTP 状态码。</param>
    /// <param name="responseBody">模型服务返回的错误文本；可能为空或非 JSON。</param>
    /// <returns>分类结果；无法判定时附带可展示的原因。</returns>
    public static AiMultimodalProbeResult ClassifyResponse(int statusCode, string? responseBody)
    {
        if (statusCode is >= 200 and <= 299)
        {
            return new AiMultimodalProbeResult(AiMultimodalProbeOutcome.Supported, null);
        }

        if (statusCode is 401 or 403)
        {
            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                $"模型服务返回 HTTP {statusCode}，密钥无效或没有访问权限，无法检测。");
        }

        if (statusCode is >= 400 and <= 499)
        {
            if (HasStrongUnsupportedSignal(responseBody))
            {
                return new AiMultimodalProbeResult(AiMultimodalProbeOutcome.NotSupported, null);
            }

            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                $"模型服务返回 HTTP {statusCode}，错误信息未明确表明图片不受支持，无法判定。");
        }

        return new AiMultimodalProbeResult(
            AiMultimodalProbeOutcome.Failed,
            $"模型服务返回 HTTP {statusCode}，模型服务异常，无法检测。");
    }

    /// <summary>合并图片探针的候选结论与纯文本确认结果：候选为不支持但纯文本也失败时降级为无法判定，其余情况保持候选结论。</summary>
    /// <param name="candidate">图片探针得到的第一步结论。</param>
    /// <param name="textRequestSucceeded">同一端点的纯文本请求是否成功。</param>
    /// <returns>最终判定结果。</returns>
    public static AiMultimodalProbeResult ResolveFinalResult(AiMultimodalProbeResult candidate, bool textRequestSucceeded)
    {
        if (candidate.Outcome == AiMultimodalProbeOutcome.NotSupported && !textRequestSucceeded)
        {
            return new AiMultimodalProbeResult(
                AiMultimodalProbeOutcome.Failed,
                "模型服务连纯文本请求也未成功，端点本身可能不可用，无法判定是否支持多模态。");
        }

        return candidate;
    }

    /// <summary>发送一次带图请求并把异常转换为分类结果；无法判定的上游错误会连同截断后的错误文本一起记录日志。</summary>
    /// <param name="client">已按目标模型构造的聊天客户端。</param>
    /// <param name="model">要检测的模型名称，仅用于日志。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>本次尝试的判定结果，以及供日志和两步确认使用的上游错误文本。</returns>
    private async Task<ProbeAttempt> TryImageRequestAsync(
        ChatClient client,
        string model,
        CancellationToken cancellationToken)
    {
        try
        {
            await client.CompleteChatAsync(
                [BuildProbeMessage()],
                new ChatCompletionOptions(),
                cancellationToken);
            return new ProbeAttempt(new AiMultimodalProbeResult(AiMultimodalProbeOutcome.Supported, null), null);
        }
        catch (ClientResultException exception)
        {
            string errorText = ReadErrorText(exception);
            AiMultimodalProbeResult result = ClassifyResponse(exception.Status, errorText);
            if (result.Outcome == AiMultimodalProbeOutcome.Failed)
            {
                logger.LogError(
                    exception,
                    "多模态探针无法判定，模型={Model}，HTTP 状态码={StatusCode}，上游错误={UpstreamError}",
                    model,
                    exception.Status,
                    Truncate(errorText));
            }

            return new ProbeAttempt(result, errorText);
        }
        catch (OperationCanceledException exception)
        {
            logger.LogError(exception, "多模态探针超时或取消，模型={Model}", model);
            return new ProbeAttempt(
                new AiMultimodalProbeResult(
                    AiMultimodalProbeOutcome.Failed,
                    "检测超时，模型服务未在时限内响应，请稍后重试或手动设置多模态开关。"),
                null);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "多模态探针连接失败，模型={Model}", model);
            return new ProbeAttempt(
                new AiMultimodalProbeResult(
                    AiMultimodalProbeOutcome.Failed,
                    "无法连接模型服务，请检查服务地址和网络后重试。"),
                null);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "多模态探针执行异常，模型={Model}", model);
            return new ProbeAttempt(
                new AiMultimodalProbeResult(
                    AiMultimodalProbeOutcome.Failed,
                    "检测请求异常，请稍后重试或手动设置多模态开关。"),
                null);
        }
    }

    /// <summary>用同一客户端发送一条纯文本请求，确认模型端点本身可用；任何异常都视为不成功并记录日志。</summary>
    /// <param name="client">已按目标模型构造的聊天客户端。</param>
    /// <param name="model">要检测的模型名称，仅用于日志。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>纯文本请求拿到完成结果时返回真。</returns>
    private async Task<bool> TryTextRequestAsync(
        ChatClient client,
        string model,
        CancellationToken cancellationToken)
    {
        try
        {
            await client.CompleteChatAsync(
                [new UserChatMessage("连接测试，请只回复 OK。")],
                new ChatCompletionOptions(),
                cancellationToken);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "多模态探针的纯文本确认请求失败，模型={Model}", model);
            return false;
        }
    }

    /// <summary>构造探针消息：一句固定英文文本加一张 64×64 纯色测试图，不设置任何输出长度上限参数。</summary>
    /// <returns>可直接发送的用户消息。</returns>
    private static UserChatMessage BuildProbeMessage()
    {
        return new UserChatMessage(
            ChatMessageContentPart.CreateTextPart("Reply with the single word OK."),
            ChatMessageContentPart.CreateImagePart(ProbeImage, ProbeImageMimeType));
    }

    /// <summary>检查错误文本是否同时提到图片类对象并带明确否定，两者齐备才认为模型明确不支持图片输入。</summary>
    /// <param name="errorText">模型服务返回的错误文本。</param>
    /// <returns>构成强不支持信号时返回真。</returns>
    private static bool HasStrongUnsupportedSignal(string? errorText)
    {
        if (string.IsNullOrWhiteSpace(errorText))
        {
            return false;
        }

        bool mentionsImage = false;
        foreach (string keyword in ImageMentionKeywords)
        {
            if (errorText.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                mentionsImage = true;
                break;
            }
        }

        if (!mentionsImage)
        {
            return false;
        }

        foreach (string phrase in ImageNegationPhrases)
        {
            if (errorText.Contains(phrase, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>读取客户端异常携带的上游响应正文；正文缺失时回退到异常消息。</summary>
    /// <param name="exception">模型客户端抛出的结果异常。</param>
    /// <returns>上游错误文本，可能为空字符串。</returns>
    private static string ReadErrorText(ClientResultException exception)
    {
        string? content = exception.GetRawResponse()?.Content?.ToString();
        return string.IsNullOrWhiteSpace(content) ? exception.Message : content;
    }

    /// <summary>把文本截断到日志允许的最大长度。</summary>
    /// <param name="text">待截断的文本。</param>
    /// <returns>截断后的文本；空值返回空字符串。</returns>
    private static string Truncate(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        return text.Length <= MaxLoggedErrorLength ? text : text[..MaxLoggedErrorLength];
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

    /// <summary>记录一次图片探针尝试的判定结果及上游错误文本，后者仅供日志与两步确认使用，不回传到界面。</summary>
    /// <param name="Result">本次尝试的判定结果。</param>
    /// <param name="ErrorText">上游返回的错误文本；请求成功或与上游无关的失败时为空。</param>
    private sealed record ProbeAttempt(AiMultimodalProbeResult Result, string? ErrorText);
}
