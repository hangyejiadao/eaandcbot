namespace OpenOrders.Domain.Entities;

/// <summary>保存网站与 SuperEa 的通信设置：全表只保留一行，NetMQ 地址存在时优先于配置文件中的 Url，保存后即时生效、无需重启网站。</summary>
public sealed class EaCommunicationSetting
{
    /// <summary>设置的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>EA 的 NetMQ 通信地址，形如 tcp://localhost:5556，最多 256 个字符。</summary>
    public string Url { get; set; } = "";

    /// <summary>当前通信方式：netmq 表示沿用 ZeroMQ 请求-应答通道；websocket 表示经 EA 主动连入站点的 WebSocket 长连接通信，最多 16 个字符。</summary>
    public string Transport { get; set; } = "netmq";

    /// <summary>WebSocket 通道的共享令牌：EA 连入 /ws/ea 时必须携带相同令牌；仅在 EA 与站点之间使用，最多 128 个字符。</summary>
    public string WsToken { get; set; } = "";

    /// <summary>最近一次保存设置的操作者用户名，最多 256 个字符。</summary>
    public string UpdatedBy { get; set; } = "";

    /// <summary>最近一次保存设置的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}
