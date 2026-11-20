namespace StoVictory.Core.Patterns;

/// <summary>
/// 回撤检测结果：是否进入“小回撤已武装”状态、是否已失效、拒绝理由以及推进段/回撤的量化数据。
/// </summary>
/// <param name="IsArmed">回撤是否已满足武装条件（持续、比例与 Sto 极值）。</param>
/// <param name="IsExpired">回撤是否已因超深、超长或推进段破坏而失效。</param>
/// <param name="Reason">状态标识，如 Armed、PullbackTooDeep、StochasticExtremeMissing。</param>
/// <param name="Impulse">前推进段的波动幅度。</param>
/// <param name="Pullback">当前回撤的波动幅度。</param>
/// <param name="Ratio">回撤幅度与推进段的比值。</param>
/// <param name="StochasticExtremeIndex">Sto 达到极值阈值时的 K 线索引；未达到时为 null。</param>
public sealed record PullbackEvaluation(bool IsArmed, bool IsExpired, string Reason, double Impulse, double Pullback, double Ratio, int? StochasticExtremeIndex)
{
    /// <summary>
    /// 构造“等待中”的评估结果，可携带可选的量化数据。
    /// </summary>
    /// <param name="reason">等待/拒绝原因标识。</param>
    /// <param name="impulse">推进段幅度，缺省为 NaN。</param>
    /// <param name="pullback">回撤幅度，缺省为 NaN。</param>
    /// <param name="ratio">回撤比例，缺省为 NaN。</param>
    /// <returns>未武装且未失效的评估结果。</returns>
    public static PullbackEvaluation Waiting(string reason, double impulse = double.NaN, double pullback = double.NaN, double ratio = double.NaN) => new(false, false, reason, impulse, pullback, ratio, null);

    /// <summary>
    /// 构造“已失效”的评估结果。
    /// </summary>
    /// <param name="reason">失效原因标识。</param>
    /// <param name="impulse">推进段幅度。</param>
    /// <param name="pullback">失效时的回撤幅度。</param>
    /// <param name="ratio">失效时的回撤比例。</param>
    /// <returns>已失效的评估结果。</returns>
    public static PullbackEvaluation Expired(string reason, double impulse, double pullback, double ratio) => new(false, true, reason, impulse, pullback, ratio, null);
}
