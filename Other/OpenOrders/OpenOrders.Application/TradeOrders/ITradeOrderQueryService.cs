using OpenOrders.Domain.Common;

namespace OpenOrders.Application.TradeOrders;

/// <summary>定义交易记录的应用层只读用例。</summary>
public interface ITradeOrderQueryService
{
    /// <summary>读取指定用户的一页交易记录。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="search">可选的品种或操作筛选文本。</param>
    /// <param name="pageNumber">从 1 开始的请求页码。</param>
    /// <param name="pageSize">请求页大小。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>映射为应用层 DTO 的分页结果。</returns>
    Task<PagedResult<TradeOrderRecordDto>> GetPageAsync(
        string userName,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>读取指定用户的一笔交易记录详情。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>交易记录 DTO；不存在或不属于该用户时返回空。</returns>
    Task<TradeOrderRecordDto?> GetAsync(
        string userName,
        long id,
        CancellationToken cancellationToken);
}
