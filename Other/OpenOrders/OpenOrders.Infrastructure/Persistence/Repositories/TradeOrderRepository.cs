using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Domain.Repositories;

namespace OpenOrders.Infrastructure.Persistence.Repositories;

/// <summary>使用 EF Core 实现按用户隔离的交易记录只读查询。</summary>
/// <param name="database">应用 SQLite 数据库上下文。</param>
public sealed class TradeOrderRepository(OpenOrdersDbContext database) : ITradeOrderRepository
{
    /// <summary>读取指定用户的一页交易记录。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="search">可选的品种或操作筛选文本。</param>
    /// <param name="pageNumber">从 1 开始的请求页码。</param>
    /// <param name="pageSize">请求页大小。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>包含当前页记录和筛选总数的分页结果。</returns>
    public async Task<PagedResult<TradeOrderRecord>> GetPageAsync(
        string userName,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        IQueryable<TradeOrderRecord> query = database.TradeOrderRecords
            .AsNoTracking()
            .Where(record => record.UserName == userName);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string normalizedSearch = search.Trim();
            query = query.Where(record =>
                record.Symbol.Contains(normalizedSearch)
                || record.Operation.Contains(normalizedSearch));
        }

        int totalCount = await query.CountAsync(cancellationToken);
        int normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)normalizedPageSize));
        int normalizedPageNumber = Math.Clamp(pageNumber, 1, totalPages);
        List<TradeOrderRecord> items = await query
            .OrderByDescending(record => record.CreatedUtc)
            .ThenByDescending(record => record.Id)
            .Skip((normalizedPageNumber - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<TradeOrderRecord>(
            items,
            normalizedPageNumber,
            normalizedPageSize,
            totalCount);
    }

    /// <summary>读取指定用户的一笔交易记录详情。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>属于该用户的交易记录；不存在时返回空。</returns>
    public Task<TradeOrderRecord?> GetByIdAsync(
        string userName,
        long id,
        CancellationToken cancellationToken)
    {
        return database.TradeOrderRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(
                record => record.Id == id && record.UserName == userName,
                cancellationToken);
    }
}
