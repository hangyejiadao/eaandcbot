using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Domain.Repositories;

/// <summary>定义 HTTP 请求审计日志的只读仓储契约。</summary>
public interface IRequestLogRepository
{
    /// <summary>按路径、TraceId、方法和错误状态筛选一页请求日志。</summary>
    /// <param name="search">可选的请求路径筛选文本。</param>
    /// <param name="traceId">可选的精确请求跟踪标识。</param>
    /// <param name="method">可选的 HTTP 方法。</param>
    /// <param name="errorsOnly">是否仅返回状态码至少为 400 或包含异常的日志。</param>
    /// <param name="pageNumber">请求页码；仓储会规范到有效范围。</param>
    /// <param name="pageSize">请求页大小；仓储会限制在安全范围内。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>包含当前页日志和筛选总数的分页结果。</returns>
    Task<PagedResult<RequestLog>> GetPageAsync(
        string? search,
        string? traceId,
        string? method,
        bool errorsOnly,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);
}
