namespace OpenOrders.Domain.Entities;

/// <summary>
/// 保存一条结构化 Serilog 事件，查询、展示和清理均通过 EF Core 完成，不绑定具体数据库提供程序。
/// </summary>
public sealed class ApplicationLogEntry
{
    /// <summary>
    /// 获取或设置日志事件的数据库自增编号。
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// 获取或设置日志事件发生时间，统一保存为 UTC。
    /// </summary>
    public DateTime TimestampUtc { get; set; }

    /// <summary>
    /// 获取或设置 Serilog 日志等级名称。
    /// </summary>
    public string Level { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置未渲染的消息模板。
    /// </summary>
    public string MessageTemplate { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置已完成占位符替换的日志消息。
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置异常链的 JSON 文本；没有异常时为空。
    /// </summary>
    public string? Exception { get; set; }

    /// <summary>
    /// 获取或设置结构化属性 JSON。
    /// </summary>
    public string Properties { get; set; } = "{}";

    /// <summary>
    /// 获取或设置分布式跟踪标识。
    /// </summary>
    public string? TraceId { get; set; }

    /// <summary>
    /// 获取或设置分布式跟踪片段标识。
    /// </summary>
    public string? SpanId { get; set; }
}
