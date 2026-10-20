namespace OpenOrders.Infrastructure.Services;

/// <summary>将页面已处理的失败原因交给请求日志，不保存原始上游正文、凭证或配对信息。</summary>
/// <param name="Type">可诊断的错误类别或异常类型，不表示仍有未处理异常。</param>
/// <param name="Message">由业务代码生成的安全中文说明，不能直接传入上游响应正文。</param>
public sealed record HandledRequestError(string Type, string Message);
