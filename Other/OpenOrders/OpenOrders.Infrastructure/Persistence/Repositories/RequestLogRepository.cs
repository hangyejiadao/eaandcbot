using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Domain.Repositories;

namespace OpenOrders.Infrastructure.Persistence.Repositories;

/// <summary>使用 EF Core 实现 HTTP 请求审计日志的只读查询。</summary>
/// <param name="database">应用 SQLite 数据库上下文。</param>
public sealed class RequestLogRepository(OpenOrdersDbContext database) : IRequestLogRepository
{
    /// <summary>按路径、TraceId、方法和错误状态筛选一页请求日志。</summary>
    /// <param name="search">可选的请求路径筛选文本。</param>
    /// <param name="traceId">可选的精确请求跟踪标识。</param>
    /// <param name="method">可选的 HTTP 方法。</param>
    /// <param name="errorsOnly">是否仅返回错误请求。</param>
    /// <param name="pageNumber">从 1 开始的请求页码。</param>
    /// <param name="pageSize">请求页大小。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>包含当前页日志和筛选总数的分页结果。</returns>
    public async Task<PagedResult<RequestLog>> GetPageAsync(
        string? search,
        string? traceId,
        string? method,
        bool errorsOnly,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        IQueryable<RequestLog> query = database.RequestLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            string normalizedSearch = search.Trim();
            query = query.Where(log => log.Path.Contains(normalizedSearch));
        }

        if (!string.IsNullOrWhiteSpace(traceId))
        {
            string normalizedTraceId = traceId.Trim();
            query = query.Where(log => log.TraceId == normalizedTraceId);
        }

        if (!string.IsNullOrWhiteSpace(method))
        {
            string normalizedMethod = method.Trim().ToUpperInvariant();
            query = query.Where(log => log.Method == normalizedMethod);
        }

        if (errorsOnly)
        {
            query = query.Where(log => log.StatusCode >= 400 || log.ExceptionType != null);
        }

        int totalCount = await query.CountAsync(cancellationToken);
        int normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)normalizedPageSize));
        int normalizedPageNumber = Math.Clamp(pageNumber, 1, totalPages);
        List<RequestLog> items = await query
            .OrderByDescending(log => log.Id)
            .Skip((normalizedPageNumber - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<RequestLog>(
            items,
            normalizedPageNumber,
            normalizedPageSize,
            totalCount);
    }
}
