using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace OpenOrders.Application.Services;

/// <summary>统一记录所有通过 IHttpClientFactory 发出的 HTTP 请求、响应、耗时和异常。</summary>
/// <remarks>
/// 日志包含请求方法、脱敏 URL、请求头、文本参数、状态码、响应头与响应正文摘要。
/// Authorization、Cookie、token、secret、二维码、会话标识等字段不会以明文写入日志；
/// 聊天、模型提示和邮件正文只记录长度与摘要，二进制及流式正文只记录类型和长度。
/// </remarks>
public sealed class HttpRequestLoggingHandler(ILogger<HttpRequestLoggingHandler> logger) : DelegatingHandler
{
    /// <summary>单次日志最多保留的正文字符数。</summary>
    private const int MaximumBodyLength = 16384;

    /// <summary>单个请求头值最多保留的字符数。</summary>
    private const int MaximumHeaderValueLength = 2048;

    /// <summary>尝试解析为 JSON 的最大原始正文长度。</summary>
    private const int MaximumJsonParseLength = 65536;

    /// <summary>保留中文可读性的日志 JSON 序列化设置。</summary>
    private static readonly JsonSerializerOptions LogJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>识别需要整体脱敏的属性名、查询参数名和请求头名。</summary>
    private static readonly Regex SensitiveNamePattern = new(
        "password|passwd|pwd|token|secret|authorization|cookie|api[\\s_-]?key|credential|verify[\\s_-]?code|qrcode|session[\\s_-]?id|sync[\\s_-]?buf",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(250));

    /// <summary>识别聊天、模型提示或邮件等隐私正文属性名。</summary>
    private static readonly Regex PrivatePayloadNamePattern = new(
        "^(?:message|messages|content|text|prompt|reply|answer|body|input)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(250));

    /// <summary>识别普通文本中形似凭证的值。</summary>
    private static readonly Regex SensitiveValuePattern = new(
        "\\b[A-Za-z0-9._~+\\-/]*(?:token|secret|password|passwd|api[_-]?key)[A-Za-z0-9._~+\\-/]*\\b|\\bBearer\\s+[^\\s\"',;]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(250));

    /// <summary>执行请求前后记录脱敏快照；日志采集失败不改变原始 HTTP 行为。</summary>
    /// <param name="request">即将发送的 HTTP 请求。</param>
    /// <param name="cancellationToken">调用方的取消标记。</param>
    /// <returns>下游处理器返回的原始响应，调用方负责释放。</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var stopwatch = Stopwatch.StartNew();
        var requestInfo = await DescribeRequestSafelyAsync(request, cancellationToken);
        logger.LogInformation("HTTP 出站请求 {HttpRequest}", requestInfo);
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            stopwatch.Stop();
            try
            {
                var responseInfo = await DescribeResponseAsync(request, response, stopwatch.Elapsed, cancellationToken);
                logger.LogInformation("HTTP 出站响应 {HttpResponse}", responseInfo);
            }
            catch (Exception loggingException)
            {
                logger.LogWarning(loggingException,
                    "HTTP 出站响应日志采集失败 Method={Method} Url={Url}",
                    request.Method.Method, RedactUrl(request.RequestUri));
            }
            return response;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();
            logger.LogError(exception, "HTTP 出站异常 {HttpRequest} DurationMs={DurationMs}",
                requestInfo, stopwatch.Elapsed.TotalMilliseconds);
            throw;
        }
    }

