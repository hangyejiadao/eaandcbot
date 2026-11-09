using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenOrders.Application.Services;

/// <summary>通过 Gitee Contents API 将图片保存到配置的仓库。</summary>
/// <param name="httpClient">用于调用 Gitee 的 HTTP 客户端。</param>
/// <param name="configuration">图床仓库、分支和私人令牌配置。</param>
/// <param name="logger">记录响应解析异常链及完整堆栈的日志；日志中不出现令牌和图片内容。</param>
public sealed class GiteeImageUploader(HttpClient httpClient, IConfiguration configuration, ILogger<GiteeImageUploader> logger) : IImageUploader
{
    /// <summary>获取是否已配置图床私人令牌和仓库，用于避免未配置时反复读取本地图片。</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["GiteeImage:Token"])
        && !string.IsNullOrWhiteSpace(configuration["GiteeImage:Repository"]);

    /// <summary>读取本地图片并上传；文件不存在或图床未配置时返回空。</summary>
    /// <param name="localPath">本地图片路径。</param>
    /// <param name="fileName">仓库中的相对文件路径。</param>
    /// <param name="cancellationToken">取消文件读取及网络请求的标记。</param>
    /// <returns>公开图片地址；无法上传时为空。</returns>
    public async Task<string?> UploadAsync(string localPath, string fileName, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || !File.Exists(localPath))
        {
            return null;
        }

        byte[] bytes = await File.ReadAllBytesAsync(localPath, cancellationToken);
        return await UploadBytesAsync(bytes, fileName, cancellationToken);
    }

    /// <summary>在内存中无损压缩并验证图片，再上传压缩结果，不保存临时文件。</summary>
    /// <param name="bytes">待上传的完整图片内容。</param>
    /// <param name="fileName">仓库中的相对文件路径。</param>
    /// <param name="cancellationToken">取消网络请求的标记。</param>
    /// <returns>公开图片地址；配置缺失时为空。</returns>
    /// <exception cref="HttpRequestException">Gitee 拒绝上传，异常包含 HTTP 状态码。</exception>
    /// <exception cref="InvalidDataException">图片损坏或类型不受支持，拒绝上传。</exception>
    public async Task<string?> UploadBytesAsync(byte[] bytes, string fileName, CancellationToken cancellationToken = default)
    {
        UploadedImageResult? result = await UploadImageAsync(bytes, fileName, cancellationToken);
        return result?.Url;
    }

    /// <summary>无损压缩并上传图片，返回公开地址和实际压缩前后字节数。</summary>
    /// <param name="bytes">原始图片内容。</param>
    /// <param name="fileName">图床仓库中的相对路径。</param>
    /// <param name="cancellationToken">取消压缩前检查和网络上传的标记。</param>
    /// <returns>上传结果；图床未配置时为空。</returns>
    /// <exception cref="InvalidDataException">图片内容损坏或格式不受支持。</exception>
    /// <exception cref="HttpRequestException">图床拒绝上传或网络连接失败。</exception>
    public async Task<UploadedImageResult?> UploadImageAsync(byte[] bytes, string fileName, CancellationToken cancellationToken = default)
    {
        string token = configuration["GiteeImage:Token"] ?? string.Empty;
        string repository = configuration["GiteeImage:Repository"] ?? string.Empty;
        string branch = configuration["GiteeImage:Branch"] ?? "master";
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(repository))
        {
            return null;
        }

        byte[] compressed = LosslessImageCompressor.Compress(bytes, cancellationToken);
        string escapedPath = string.Join("/", fileName.Split('/').Select(Uri.EscapeDataString));
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://gitee.com/api/v5/repos/{repository}/contents/{escapedPath}");
        request.Headers.UserAgent.ParseAdd("OpenOrders/1.0");
        request.Content = JsonContent.Create(new
        {
            access_token = token,
            message = $"Add image {fileName}",
            content = Convert.ToBase64String(compressed),
            branch
        });
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Gitee 图片上传失败：HTTP {(int)response.StatusCode} ({response.StatusCode})。请检查仓库、分支及私人令牌的仓库写入权限。",
                null,
                response.StatusCode);
        }

        string responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        string? downloadUrl = TryGetDownloadUrl(responseText);
        string url = downloadUrl ?? $"https://raw.gitee.com/{repository}/{Uri.EscapeDataString(branch)}/{escapedPath}";
        return new UploadedImageResult(url, bytes.Length, compressed.Length);
    }

    /// <summary>从 Gitee 创建文件响应中提取 content.download_url；响应缺失该字段或不是合法 JSON 时返回空，由调用方回退到 raw 地址。</summary>
    /// <param name="responseText">Gitee 返回的 JSON 文本。</param>
    /// <returns>响应中声明的图片下载地址；缺失或无法解析时为空。</returns>
    private string? TryGetDownloadUrl(string responseText)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(responseText);
            JsonElement root = document.RootElement;
            if (!root.TryGetProperty("content", out JsonElement content))
            {
                return null;
            }

            if (!content.TryGetProperty("download_url", out JsonElement downloadUrl))
            {
                return null;
            }

            string? url = downloadUrl.GetString();
            if (string.IsNullOrWhiteSpace(url))
            {
                return null;
            }

            return url;
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "Gitee 上传响应不是合法 JSON，改用 raw 地址作为图片地址");
            return null;
        }
    }
}
