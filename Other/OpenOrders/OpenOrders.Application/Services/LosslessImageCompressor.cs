using ImageMagick;

namespace OpenOrders.Application.Services;

/// <summary>在内存中无损优化上传图片，逐帧验证像素及显示信息，压缩无收益时保留原字节。</summary>
public static class LosslessImageCompressor
{
    /// <summary>保持图片格式、尺寸、透明度及动画信息，仅采用更小且像素完全一致的结果。</summary>
    /// <param name="bytes">PNG、JPEG、GIF 或 WebP 的完整内容。</param>
    /// <param name="cancellationToken">开始压缩及上传前的取消标记。</param>
    /// <returns>验证通过的较小图片，或已经无法继续无损压缩的原始图片。</returns>
    /// <exception cref="InvalidDataException">图片类型不受支持或内容损坏，禁止上传未验证的内容。</exception>
    public static byte[] Compress(byte[] bytes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MagickFormat format = GetFormat(bytes);
        try
        {
            using var original = new MagickImageCollection(bytes, new MagickReadSettings { Format = format });
            using var stream = new MemoryStream();
            stream.Write(bytes);
            stream.Position = 0;
            if (format == MagickFormat.Png && original.Count == 1 && original[0].GetAttribute("png:acTL") == null)
            {
                IMagickImage<ushort> image = original[0];
                image.Settings.SetDefine(MagickFormat.Png, "compression-level", "9");
                image.Settings.SetDefine(MagickFormat.Png, "compression-filter", "5");
                image.Settings.SetDefine(MagickFormat.Png, "bit-depth", image.Depth.ToString());
                image.Settings.SetDefine(MagickFormat.Png, "color-type", image.HasAlpha ? "6" : "2");
                stream.SetLength(0);
                original.Write(stream, format);
            }
            else if (format == MagickFormat.WebP || format == MagickFormat.Gif && original.Count > 1)
            {
                foreach (IMagickImage<ushort> image in original)
                {
                    if (format == MagickFormat.WebP)
                    {
                        image.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
                        image.Settings.SetDefine(MagickFormat.WebP, "method", "6");
                        image.Settings.SetDefine(MagickFormat.WebP, "exact", "true");
                    }
                }

                stream.SetLength(0);
                original.Write(stream, format);
            }
            else if (original.Count == 1 && original[0].GetAttribute("png:acTL") == null)
            {
                var optimizer = new ImageOptimizer { OptimalCompression = true };
                optimizer.LosslessCompress(stream);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (stream.Length >= bytes.Length)
            {
                return bytes;
            }

            byte[] compressed = stream.ToArray();
            using var candidate = new MagickImageCollection(compressed, new MagickReadSettings { Format = format });
            return AreEquivalent(original, candidate) ? compressed : bytes;
        }
        catch (MagickException exception)
        {
            throw new InvalidDataException("图片内容无效，无法进行无损压缩。", exception);
        }
    }

    /// <summary>根据文件头限定解码器，拒绝伪装图片及不支持的格式。</summary>
    /// <param name="bytes">待识别的图片内容。</param>
    /// <returns>与原文件一致的图片格式。</returns>
    /// <exception cref="InvalidDataException">文件头不属于支持的图片格式。</exception>
    private static MagickFormat GetFormat(byte[] bytes)
    {
        ReadOnlySpan<byte> header = bytes;
        if (header.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return MagickFormat.Png;
        }

        if (header.StartsWith(new byte[] { 255, 216, 255 }))
        {
            return MagickFormat.Jpeg;
        }

        if (header.StartsWith("GIF87a"u8) || header.StartsWith("GIF89a"u8))
        {
            return MagickFormat.Gif;
        }

        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return MagickFormat.WebP;
        }

        throw new InvalidDataException("仅支持 PNG、JPEG、GIF、WebP 图片的无损压缩。");
    }

    /// <summary>逐帧比较全部像素、颜色配置、透明度和动画时序，避免编码优化改变显示结果。</summary>
    /// <param name="original">压缩前完整解码的图片。</param>
    /// <param name="candidate">压缩后重新解码的图片。</param>
    /// <returns>所有帧的图像信息和像素完全一致时为真。</returns>
    private static bool AreEquivalent(MagickImageCollection original, MagickImageCollection candidate)
    {
        if (original.Count != candidate.Count)
        {
            return false;
        }

        for (int index = 0; index < original.Count; index++)
        {
            IMagickImage<ushort> before = original[index];
            IMagickImage<ushort> after = candidate[index];
            if (before.Width != after.Width || before.Height != after.Height
                || before.Depth != after.Depth || before.HasAlpha != after.HasAlpha
                || before.ColorSpace != after.ColorSpace || before.Gamma != after.Gamma
                || before.Orientation != after.Orientation || before.Page.ToString() != after.Page.ToString()
                || before.AnimationDelay != after.AnimationDelay || before.AnimationTicksPerSecond != after.AnimationTicksPerSecond
                || before.AnimationIterations != after.AnimationIterations || before.GifDisposeMethod != after.GifDisposeMethod)
            {
                return false;
            }

            foreach (string profileName in before.ProfileNames)
            {
                byte[]? beforeProfile = before.GetProfile(profileName)?.ToByteArray();
                byte[]? afterProfile = after.GetProfile(profileName)?.ToByteArray();
                if (beforeProfile == null || afterProfile == null || !beforeProfile.AsSpan().SequenceEqual(afterProfile))
                {
                    return false;
                }
            }

            using IPixelCollection<ushort> beforePixels = before.GetPixels();
            using IPixelCollection<ushort> afterPixels = after.GetPixels();
            if (!beforePixels.ToArray().AsSpan().SequenceEqual(afterPixels.ToArray()))
            {
                return false;
            }
        }

        return true;
    }
}
