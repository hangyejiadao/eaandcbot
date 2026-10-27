using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenOrders.Application.Services;

/// <summary>管理 AI 对话附件的两段式存储：先按用户暂存，消息落库后再转存为正式附件文件。</summary>
/// <param name="rootDirectory">附件存储根目录，内部按暂存区和正式区分子目录。</param>
/// <param name="logger">记录附件存储异常链及完整堆栈的日志。</param>
public sealed class AiChatAttachmentService(string rootDirectory, ILogger<AiChatAttachmentService> logger)
{
    /// <summary>单个附件允许的最大字节数，为 500 MB。</summary>
    public const int MaximumFileBytes = 500 * 1024 * 1024;

    /// <summary>单条消息允许的附件数量上限。</summary>
    public const int MaximumAttachmentsPerMessage = 5;

    /// <summary>文本类附件提取正文的最大字符数，超出部分截断。</summary>
    private const int MaximumExtractedTextCharacters = 20000;

    /// <summary>暂存附件的最长保留时间，未被消息认领的暂存文件过期后自动清理。</summary>
    private static readonly TimeSpan StagedLifetime = TimeSpan.FromHours(24);

    /// <summary>校验并暂存一个上传附件，内容类型只按文件内容识别，不信任客户端声明。</summary>
    /// <param name="owner">已经认证的用户名，暂存文件按用户隔离。</param>
    /// <param name="fileName">用户上传时的原始文件名，仅用于展示和文本类型判断。</param>
    /// <param name="content">上传文件的内容流，读取时强制执行大小上限。</param>
    /// <param name="cancellationToken">取消读取和写入的标记。</param>
    /// <returns>暂存附件的标识和元数据。</returns>
    /// <exception cref="ArgumentException">文件为空、过大或类型不受支持时抛出。</exception>
    public async Task<AiStagedAttachment> StageAsync(
        string owner,
        string fileName,
        Stream content,
        CancellationToken cancellationToken)
    {
        byte[] bytes = await ReadWithLimitAsync(content, cancellationToken);
        if (bytes.Length == 0)
        {
            throw new ArgumentException("附件文件为空，请重新选择。");
        }

        var detected = DetectContentType(fileName, bytes)
            ?? throw new ArgumentException("仅支持 PNG、JPEG、GIF、WebP 图片，以及 PDF、TXT、MD 文件。");
        string ownerKey = GetOwnerKey(owner);
        string stagingDirectory = Path.Combine(rootDirectory, "staging", ownerKey);
        Directory.CreateDirectory(stagingDirectory);
        SweepExpiredStaging(stagingDirectory);
        string token = Guid.NewGuid().ToString("N");
        string blobPath = Path.Combine(stagingDirectory, token + detected.Extension);
        await File.WriteAllBytesAsync(blobPath, bytes, cancellationToken);
        var metadata = new StagedMetadata(
            owner,
            NormalizeFileName(fileName),
            detected.ContentType,
            detected.Extension,
            detected.Kind,
            bytes.Length,
            DateTime.UtcNow);
        string sidecarPath = Path.Combine(stagingDirectory, token + ".json");
        await File.WriteAllTextAsync(sidecarPath, JsonSerializer.Serialize(metadata), cancellationToken);
        return new AiStagedAttachment(
            token,
            metadata.FileName,
            metadata.ContentType,
            metadata.Size,
            metadata.Kind == "image");
    }

    /// <summary>校验一组暂存附件是否仍可被当前用户认领，不移动任何文件。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="attachmentIds">前端回传的暂存附件标识。</param>
    /// <param name="cancellationToken">取消校验的标记。</param>
    /// <returns>校验通过的暂存附件元数据，顺序与去重后的标识一致。</returns>
    /// <exception cref="ArgumentException">数量超限、标识无效或附件已失效时抛出。</exception>
    public async Task<IReadOnlyList<AiStagedAttachment>> PeekAsync(
        string owner,
        IReadOnlyList<string> attachmentIds,
        CancellationToken cancellationToken)
    {
        var staged = new List<AiStagedAttachment>();
        foreach (string token in NormalizeTokens(attachmentIds))
        {
            var loaded = await LoadStagedAsync(owner, token, cancellationToken);
            staged.Add(new AiStagedAttachment(
                token,
                loaded.Metadata.FileName,
                loaded.Metadata.ContentType,
                loaded.Metadata.Size,
                loaded.Metadata.Kind == "image"));
        }

        return staged;
    }

