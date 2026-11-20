using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;

namespace StoVictory.Core.Signals;

/// <summary>
/// 入场确认规则评估器：按冻结基线（价格确认或 Sto 交叉）判断最终延伸后的反转确认，
/// 只使用已收盘值，并输出保护锚点用于后续硬止损计算。
/// </summary>
public static class EntryRuleEvaluator
{
    /// <summary>
    /// 在指定索引评估入场确认。
    /// </summary>
    /// <param name="setup">当前形态快照，须处于 FinalExtensionSeen 状态。</param>
    /// <param name="baseline">入场确认基线。</param>
    /// <param name="parameters">策略参数。</param>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <param name="slowK">慢化后的 Sto 主线序列。</param>
    /// <param name="percentD">Sto 信号线序列。</param>
    /// <param name="index">当前已收盘 K 线索引。</param>
    /// <param name="requireNextBar">为 true 时要求存在下一根可成交 K 线。</param>
    /// <returns>入场确认决策，包含计划入场索引与保护锚点。</returns>
    /// <exception cref="ArgumentNullException">parameters 为 null 时抛出。</exception>
    public static EntryDecision Evaluate(SetupSnapshot setup, StrategyBaseline baseline, StrategyParameters parameters, IReadOnlyList<MarketBar> bars, IReadOnlyList<double> slowK, IReadOnlyList<double> percentD, int index, bool requireNextBar = true)
    {
        if (parameters is null) throw new ArgumentNullException(nameof(parameters));
        parameters.Validate();
        if (setup.State != SetupState.FinalExtensionSeen || setup.Trend is null || setup.FinalExtensionIndex is null) return EntryDecision.Rejected("SetupNotReady");
        if (index <= setup.FinalExtensionIndex || index >= bars.Count || index >= slowK.Count || index >= percentD.Count) return EntryDecision.Rejected("InvalidIndex");
        if (!bars[index].HasPositiveRange || !bars[index - 1].HasPositiveRange) return EntryDecision.Rejected("InvalidBar");
        var isLong = setup.Trend.Direction == TrendDirection.DowntrendForLong;
        var confirmed = false;
        if (baseline == StrategyBaseline.PriceConfirmation)
            confirmed = isLong ? bars[index].Close > bars[index - 1].High : bars[index].Close < bars[index - 1].Low;
        else
        {
            if (!IsFinite(slowK[index]) || !IsFinite(percentD[index]) || !IsFinite(slowK[index - 1]) || !IsFinite(percentD[index - 1])) return EntryDecision.Rejected("InvalidStochastic");
            var extremeSeen = parameters.StochasticExtremeMode == StochasticExtremeMode.Armed;
            for (var i = setup.FinalExtensionIndex.Value + 1; !extremeSeen && i <= index; i++)
                extremeSeen = isLong ? slowK[i] <= parameters.Oversold : slowK[i] >= parameters.Overbought;
            var crossed = isLong
                ? slowK[index - 1] <= percentD[index - 1] && slowK[index] > percentD[index]
                : slowK[index - 1] >= percentD[index - 1] && slowK[index] < percentD[index];
            confirmed = extremeSeen && crossed;
        }
        if (!confirmed) return EntryDecision.Rejected("ConfirmationMissing");
        if (requireNextBar && index + 1 >= bars.Count) return EntryDecision.Rejected("NoNextBar");
        var anchor = setup.ProtectiveAnchor!.Value;
        for (var i = setup.FinalExtensionIndex.Value; i <= index; i++) anchor = isLong ? Math.Min(anchor, bars[i].Low) : Math.Max(anchor, bars[i].High);
        return new EntryDecision(true, "Confirmed", index, index + 1 < bars.Count ? index + 1 : null, anchor);
    }

    /// <summary>
    /// 判断数值是否为有限值（非 NaN、非无穷）。
    /// </summary>
    /// <param name="value">待检查的数值。</param>
    /// <returns>有限时返回 true。</returns>
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
