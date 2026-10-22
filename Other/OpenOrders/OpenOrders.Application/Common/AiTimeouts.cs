namespace OpenOrders.Application.Common;

/// <summary>统一 AI 对话相关请求的超时上限，避免长任务被默认一百秒超时中断。</summary>
public static class AiTimeouts
{
    /// <summary>单轮对话及本轮 MCP 工具调用的最长处理时间。</summary>
    public static readonly TimeSpan Chat = TimeSpan.FromMinutes(10);

    /// <summary>Web 前端转发到 OpenOrders API 的请求超时，需大于对话处理上限以保留完整错误响应。</summary>
    public static readonly TimeSpan Proxy = TimeSpan.FromMinutes(11);

    /// <summary>模型和 MCP 客户端单次 HTTP 请求的最长等待时间。</summary>
    public static readonly TimeSpan Client = TimeSpan.FromMinutes(10);
}