    /// <summary>把一组暂存附件转存为指定消息的正式附件，并提取文本类附件的正文。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="attachmentIds">前端回传的暂存附件标识。</param>
    /// <param name="messageId">附件所属的消息编号，用作正式存储的子目录。</param>
    /// <param name="cancellationToken">取消转存的标记。</param>
    /// <returns>已转存附件的元数据和相对存储路径。</returns>
    /// <exception cref="ArgumentException">数量超限、标识无效或附件已失效时抛出。</exception>
    public async Task<IReadOnlyList<AiClaimedAttachment>> ClaimAsync(
        string owner,
        IReadOnlyList<string> attachmentIds,
        int messageId,
        CancellationToken cancellationToken)
    {
        var claimed = new List<AiClaimedAttachment>();
        string relativeDirectory = Path.Combine("files", messageId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        string finalDirectory = Path.Combine(rootDirectory, relativeDirectory);
        Directory.CreateDirectory(finalDirectory);
        foreach (string token in NormalizeTokens(attachmentIds))
        {
            var loaded = await LoadStagedAsync(owner, token, cancellationToken);
            string finalName = Guid.NewGuid().ToString("N") + loaded.Metadata.Extension;
            string finalPath = Path.Combine(finalDirectory, finalName);
            File.Move(loaded.BlobPath, finalPath);
            string? extractedText = loaded.Metadata.Kind == "text"
                ? await ReadExtractedTextAsync(finalPath, cancellationToken)
                : null;
            File.Delete(loaded.SidecarPath);
            claimed.Add(new AiClaimedAttachment(
                loaded.Metadata.FileName,
                loaded.Metadata.ContentType,
                loaded.Metadata.Size,
                Path.Combine(relativeDirectory, finalName),
                loaded.Metadata.Kind == "image",
                extractedText));
        }

        return claimed;
    }

    /// <summary>读取正式附件图片并组装为多模态内容需要的 data URI。</summary>
    /// <param name="storagePath">附件在存储根目录下的相对路径。</param>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>带内容类型的 base64 data URI；文件不存在时为空。</returns>
    public async Task<string?> BuildImageDataAsync(string storagePath, CancellationToken cancellationToken)
    {
        string? fullPath = ResolvePath(storagePath);
        if (fullPath == null || !File.Exists(fullPath))
        {
            return null;
        }

        byte[] bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
        string contentType = GetContentTypeByExtension(Path.GetExtension(fullPath));
        return $"data:{contentType};base64,{Convert.ToBase64String(bytes)}";
    }

    /// <summary>打开正式附件的内容流，供授权下载接口输出。</summary>
    /// <param name="storagePath">附件在存储根目录下的相对路径。</param>
    /// <returns>只读文件流；路径无效或文件不存在时为空。</returns>
    public FileStream? OpenRead(string storagePath)
    {
        string? fullPath = ResolvePath(storagePath);
        if (fullPath == null || !File.Exists(fullPath))
        {
            return null;
        }

        return new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    /// <summary>删除一个正式附件文件；文件已不存在或删除失败时只记录日志不抛出。</summary>
    /// <param name="storagePath">附件在存储根目录下的相对路径。</param>
    public void DeleteFile(string storagePath)
    {
        try
        {
            string? fullPath = ResolvePath(storagePath);
            if (fullPath != null && File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "删除 AI 对话附件文件失败，相对路径={StoragePath}", storagePath);
        }
    }

    /// <summary>把用户上传的显示文件名收敛为安全的单段名称。</summary>
    /// <param name="fileName">客户端提供的原始文件名，可能包含路径分隔符。</param>
    /// <returns>去除路径部分并限制长度后的文件名。</returns>
    private static string NormalizeFileName(string fileName)
    {
        string name = Path.GetFileName(fileName.Trim());
        if (string.IsNullOrWhiteSpace(name))
        {
            name = "attachment";
        }

        return name.Length > 200 ? name[..200] : name;
    }

    /// <summary>把用户名哈希为可安全用作目录名且不可反推的隔离键。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <returns>SHA-256 十六进制摘要的前 32 个字符。</returns>
    private static string GetOwnerKey(string owner)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(owner));
        return Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }

