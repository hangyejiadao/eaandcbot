using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace OpenOrders.Application.Services;

/// <summary>通过 GitHub Contents API 将图片保存到配置的仓库。</summary>
/// <param name="httpClient">用于调用 GitHub 的 HTTP 客户端。</param>
/// <param name="configuration">图床仓库、分支和访问令牌配置。</param>
public sealed class GitHubImageUploader(HttpClient httpClient, IConfiguration configuration) : IImageUploader
{
    /// <summary>获取是否已配置图床令牌和仓库，用于避免未配置时反复读取本地图片。</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["GitHubImage:Token"])
        && !string.IsNullOrWhiteSpace(configuration["GitHubImage:Repository"]);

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
    /// <exception cref="HttpRequestException">GitHub 拒绝上传，异常包含 HTTP 状态码。</exception>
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
        string token = configuration["GitHubImage:Token"] ?? string.Empty;
        string repository = configuration["GitHubImage:Repository"] ?? string.Empty;
        string branch = configuration["GitHubImage:Branch"] ?? "main";
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(repository))
        {
            return null;
        }

        byte[] compressed = LosslessImageCompressor.Compress(bytes, cancellationToken);
        string escapedPath = string.Join("/", fileName.Split('/').Select(Uri.EscapeDataString));
        using var request = new HttpRequestMessage(HttpMethod.Put, $"https://api.github.com/repos/{repository}/contents/{escapedPath}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("OpenOrders/1.0");
        request.Content = JsonContent.Create(new
        {
            message = $"Add image {fileName}",
            content = Convert.ToBase64String(compressed),
            branch
        });
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"GitHub 图片上传失败：HTTP {(int)response.StatusCode} ({response.StatusCode})。请检查仓库、分支及令牌的 Contents 写入权限。",
                null,
                response.StatusCode);
        }

        string url = $"https://raw.githubusercontent.com/{repository}/{Uri.EscapeDataString(branch)}/{escapedPath}";
        return new UploadedImageResult(url, bytes.Length, compressed.Length);
    }
}

/// <summary>表示已上传的无损压缩图片及其实际字节大小。</summary>
/// <param name="Url">图床公开图片地址。</param>
/// <param name="OriginalSize">原始图片字节数。</param>
/// <param name="Size">实际上传的压缩后字节数，不大于原始大小。</param>
public sealed record UploadedImageResult(string Url, int OriginalSize, int Size);
