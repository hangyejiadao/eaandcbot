namespace OpenOrders.Domain.Entities;

/// <summary>保存每次 HTTP 请求的参数、处理结果和异常诊断信息。</summary>
public sealed class RequestLog
{
    /// <summary>日志主键。</summary>
    public long Id { get; set; }
    /// <summary>请求开始时间，单位为 UTC。</summary>
    public DateTime CreatedUtc { get; set; }
    /// <summary>用于关联服务端诊断的请求标识。</summary>
    public string TraceId { get; set; } = "";
    /// <summary>HTTP 请求方式。</summary>
    public string Method { get; set; } = "";
    /// <summary>不包含查询字符串的请求路径。</summary>
    public string Path { get; set; } = "";
    /// <summary>脱敏后的查询参数和正文参数。</summary>
    public string Parameters { get; set; } = "";
    /// <summary>请求结束时的 HTTP 状态码。</summary>
    public int StatusCode { get; set; }
    /// <summary>请求处理耗时，单位为毫秒。</summary>
    public long ElapsedMilliseconds { get; set; }
    /// <summary>直接连接服务器的客户端 IP。</summary>
    public string? RemoteIp { get; set; }
    /// <summary>经过认证的用户名，匿名请求为空。</summary>
    public string? UserName { get; set; }
    /// <summary>未处理异常的类型或页面已处理错误的类别，无失败详情时为空。</summary>
    public string? ExceptionType { get; set; }
    /// <summary>脱敏后的异常链信息或页面主动报告的安全错误说明。</summary>
    public string? ExceptionMessage { get; set; }
    /// <summary>异常调用堆栈，没有异常时为空。</summary>
    public string? ExceptionStackTrace { get; set; }
    /// <summary>包含异常链、堆栈和异常数据的脱敏 JSON；页面已处理错误时为空。</summary>
    public string? ExceptionJson { get; set; }
}