    /// <summary>去重并校验暂存标识列表，同时强制单条消息的附件数量上限。</summary>
    /// <param name="attachmentIds">前端回传的暂存附件标识。</param>
    /// <returns>去重后保持原顺序的标识列表。</returns>
    /// <exception cref="ArgumentException">数量超过上限时抛出。</exception>
    private static List<string> NormalizeTokens(IReadOnlyList<string> attachmentIds)
    {
        var tokens = attachmentIds
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (tokens.Count > MaximumAttachmentsPerMessage)
        {
            throw new ArgumentException($"每条消息最多添加 {MaximumAttachmentsPerMessage} 个附件。");
        }

        return tokens;
    }

    /// <summary>读取并校验一个暂存附件的元数据和内容文件。</summary>
    /// <param name="owner">已经认证的用户名，必须与暂存时记录一致。</param>
    /// <param name="token">暂存附件标识。</param>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>暂存元数据及内容文件、元数据文件的完整路径。</returns>
    /// <exception cref="ArgumentException">标识格式错误、附件不存在或不属于当前用户时抛出。</exception>
    private async Task<LoadedStaged> LoadStagedAsync(string owner, string token, CancellationToken cancellationToken)
    {
        if (token.Length != 32 || token.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("附件已失效，请重新添加附件。");
        }

        string stagingDirectory = Path.Combine(rootDirectory, "staging", GetOwnerKey(owner));
        string sidecarPath = Path.Combine(stagingDirectory, token + ".json");
        if (!File.Exists(sidecarPath))
        {
            throw new ArgumentException("附件已失效，请重新添加附件。");
        }

        string json = await File.ReadAllTextAsync(sidecarPath, cancellationToken);
        StagedMetadata? metadata = JsonSerializer.Deserialize<StagedMetadata>(json);
        if (metadata == null || !string.Equals(metadata.Owner, owner, StringComparison.Ordinal))
        {
            throw new ArgumentException("附件已失效，请重新添加附件。");
        }

        string blobPath = Path.Combine(stagingDirectory, token + metadata.Extension);
        if (!File.Exists(blobPath))
        {
            throw new ArgumentException("附件已失效，请重新添加附件。");
        }

        return new LoadedStaged(metadata, blobPath, sidecarPath);
    }

