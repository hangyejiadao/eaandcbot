namespace StoVictory.Core.Signals;

/// <summary>
/// 入场确认决策：是否确认、拒绝理由、确认索引、计划入场索引与保护锚点价格。
/// </summary>
/// <param name="IsConfirmed">入场是否被确认。</param>
/// <param name="Reason">拒绝或确认状态标识。</param>
/// <param name="ConfirmationIndex">确认发生的 K 线索引。</param>
/// <param name="PlannedEntryIndex">计划执行入场的 K 线索引；数据不足时可能为 null。</param>
/// <param name="ProtectiveAnchor">用于计算硬止损的最终延伸保护锚点。</param>
public sealed record EntryDecision(bool IsConfirmed, string Reason, int? ConfirmationIndex, int? PlannedEntryIndex, double? ProtectiveAnchor)
{
    /// <summary>
    /// 构造被拒绝的入场决策。
    /// </summary>
    /// <param name="reason">拒绝原因标识。</param>
    /// <returns>未确认的入场决策。</returns>
    public static EntryDecision Rejected(string reason) => new(false, reason, null, null, null);
}
