namespace OpenOrders.Domain.Entities;

/// <summary>保存网站与 SuperEa 通信的 NetMQ 地址覆盖值：全表只保留一行，存在时优先于配置文件中的 Url，保存后即时生效、无需重启网站。</summary>
public sealed class EaCommunicationSetting
{
    /// <summary>设置的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>EA 的 NetMQ 通信地址，形如 tcp://localhost:5556，最多 256 个字符。</summary>
    public string Url { get; set; } = "";

    /// <summary>最近一次保存设置的操作者用户名，最多 256 个字符。</summary>
    public string UpdatedBy { get; set; } = "";

    /// <summary>最近一次保存设置的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}
