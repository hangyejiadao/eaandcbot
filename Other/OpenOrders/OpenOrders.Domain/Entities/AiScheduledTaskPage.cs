namespace OpenOrders.Domain.Entities;

/// <summary>保存一次按创建时间快照读取的本人任务分页，后续页沿用相同快照以排除新建任务。</summary>
/// <param name="Tasks">当前页的任务摘要，不包含完整指令、工具参数或执行结果。</param>
/// <param name="PageNumber">从一开始、已限制在有效范围内的当前页码。</param>
/// <param name="PageSize">每页任务数量，范围为一到一百。</param>
/// <param name="TotalCount">快照时间内属于当前用户的任务总数。</param>
/// <param name="SnapshotUtc">后续翻页必须沿用的 UTC 查询时间。</param>
public sealed record AiScheduledTaskPage(
    IReadOnlyList<AiScheduledTask> Tasks,
    int PageNumber,
    int PageSize,
    int TotalCount,
    DateTimeOffset SnapshotUtc)
{
    /// <summary>总页数；没有任务时仍返回一页，便于统一处理页码。</summary>
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    /// <summary>当前页前是否仍有任务页。</summary>
    public bool HasPrevious => PageNumber > 1;

    /// <summary>当前页后是否仍有任务页。</summary>
    public bool HasNext => PageNumber < TotalPages;
}
