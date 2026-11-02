namespace OpenOrders.Domain.Entities;

/// <summary>保存网站与 SuperEa 的 WebSocket 通信设置：全表只保留一行，保存后即时生效、无需重启网站。</summary>
public sealed class EaCommunicationSetting
{
    /// <summary>设置的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>WebSocket 通道的共享令牌：EA 连入 /ws/ea 时必须携带相同令牌；仅在 EA 与站点之间使用，最多 128 个字符。</summary>
    public string WsToken { get; set; } = "";

    /// <summary>网站要连接的 EA 主机（IP 地址或主机名）：为空时使用默认回环地址 127.0.0.1（EA 与站点同机部署）；最多 255 个字符。</summary>
    public string WsHost { get; set; } = "";

    /// <summary>网站要连接的 EA WebSocket 监听端口：为 0 时使用默认端口 5556。</summary>
    public int WsPort { get; set; }

    /// <summary>最近一次保存设置的操作者用户名，最多 256 个字符。</summary>
    public string UpdatedBy { get; set; } = "";

    /// <summary>最近一次保存设置的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}
