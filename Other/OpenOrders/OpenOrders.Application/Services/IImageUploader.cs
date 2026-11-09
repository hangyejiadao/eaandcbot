namespace OpenOrders.Application.Services;

/// <summary>图床上传服务的统一抽象：把图片无损压缩后保存到配置的图片仓库，并返回公开地址；具体提供方由配置决定。</summary>
public interface IImageUploader
{
    /// <summary>获取是否已配置图床令牌和仓库，用于避免未配置时反复读取本地图片。</summary>
    bool IsConfigured { get; }

    /// <summary>读取本地图片并上传；文件不存在或图床未配置时返回空。</summary>
    /// <param name="localPath">本地图片路径。</param>
    /// <param name="fileName">仓库中的相对文件路径。</param>
    /// <param name="cancellationToken">取消文件读取及网络请求的标记。</param>
    /// <returns>公开图片地址；无法上传时为空。</returns>
    Task<string?> UploadAsync(string localPath, string fileName, CancellationToken cancellationToken = default);

    /// <summary>在内存中无损压缩并验证图片，再上传压缩结果，不保存临时文件。</summary>
    /// <param name="bytes">待上传的完整图片内容。</param>
    /// <param name="fileName">仓库中的相对文件路径。</param>
    /// <param name="cancellationToken">取消网络请求的标记。</param>
    /// <returns>公开图片地址；配置缺失时为空。</returns>
    /// <exception cref="HttpRequestException">图床拒绝上传，异常包含 HTTP 状态码。</exception>
    /// <exception cref="InvalidDataException">图片损坏或类型不受支持，拒绝上传。</exception>
    Task<string?> UploadBytesAsync(byte[] bytes, string fileName, CancellationToken cancellationToken = default);

    /// <summary>无损压缩并上传图片，返回公开地址和实际压缩前后字节数。</summary>
    /// <param name="bytes">原始图片内容。</param>
    /// <param name="fileName">图床仓库中的相对路径。</param>
    /// <param name="cancellationToken">取消压缩前检查和网络上传的标记。</param>
    /// <returns>上传结果；图床未配置时为空。</returns>
    /// <exception cref="InvalidDataException">图片内容损坏或格式不受支持。</exception>
    /// <exception cref="HttpRequestException">图床拒绝上传或网络连接失败。</exception>
    Task<UploadedImageResult?> UploadImageAsync(byte[] bytes, string fileName, CancellationToken cancellationToken = default);
}
