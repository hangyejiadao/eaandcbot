using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供登录用户的独立图床上传入口。</summary>
/// <param name="imageUploader">GitHub 图床上传服务。</param>
/// <param name="logger">记录图片校验和图床请求异常链及完整堆栈的日志。</param>
[ApiController]
[Authorize]
[Route("api/images")]
public sealed class ImagesController(
    GitHubImageUploader imageUploader,
    ILogger<ImagesController>? logger = null) : ControllerBase
{
    /// <summary>单张图片允许的最大字节数，为 10 MB。</summary>
    private const int MaximumImageBytes = 10 * 1024 * 1024;

    /// <summary>接收图片文件，检查文件头并在无损压缩后上传到仓库，返回公开 URL。</summary>
    /// <param name="input">multipart/form-data 中名为 file 的图片。</param>
    /// <param name="cancellationToken">取消读取及上传的标记。</param>
    /// <returns>成功返回 URL，格式错误返回 400，过大返回 413，图床失败返回 502。</returns>
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumImageBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumImageBytes + 64 * 1024)]
    public async Task<IActionResult> Upload([FromForm] ImageUploadRequest input, CancellationToken cancellationToken)
    {
        IFormFile? file = input.File;
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "请选择图片文件。" });
        }

        if (file.Length > MaximumImageBytes)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { message = "图片不能超过 10 MB。" });
        }

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        byte[] bytes = buffer.ToArray();
        string? extension = GetImageExtension(bytes);
        if (extension == null)
        {
            return BadRequest(new { message = "仅支持 PNG、JPEG、GIF、WebP 图片。" });
        }

        string fileName = $"images/{DateTime.UtcNow:yyyyMMdd}/{Guid.NewGuid():N}{extension}";
        try
        {
            UploadedImageResult? uploaded = await imageUploader.UploadImageAsync(bytes, fileName, cancellationToken);
            if (uploaded == null)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new { message = "图床未配置或上传失败。" });
            }

            return Ok(new { url = uploaded.Url, fileName, size = uploaded.Size, originalSize = uploaded.OriginalSize });
        }
        catch (InvalidDataException exception)
        {
            logger?.LogError(exception, "图片内容损坏，文件名={FileName}", file.FileName);
            return BadRequest(new { message = "图片内容损坏，无法进行无损压缩，请重新选择图片。" });
        }
        catch (HttpRequestException exception) when (exception.StatusCode.HasValue)
        {
            logger?.LogError(exception, "GitHub 图床拒绝上传，文件名={FileName}，状态码={StatusCode}", file.FileName, exception.StatusCode);
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                message = $"GitHub 拒绝上传（HTTP {(int)exception.StatusCode.Value}），请检查仓库、分支及令牌的 Contents 写入权限。"
            });
        }
        catch (HttpRequestException exception)
        {
            logger?.LogError(exception, "GitHub 图床连接失败，文件名={FileName}", file.FileName);
            return StatusCode(StatusCodes.Status502BadGateway, new { message = "无法连接图床，请稍后重试。" });
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger?.LogError(exception, "GitHub 图床上传超时，文件名={FileName}", file.FileName);
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { message = "图床上传超时，请稍后重试。" });
        }
    }

    /// <summary>根据文件头识别允许的图片类型，不信任客户端扩展名和内容类型。</summary>
    /// <param name="bytes">上传文件的完整内容。</param>
    /// <returns>规范化扩展名；无法识别时为空。</returns>
    private static string? GetImageExtension(byte[] bytes)
    {
        ReadOnlySpan<byte> header = bytes;
        if (header.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return ".png";
        }

        if (header.StartsWith(new byte[] { 255, 216, 255 }))
        {
            return ".jpg";
        }

        if (header.StartsWith("GIF87a"u8) || header.StartsWith("GIF89a"u8))
        {
            return ".gif";
        }

        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return ".webp";
        }

        return null;
    }
}

/// <summary>图片上传表单，在 Swagger 中展示文件选择器。</summary>
public sealed class ImageUploadRequest
{
    /// <summary>获取或设置需要上传的单张图片。</summary>
    public IFormFile? File { get; set; }
}
