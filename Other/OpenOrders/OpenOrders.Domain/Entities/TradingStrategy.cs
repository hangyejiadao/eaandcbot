namespace OpenOrders.Domain.Entities;

/// <summary>保存用户自定义的一条交易策略：开仓时至少选择一条，可多选，所选策略会随订单记录保存供复盘。</summary>
public sealed class TradingStrategy
{
    /// <summary>策略的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>策略所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>策略名称，同一用户名下不可重复，最多 100 个字符。</summary>
    public string Name { get; set; } = "";

    /// <summary>策略说明，描述入场条件、适用品种与风险要点，最多 1000 个字符。</summary>
    public string Description { get; set; } = "";

    /// <summary>是否启用；停用后不再出现在开仓页的可选列表中，也不能再被新订单选用。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>策略创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>策略最近修改的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}
