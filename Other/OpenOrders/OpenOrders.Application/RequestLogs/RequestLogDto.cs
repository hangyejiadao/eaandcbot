namespace OpenOrders.Application.RequestLogs;

/// <summary>表示返回给前端或 API 调用方的 HTTP 请求审计日志视图。</summary>
public sealed record RequestLogDto
{
    /// <summary>获取或初始化日志主键。</summary>
    public long Id { get; init; }

    /// <summary>获取或初始化请求开始时间，单位为 UTC。</summary>
    public DateTime CreatedUtc { get; init; }

    /// <summary>获取或初始化用于关联诊断的请求标识。</summary>
    public string TraceId { get; init; } = string.Empty;

    /// <summary>获取或初始化 HTTP 请求方法。</summary>
    public string Method { get; init; } = string.Empty;

    /// <summary>获取或初始化不含查询字符串的请求路径。</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>获取或初始化脱敏后的请求参数。</summary>
    public string Parameters { get; init; } = string.Empty;

    /// <summary>获取或初始化 HTTP 状态码。</summary>
    public int StatusCode { get; init; }

    /// <summary>获取或初始化请求处理耗时，单位为毫秒。</summary>
    public long ElapsedMilliseconds { get; init; }

    /// <summary>获取或初始化直接连接服务器的客户端 IP。</summary>
    public string? RemoteIp { get; init; }

    /// <summary>获取或初始化已认证用户名。</summary>
    public string? UserName { get; init; }

    /// <summary>获取或初始化异常类型或已处理错误类别。</summary>
    public string? ExceptionType { get; init; }

    /// <summary>获取或初始化脱敏后的错误说明。</summary>
    public string? ExceptionMessage { get; init; }

    /// <summary>获取或初始化异常调用堆栈。</summary>
    public string? ExceptionStackTrace { get; init; }

    /// <summary>获取或初始化包含异常链、堆栈和异常数据的脱敏 JSON。</summary>
    public string? ExceptionJson { get; init; }
}
