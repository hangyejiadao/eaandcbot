namespace OpenOrders.Application.Services;

/// <summary>本地图片存储：图床未配置时使用，把无损压缩后的图片写入站点数据目录的 uploads 子目录，并以 /uploads 站点路径对外提供，与图床实现共用同一抽象，调用方无需感知差异。</summary>
/// <param name="uploadRootDirectory">图片文件实际存放的根目录（数据目录下的 uploads，跨部署保留）。</param>
public sealed class LocalImageUploader(string uploadRootDirectory) : IImageUploader
{
    /// <summary>对外访问本地图片的站点路径前缀，与 Program 中静态文件映射的请求路径一致。</summary>
    public const string RequestPath = "/uploads";

    /// <summary>本地存储不依赖任何外部配置，恒为已配置；据此截图等后台流程在图床未配置时也会把图片存到本地而不是跳过。</summary>
    public bool IsConfigured => true;

    /// <summary>读取本地图片并转存到本地图片目录；源文件不存在或文件名不合法时返回空。</summary>
    /// <param name="localPath">本地图片路径。</param>
    /// <param name="fileName">图片目录中的相对文件路径。</param>
    /// <param name="cancellationToken">取消文件读取及写入的标记。</param>
    /// <returns>站点内图片地址；无法保存时为空。</returns>
    public async Task<string?> UploadAsync(string localPath, string fileName, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(localPath))
        {
            return null;
        }

        byte[] bytes = await File.ReadAllBytesAsync(localPath, cancellationToken);
        return await UploadBytesAsync(bytes, fileName, cancellationToken);
    }

    /// <summary>在内存中无损压缩并验证图片，再把压缩结果写入本地图片目录，不经过网络。</summary>
    /// <param name="bytes">待保存的完整图片内容。</param>
    /// <param name="fileName">图片目录中的相对文件路径。</param>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>站点内图片地址；文件名不合法时为空。</returns>
    /// <exception cref="InvalidDataException">图片损坏或类型不受支持，拒绝保存。</exception>
    public async Task<string?> UploadBytesAsync(byte[] bytes, string fileName, CancellationToken cancellationToken = default)
    {
        UploadedImageResult? result = await UploadImageAsync(bytes, fileName, cancellationToken);
        return result?.Url;
    }

    /// <summary>无损压缩并保存图片到本地目录，返回站点内地址和实际压缩前后字节数。</summary>
    /// <param name="bytes">原始图片内容。</param>
    /// <param name="fileName">图片目录中的相对路径。</param>
    /// <param name="cancellationToken">取消压缩前检查和文件写入的标记。</param>
    /// <returns>保存结果；文件名不合法（根路径或包含上级跳转）时为空。</returns>
    /// <exception cref="InvalidDataException">图片内容损坏或格式不受支持。</exception>
    public async Task<UploadedImageResult?> UploadImageAsync(byte[] bytes, string fileName, CancellationToken cancellationToken = default)
    {
        string? normalized = NormalizeFileName(fileName);
        string? targetPath = normalized == null ? null : ResolveTargetPath(normalized);
        if (normalized == null || targetPath == null)
        {
            return null;
        }

        byte[] compressed = LosslessImageCompressor.Compress(bytes, cancellationToken);
        string? directory = Path.GetDirectoryName(targetPath);
        if (directory != null)
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllBytesAsync(targetPath, compressed, cancellationToken);
        string escaped = string.Join("/", normalized.Split('/').Select(Uri.EscapeDataString));
        return new UploadedImageResult($"{RequestPath}/{escaped}", bytes.Length, compressed.Length);
    }

    /// <summary>把相对文件名规范化为正斜杠分隔形式；为空、根路径或包含空段、当前段、上级段时判定不合法并返回空。</summary>
    /// <param name="fileName">调用方给出的相对文件路径。</param>
    /// <returns>规范化后的相对路径；不合法时为空。</returns>
    private static string? NormalizeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        string normalized = fileName.Replace('\\', '/').Trim();
        if (normalized.StartsWith('/'))
        {
            return null;
        }

        foreach (string segment in normalized.Split('/'))
        {
            if (segment.Length == 0 || segment == "." || segment == "..")
            {
                return null;
            }
        }

        return normalized;
    }

    /// <summary>把规范化相对路径落到图片根目录下并校验最终路径仍在根目录内，防止路径穿越。</summary>
    /// <param name="normalizedFileName">已规范化的相对文件路径。</param>
    /// <returns>目标文件的绝对路径；越界时为空。</returns>
    private string? ResolveTargetPath(string normalizedFileName)
    {
        string root = Path.GetFullPath(uploadRootDirectory);
        string target = Path.GetFullPath(
            Path.Combine(root, normalizedFileName.Replace('/', Path.DirectorySeparatorChar)));
        string prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        return target.StartsWith(prefix, StringComparison.Ordinal) ? target : null;
    }
}
