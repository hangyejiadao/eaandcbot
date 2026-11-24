namespace OpenOrders.Domain.Entities;

/// <summary>保存日志 MCP（/mcp/logs）的访问设置：全表只保留一行，保存后即时生效、无需重启网站。</summary>
public sealed class LogMcpSetting
{
    /// <summary>设置的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>是否允许携带令牌的远程访问；关闭时仅本机回环地址可访问日志 MCP。</summary>
    public bool Enabled { get; set; }

    /// <summary>远程访问的 Bearer 令牌：MCP 客户端在 Authorization 头中携带；为空时不接受远程访问，最多 128 个字符。</summary>
    public string AccessToken { get; set; } = "";

    /// <summary>最近一次保存设置的操作者用户名，最多 256 个字符。</summary>
    public string UpdatedBy { get; set; } = "";

    /// <summary>最近一次保存设置的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}
