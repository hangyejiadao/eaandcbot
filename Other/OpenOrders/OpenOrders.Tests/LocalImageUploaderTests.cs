using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证本地图片存储的写入、地址生成与路径安全：全部使用临时目录，不触碰站点真实数据目录。</summary>
public sealed class LocalImageUploaderTests
{
    /// <summary>上传后文件落到根目录的相对路径下，返回 /uploads 站点地址，压缩后字节数与实际文件一致。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task UploadImageWritesFileAndReturnsLocalUrl()
    {
        string root = CreateTempRoot();
        try
        {
            byte[] png = TestImageFactory.CreatePng();
            var uploader = new LocalImageUploader(root);
            UploadedImageResult? result = await uploader.UploadImageAsync(
                png, "images/20261108/pic.png", CancellationToken.None);
            Assert.NotNull(result);
            Assert.Equal("/uploads/images/20261108/pic.png", result.Url);
            Assert.Equal(png.Length, result.OriginalSize);
            string savedPath = Path.Combine(root, "images", "20261108", "pic.png");
            Assert.True(File.Exists(savedPath));
            Assert.Equal(result.Size, new FileInfo(savedPath).Length);
            Assert.True(result.Size <= png.Length);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>读取本地文件转存成功返回站点地址；源文件不存在时返回空且不写出文件。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task UploadAsyncReadsLocalFileAndMissingFileReturnsNull()
    {
        string root = CreateTempRoot();
        try
        {
            var uploader = new LocalImageUploader(root);
            string sourcePath = Path.Combine(root, "source.png");
            await File.WriteAllBytesAsync(sourcePath, TestImageFactory.CreatePng());
            string? url = await uploader.UploadAsync(sourcePath, "trade-charts/shot.png", CancellationToken.None);
            Assert.Equal("/uploads/trade-charts/shot.png", url);
            Assert.True(File.Exists(Path.Combine(root, "trade-charts", "shot.png")));
            string? missing = await uploader.UploadAsync(
                Path.Combine(root, "not-exists.png"), "images/x.png", CancellationToken.None);
            Assert.Null(missing);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>包含上级跳转或根路径的文件名被拒绝，返回空且不写出任何文件。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task UploadImageRejectsTraversalFileNames()
    {
        string root = CreateTempRoot();
        try
        {
            var uploader = new LocalImageUploader(root);
            byte[] png = TestImageFactory.CreatePng();
            Assert.Null(await uploader.UploadImageAsync(png, "../evil.png", CancellationToken.None));
            Assert.Null(await uploader.UploadImageAsync(png, "images/../../evil.png", CancellationToken.None));
            Assert.Null(await uploader.UploadImageAsync(png, "/evil.png", CancellationToken.None));
            Assert.Empty(Directory.GetFiles(root, "*", SearchOption.AllDirectories));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>本地存储恒为已配置，使图床未配置时后台流程不跳过存图。</summary>
    [Fact]
    public void IsConfiguredAlwaysTrue()
    {
        var uploader = new LocalImageUploader(CreateTempRoot());
        Assert.True(uploader.IsConfigured);
    }

    /// <summary>创建并返回一个已存在的临时根目录。</summary>
    /// <returns>临时目录完整路径。</returns>
    private static string CreateTempRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "OpenOrders-LocalImage-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
