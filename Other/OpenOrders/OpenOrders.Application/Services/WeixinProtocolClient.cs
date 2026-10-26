using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenOrders.Application.Services;

/// <summary>携带经过脱敏的微信接口错误码，不保留服务器原始正文。</summary>
/// <param name="code">HTTP 或 iLink 业务错误码。</param>
/// <param name="retryWithoutContextToken">是否可在移除上下文凭证后安全重试一次。</param>
public sealed class WeixinProtocolException(int code, bool retryWithoutContextToken = false)
    : Exception(code == -2 && retryWithoutContextToken
        ? "微信接口返回错误码 -2（上下文凭证可能已失效，请用户在微信中重新发送一条消息）。"
        : $"微信接口返回错误码 {code}。")
{
    /// <summary>用于识别会话失效等可处理状态的数字错误码。</summary>
    public int Code { get; } = code;

    /// <summary>获取发送失败是否属于上下文凭证失效，可在不带 context_token 时重试一次。</summary>
    public bool RetryWithoutContextToken { get; } = retryWithoutContextToken;
}

/// <summary>实现腾讯 iLink 的扫码登录、长轮询及文字回复协议，仅对已拒绝的上下文失效发送重试一次。</summary>
/// <param name="clients">注册为禁用自动重定向的微信客户端工厂。</param>
/// <param name="logger">记录上下文凭证失效后的脱敏重试事件。</param>
public sealed class WeixinProtocolClient(IHttpClientFactory clients, ILogger<WeixinProtocolClient> logger)
{
    /// <summary>二维码获取始终使用的微信官方服务地址。</summary>
    public const string DefaultBaseUrl = "https://ilinkai.weixin.qq.com/";

    /// <summary>参照公开插件协议的版本号，用于公共版本头和 base_info。</summary>
    private const string ProtocolVersion = "2.4.10";

    /// <summary>获取扫码内容，首次绑定不上传其他网站用户的本地凭证。</summary>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>包含 qrcode 和待编码显示内容的微信响应。</returns>
    public async Task<JsonElement> CreateQrAsync(CancellationToken cancellationToken)
    {
        return await RequestAsync(DefaultBaseUrl, "ilink/bot/get_bot_qrcode?bot_type=3",
            new { local_token_list = Array.Empty<string>() }, null, false, cancellationToken);
    }

    /// <summary>轮询扫码结果；验证码只发往经过校验的微信官方域名。</summary>
    /// <param name="baseUrl">默认地址或扫码返回的已校验重定向地址。</param>
    /// <param name="qrCode">保存在服务端内存中的远程扫码标识。</param>
    /// <param name="verifyCode">用户从微信界面输入的可选配对码。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>扫码状态及仅供服务端保存的绑定凭证。</returns>
    public async Task<JsonElement> PollQrAsync(string baseUrl, string qrCode, string? verifyCode, CancellationToken cancellationToken)
    {
        var path = $"ilink/bot/get_qrcode_status?qrcode={Uri.EscapeDataString(qrCode)}";
        if (!string.IsNullOrWhiteSpace(verifyCode))
        {
            path += $"&verify_code={Uri.EscapeDataString(verifyCode)}";
        }
        return await RequestAsync(baseUrl, path, null, null, true, cancellationToken);
    }

    /// <summary>使用上次已提交游标获取一批远程消息，最长等待 40 秒。</summary>
    /// <param name="baseUrl">已经验证的微信服务根地址。</param>
    /// <param name="token">仅用于请求头的解密机器人凭证。</param>
    /// <param name="cursor">上个成功处理批次返回的游标。</param>
    /// <param name="cancellationToken">宿主停止、暂停或重新绑定时的取消标记。</param>
    /// <returns>消息批次和下一游标。</returns>
    public async Task<JsonElement> GetUpdatesAsync(string baseUrl, string token, string cursor, CancellationToken cancellationToken)
    {
        return await RequestAsync(baseUrl, "ilink/bot/getupdates", new { get_updates_buf = cursor, base_info = BaseInfo() },
            token, false, cancellationToken);
    }

    /// <summary>向来源私聊发送一段文字，带回该消息的 context_token；不重试未确认提交。</summary>
    /// <param name="baseUrl">已经验证的微信服务根地址。</param>
    /// <param name="token">解密机器人凭证。</param>
    /// <param name="peerId">已校验的扫码人标识。</param>
    /// <param name="contextToken">来源消息提供的上下文凭证。</param>
    /// <param name="clientId">本地生成的稳定发送标识。</param>
    /// <param name="text">本段 UTF-8 文字。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>微信服务确认接收后完成的任务。</returns>
    public async Task SendTextAsync(string baseUrl, string token, string peerId, string contextToken,
        string clientId, string text, CancellationToken cancellationToken)
    {
        try
        {
            await RequestAsync(baseUrl, "ilink/bot/sendmessage",
                TextMessageBody(peerId, clientId, text, contextToken), token, false, cancellationToken);
        }
        catch (WeixinProtocolException exception) when (exception.RetryWithoutContextToken
            && !string.IsNullOrWhiteSpace(contextToken))
        {
            logger.LogWarning("微信发送上下文凭证已失效，移除 context_token 后重试一次。");
            await RequestAsync(baseUrl, "ilink/bot/sendmessage",
                TextMessageBody(peerId, clientId, text, null), token, false, cancellationToken);
        }
    }

