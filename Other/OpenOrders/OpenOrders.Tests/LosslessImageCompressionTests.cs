using ImageMagick;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过实际解码逐帧检查无损压缩结果，不以文件大小替代图像完整性验证。</summary>
public sealed class LosslessImageCompressionTests
{
    /// <summary>PNG 压缩必须减小体积，保留全部像素、透明度及原始位深。</summary>
    /// <param name="depth">需要验证的 PNG 通道位深。</param>
    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    public void CompressesPngWithoutChangingPixelsOrDepth(int depth)
    {
        byte[] original = TestImageFactory.CreatePng((uint)depth);
        byte[] compressed = LosslessImageCompressor.Compress(original);
        Assert.True(compressed.Length < original.Length, $"压缩前 {original.Length}，压缩后 {compressed.Length}");
        AssertEquivalent(original, compressed);
        using var image = new MagickImage(compressed);
        Assert.Equal((uint)depth, image.Depth);
        Assert.True(image.HasAlpha);
    }

    /// <summary>JPEG、GIF 和 WebP 保持原格式，压缩后的像素和显示参数不变且文件不变大。</summary>
    /// <param name="format">需要验证的上传图片格式。</param>
    [Theory]
    [InlineData(MagickFormat.Jpeg)]
    [InlineData(MagickFormat.Gif)]
    [InlineData(MagickFormat.WebP)]
    public void PreservesOtherSupportedFormats(MagickFormat format)
    {
        using var image = new MagickImage(MagickColors.CornflowerBlue, 128, 72);
        byte[] original = image.ToByteArray(format);
        byte[] compressed = LosslessImageCompressor.Compress(original);
        Assert.True(compressed.Length <= original.Length);
        AssertEquivalent(original, compressed);
        using var result = new MagickImage(compressed);
        Assert.Equal(format, result.Format);
    }

    /// <summary>GIF 和 WebP 动画压缩必须保留全部帧、帧延时、循环次数和帧像素。</summary>
    /// <param name="format">支持动画的图片格式。</param>
    [Theory]
    [InlineData(MagickFormat.Gif)]
    [InlineData(MagickFormat.WebP)]
    public void PreservesAnimatedFramesAndTiming(MagickFormat format)
    {
        using var images = new MagickImageCollection();
        images.Add(new MagickImage(MagickColors.Red, 48, 32));
        images.Add(new MagickImage(MagickColors.Blue, 48, 32));
        images[0].AnimationDelay = 12;
        images[1].AnimationDelay = 24;
        images[0].AnimationIterations = 3;
        foreach (IMagickImage<ushort> image in images)
        {
            image.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
        }

        byte[] original = images.ToByteArray(format);
        byte[] compressed = LosslessImageCompressor.Compress(original);
        Assert.True(compressed.Length <= original.Length);
        AssertEquivalent(original, compressed);
        using var result = new MagickImageCollection(compressed);
        Assert.Equal(2, result.Count);
    }

    /// <summary>压缩结果再次处理仍保持像素一致，损坏文件和非图片必须拒绝。</summary>
    [Fact]
    public void HandlesOptimizedImagesAndRejectsCorruptContent()
    {
        byte[] original = LosslessImageCompressor.Compress(TestImageFactory.CreatePng());
        byte[] compressed = LosslessImageCompressor.Compress(original);
        Assert.True(compressed.Length <= original.Length);
        AssertEquivalent(original, compressed);
        Assert.Throws<InvalidDataException>(() => LosslessImageCompressor.Compress(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
        Assert.Throws<InvalidDataException>(() => LosslessImageCompressor.Compress("not an image"u8.ToArray()));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => LosslessImageCompressor.Compress(original, cancellation.Token));
    }

    /// <summary>逐帧验证像素、位深、透明度和动画展示信息均保持不变。</summary>
    /// <param name="original">压缩前的图片。</param>
    /// <param name="compressed">待验证的压缩图片。</param>
    internal static void AssertEquivalent(byte[] original, byte[] compressed)
    {
        using var before = new MagickImageCollection(original);
        using var after = new MagickImageCollection(compressed);
        Assert.Equal(before.Count, after.Count);
        for (int index = 0; index < before.Count; index++)
        {
            Assert.Equal(before[index].Width, after[index].Width);
            Assert.Equal(before[index].Height, after[index].Height);
            Assert.Equal(before[index].Depth, after[index].Depth);
            Assert.Equal(before[index].HasAlpha, after[index].HasAlpha);
            Assert.Equal(before[index].AnimationDelay, after[index].AnimationDelay);
            Assert.Equal(before[index].AnimationIterations, after[index].AnimationIterations);
            Assert.Equal(before[index].GifDisposeMethod, after[index].GifDisposeMethod);
            using IPixelCollection<ushort> beforePixels = before[index].GetPixels();
            using IPixelCollection<ushort> afterPixels = after[index].GetPixels();
            Assert.Equal(beforePixels.ToArray(), afterPixels.ToArray());
        }
    }
}
