using System.Text.Json;

namespace OpenOrders.Application.TradeOrders;

/// <summary>统一读取新旧交易截图归档，兼容缺失或损坏的历史 JSON。</summary>
public static class TradeOrderScreenshots
{
    /// <summary>读取非空字符串字典，统一周期名称并忽略无效成员。</summary>
    /// <param name="json">按周期保存的路径或地址 JSON。</param>
    /// <returns>大小写无关的截图字典。</returns>
    public static Dictionary<string, string> ReadMap(string? json)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(property.Name)
                    && !string.IsNullOrWhiteSpace(property.Value.GetString()))
                {
                    result[property.Name.Trim().ToUpperInvariant()] = property.Value.GetString()!.Trim();
                }
            }
        }
        catch (JsonException)
        {
            // 保留旧版字段和 EA 原始响应的恢复机会。
        }

        return result;
    }

    /// <summary>从 EA 响应中提取全部标准图表周期的截图路径。</summary>
    /// <param name="response">分号分隔的 EA 原始响应。</param>
    /// <returns>以标准周期为键的截图路径。</returns>
    public static Dictionary<string, string> ExtractPaths(string response)
    {
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string item in response.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int separator = item.IndexOf('=');
            if (separator <= 0 || separator == item.Length - 1)
            {
                continue;
            }

            string key = item[..separator].Trim().ToUpperInvariant();
            if (key == "SCREENSHOTPATH")
            {
                key = "H1";
            }
            else if (key.StartsWith("SCREENSHOT", StringComparison.Ordinal))
            {
                key = key["SCREENSHOT".Length..];
            }

            if (key is "M1" or "M2" or "M3" or "M4" or "M5" or "M6" or "M10" or "M12" or "M15" or "M20" or "M30"
                or "H1" or "H2" or "H3" or "H4" or "H6" or "H8" or "H12" or "D1" or "W1" or "MN1")
            {
                paths[key] = item[(separator + 1)..].Trim();
            }
        }

        return paths;
    }

    /// <summary>合并周期归档、旧版首图及 EA 响应中的本地路径。</summary>
    /// <param name="json">周期截图路径 JSON。</param>
    /// <param name="legacyPath">旧版首图路径。</param>
    /// <param name="response">用于恢复遗漏路径的 EA 响应。</param>
    /// <returns>可供后台补传的全部截图路径。</returns>
    public static Dictionary<string, string> GetPaths(string? json, string? legacyPath, string response)
    {
        Dictionary<string, string> paths = ReadMap(json);
        foreach ((string timeframe, string path) in ExtractPaths(response))
        {
            paths.TryAdd(timeframe, path);
        }

        if (!string.IsNullOrWhiteSpace(legacyPath)
            && !paths.Values.Contains(legacyPath, StringComparer.OrdinalIgnoreCase))
        {
            paths.TryAdd("H1", legacyPath);
        }

        return paths;
    }

    /// <summary>读取可用于图片元素的 HTTP 或 HTTPS 地址，过滤不安全协议并兼容旧版首图。</summary>
    /// <param name="json">周期截图地址 JSON。</param>
    /// <param name="legacyUrl">旧版首图地址。</param>
    /// <param name="legacyTimeframe">旧版首图对应的周期，默认为 H1。</param>
    /// <returns>经过协议校验的图片地址字典。</returns>
    public static Dictionary<string, string> GetUrls(string? json, string? legacyUrl, string legacyTimeframe = "H1")
    {
        Dictionary<string, string> urls = ReadMap(json);
        foreach (string key in urls.Keys.ToArray())
        {
            if (!IsImageUrl(urls[key]))
            {
                urls.Remove(key);
            }
        }

        if (IsImageUrl(legacyUrl) && !urls.Values.Contains(legacyUrl, StringComparer.Ordinal))
        {
            urls.TryAdd(legacyTimeframe, legacyUrl!);
        }

        return urls;
    }

    /// <summary>检查地址是否为不含用户凭据的绝对 HTTP 或 HTTPS 地址。</summary>
    /// <param name="url">待检查的图片地址。</param>
    /// <returns>允许浏览器加载时为真。</returns>
    private static bool IsImageUrl(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && uri.Scheme is "https" or "http"
            && string.IsNullOrEmpty(uri.UserInfo);
    }
}
