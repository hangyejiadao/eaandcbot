namespace OpenOrders.Domain.Entities;

/// <summary>保存用户在行情分析页收藏的一个 MT5 交易品种，收藏列表按用户隔离。</summary>
public sealed class UserSymbolFavorite
{
    /// <summary>收藏记录的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>收藏所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>收藏的交易品种名称，与 MT5 中的品种名一致，最多 64 个字符。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>收藏创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }
}
