using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace OpenOrders.Infrastructure.Services;

/// <summary>Uploads chart images to a GitHub repository through the Contents API.</summary>
public sealed class GitHubImageUploader(HttpClient httpClient, IConfiguration configuration)
{
    /// <summary>Uploads a local image when GitHub settings and the file are available.</summary>
    /// <param name="localPath">The local image path.</param>
    /// <param name="fileName">The target repository file name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The public URL, or null when upload is not configured.</returns>
    public async Task<string?> UploadAsync(string localPath, string fileName, CancellationToken cancellationToken = default)
    {
        string token = configuration["GitHubImage:Token"] ?? string.Empty;
        string repository = configuration["GitHubImage:Repository"] ?? string.Empty;
        string branch = configuration["GitHubImage:Branch"] ?? "main";
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(repository) || !File.Exists(localPath)) return null;
        byte[] bytes = await File.ReadAllBytesAsync(localPath, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"https://api.github.com/repos/{repository}/contents/{Uri.EscapeDataString(fileName)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("OpenOrders/1.0");
        request.Content = JsonContent.Create(new { message = $"Add trade chart {fileName}", content = Convert.ToBase64String(bytes), branch });
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) return null;
        return $"https://raw.githubusercontent.com/{repository}/{branch}/{fileName}";
    }
}