    /// <summary>校验服务端返回的根地址，禁止向其他域名、明文 HTTP 或非默认端口发送凭证。</summary>
    /// <param name="value">微信返回的 HTTPS 根地址或重定向主机名。</param>
    /// <returns>规范化的微信官方 HTTPS 根地址。</returns>
    /// <exception cref="ArgumentException">地址不符合微信官方域名白名单或包含额外组件。</exception>
    public static string NormalizeBaseUrl(string value)
    {
        var candidate = value.Contains("://", StringComparison.Ordinal) ? value : "https://" + value;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Port != 443
            || !uri.IdnHost.EndsWith(".weixin.qq.com", StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment) || uri.AbsolutePath != "/")
        {
            throw new ArgumentException("微信接口必须使用已验证的 weixin.qq.com 子域名 HTTPS 根地址。");
        }
        return uri.AbsoluteUri;
    }

    /// <summary>从 JSON 对象中读取字符串，数字标识保留原始十进制文本。</summary>
    /// <param name="json">服务器 JSON 对象。</param>
    /// <param name="name">需要读取的固定属性名。</param>
    /// <returns>字符串或数字文本；缺失时返回空字符串。</returns>
    public static string ReadString(JsonElement json, string name)
    {
        if (json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value))
        {
            return value.ValueKind == JsonValueKind.String ? value.GetString() ?? ""
                : value.ValueKind == JsonValueKind.Number ? value.GetRawText() : "";
        }
        return "";
    }

    /// <summary>生成协议版本和真实应用标识，不把自己标记为 OpenClaw 运行时。</summary>
    /// <returns>每个已认证 POST 请求使用的公共元信息。</returns>
    private static object BaseInfo()
    {
        return new { channel_version = ProtocolVersion, bot_agent = "OpenOrders/1.0.0" };
    }

    /// <summary>构造文字消息正文，并仅在上下文凭证有效时序列化 context_token 字段。</summary>
    /// <param name="peerId">已校验的接收人标识。</param>
    /// <param name="clientId">本次发送的稳定客户端编号。</param>
    /// <param name="text">需要发送的 UTF-8 文字。</param>
    /// <param name="contextToken">可选的前序消息上下文凭证。</param>
    /// <returns>可由微信网关解析的匿名请求正文。</returns>
    private static object TextMessageBody(string peerId, string clientId, string text, string? contextToken)
    {
        var message = new Dictionary<string, object?>
        {
            ["from_user_id"] = "",
            ["to_user_id"] = peerId,
            ["client_id"] = clientId,
            ["message_type"] = 2,
            ["message_state"] = 2,
            ["item_list"] = new[] { new { type = 1, text_item = new { text } } }
        };
        if (!string.IsNullOrEmpty(contextToken))
        {
            message["context_token"] = contextToken;
        }
        return new { msg = message, base_info = BaseInfo() };
    }

    /// <summary>判断 -2 返回是否表示上下文凭证已失效，而不是限流或其他参数错误。</summary>
    /// <param name="detail">服务器返回的 errmsg；只用于本地分类，不写入安全异常消息。</param>
    /// <returns>空说明、prepare failed 或明确的凭证过期说明返回真。</returns>
    private static bool IsContextTokenFailure(string detail)
    {
        return string.IsNullOrWhiteSpace(detail)
            || detail.Contains("prepare failed", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("context token", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("context_token", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("expired", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("过期", StringComparison.Ordinal)
            || detail.Contains("上下文", StringComparison.Ordinal);
    }

    /// <summary>构造单个受限微信请求，处理 HTTP 与业务错误码并限制响应大小。</summary>
    /// <param name="baseUrl">需要再次验证的微信服务根地址。</param>
    /// <param name="path">应用提供的固定相对路径及编码查询。</param>
    /// <param name="body">POST 正文；空值表示 GET。</param>
    /// <param name="token">可选的机器人凭证。</param>
    /// <param name="statusPoll">是否为不携带认证和随机 UIN 的扫码状态 GET。</param>
    /// <param name="cancellationToken">调用取消标记。</param>
    /// <returns>独立于解析文档生命周期的响应对象。</returns>
    private async Task<JsonElement> RequestAsync(string baseUrl, string path, object? body, string? token,
        bool statusPoll, CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient("Weixin");
        client.Timeout = TimeSpan.FromSeconds(statusPoll || path.EndsWith("getupdates", StringComparison.Ordinal) ? 40 : 20);
        client.MaxResponseContentBufferSize = 4 * 1024 * 1024;
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post,
            new Uri(new Uri(NormalizeBaseUrl(baseUrl)), path));
        request.Headers.Add("iLink-App-Id", "bot");
        request.Headers.Add("iLink-App-ClientVersion", "132106");
        if (!statusPoll)
        {
            request.Headers.Add("AuthorizationType", "ilink_bot_token");
            var random = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
            request.Headers.Add("X-WECHAT-UIN", Convert.ToBase64String(Encoding.UTF8.GetBytes(random.ToString(CultureInfo.InvariantCulture))));
        }
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        if (body != null)
        {
            // 微信网关不能稳定处理分块 JSON；预先编码以发送明确的 Content-Length。
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        }
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new WeixinProtocolException((int)response.StatusCode);
        }
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var json = document.RootElement;
        if (json.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("微信接口返回的 JSON 不是对象。");
        }
        foreach (var name in new[] { "ret", "errcode" })
        {
            if (json.TryGetProperty(name, out var code) && code.ValueKind == JsonValueKind.Number
                && code.TryGetInt32(out var number) && number != 0)
            {
                var detail = ReadString(json, "errmsg").Trim();
                throw new WeixinProtocolException(number, number == -2 && IsContextTokenFailure(detail));
            }
        }
        return json.Clone();
    }
}
