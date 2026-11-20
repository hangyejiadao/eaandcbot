namespace StoVictory.Core.Signals;

/// <summary>
/// 退出原因：无、均线穿越、时间超限或两者同时成立。
/// </summary>
public enum ExitReason
{
    /// <summary>无需退出。</summary>
    None,
    /// <summary>均线收盘穿越触发。</summary>
    EmaCross,
    /// <summary>最大持仓时间触发。</summary>
    Time,
    /// <summary>均线穿越与时间退出同时成立。</summary>
    EmaAndTime
}

/// <summary>
/// 退出规则决策：是否应退出、退出原因、信号索引与计划退出索引。
/// </summary>
/// <param name="ShouldExit">是否应触发退出。</param>
/// <param name="Reason">退出原因。</param>
/// <param name="SignalIndex">触发退出的 K 线索引。</param>
/// <param name="PlannedExitIndex">计划执行退出的 K 线索引；数据不足时可能为 null。</param>
public sealed record ExitDecision(bool ShouldExit, ExitReason Reason, int? SignalIndex, int? PlannedExitIndex);
