using System.Collections.Generic;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;

namespace StoVictory.Core.Signals;

/// <summary>
/// 退出规则评估器：按已收盘 K 线判断 EMA 收盘穿越与最大持仓时间退出，
/// 并在下一可成交价格安排实际执行。
/// </summary>
public static class ExitRuleEvaluator
{
    /// <summary>
    /// 在指定索引评估持仓退出。
    /// </summary>
    /// <param name="positionDirection">持仓对应的策略方向。</param>
    /// <param name="bars">按时间升序排列的 K 线列表。</param>
    /// <param name="ema20">与 K 线等长的退出 EMA 序列。</param>
    /// <param name="entryBarIndex">入场 K 线索引。</param>
    /// <param name="index">当前已收盘 K 线索引。</param>
    /// <param name="maximumHoldingBars">最大持仓 K 线数。</param>
    /// <param name="requireNextBar">为 true 时要求存在下一根可成交 K 线。</param>
    /// <returns>退出决策，含原因与计划退出索引。</returns>
    /// <exception cref="System.ArgumentOutOfRangeException">maximumHoldingBars 小于 1 时抛出。</exception>
    public static ExitDecision Evaluate(TrendDirection positionDirection, IReadOnlyList<MarketBar> bars, IReadOnlyList<double> ema20, int entryBarIndex, int index, int maximumHoldingBars = 50, bool requireNextBar = true)
    {
        if (maximumHoldingBars < 1) throw new System.ArgumentOutOfRangeException(nameof(maximumHoldingBars));
        if (index <= entryBarIndex || index <= 0 || index >= bars.Count || index >= ema20.Count || double.IsNaN(ema20[index]) || double.IsNaN(ema20[index - 1])) return new(false, ExitReason.None, null, null);
        var isLong = positionDirection == TrendDirection.DowntrendForLong;
        var ema = isLong
            ? bars[index - 1].Close <= ema20[index - 1] && bars[index].Close > ema20[index]
            : bars[index - 1].Close >= ema20[index - 1] && bars[index].Close < ema20[index];
        var time = index - entryBarIndex >= maximumHoldingBars;
        if (!ema && !time) return new(false, ExitReason.None, null, null);
        var reason = ema && time ? ExitReason.EmaAndTime : ema ? ExitReason.EmaCross : ExitReason.Time;
        if (requireNextBar && index + 1 >= bars.Count) return new(false, ExitReason.None, index, null);
        return new(true, reason, index, index + 1 < bars.Count ? index + 1 : null);
    }
}
