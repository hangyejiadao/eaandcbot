namespace OpenOrders.Domain.Entities;

/// <summary>用户设置的一条价格提醒：被监控品种的现价达到目标价位时触发一次，经微信推送通知后自动失效。</summary>
public sealed class PriceAlert
{
    /// <summary>提醒记录的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>提醒所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>被监控的交易品种名称，与 MT5 中的品种名一致，最多 64 个字符。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>触发方向：Above 表示现价大于等于目标价时触发，Below 表示现价小于等于目标价时触发。</summary>
    public string Condition { get; set; } = "Above";

    /// <summary>目标价格，使用品种自身的报价单位。</summary>
    public decimal TargetPrice { get; set; }

    /// <summary>用户备注，可为空，最多 128 个字符。</summary>
    public string Note { get; set; } = "";

    /// <summary>是否仍在监控中；触发后置为 false，不再重复通知。</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>提醒创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>实际触发的 UTC 时间；未触发时为空。</summary>
    public DateTime? TriggeredUtc { get; set; }

    /// <summary>触发时读取到的实际价格；未触发时为空。</summary>
    public decimal? TriggeredPrice { get; set; }
}