    /// <summary>安全构造请求日志；日志采集异常时返回最小请求摘要而不阻断网络调用。</summary>
    /// <param name="request">待记录的 HTTP 请求。</param>
    /// <param name="cancellationToken">读取请求正文时使用的取消标记。</param>
    /// <returns>完整请求快照或最小安全摘要。</returns>
    private static async Task<string> DescribeRequestSafelyAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await DescribeRequestAsync(request, cancellationToken);
        }
        catch (Exception)
        {
            return new JsonObject
            {
                ["method"] = request.Method.Method,
                ["url"] = RedactUrl(request.RequestUri),
                ["captureStatus"] = "请求日志采集失败"
            }.ToJsonString(LogJsonOptions);
        }
    }

    /// <summary>构造请求日志 JSON，包含方法、地址、请求头、参数和关联追踪编号。</summary>
    /// <param name="request">待记录的 HTTP 请求。</param>
    /// <param name="cancellationToken">读取请求正文时使用的取消标记。</param>
    /// <returns>已脱敏并限制大小的请求快照。</returns>
    private static async Task<string> DescribeRequestAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var info = new JsonObject
        {
            ["method"] = request.Method.Method,
            ["url"] = RedactUrl(request.RequestUri),
            ["headers"] = DescribeHeaders(request.Headers, request.Content?.Headers),
            ["body"] = await DescribeContentAsync(request.Content, cancellationToken),
            ["traceId"] = Activity.Current?.Id ?? (request.Headers.TryGetValues("traceparent", out var traces)
                ? traces.FirstOrDefault()
                : null)
        };
        return info.ToJsonString(LogJsonOptions);
    }

    /// <summary>构造响应日志 JSON，包含请求定位信息、状态码、响应头、结果正文和请求耗时。</summary>
    /// <param name="request">产生该响应的 HTTP 请求，仅用于读取方法和已脱敏地址。</param>
    /// <param name="response">下游返回的 HTTP 响应，不会被本方法释放。</param>
    /// <param name="elapsed">请求已消耗的时间。</param>
    /// <param name="cancellationToken">读取响应正文时使用的取消标记。</param>
    /// <returns>已脱敏并限制大小的响应快照。</returns>
    private static async Task<string> DescribeResponseAsync(HttpRequestMessage request,
        HttpResponseMessage response, TimeSpan elapsed, CancellationToken cancellationToken)
    {
        var info = new JsonObject
        {
            ["method"] = request.Method.Method,
            ["url"] = RedactUrl(request.RequestUri),
            ["traceId"] = Activity.Current?.Id ?? (request.Headers.TryGetValues("traceparent", out var traces)
                ? traces.FirstOrDefault()
                : null),
            ["statusCode"] = (int)response.StatusCode,
            ["reasonPhrase"] = response.ReasonPhrase,
            ["success"] = response.IsSuccessStatusCode,
            ["headers"] = DescribeHeaders(response.Headers, response.Content.Headers),
            ["body"] = await DescribeContentAsync(response.Content, cancellationToken),
            ["durationMs"] = Math.Round(elapsed.TotalMilliseconds, 3)
        };
        return info.ToJsonString(LogJsonOptions);
    }

    /// <summary>合并请求头与正文头，并对凭证类头名整体脱敏。</summary>
    /// <param name="headerGroups">需要合并的 HTTP 头集合。</param>
    /// <returns>以头名称为键的脱敏 JSON 对象。</returns>
    private static JsonObject DescribeHeaders(params System.Net.Http.Headers.HttpHeaders?[] headerGroups)
    {
        var result = new JsonObject();
        foreach (var headers in headerGroups)
        {
            if (headers == null)
            {
                continue;
            }
            foreach (var header in headers)
            {
                var value = SensitiveNamePattern.IsMatch(header.Key)
                    ? "[已脱敏]"
                    : Truncate(RedactText(string.Join(", ", header.Value)), MaximumHeaderValueLength);
                result[header.Key] = value;
            }
        }
        return result;
    }

    /// <summary>按内容类型记录文本参数；二进制、上传和超长内容只记录类型与长度。</summary>
    /// <param name="content">可选 HTTP 正文。</param>
    /// <param name="cancellationToken">读取正文时使用的取消标记。</param>
    /// <returns>可直接写入日志的安全正文摘要。</returns>
    private static async Task<string> DescribeContentAsync(HttpContent? content,
        CancellationToken cancellationToken)
    {
        if (content == null)
        {
            return "";
        }
        var mediaType = content.Headers.ContentType?.MediaType ?? "";
        var length = content.Headers.ContentLength;
        if (mediaType.Contains("event-stream", StringComparison.OrdinalIgnoreCase))
        {
            return $"[{mediaType}; bytes={length?.ToString() ?? "unknown"}; 流式内容未读取]";
        }
        if (!IsTextContent(mediaType))
        {
            return $"[{mediaType}; bytes={length?.ToString() ?? "unknown"}; 内容未记录]";
        }
        try
        {
            var text = await content.ReadAsStringAsync(cancellationToken);
            return RedactBody(text);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException
            or OperationCanceledException or ObjectDisposedException)
        {
            return $"[正文读取失败：{exception.GetType().Name}]";
        }
    }

    /// <summary>判断内容类型是否适合安全地按文本记录。</summary>
    /// <param name="mediaType">HTTP Content-Type 的媒体类型。</param>
    /// <returns>JSON、文本、XML 或表单返回真。</returns>
    private static bool IsTextContent(string mediaType)
    {
        return mediaType.Length == 0
            || mediaType.Contains("json", StringComparison.OrdinalIgnoreCase)
            || mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || mediaType.Contains("xml", StringComparison.OrdinalIgnoreCase)
            || mediaType.Contains("x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>优先解析 JSON 并逐字段脱敏，否则按文本规则脱敏后截断。</summary>
    /// <param name="body">原始正文。</param>
    /// <returns>适合日志记录的安全正文。</returns>
    private static string RedactBody(string body)
    {
        if (body.Length <= MaximumJsonParseLength)
        {
            try
            {
                var node = JsonNode.Parse(body);
                if (node != null)
                {
                    var redacted = RedactNode(node) ?? node;
                    return Truncate(redacted.ToJsonString(LogJsonOptions), MaximumBodyLength);
                }
            }
            catch (JsonException)
            {
                // 非 JSON 的文本正文继续使用通用文本脱敏。
            }
        }
        return Truncate(RedactText(body), MaximumBodyLength);
    }

    /// <summary>递归替换 JSON 中的敏感属性值，并清理普通字符串中的凭证形态内容。</summary>
    /// <param name="node">待处理的 JSON 节点。</param>
    /// <returns>完成脱敏的同一节点或替换后的文本节点。</returns>
    private static JsonNode? RedactNode(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToArray())
            {
                if (SensitiveNamePattern.IsMatch(key))
                {
                    obj[key] = "[已脱敏]";
                }
                else if (PrivatePayloadNamePattern.IsMatch(key))
                {
                    obj[key] = DescribePrivatePayload(obj[key]);
                }
                else
                {
                    obj[key] = RedactNode(obj[key]);
                }
            }
            return obj;
        }
        if (node is JsonArray array)
        {
            for (var index = 0; index < array.Count; index++)
            {
                array[index] = RedactNode(array[index]);
            }
            return array;
        }
        if (node is JsonValue value && value.TryGetValue<string>(out var text))
        {
            return JsonValue.Create(RedactText(text));
        }
        return node;
    }

    /// <summary>用长度和摘要代替聊天、提示词或邮件正文，保留关联能力但不记录原文。</summary>
    /// <param name="node">需要保护的私有正文节点。</param>
    /// <returns>包含字符数和 SHA-256 前缀的脱敏说明。</returns>
    private static string DescribePrivatePayload(JsonNode? node)
    {
        var text = node?.ToJsonString(LogJsonOptions) ?? "";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
        return $"[正文已脱敏；长度 {text.Length}；SHA256 {hash}]";
    }

    /// <summary>对 URL 的查询参数逐项脱敏，并移除可能存在的用户信息。</summary>
    /// <param name="uri">原始请求地址。</param>
    /// <returns>不含明文凭证的绝对地址。</returns>
    private static string RedactUrl(Uri? uri)
    {
        if (uri == null)
        {
            return "";
        }
        var builder = new UriBuilder(uri)
        {
            UserName = "",
            Password = ""
        };
        var query = QueryHelpers.ParseQuery(uri.Query);
        builder.Query = string.Join("&", query.Select(pair =>
        {
            var value = SensitiveNamePattern.IsMatch(pair.Key) ? "[已脱敏]" : string.Join(",", pair.Value.ToArray());
            return $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(RedactText(value))}";
        }));
        return builder.Uri.AbsoluteUri;
    }

    /// <summary>脱敏普通文本中的 Bearer 凭证和形似 token/secret 的值。</summary>
    /// <param name="text">待处理文本。</param>
    /// <returns>凭证替换为 [已脱敏] 的文本。</returns>
    private static string RedactText(string text)
    {
        return SensitiveValuePattern.Replace(text, "[已脱敏]");
    }

    /// <summary>限制日志字段长度并保留截断标记。</summary>
    /// <param name="value">原始日志值。</param>
    /// <param name="maximum">允许保留的最大字符数。</param>
    /// <returns>原值或带截断说明的前缀。</returns>
    private static string Truncate(string value, int maximum)
    {
        return value.Length <= maximum
            ? value
            : $"{value[..maximum]}...[已截断，原长度 {value.Length} 字符]";
    }
}