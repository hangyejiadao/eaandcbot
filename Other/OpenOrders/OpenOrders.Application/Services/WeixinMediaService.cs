using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenOrders.Application.Services;

/// <summary>携带可直接回复微信用户的安全媒体错误说明，不包含密钥、查询参数或服务器原始正文。</summary>
/// <param name="message">可展示给用户的中文原因。</param>
/// <param name="innerException">触发本次失败的底层异常，仅用于日志链。</param>
public sealed class WeixinMediaException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>微信入站媒体的 CDN 引用，密钥与查询参数只在当前进程内存中短暂使用。</summary>
/// <param name="ItemType">消息项类型：二为图片、四为文件。</param>
/// <param name="FileName">文件项声明的原始文件名；图片项为空，最终类型以文件头识别为准。</param>
/// <param name="EncryptQueryParam">CDN 下载所需的加密查询参数；带完整地址时可为空。</param>
/// <param name="AesKey">消息携带的密钥编码，下载后解析为十六字节真实密钥。</param>
/// <param name="FullUrl">消息直接给出的完整下载地址；为空时按加密查询参数拼接 CDN 地址。</param>
public sealed record WeixinMediaReference(
    int ItemType,
    string? FileName,
    string EncryptQueryParam,
    string AesKey,
    string? FullUrl);

/// <summary>单个媒体消息项的解析结果：可下载引用，或不可下载时的安全原因与字段形状。</summary>
/// <param name="Reference">解析成功时的 CDN 引用；非媒体项或解析失败时为空。</param>
/// <param name="Problem">解析失败时可回复用户的安全原因；非媒体项时为空。</param>
/// <param name="Shape">项及子对象的字段名清单，仅含字段名不含任何值，供线上定位协议差异。</param>
public sealed record WeixinMediaParseResult(WeixinMediaReference? Reference, string? Problem, string Shape);

/// <summary>按 iLink 协议解析微信图片与文件消息项，并从微信 CDN 下载后以 AES-128-ECB 解密为原始字节。</summary>
/// <param name="clients">与微信协议共用的客户端工厂；CDN 下载不携带机器人凭证。</param>
/// <param name="logger">记录媒体下载与解密失败的诊断日志，不写出密钥和查询参数。</param>
public sealed class WeixinMediaService(IHttpClientFactory clients, ILogger<WeixinMediaService> logger)
{
    /// <summary>微信 CDN 固定根地址，下载地址在其下按 download 路径拼接。</summary>
    public const string CdnBaseUrl = "https://novac2c.cdn.weixin.qq.com/c2c";

    /// <summary>密文允许的最大字节数：明文上限加六十四 KB 填充与协议余量，防止异常引用耗尽内存。</summary>
    private const int MaximumCipherBytes = AiChatAttachmentService.MaximumFileBytes + 64 * 1024;

    /// <summary>判断消息项是否为本期暂不支持的语音或视频项。</summary>
    /// <param name="itemType">消息项的 type 字段。</param>
    /// <returns>三为语音、五为视频时返回真。</returns>
    public static bool IsUnsupportedMediaType(int itemType)
    {
        return itemType is 3 or 5;
    }

    /// <summary>从单个消息项解析图片或文件的 CDN 引用，非媒体项返回空引用和空原因。</summary>
    /// <param name="item">getupdates 返回的单个消息项。</param>
    /// <returns>引用、失败原因与字段名形状；媒体字段缺失时引用为空且原因可直接回复用户。</returns>
    public static WeixinMediaParseResult ParseItem(JsonElement item)
    {
        int itemType = ReadItemType(item);
        if (itemType is not (2 or 4))
        {
            return new WeixinMediaParseResult(null, null, "");
        }

        string subName = itemType == 2 ? "image_item" : "file_item";
        string shape = DescribeShape(item, subName);
        if (!item.TryGetProperty(subName, out var sub) || sub.ValueKind != JsonValueKind.Object)
        {
            return new WeixinMediaParseResult(null, $"附件缺少{subName}内容，没能取下来。", shape);
        }

        JsonElement media = default;
        if (sub.TryGetProperty("media", out var subMedia) && subMedia.ValueKind == JsonValueKind.Object)
        {
            media = subMedia;
        }
        else if (item.TryGetProperty("media", out var itemMedia) && itemMedia.ValueKind == JsonValueKind.Object)
        {
            media = itemMedia;
        }

        string encryptQueryParam = FirstString(media, "encrypt_query_param", "encrypted_query_param");
        if (encryptQueryParam.Length == 0)
        {
            encryptQueryParam = FirstString(sub, "encrypt_query_param", "encrypted_query_param");
        }

        string aesKey = FirstString(media, "aes_key");
        if (aesKey.Length == 0)
        {
            aesKey = FirstString(sub, "aeskey", "aes_key");
        }

        if (aesKey.Length == 0)
        {
            aesKey = FirstString(item, "aeskey", "aes_key");
        }

        string fullUrl = FirstString(media, "full_url");
        string? fileName = itemType == 4 ? NullIfEmpty(FirstString(sub, "file_name")) : null;
        if ((encryptQueryParam.Length == 0 && fullUrl.Length == 0) || aesKey.Length == 0)
        {
            return new WeixinMediaParseResult(null, "附件缺少下载参数或解密密钥，没能取下来。", shape);
        }

        return new WeixinMediaParseResult(
            new WeixinMediaReference(itemType, fileName, encryptQueryParam, aesKey, NullIfEmpty(fullUrl)),
            null,
            shape);
    }

