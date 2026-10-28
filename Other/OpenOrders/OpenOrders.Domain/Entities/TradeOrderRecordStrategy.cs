namespace OpenOrders.Domain.Entities;

/// <summary>保存一笔交易记录与所选策略的一条关联：策略名称按下单时刻快照，策略后续改名或删除不影响历史记录展示。</summary>
public sealed class TradeOrderRecordStrategy
{
    /// <summary>关联的唯一编号。</summary>
    public long Id { get; set; }

    /// <summary>所属交易记录的编号。</summary>
    public long TradeOrderRecordId { get; set; }

    /// <summary>所属交易记录；保存新记录时通过该导航写入外键。</summary>
    public TradeOrderRecord? TradeOrderRecord { get; set; }

    /// <summary>下单时所选策略的编号；仅作溯源，策略删除后该编号可能已不存在。</summary>
    public int StrategyId { get; set; }

    /// <summary>下单时刻的策略名称快照，最多 100 个字符。</summary>
    public string StrategyName { get; set; } = "";
}
