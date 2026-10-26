namespace OpenOrders.Domain.Entities;

/// <summary>保存当前用户从 AI 对话创建的持久化任务、执行参数和最近结果；凭证始终从原配置读取。</summary>
public sealed class AiScheduledTask
{
    /// <summary>业务任务及对应 TickerQ 时间任务或循环任务的唯一编号。</summary>
    public Guid Id { get; set; }

    /// <summary>任务所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>执行结果投递位置：conversation 写回网站会话，weixin 回复绑定的微信私聊。</summary>
    public string Delivery { get; set; } = "conversation";

    /// <summary>微信投递使用的机器人标识；仅 Delivery 为 weixin 时有值。</summary>
    public string? WeixinBotId { get; set; }

    /// <summary>微信投递使用的私聊对象标识；仅 Delivery 为 weixin 时有值。</summary>
    public string? WeixinPeerId { get; set; }

    /// <summary>用于对话和任务列表展示的名称，最多 100 个字符。</summary>
    public string Name { get; set; } = "";

    /// <summary>执行类型：ai 为模型指令，mcp 为直接调用指定工具，message 为把自定义文本投递到微信私聊。</summary>
    public string Kind { get; set; } = "ai";

    /// <summary>接收执行结果的原始对话编号。</summary>
    public int ConversationId { get; set; }

    /// <summary>创建时选定的模型配置编号，仅执行 AI 指令时使用。</summary>
    public int ProviderId { get; set; }

    /// <summary>创建时选定的可选 Skill 配置编号。</summary>
    public int? SkillId { get; set; }

    /// <summary>到点交给模型执行的指令；Kind 为 message 时保存要原样发送到微信的自定义文本。最多 16000 个字符。</summary>
    public string Prompt { get; set; } = "";

    /// <summary>直接调用工具时所属的 MCP 配置编号。</summary>
    public int? McpConfigurationId { get; set; }

    /// <summary>直接调用的真实 MCP 工具名称，不使用临时模型别名。</summary>
    public string McpTool { get; set; } = "";

    /// <summary>直接调用工具使用的 JSON 对象参数，最多 16000 个字符，不保存服务凭证。</summary>
    public string McpArguments { get; set; } = "{}";

    /// <summary>五段 Cron 循环表达式；null 表示单次任务。</summary>
    public string? Schedule { get; set; }

    /// <summary>循环表达式使用的 IANA 或系统时区编号，默认 Asia/Shanghai。</summary>
    public string TimeZoneId { get; set; } = "Asia/Shanghai";

    /// <summary>预计下一次执行的 UTC 时间；已完成或取消时为 null。</summary>
    public DateTime? NextRunUtc { get; set; }

    /// <summary>是否允许执行；取消后即使已有调度排队也不再开始新执行。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>业务状态：scheduled、running、completed、failed 或 cancelled。</summary>
    public string Status { get; set; } = "scheduled";

    /// <summary>创建请求与规范化参数的摘要，防止同一轮对话重复创建相同任务。</summary>
    public string DeduplicationKey { get; set; } = "";

    /// <summary>任务创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>最近开始执行的 UTC 时间。</summary>
    public DateTime? LastRunUtc { get; set; }

    /// <summary>最近完成执行的 UTC 时间。</summary>
    public DateTime? LastFinishedUtc { get; set; }

    /// <summary>最近被认领的 TickerQ 执行编号，防止同一执行重复产生副作用。</summary>
    public Guid? LastExecutionId { get; set; }

    /// <summary>最近执行返回的完整文本；单次持久化限制为 64000 个字符。</summary>
    public string? LastResult { get; set; }

    /// <summary>最近执行失败的说明，不包含凭证、原始请求或异常堆栈。</summary>
    public string? LastError { get; set; }
}

/// <summary>传给 TickerQ 的最小请求，只包含业务任务编号。</summary>
/// <param name="TaskId">待执行的业务任务编号。</param>
public sealed record AiScheduledTaskRequest(Guid TaskId);
