using Microsoft.Extensions.Logging;

namespace OpenOrders.Application.Services;

/// <summary>保存 SuperEa 手动开单前上传的分析文档：与 WinForm 版把所选文件另存为时间戳命名的 .md 文件到 Tmp 目录的口径一致，网页版保存到应用数据目录的 SuperEaAnalysis 子目录下，按用户分文件夹留存备查；只保存文件，不解析内容。</summary>
/// <param name="rootDirectory">分析文档的保存根目录（应用数据目录下的 SuperEaAnalysis）。</param>
/// <param name="logger">记录保存失败及完整堆栈的诊断日志；只记用户与相对路径，不记文件内容。</param>
public sealed class SuperEaAnalysisFileService(
    string rootDirectory,
    ILogger<SuperEaAnalysisFileService> logger)
{
    /// <summary>单个分析文档允许的最大字节数（10 MB），与聊天附件的量级一致，避免异常大文件占满磁盘。</summary>
    public const long MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>把一份分析文档保存为当前用户目录下的时间戳文件（扩展名固定为 .md，与 WinForm 的另存口径一致）。</summary>
    /// <param name="owner">上传文档的已认证用户名；用于分目录与日志定位，目录名做文件名安全化处理。</param>
    /// <param name="content">文档内容流。</param>
    /// <param name="cancellationToken">取消保存的标记。</param>
    /// <returns>相对保存根目录的文件路径（用户目录/文件名）。</returns>
    /// <exception cref="IOException">写入失败时抛出，由调用方记录并反馈。</exception>
    public async Task<string> SaveAsync(
        string owner,
        Stream content,
        CancellationToken cancellationToken)
    {
        string safeOwner = SanitizeSegment(owner);
        string directory = Path.Combine(rootDirectory, safeOwner);
        Directory.CreateDirectory(directory);
        string fileName = DateTime.Now.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture)
            + "-" + Guid.NewGuid().ToString("N")[..8] + ".md";
        string fullPath = Path.Combine(directory, fileName);
        await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await content.CopyToAsync(stream, cancellationToken);
        }

        string relative = safeOwner + "/" + fileName;
        logger.LogInformation("SuperEa 手动开单分析文档已保存，用户={UserName}，文件={File}", owner, relative);
        return relative;
    }

    /// <summary>把用户名清理为可安全用作目录名的片段：仅保留字母、数字、点、横线与下划线，其余字符替换为下划线；结果为空时使用 anonymous。</summary>
    /// <param name="value">原始用户名。</param>
    /// <returns>可安全用作目录名的片段。</returns>
    private static string SanitizeSegment(string? value)
    {
        string text = (value ?? "").Trim();
        if (text.Length == 0)
        {
            return "anonymous";
        }

        char[] chars = text.ToCharArray();
        for (int index = 0; index < chars.Length; index++)
        {
            char current = chars[index];
            bool keep = char.IsLetterOrDigit(current) || current == '.' || current == '-' || current == '_';
            if (!keep)
            {
                chars[index] = '_';
            }
        }

        return new string(chars);
    }
}
