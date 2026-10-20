namespace OpenOrders.Domain.Common;

/// <summary>表示经过分页和总数校验的只读查询结果。</summary>
/// <typeparam name="T">分页项的类型。</typeparam>
public sealed class PagedResult<T>
{
    /// <summary>创建分页结果，并规范页码、页大小和总数。</summary>
    /// <param name="items">当前页的项目集合。</param>
    /// <param name="pageNumber">从 1 开始的有效页码。</param>
    /// <param name="pageSize">每页允许返回的最大项目数。</param>
    /// <param name="totalCount">符合筛选条件的项目总数。</param>
    public PagedResult(IReadOnlyList<T> items, int pageNumber, int pageSize, int totalCount)
    {
        Items = items;
        TotalCount = Math.Max(0, totalCount);
        PageSize = Math.Max(1, pageSize);
        PageNumber = Math.Clamp(pageNumber, 1, TotalPages);
    }

    /// <summary>获取当前页的项目集合。</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>获取从 1 开始的有效页码。</summary>
    public int PageNumber { get; }

    /// <summary>获取每页允许返回的最大项目数。</summary>
    public int PageSize { get; }

    /// <summary>获取符合筛选条件的项目总数。</summary>
    public int TotalCount { get; }

    /// <summary>获取总页数；空结果也返回一页。</summary>
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}
