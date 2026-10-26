using OpenOrders.Domain.Common;

namespace OpenOrders.Application.RequestLogs;

/// <summary>定义请求审计日志的应用层只读用例。</summary>
public interface IRequestLogQueryService
{
    /// <summary>按路径、TraceId、方法和错误状态读取一页请求日志。</summary>
    /// <param name="search">可选的请求路径筛选文本。</param>
    /// <param name="traceId">可选的精确请求跟踪标识。</param>
    /// <param name="method">可选的 HTTP 方法。</param>
    /// <param name="errorsOnly">是否仅返回错误请求。</param>
    /// <param name="pageNumber">从 1 开始的请求页码。</param>
    /// <param name="pageSize">请求页大小。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>映射为应用层 DTO 的分页结果。</returns>
    Task<PagedResult<RequestLogDto>> GetPageAsync(
        string? search,
        string? traceId,
        string? method,
        bool errorsOnly,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);
}
