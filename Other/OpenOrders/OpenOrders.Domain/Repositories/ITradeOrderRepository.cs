using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Domain.Repositories;

/// <summary>定义交易提交记录按用户隔离的只读仓储契约。</summary>
public interface ITradeOrderRepository
{
    /// <summary>读取指定用户的一页交易记录。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="search">可选的品种或操作筛选文本。</param>
    /// <param name="pageNumber">请求页码；仓储会规范到有效范围。</param>
    /// <param name="pageSize">请求页大小；仓储会限制在安全范围内。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>包含当前页记录和筛选总数的分页结果。</returns>
    Task<PagedResult<TradeOrderRecord>> GetPageAsync(
        string userName,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>读取指定用户的一笔交易记录详情。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>属于该用户的交易记录；不存在时返回空。</returns>
    Task<TradeOrderRecord?> GetByIdAsync(
        string userName,
        long id,
        CancellationToken cancellationToken);
}
