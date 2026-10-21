using Microsoft.Extensions.Configuration;
using OpenOrders.Application.Services;
using Xunit;
using Xunit.Abstractions;

namespace OpenOrders.Tests;

/// <summary>显式启用后，将桌面图片写入实际配置的 GitHub 仓库。</summary>
/// <param name="output">用于显示实际上传结果的测试输出。</param>
public sealed class RealImageUploadTests(ITestOutputHelper output)
{
    /// <summary>设置 RUN_REAL_IMAGE_UPLOAD=1 后，上传桌面 1.png 并打印仓库文件地址。</summary>
    /// <returns>真实网络上传的异步任务。</returns>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task UploadsDesktopImageToConfiguredRepository()
    {
        if (Environment.GetEnvironmentVariable("RUN_REAL_IMAGE_UPLOAD") != "1")
        {
            output.WriteLine("未启用真实上传；设置 RUN_REAL_IMAGE_UPLOAD=1 后执行此测试。");
         //   return;
        }

        string settingsPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "../../../../OpenOrders/appsettings.json"));
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(settingsPath, optional: false)
            .AddEnvironmentVariables()
            .Build();
        string imagePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "1.png");
        Assert.True(File.Exists(imagePath), $"图片不存在：{imagePath}");
        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(60);
        var uploader = new GitHubImageUploader(client, configuration);
        string fileName = $"images/{DateTime.UtcNow:yyyyMMdd}/{Guid.NewGuid():N}.png";
        string? url = await uploader.UploadAsync(imagePath, fileName);
        Assert.False(string.IsNullOrWhiteSpace(url), "缺少 GitHubImage:Token 或 GitHubImage:Repository 配置。");
        output.WriteLine($"图片已上传：{url}");
        output.WriteLine($"仓库路径：{fileName}");
    }
}
