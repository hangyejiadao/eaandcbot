namespace OpenOrders.Application.ScheduledTasks;

/// <summary>表示定时任务列表所需的安全摘要。</summary>
public sealed record ScheduledTaskSummaryDto
{
    /// <summary>获取或初始化任务唯一标识。</summary>
    public Guid Id { get; init; }

    /// <summary>获取或初始化任务名称。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>获取或初始化任务类型。</summary>
    public string Kind { get; init; } = "ai";

    /// <summary>获取或初始化结果投递方式。</summary>
    public string Delivery { get; init; } = "conversation";

    /// <summary>获取或初始化循环 Cron 表达式。</summary>
    public string? Schedule { get; init; }

    /// <summary>获取或初始化任务时区。</summary>
    public string TimeZoneId { get; init; } = "Asia/Shanghai";

    /// <summary>获取或初始化下一次执行时间，单位为 UTC。</summary>
    public DateTime? NextRunUtc { get; init; }

    /// <summary>获取或初始化最近执行时间，单位为 UTC。</summary>
    public DateTime? LastRunUtc { get; init; }

    /// <summary>获取或初始化任务是否仍允许执行。</summary>
    public bool Enabled { get; init; }

    /// <summary>获取或初始化任务状态。</summary>
    public string Status { get; init; } = "scheduled";

    /// <summary>获取或初始化来源 AI 会话编号。</summary>
    public int ConversationId { get; init; }

    /// <summary>获取或初始化最近错误说明。</summary>
    public string? LastError { get; init; }
}

/// <summary>表示定时任务列表的一页结果。</summary>
public sealed record ScheduledTaskPageDto
{
    /// <summary>获取或初始化任务摘要集合。</summary>
    public IReadOnlyList<ScheduledTaskSummaryDto> Tasks { get; init; } = [];

    /// <summary>获取或初始化当前页码。</summary>
    public int PageNumber { get; init; }

    /// <summary>获取或初始化每页任务数。</summary>
    public int PageSize { get; init; }

    /// <summary>获取或初始化筛选后的任务总数。</summary>
    public int TotalCount { get; init; }

    /// <summary>获取或初始化总页数。</summary>
    public int TotalPages { get; init; }

    /// <summary>获取或初始化查询快照时间。</summary>
    public DateTimeOffset SnapshotUtc { get; init; }
}

/// <summary>表示一次任务操作的安全反馈。</summary>
/// <param name="Success">操作是否成功。</param>
/// <param name="Message">可展示给用户的中文说明。</param>
public sealed record ScheduledTaskOperationDto(bool Success, string Message);