    /// <summary>清理指定用户暂存区内超过保留时间的文件，失败只记录日志不影响本次上传。</summary>
    /// <param name="stagingDirectory">当前用户的暂存目录。</param>
    private void SweepExpiredStaging(string stagingDirectory)
    {
        try
        {
            var directory = new DirectoryInfo(stagingDirectory);
            if (!directory.Exists)
            {
                return;
            }

            DateTime threshold = DateTime.UtcNow - StagedLifetime;
            foreach (FileInfo file in directory.EnumerateFiles())
            {
                if (file.LastWriteTimeUtc < threshold)
                {
                    file.Delete();
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "清理过期 AI 对话暂存附件失败，目录={StagingDirectory}", stagingDirectory);
        }
    }

    /// <summary>把相对存储路径解析为根目录内的完整路径，拒绝越界路径。</summary>
    /// <param name="storagePath">数据库中保存的相对路径。</param>
    /// <returns>根目录内的完整路径；路径越界时为空。</returns>
    private string? ResolvePath(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
        {
            return null;
        }

        string root = Path.GetFullPath(rootDirectory);
        string fullPath = Path.GetFullPath(Path.Combine(root, storagePath));
        return fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? fullPath
            : null;
    }

    /// <summary>按上限读取上传流，超过上限立即失败，避免把超大文件完整读入内存。</summary>
    /// <param name="content">上传文件的内容流。</param>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>完整文件内容。</returns>
    /// <exception cref="AiAttachmentSizeException">文件超过大小上限时抛出。</exception>
    private static async Task<byte[]> ReadWithLimitAsync(Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[81920];
        while (true)
        {
            int read = await content.ReadAsync(chunk.AsMemory(), cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > MaximumFileBytes)
            {
                throw new AiAttachmentSizeException($"附件不能超过 {MaximumFileBytes / 1024 / 1024} MB。");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    /// <summary>读取文本类附件正文并按字符上限截断，解码失败时返回空。</summary>
    /// <param name="fullPath">正式附件文件的完整路径。</param>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>提取出的正文；无法解码时为空。</returns>
    private async Task<string?> ReadExtractedTextAsync(string fullPath, CancellationToken cancellationToken)
    {
        try
        {
            string text = await File.ReadAllTextAsync(fullPath, Encoding.UTF8, cancellationToken);
            return text.Length > MaximumExtractedTextCharacters ? text[..MaximumExtractedTextCharacters] : text;
        }
        catch (Exception exception) when (exception is DecoderFallbackException or IOException)
        {
            logger.LogError(exception, "提取 AI 对话文本附件正文失败，路径={FullPath}", fullPath);
            return null;
        }
    }

    /// <summary>根据文件头和扩展名识别允许的附件类型，不信任客户端声明的内容类型。</summary>
    /// <param name="fileName">用户上传时的原始文件名，文本类型靠扩展名区分。</param>
    /// <param name="bytes">文件完整内容。</param>
    /// <returns>识别出的内容类型、规范扩展名和类别；不受支持时为空。</returns>
    private static (string ContentType, string Extension, string Kind)? DetectContentType(string fileName, byte[] bytes)
    {
        ReadOnlySpan<byte> header = bytes;
        if (header.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return ("image/png", ".png", "image");
        }

        if (header.StartsWith(new byte[] { 255, 216, 255 }))
        {
            return ("image/jpeg", ".jpg", "image");
        }

        if (header.StartsWith("GIF87a"u8) || header.StartsWith("GIF89a"u8))
        {
            return ("image/gif", ".gif", "image");
        }

        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return ("image/webp", ".webp", "image");
        }

        if (header.StartsWith("%PDF-"u8))
        {
            return ("application/pdf", ".pdf", "pdf");
        }

        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is ".txt" or ".md" or ".markdown")
        {
            try
            {
                _ = new UTF8Encoding(false, true).GetString(bytes);
                return (extension == ".txt" ? "text/plain" : "text/markdown", extension, "text");
            }
            catch (DecoderFallbackException)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>按正式附件的扩展名还原内容类型。</summary>
    /// <param name="extension">包含点号的小写扩展名。</param>
    /// <returns>对应的内容类型；未知扩展名按二进制流返回。</returns>
    private static string GetContentTypeByExtension(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            ".md" or ".markdown" => "text/markdown",
            ".txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }

    /// <summary>暂存附件在磁盘上的元数据，随内容文件一起保存在暂存区。</summary>
    /// <param name="Owner">暂存附件所属的用户名。</param>
    /// <param name="FileName">规范化后的展示文件名。</param>
    /// <param name="ContentType">服务端识别出的内容类型。</param>
    /// <param name="Extension">规范化扩展名，含点号。</param>
    /// <param name="Kind">附件类别：image、pdf 或 text。</param>
    /// <param name="Size">附件字节数。</param>
    /// <param name="CreatedUtc">暂存时间。</param>
    private sealed record StagedMetadata(
        string Owner,
        string FileName,
        string ContentType,
        string Extension,
        string Kind,
        long Size,
        DateTime CreatedUtc);

    /// <summary>已通过校验的暂存附件，包含元数据和两个磁盘文件的完整路径。</summary>
    /// <param name="Metadata">暂存元数据。</param>
    /// <param name="BlobPath">内容文件的完整路径。</param>
    /// <param name="SidecarPath">元数据文件的完整路径。</param>
    private sealed record LoadedStaged(StagedMetadata Metadata, string BlobPath, string SidecarPath);
}

/// <summary>表示已暂存、等待随消息认领的一个附件。</summary>
/// <param name="Id">暂存标识，前端随聊天请求回传。</param>
/// <param name="FileName">规范化后的展示文件名。</param>
/// <param name="ContentType">服务端识别出的内容类型。</param>
/// <param name="Size">附件字节数。</param>
/// <param name="IsImage">是否为图片附件。</param>
public sealed record AiStagedAttachment(string Id, string FileName, string ContentType, long Size, bool IsImage);

/// <summary>表示已转存为正式附件并可落库的一条附件记录。</summary>
/// <param name="FileName">规范化后的展示文件名。</param>
/// <param name="ContentType">服务端识别出的内容类型。</param>
/// <param name="Size">附件字节数。</param>
/// <param name="StoragePath">附件在存储根目录下的相对路径。</param>
/// <param name="IsImage">是否为图片附件。</param>
/// <param name="ExtractedText">文本类附件提取的正文；其他类型为空。</param>
public sealed record AiClaimedAttachment(
    string FileName,
    string ContentType,
    long Size,
    string StoragePath,
    bool IsImage,
    string? ExtractedText);

/// <summary>表示附件超过大小上限，继承参数异常以便接口层区分状态码。</summary>
/// <param name="message">可展示给用户的中文错误说明。</param>
public sealed class AiAttachmentSizeException(string message) : ArgumentException(message);
