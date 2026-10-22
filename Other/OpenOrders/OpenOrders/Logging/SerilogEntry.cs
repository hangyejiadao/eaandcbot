namespace OpenOrders.Logging;

/// <summary>保留日志原始消息、结构化属性、异常和跟踪上下文的只读查询项。</summary>
public sealed class SerilogEntry
{
    /// <summary>日志数据库的唯一编号。</summary>
    public long Id { get; init; }
    /// <summary>保留原始时区偏移的事件发生时间。</summary>
    public DateTimeOffset Timestamp { get; init; }
    /// <summary>Serilog 原始等级名称。</summary>
    public string Level { get; init; } = string.Empty;
    /// <summary>未渲染的结构化消息模板。</summary>
    public string MessageTemplate { get; init; } = string.Empty;
    /// <summary>渲染后的完整消息。</summary>
    public string Message { get; init; } = string.Empty;
    /// <summary>包含类型、消息、堆栈、异常数据和内部异常链的 JSON；无异常时为空。</summary>
    public string? Exception { get; init; }
    /// <summary>结构化属性 JSON。</summary>
    public string Properties { get; init; } = "{}";
    /// <summary>分布式跟踪标识。</summary>
    public string? TraceId { get; init; }
    /// <summary>分布式跟踪片段标识。</summary>
    public string? SpanId { get; init; }
}
