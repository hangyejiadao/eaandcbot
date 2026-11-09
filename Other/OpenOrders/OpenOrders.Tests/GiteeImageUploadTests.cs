using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过 HTTP 替身验证 Gitee 图床的请求格式、地址解析与回退，不写入真实 Gitee 仓库。</summary>
public sealed class GiteeImageUploadTests
{
    /// <summary>验证以 POST 调用 Gitee Contents API，请求体带私人令牌与分支，返回地址取响应中的 download_url。</summary>
    /// <returns>上传及请求验证任务。</returns>
    [Fact]
    public async Task UploadsImageWithPostAndReturnsDownloadUrl()
    {
        byte[] png = TestImageFactory.CreatePng();
        using var handler = new GiteeUploadHandler
        {
            ResponseBody = "{\"content\":{\"download_url\":\"https://gitee.com/test/images/raw/master/images/pic.png\"}}"
        };
        using var client = new HttpClient(handler);
        GiteeImageUploader uploader = CreateUploader(client, ConfiguredValues());
        UploadedImageResult? result = await uploader.UploadImageAsync(png, "images/pic.png", CancellationToken.None);
        Assert.NotNull(result);
        Assert.Equal("https://gitee.com/test/images/raw/master/images/pic.png", result.Url);
        Assert.Equal(png.Length, result.OriginalSize);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("gitee.com", handler.RequestUri!.Host);
        Assert.Equal("/api/v5/repos/test/images/contents/images/pic.png", handler.RequestUri.AbsolutePath);
        Assert.DoesNotContain("%2F", handler.RequestUri.AbsolutePath, StringComparison.OrdinalIgnoreCase);
        using JsonDocument body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("test-token", body.RootElement.GetProperty("access_token").GetString());
        Assert.Equal("master", body.RootElement.GetProperty("branch").GetString());
        byte[] uploaded = Convert.FromBase64String(body.RootElement.GetProperty("content").GetString()!);
        Assert.True(uploaded.Length < png.Length);
        Assert.Equal(uploaded.Length, result.Size);
    }

    /// <summary>验证响应缺少 download_url 时，回退到 raw.gitee.com 直链地址。</summary>
    /// <returns>地址回退验证任务。</returns>
    [Fact]
    public async Task FallsBackToRawUrlWhenDownloadUrlMissing()
    {
        byte[] png = TestImageFactory.CreatePng();
        using var handler = new GiteeUploadHandler { ResponseBody = "{\"content\":{}}" };
        using var client = new HttpClient(handler);
        GiteeImageUploader uploader = CreateUploader(client, ConfiguredValues());
        UploadedImageResult? result = await uploader.UploadImageAsync(png, "images/pic.png", CancellationToken.None);
        Assert.NotNull(result);
        Assert.Equal("https://raw.gitee.com/test/images/master/images/pic.png", result.Url);
    }

    /// <summary>验证未配置令牌与仓库时不发起请求，上传方法返回空。</summary>
    /// <returns>未配置行为验证任务。</returns>
    [Fact]
    public async Task ReturnsNullWhenNotConfigured()
    {
        using var handler = new GiteeUploadHandler();
        using var client = new HttpClient(handler);
        GiteeImageUploader uploader = CreateUploader(client, new Dictionary<string, string?>());
        Assert.False(uploader.IsConfigured);
        Assert.Null(await uploader.UploadImageAsync(TestImageFactory.CreatePng(), "images/pic.png", CancellationToken.None));
        Assert.Null(await uploader.UploadBytesAsync(TestImageFactory.CreatePng(), "images/pic.png", CancellationToken.None));
        Assert.Null(handler.Body);
    }

    /// <summary>验证 Gitee 拒绝写入时抛出带状态码的 HttpRequestException，并注明 Gitee。</summary>
    /// <returns>上传失败验证任务。</returns>
    [Fact]
    public async Task ThrowsHttpRequestExceptionWhenGiteeRejects()
    {
        using var handler = new GiteeUploadHandler { StatusCode = HttpStatusCode.Forbidden };
        using var client = new HttpClient(handler);
        GiteeImageUploader uploader = CreateUploader(client, ConfiguredValues());
        HttpRequestException exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => uploader.UploadImageAsync(TestImageFactory.CreatePng(), "images/pic.png", CancellationToken.None));
        Assert.Equal(HttpStatusCode.Forbidden, exception.StatusCode);
        Assert.Contains("Gitee", exception.Message);
        Assert.Contains("403", exception.Message);
    }

    /// <summary>生成已填写测试令牌与仓库的内存配置。</summary>
    /// <returns>包含 GiteeImage 配置节的键值集合。</returns>
    private static Dictionary<string, string?> ConfiguredValues()
    {
        return new Dictionary<string, string?>
        {
            ["GiteeImage:Token"] = "test-token",
            ["GiteeImage:Repository"] = "test/images"
        };
    }

    /// <summary>用替身处理器和内存配置创建 Gitee 上传器。</summary>
    /// <param name="client">绑定替身处理器的 HTTP 客户端。</param>
    /// <param name="values">内存配置键值。</param>
    /// <returns>可直接调用的 Gitee 图床上传器。</returns>
    private static GiteeImageUploader CreateUploader(HttpClient client, Dictionary<string, string?> values)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new GiteeImageUploader(client, configuration, NullLogger<GiteeImageUploader>.Instance);
    }

    /// <summary>捕获 Gitee 请求并模拟创建文件响应。</summary>
    private sealed class GiteeUploadHandler : HttpMessageHandler
    {
        /// <summary>获取或设置模拟响应状态，默认表示创建成功。</summary>
        public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.Created;

        /// <summary>获取或设置模拟响应正文，默认是空 JSON 对象。</summary>
        public string ResponseBody { get; set; } = "{}";

        /// <summary>获取最近一次请求方法。</summary>
        public HttpMethod? Method { get; private set; }

        /// <summary>获取最近一次请求地址。</summary>
        public Uri? RequestUri { get; private set; }

        /// <summary>获取最近一次请求的 JSON 内容。</summary>
        public string? Body { get; private set; }

        /// <summary>记录上传请求并返回模拟的 Gitee 响应。</summary>
        /// <param name="request">图片上传请求。</param>
        /// <param name="cancellationToken">取消读取的标记。</param>
        /// <returns>模拟的 Gitee HTTP 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(StatusCode)
            {
                Content = new StringContent(ResponseBody)
            };
        }
    }
}
