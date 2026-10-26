using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Domain.Repositories;

namespace OpenOrders.Application.RequestLogs;

/// <summary>通过仓储读取请求审计日志，并隔离领域实体与接口模型。</summary>
/// <param name="repository">请求日志只读仓储。</param>
public sealed class RequestLogQueryService(IRequestLogRepository repository) : IRequestLogQueryService
{
    /// <summary>默认每页日志数。</summary>
    public const int DefaultPageSize = 50;

    /// <summary>单次查询允许返回的最大日志数。</summary>
    public const int MaximumPageSize = 100;

    /// <summary>按路径、TraceId、方法和错误状态读取一页请求日志。</summary>
    /// <param name="search">可选的请求路径筛选文本。</param>
    /// <param name="traceId">可选的精确请求跟踪标识。</param>
    /// <param name="method">可选的 HTTP 方法。</param>
    /// <param name="errorsOnly">是否仅返回错误请求。</param>
    /// <param name="pageNumber">从 1 开始的请求页码。</param>
    /// <param name="pageSize">请求页大小。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>映射为 DTO 的分页结果。</returns>
    public async Task<PagedResult<RequestLogDto>> GetPageAsync(
        string? search,
        string? traceId,
        string? method,
        bool errorsOnly,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        int normalizedPageSize = Math.Clamp(pageSize, 1, MaximumPageSize);
        PagedResult<RequestLog> page = await repository.GetPageAsync(
            search,
            traceId,
            method,
            errorsOnly,
            Math.Max(1, pageNumber),
            normalizedPageSize,
            cancellationToken);
        IReadOnlyList<RequestLogDto> items = page.Items.Select(Map).ToArray();
        return new PagedResult<RequestLogDto>(
            items,
            page.PageNumber,
            page.PageSize,
            page.TotalCount);
    }

    /// <summary>将请求日志实体映射为稳定的应用层 DTO。</summary>
    /// <param name="record">待映射的领域实体。</param>
    /// <returns>不包含持久化行为的日志视图。</returns>
    private static RequestLogDto Map(RequestLog record)
    {
        return new RequestLogDto
        {
            Id = record.Id,
            CreatedUtc = record.CreatedUtc,
            TraceId = record.TraceId,
            Method = record.Method,
            Path = record.Path,
            Parameters = record.Parameters,
            StatusCode = record.StatusCode,
            ElapsedMilliseconds = record.ElapsedMilliseconds,
            RemoteIp = record.RemoteIp,
            UserName = record.UserName,
            ExceptionType = record.ExceptionType,
            ExceptionMessage = record.ExceptionMessage,
            ExceptionStackTrace = record.ExceptionStackTrace,
            ExceptionJson = record.ExceptionJson
        };
    }
}
