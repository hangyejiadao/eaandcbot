using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using OpenOrders.Application.Services;
using OpenOrders.Controllers;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过 HTTP 替身验证上传内容与错误处理，不写入真实 GitHub 仓库。</summary>
public sealed class ImageUploadTests
{

    /// <summary>验证图片转为 Base64 上传，仓库子目录保持为路径，并返回公开 URL。</summary>
    /// <returns>上传及请求验证任务。</returns>
    [Fact]
    public async Task UploadsImageAndPreservesRepositoryDirectories()
    {
        byte[] png = TestImageFactory.CreatePng();
        using var handler = new UploadHandler();
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GitHubImage:Token"] = "test-token",
            ["GitHubImage:Repository"] = "test/images"
        }).Build();
        var controller = new ImagesController(new GitHubImageUploader(client, configuration));
        using var stream = new MemoryStream(png);
        var file = new FormFile(stream, 0, png.Length, "file", "../../image.png");
        IActionResult result = await controller.Upload(new ImageUploadRequest { File = file }, CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(result);
        using JsonDocument response = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
        Assert.StartsWith("https://raw.githubusercontent.com/test/images/main/images/", response.RootElement.GetProperty("url").GetString());
        Assert.StartsWith("/repos/test/images/contents/images/", handler.Path);
        Assert.DoesNotContain("%2F", handler.Path, StringComparison.OrdinalIgnoreCase);
        using JsonDocument body = JsonDocument.Parse(handler.Body!);
        byte[] uploaded = Convert.FromBase64String(body.RootElement.GetProperty("content").GetString()!);
        Assert.True(uploaded.Length < png.Length);
        Assert.Equal(uploaded.Length, response.RootElement.GetProperty("size").GetInt32());
        Assert.Equal(png.Length, response.RootElement.GetProperty("originalSize").GetInt32());
        LosslessImageCompressionTests.AssertEquivalent(png, uploaded);
    }

    /// <summary>验证伪装为 PNG 的文本文件在调用图床之前被拒绝。</summary>
    /// <returns>非法文件校验任务。</returns>
    [Fact]
    public async Task RejectsNonImageWithoutUploading()
    {
        using var handler = new UploadHandler();
        using var client = new HttpClient(handler);
        var controller = new ImagesController(new GitHubImageUploader(client, new ConfigurationBuilder().Build()));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not an image"));
        var file = new FormFile(stream, 0, stream.Length, "file", "image.png");
        var result = await controller.Upload(new ImageUploadRequest { File = file }, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Null(handler.Path);
    }

    /// <summary>验证 GitHub 拒绝写入时，接口返回 502 并包含上游状态码。</summary>
    /// <returns>上传失败处理的异步验证任务。</returns>
    [Fact]
    public async Task ReportsGitHubForbiddenResponse()
    {
        using var handler = new UploadHandler { StatusCode = HttpStatusCode.Forbidden };
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GitHubImage:Token"] = "test-token",
            ["GitHubImage:Repository"] = "test/images"
        }).Build();
        var controller = new ImagesController(new GitHubImageUploader(client, configuration));
        using var stream = new MemoryStream(TestImageFactory.CreatePng());
        var file = new FormFile(stream, 0, stream.Length, "file", "image.png");
        var result = await controller.Upload(new ImageUploadRequest { File = file }, CancellationToken.None);
        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(502, error.StatusCode);
        Assert.Contains("403", JsonSerializer.Serialize(error.Value));
    }

    /// <summary>只有图片文件头但内容已损坏时返回 400，且不会调用图床。</summary>
    /// <returns>损坏图片拒绝上传的验证任务。</returns>
    [Fact]
    public async Task RejectsCorruptImageBeforeUploading()
    {
        using var handler = new UploadHandler();
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GitHubImage:Token"] = "test-token",
            ["GitHubImage:Repository"] = "test/images"
        }).Build();
        var controller = new ImagesController(new GitHubImageUploader(client, configuration));
        using var stream = new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var file = new FormFile(stream, 0, stream.Length, "file", "broken.png");
        Assert.IsType<BadRequestObjectResult>(await controller.Upload(new ImageUploadRequest { File = file }, CancellationToken.None));
        Assert.Null(handler.Path);
    }

    /// <summary>捕获 GitHub 请求并模拟上传响应。</summary>
    private sealed class UploadHandler : HttpMessageHandler
    {
        /// <summary>获取或设置模拟响应状态，默认表示创建成功。</summary>
        public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.Created;

        /// <summary>获取最近一次请求路径。</summary>
        public string? Path { get; private set; }

        /// <summary>获取最近一次请求的 JSON 内容。</summary>
        public string? Body { get; private set; }

        /// <summary>记录上传请求并返回模拟的创建成功响应。</summary>
        /// <param name="request">图片上传请求。</param>
        /// <param name="cancellationToken">取消读取的标记。</param>
        /// <returns>模拟的 GitHub HTTP 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Put, request.Method);
            Path = request.RequestUri!.AbsolutePath;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(StatusCode);
        }
    }
}
