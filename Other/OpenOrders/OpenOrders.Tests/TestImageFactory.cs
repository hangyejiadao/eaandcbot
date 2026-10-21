using ImageMagick;

namespace OpenOrders.Tests;

/// <summary>生成完整、可解码且不依赖桌面文件的测试图片。</summary>
internal static class TestImageFactory
{
    /// <summary>生成未压缩的半透明 PNG，便于验证无损压缩体积和像素。</summary>
    /// <param name="depth">通道位深，为 8 或 16 位。</param>
    /// <returns>包含完整文件头和像素数据的 PNG 内容。</returns>
    internal static byte[] CreatePng(uint depth = 8)
    {
        using var image = new MagickImage(new MagickColor("#123456789abcabcd"), 128, 72);
        image.Depth = depth;
        image.Settings.SetDefine(MagickFormat.Png, "compression-level", "0");
        image.Settings.SetDefine(MagickFormat.Png, "color-type", "6");
        image.Settings.SetDefine(MagickFormat.Png, "bit-depth", depth.ToString());
        return image.ToByteArray(MagickFormat.Png);
    }
}