    /// <summary>拼接 CDN 下载地址：优先使用通过微信域名校验的完整地址，否则按加密查询参数拼接固定地址。</summary>
    /// <param name="reference">已解析的媒体引用。</param>
    /// <returns>可直接 GET 的 HTTPS 下载地址。</returns>
    public static string BuildDownloadUrl(WeixinMediaReference reference)
    {
        if (!string.IsNullOrWhiteSpace(reference.FullUrl)
            && Uri.TryCreate(reference.FullUrl, UriKind.Absolute, out var full)
            && full.Scheme == Uri.UriSchemeHttps
            && full.IdnHost.EndsWith(".weixin.qq.com", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty(full.UserInfo))
        {
            return full.AbsoluteUri;
        }

        return CdnBaseUrl + "/download?encrypted_query_param=" + Uri.EscapeDataString(reference.EncryptQueryParam);
    }

    /// <summary>把消息携带的密钥编码还原为十六字节：支持三十二字符十六进制原文、十六字节的 Base64，以及十六进制文本的 Base64。</summary>
    /// <param name="encoded">消息中的 aes_key 或 aeskey 字段值。</param>
    /// <returns>十六字节真实密钥。</returns>
    /// <exception cref="ArgumentException">编码格式无法识别或解码后长度不是十六字节时抛出。</exception>
    /// <exception cref="FormatException">Base64 内容非法时由解码器抛出。</exception>
    public static byte[] ParseAesKey(string encoded)
    {
        string value = (encoded ?? "").Trim();
        if (value.Length == 32 && IsHex(value))
        {
            return Convert.FromHexString(value);
        }

        byte[] decoded = Convert.FromBase64String(value);
        if (decoded.Length == 16)
        {
            return decoded;
        }

        if (decoded.Length == 32)
        {
            string hex = Encoding.ASCII.GetString(decoded);
            if (IsHex(hex))
            {
                return Convert.FromHexString(hex);
            }
        }

        throw new ArgumentException("微信附件密钥长度无效，无法解密。");
    }

    /// <summary>使用 AES-128-ECB 与 PKCS7 填充解密 CDN 密文。</summary>
    /// <param name="ciphertext">从 CDN 下载的完整密文，长度必须是十六的倍数。</param>
    /// <param name="key">十六字节密钥。</param>
    /// <returns>解密后的原始文件字节。</returns>
    /// <exception cref="ArgumentException">密钥或密文长度无效时抛出。</exception>
    /// <exception cref="CryptographicException">填充校验失败时抛出，说明密钥或数据不匹配。</exception>
    public static byte[] DecryptAesEcb(byte[] ciphertext, byte[] key)
    {
        if (key.Length != 16)
        {
            throw new ArgumentException("微信附件密钥必须为十六字节。");
        }

        if (ciphertext.Length == 0 || ciphertext.Length % 16 != 0)
        {
            throw new ArgumentException("微信附件密文长度无效。");
        }

        using var aes = Aes.Create();
        aes.Key = key;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.PKCS7;
        using var decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
    }

    /// <summary>下载一个媒体引用并解密，失败时记录日志并抛出带安全说明的异常。</summary>
    /// <param name="reference">已解析的媒体引用。</param>
    /// <param name="cancellationToken">账号暂停、解绑或宿主停止时的取消标记，下载另有十分钟上限。</param>
    /// <returns>解密后的原始文件字节。</returns>
    /// <exception cref="WeixinMediaException">下载、密钥解析或解密失败时抛出，说明可直接回复用户。</exception>
    public async Task<byte[]> DownloadAsync(WeixinMediaReference reference, CancellationToken cancellationToken)
    {
        try
        {
            string url = BuildDownloadUrl(reference);
            using var client = clients.CreateClient("Weixin");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(10));
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"微信 CDN 下载失败，HTTP 状态码={(int)response.StatusCode}。",
                    null,
                    response.StatusCode);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            byte[] chunk = new byte[81920];
            while (true)
            {
                int read = await stream.ReadAsync(chunk.AsMemory(), timeout.Token);
                if (read == 0)
                {
                    break;
                }

                if (buffer.Length + read > MaximumCipherBytes)
                {
                    throw new ArgumentException(
                        $"附件不能超过 {AiChatAttachmentService.MaximumFileBytes / 1024 / 1024} MB。");
                }

                buffer.Write(chunk, 0, read);
            }

            byte[] key = ParseAesKey(reference.AesKey);
            return DecryptAesEcb(buffer.ToArray(), key);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "微信附件下载或解密失败，项类型={ItemType}", reference.ItemType);
            string message = exception switch
            {
                ArgumentException argument => argument.Message,
                HttpRequestException http => $"附件下载失败（HTTP {(int?)http.StatusCode ?? 0}），请稍后重试。",
                CryptographicException => "附件解密失败，媒体密钥或数据不完整。",
                _ => "附件下载失败，请稍后重试。"
            };
            throw new WeixinMediaException(message, exception);
        }
    }

    /// <summary>读取消息项的 type 数值字段，缺失或形状不符时返回零。</summary>
    /// <param name="item">单个消息项。</param>
    /// <returns>项类型数值或零。</returns>
    private static int ReadItemType(JsonElement item)
    {
        return item.ValueKind == JsonValueKind.Object && item.TryGetProperty("type", out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;
    }

    /// <summary>从对象中按候选字段名顺序读取第一个非空字符串，兼容协议字段的多种摆放位置。</summary>
    /// <param name="json">待读取的 JSON 对象；不是对象时返回空。</param>
    /// <param name="names">按优先级排列的候选字段名。</param>
    /// <returns>第一个非空字符串值；全部缺失时为空字符串。</returns>
    private static string FirstString(JsonElement json, params string[] names)
    {
        if (json.ValueKind != JsonValueKind.Object)
        {
            return "";
        }

        foreach (string name in names)
        {
            if (json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                string text = value.GetString() ?? "";
                if (text.Length > 0)
                {
                    return text;
                }
            }
        }

        return "";
    }

    /// <summary>把空字符串转换为 null，非空原样返回。</summary>
    /// <param name="value">待规范化的可选字符串。</param>
    /// <returns>空时为 null，否则原值。</returns>
    private static string? NullIfEmpty(string value)
    {
        return value.Length == 0 ? null : value;
    }

    /// <summary>判断字符串是否全部由十六进制字符组成。</summary>
    /// <param name="value">待判断的密钥文本。</param>
    /// <returns>每个字符都是十六进制数字时返回真。</returns>
    private static bool IsHex(string value)
    {
        foreach (char character in value)
        {
            if (!Uri.IsHexDigit(character))
            {
                return false;
            }
        }

        return value.Length > 0;
    }

    /// <summary>生成仅含字段名的形状说明，覆盖项、子对象和 media 三层，绝不包含字段值。</summary>
    /// <param name="item">单个消息项。</param>
    /// <param name="subName">期望存在的子对象字段名。</param>
    /// <returns>形如 item[...];image_item[...];media[...] 的字段名清单。</returns>
    private static string DescribeShape(JsonElement item, string subName)
    {
        var builder = new StringBuilder("item[");
        builder.Append(FieldNames(item));
        builder.Append(']');
        if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty(subName, out var sub)
            && sub.ValueKind == JsonValueKind.Object)
        {
            builder.Append(';');
            builder.Append(subName);
            builder.Append('[');
            builder.Append(FieldNames(sub));
            builder.Append(']');
            if (sub.TryGetProperty("media", out var media) && media.ValueKind == JsonValueKind.Object)
            {
                builder.Append(";media[");
                builder.Append(FieldNames(media));
                builder.Append(']');
            }
        }

        return builder.ToString();
    }

    /// <summary>列出 JSON 对象的全部字段名，逗号分隔；不是对象时返回空。</summary>
    /// <param name="json">待列字段名的对象。</param>
    /// <returns>字段名清单或空字符串。</returns>
    private static string FieldNames(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object)
        {
            return "";
        }

        return string.Join(",", json.EnumerateObject().Select(property => property.Name));
    }
}
