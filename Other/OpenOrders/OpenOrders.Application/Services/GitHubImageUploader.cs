using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace OpenOrders.Application.Services;

/// <summary>通过 GitHub Contents API 将图片保存到配置的仓库。</summary>
/// <param name="httpClient">用于调用 GitHub 的 HTTP 客户端。</param>
/// <param name="configuration">图床仓库、分支和访问令牌配置。</param>
public sealed class GitHubImageUploader(HttpClient httpClient, IConfiguration configuration)
{
    /// <summary>读取本地图片并上传；文件不存在或图床未配置时返回空。</summary>
    /// <param name="localPath">本地图片路径。</param>
    /// <param name="fileName">仓库中的相对文件路径。</param>
    /// <param name="cancellationToken">取消文件读取及网络请求的标记。</param>
    /// <returns>公开图片地址；无法上传时为空。</returns>
    public async Task<string?> UploadAsync(string localPath, string fileName, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(localPath))
        {
            return null;
        }

        byte[] bytes = await File.ReadAllBytesAsync(localPath, cancellationToken);
        return await UploadBytesAsync(bytes, fileName, cancellationToken);
    }

    /// <summary>直接上传图片字节，不在服务器保存临时文件。</summary>
    /// <param name="bytes">待上传的完整图片内容。</param>
    /// <param name="fileName">仓库中的相对文件路径。</param>
    /// <param name="cancellationToken">取消网络请求的标记。</param>
    /// <returns>公开图片地址；配置缺失或 GitHub 拒绝上传时为空。</returns>
    public async Task<string?> UploadBytesAsync(byte[] bytes, string fileName, CancellationToken cancellationToken = default)
    {
        string token = configuration["GitHubImage:Token"] ?? string.Empty;
        string repository = configuration["GitHubImage:Repository"] ?? string.Empty;
        string branch = configuration["GitHubImage:Branch"] ?? "main";
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(repository))
        {
            return null;
        }

        string escapedPath = string.Join("/", fileName.Split('/').Select(Uri.EscapeDataString));
        using var request = new HttpRequestMessage(HttpMethod.Put, $"https://api.github.com/repos/{repository}/contents/{escapedPath}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("OpenOrders/1.0");
        request.Content = JsonContent.Create(new
        {
            message = $"Add image {fileName}",
            content = Convert.ToBase64String(bytes),
            branch
        });
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        return $"https://raw.githubusercontent.com/{repository}/{Uri.EscapeDataString(branch)}/{escapedPath}";
    }
}
