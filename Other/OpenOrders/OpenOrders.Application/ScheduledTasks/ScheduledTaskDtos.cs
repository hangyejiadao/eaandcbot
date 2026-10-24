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

/// <summary>表示应用内置、所有用户都可见的后台定时任务摘要。</summary>
public sealed record SystemScheduledTaskDto
{
    /// <summary>获取或初始化系统任务的稳定标识。</summary>
    public Guid Id { get; init; }

    /// <summary>获取或初始化系统任务名称。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>获取或初始化系统任务用途说明。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>获取或初始化五段 Cron 执行计划。</summary>
    public string Schedule { get; init; } = string.Empty;

    /// <summary>获取或初始化任务时区。</summary>
    public string TimeZoneId { get; init; } = "Asia/Shanghai";

    /// <summary>获取或初始化下一次执行时间，单位为 UTC。</summary>
    public DateTime? NextRunUtc { get; init; }

    /// <summary>获取或初始化最近一次计划执行时间，单位为 UTC。</summary>
    public DateTime? LastRunUtc { get; init; }

    /// <summary>获取或初始化任务是否已启用。</summary>
    public bool Enabled { get; init; }

    /// <summary>获取或初始化任务状态。</summary>
    public string Status { get; init; } = "scheduled";

    /// <summary>获取或初始化最近一次执行错误。</summary>
    public string? LastError { get; init; }

    /// <summary>获取或初始化当前应用日志条数。</summary>
    public int CurrentApplicationLogCount { get; init; }

    /// <summary>获取或初始化当前请求日志条数。</summary>
    public int CurrentRequestLogCount { get; init; }

    /// <summary>获取或初始化每类日志保留的最新条数上限。</summary>
    public int KeepLatest { get; init; }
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

    /// <summary>获取或初始化应用内置的后台任务摘要。</summary>
    public IReadOnlyList<SystemScheduledTaskDto> SystemTasks { get; init; } = [];
}

/// <summary>表示一次任务操作的安全反馈。</summary>
/// <param name="Success">操作是否成功。</param>
/// <param name="Message">可展示给用户的中文说明。</param>
public sealed record ScheduledTaskOperationDto(bool Success, string Message);

/// <summary>表示配置界面提交的定时微信消息任务参数。</summary>
public sealed record ScheduledMessageTaskInputDto
{
    /// <summary>获取或初始化任务名称。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>获取或初始化到点原样发送到微信的自定义文本。</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>获取或初始化五段 Cron 表达式，按北京时间执行。</summary>
    public string Cron { get; init; } = string.Empty;

    /// <summary>获取或初始化保存后是否启用。</summary>
    public bool Enabled { get; init; } = true;
}

/// <summary>表示配置界面编辑定时微信消息任务所需的完整信息。</summary>
public sealed record ScheduledMessageTaskDetailDto
{
    /// <summary>获取或初始化任务唯一标识。</summary>
    public Guid Id { get; init; }

    /// <summary>获取或初始化任务名称。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>获取或初始化消息文本。</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>获取或初始化五段 Cron 表达式。</summary>
    public string? Cron { get; init; }

    /// <summary>获取或初始化任务是否仍允许执行。</summary>
    public bool Enabled { get; init; }

    /// <summary>获取或初始化任务状态。</summary>
    public string Status { get; init; } = "scheduled";

    /// <summary>获取或初始化下一次执行时间，单位为 UTC。</summary>
    public DateTime? NextRunUtc { get; init; }

    /// <summary>获取或初始化最近执行时间，单位为 UTC。</summary>
    public DateTime? LastRunUtc { get; init; }

    /// <summary>获取或初始化最近错误说明。</summary>
    public string? LastError { get; init; }
}

/// <summary>表示一次定时微信消息任务操作的安全反馈。</summary>
/// <param name="Success">操作是否成功。</param>
/// <param name="Message">可展示给用户的中文说明。</param>
/// <param name="TaskId">受影响的任务编号；失败时可能为空。</param>
public sealed record ScheduledMessageTaskOperationDto(bool Success, string Message, Guid? TaskId);
