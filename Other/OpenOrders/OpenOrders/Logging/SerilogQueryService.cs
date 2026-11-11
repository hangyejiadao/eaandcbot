using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.Common;
using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Serilog.Events;

namespace OpenOrders.Logging;

/// <summary>
/// 通过 EF Core 查询应用日志，提供中国上海日期筛选、精确跟踪编号和一致分页。
/// </summary>
/// <param name="database">当前请求作用域内的应用日志数据库上下文。</param>
public sealed class SerilogQueryService(ApplicationLogDbContext database)
{
    /// <summary>
    /// 按上海日期、精确 TraceId、精确等级、文本和异常状态查询日志，时间倒序且同刻按编号倒序。
    /// </summary>
    /// <param name="startDate">上海起始日期，包含当日。</param>
    /// <param name="endDate">上海结束日期，包含当日。</param>
    /// <param name="traceId">可选的精确分布式跟踪标识。</param>
    /// <param name="level">精确等级；空白表示全部。</param>
    /// <param name="search">消息、异常、属性及跟踪标识中的字面文本。</param>
    /// <param name="exceptionsOnly">是否仅查看有异常的事件。</param>
    /// <param name="pageNumber">从 1 开始的页码，超界时自动归一。</param>
    /// <param name="pageSize">每页条数，限制在 1 至 100。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>同一数据库快照中的总数与当前页。</returns>
    /// <exception cref="ArgumentException">日期范围或等级无效。</exception>
    public async Task<PagedResult<SerilogEntry>> GetPageAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        string? traceId,
        string? level,
        string? search,
        bool exceptionsOnly,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (startDate > endDate)
        {
            throw new ArgumentException("开始日期不能晚于结束日期。");
        }

        if (!string.IsNullOrWhiteSpace(level)
            && (!Enum.TryParse(level, out LogEventLevel parsed) || !Enum.IsDefined(parsed) || parsed.ToString() != level))
        {
            throw new ArgumentException("日志等级无效。", nameof(level));
        }

        pageSize = Math.Clamp(pageSize, 1, 100);
        IQueryable<ApplicationLogEntry> query = database.Events.AsNoTracking();
        if (startDate.HasValue)
        {
            DateTime start = ChinaDateToUtc(startDate.Value);
            query = query.Where(item => item.TimestampUtc >= start);
        }

        if (endDate.HasValue)
        {
            DateTime endExclusive = ChinaDateToUtc(endDate.Value.AddDays(1));
            query = query.Where(item => item.TimestampUtc < endExclusive);
        }

        if (!string.IsNullOrWhiteSpace(traceId))
        {
            string trimmedTraceId = traceId.Trim();
            query = query.Where(item => item.TraceId == trimmedTraceId);
        }

        if (!string.IsNullOrWhiteSpace(level))
        {
            query = query.Where(item => item.Level == level);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string trimmedSearch = search.Trim();
            query = query.Where(item =>
                item.Message.Contains(trimmedSearch)
                || (item.Exception != null && item.Exception.Contains(trimmedSearch))
                || item.Properties.Contains(trimmedSearch)
                || (item.TraceId != null && item.TraceId.Contains(trimmedSearch)));
        }

        if (exceptionsOnly)
        {
            query = query.Where(item => item.Exception != null && item.Exception != string.Empty);
        }

        int total = await query.CountAsync(cancellationToken);
        int pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        pageNumber = Math.Clamp(pageNumber, 1, pages);
        List<SerilogEntry> items = await query
            .OrderByDescending(item => item.TimestampUtc)
            .ThenByDescending(item => item.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new SerilogEntry
            {
                Id = item.Id,
                TimestampUtc = item.TimestampUtc,
                Level = item.Level,
                MessageTemplate = item.MessageTemplate,
                Message = item.Message,
                Exception = item.Exception,
                Properties = item.Properties,
                TraceId = item.TraceId,
                SpanId = item.SpanId
            })
            .ToListAsync(cancellationToken);
        return new PagedResult<SerilogEntry>(items, pageNumber, pageSize, total);
    }

    /// <summary>
    /// 按编号读取单条日志的完整内容，供异常详情查看和 MCP 工具按需取用。
    /// </summary>
    /// <param name="id">日志数据库编号。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>找到时返回完整日志条目；不存在时返回 <see langword="null"/>。</returns>
    public async Task<SerilogEntry?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        SerilogEntry? entry = await database.Events
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new SerilogEntry
            {
                Id = item.Id,
                TimestampUtc = item.TimestampUtc,
                Level = item.Level,
                MessageTemplate = item.MessageTemplate,
                Message = item.Message,
                Exception = item.Exception,
                Properties = item.Properties,
                TraceId = item.TraceId,
                SpanId = item.SpanId
            })
            .FirstOrDefaultAsync(cancellationToken);
        return entry;
    }

    /// <summary>
    /// 将中国上海日期转换为该日当地午夜对应的 UTC 时间。
    /// </summary>
    /// <param name="date">需要转换的上海日期。</param>
    /// <returns>该日期上海午夜对应的 UTC 时间。</returns>
    private static DateTime ChinaDateToUtc(DateOnly date)
    {
        DateTime localMidnight = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return DateTime.SpecifyKind(localMidnight - ChinaTime.Offset, DateTimeKind.Utc);
    }
}
