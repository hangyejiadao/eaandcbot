using StoVictory.Core.Patterns;

namespace StoVictory.Core.Signals;

/// <summary>
/// 形态状态机的不可变快照：当前状态、理由、趋势、进入索引、最终延伸锚点、信号 ID 与冷却余量。
/// </summary>
/// <param name="State">当前状态。</param>
/// <param name="Reason">状态转移或保持的理由标识。</param>
/// <param name="Trend">形态绑定的趋势判定；未合格或已复位时为 null。</param>
/// <param name="StateEnteredIndex">进入当前状态的 K 线索引。</param>
/// <param name="FinalExtensionIndex">最终延伸发生的 K 线索引。</param>
/// <param name="ProtectiveAnchor">用于硬止损的保护锚点价格。</param>
/// <param name="SignalId">形态的稳定信号标识。</param>
/// <param name="CooldownBarsRemaining">冷却剩余 K 线数。</param>
public sealed record SetupSnapshot(
    SetupState State,
    string Reason,
    TrendQualification? Trend,
    int StateEnteredIndex,
    int? FinalExtensionIndex,
    double? ProtectiveAnchor,
    string? SignalId,
    int CooldownBarsRemaining);
