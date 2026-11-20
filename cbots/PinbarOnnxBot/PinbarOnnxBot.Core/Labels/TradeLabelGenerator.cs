using System;
using System.Collections.Generic;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Patterns;

namespace PinbarOnnxBot.Core.Labels
{
    /// <summary>定义冻结标签生成器的互斥结果。</summary>
    public enum TradeLabelOutcome
    {
        /// <summary>目标先于止损触发。</summary>
        TakeProfit,

        /// <summary>止损先触发，包含保守同根冲突。</summary>
        StopLoss,

        /// <summary>12 根完整持仓 K 线内均未触发止损或目标。</summary>
        Timeout,

        /// <summary>成本后入场价已经越过影线外原始止损。</summary>
        NoEntryRiskGap,

        /// <summary>已有策略仓位而不允许入场。</summary>
        PositionConflict,

        /// <summary>信号 K 线、ATR 或方向不合法。</summary>
        InvalidBar,

        /// <summary>缺少下一根入场 K 线或完整观察窗口。</summary>
        DataInsufficient,

        /// <summary>形态实现产生理论上不可能的双方向。</summary>
        RuleConflict
    }

    /// <summary>保存标签、价格水平和基础成本后 R 结果。</summary>
    public sealed class TradeLabelResult
    {
        /// <summary>初始化不可变标签结果。</summary>
        /// <param name="outcome">互斥标签结果。</param>
        /// <param name="sameBarConflict">同一 K 线同时覆盖止损和目标。</param>
        /// <param name="entryPrice">成本后入场价，未入场时为 NaN。</param>
        /// <param name="stopPrice">冻结止损价，未入场时为 NaN。</param>
        /// <param name="targetPrice">冻结目标价，未入场时为 NaN。</param>
        /// <param name="exitReferencePrice">退出中间价参考，未退出时为 NaN。</param>
        /// <param name="exitExecutionPrice">成本后退出价，未退出时为 NaN。</param>
        /// <param name="grossR">不含点差、滑点、佣金和隔夜成本的 R。</param>
        /// <param name="netR">基础成本后的净 R。</param>
        /// <param name="holdingBars">已处理的完整持仓 K 线数量。</param>
        /// <param name="overnightCrossings">跨过 21:00 UTC 的次数。</param>
        public TradeLabelResult(
            TradeLabelOutcome outcome,
            bool sameBarConflict,
            double entryPrice,
            double stopPrice,
            double targetPrice,
            double exitReferencePrice,
            double exitExecutionPrice,
            double grossR,
            double netR,
            int holdingBars,
            int overnightCrossings)
        {
            Outcome = outcome;
            SameBarConflict = sameBarConflict;
            EntryPrice = entryPrice;
            StopPrice = stopPrice;
            TargetPrice = targetPrice;
            ExitReferencePrice = exitReferencePrice;
            ExitExecutionPrice = exitExecutionPrice;
            GrossR = grossR;
            NetR = netR;
            HoldingBars = holdingBars;
            OvernightCrossings = overnightCrossings;
        }

        /// <summary>互斥标签结果。</summary>
        public TradeLabelOutcome Outcome { get; }

        /// <summary>同一 K 线同时覆盖止损和目标。</summary>
        public bool SameBarConflict { get; }

        /// <summary>成本后入场价，未入场时为 NaN。</summary>
        public double EntryPrice { get; }

        /// <summary>冻结止损价，未入场时为 NaN。</summary>
        public double StopPrice { get; }

        /// <summary>冻结目标价，未入场时为 NaN。</summary>
        public double TargetPrice { get; }

        /// <summary>退出中间价参考，未退出时为 NaN。</summary>
        public double ExitReferencePrice { get; }

        /// <summary>成本后退出价，未退出时为 NaN。</summary>
        public double ExitExecutionPrice { get; }

        /// <summary>不含点差、滑点、佣金和隔夜成本的 R。</summary>
        public double GrossR { get; }

        /// <summary>基础成本后的净 R。</summary>
        public double NetR { get; }

        /// <summary>已处理的完整持仓 K 线数量。</summary>
        public int HoldingBars { get; }

        /// <summary>跨过 21:00 UTC 的次数。</summary>
        public int OvernightCrossings { get; }
    }

    /// <summary>按 T0.2 与 T0.3 基础成本生成确定性交易标签。</summary>
    public static class TradeLabelGenerator
    {
        private const int MaximumHoldingBars = 12;
        private const double HalfSpreadPips = 12.5;
        private const double SlippagePipsPerSide = 5.0;
        private const double CommissionUsdPerMillionPerSide = 35.0;
        private const double OvernightUsdPerUnit = 0.1;

        /// <summary>从 Pinbar 信号和后续 OHLC 生成互斥结果及基础成本后 R。</summary>
        /// <param name="bars">按 UTC 严格升序的已收盘行情。</param>
        /// <param name="signalIndex">Pinbar 信号 K 线索引。</param>
        /// <param name="signalAtr">包含信号 K 线的冻结 ATR14。</param>
        /// <param name="direction">必须是看涨或看跌 Pinbar。</param>
        /// <param name="pipSize">目标经纪商的 pip 大小。</param>
        /// <param name="hasPositionConflict">是否已有同 Label 同品种策略仓位。</param>
        /// <returns>不静默合并未入场状态的标签结果。</returns>
        public static TradeLabelResult Generate(
            IReadOnlyList<HistoricalBar> bars,
            int signalIndex,
            double signalAtr,
            PinbarClassification direction,
            double pipSize,
            bool hasPositionConflict = false)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));
            if (signalIndex < 0 || signalIndex >= bars.Count)
                throw new ArgumentOutOfRangeException(nameof(signalIndex));
            if (!IsFinite(pipSize) || pipSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(pipSize));
            if (hasPositionConflict)
                return Empty(TradeLabelOutcome.PositionConflict);
            if (direction != PinbarClassification.Bullish && direction != PinbarClassification.Bearish)
                return direction == PinbarClassification.RuleConflict
                    ? Empty(TradeLabelOutcome.RuleConflict)
                    : Empty(TradeLabelOutcome.InvalidBar);

            var signal = bars[signalIndex];
            var detected = PinbarDetector.Detect(signal.Open, signal.High, signal.Low, signal.Close, signalAtr);
            if (detected.Classification == PinbarClassification.RuleConflict)
                return Empty(TradeLabelOutcome.RuleConflict);
            if (detected.Classification != direction)
                return Empty(TradeLabelOutcome.InvalidBar);
            if (signalIndex + 1 >= bars.Count)
                return Empty(TradeLabelOutcome.DataInsufficient);

            ValidateOrderedHistory(bars, signalIndex, Math.Min(bars.Count - 1, signalIndex + MaximumHoldingBars));
            var isLong = direction == PinbarClassification.Bullish;
            var entryBar = bars[signalIndex + 1];
            var sideFriction = (HalfSpreadPips + SlippagePipsPerSide) * pipSize;
            var entryPrice = isLong ? entryBar.Open + sideFriction : entryBar.Open - sideFriction;
            var rawStop = isLong ? signal.Low - 0.10 * signalAtr : signal.High + 0.10 * signalAtr;
            if (isLong && entryPrice <= rawStop || !isLong && entryPrice >= rawStop)
                return Empty(TradeLabelOutcome.NoEntryRiskGap);

            var minimumRisk = 0.25 * signalAtr;
            var stop = isLong
                ? Math.Min(rawStop, entryPrice - minimumRisk)
                : Math.Max(rawStop, entryPrice + minimumRisk);
            var risk = isLong ? entryPrice - stop : stop - entryPrice;
            if (!IsFinite(risk) || risk <= 0)
                return Empty(TradeLabelOutcome.InvalidBar);
            var target = isLong ? entryPrice + 2.0 * risk : entryPrice - 2.0 * risk;

            var availableHoldingBars = Math.Min(MaximumHoldingBars, bars.Count - signalIndex - 1);
            var overnightCrossings = 0;
            for (var offset = 1; offset <= availableHoldingBars; offset++)
            {
                var bar = bars[signalIndex + offset];
                if (bar.OpenTimeUtc > entryBar.OpenTimeUtc && bar.OpenTimeUtc.Hour == 21)
                    overnightCrossings++;

                var stopAtOpen = isLong ? bar.Open <= stop : bar.Open >= stop;
                var targetAtOpen = isLong ? bar.Open >= target : bar.Open <= target;
                if (stopAtOpen)
                    return Complete(TradeLabelOutcome.StopLoss, false, bar.Open, offset, overnightCrossings);
                if (targetAtOpen)
                    return Complete(TradeLabelOutcome.TakeProfit, false, bar.Open, offset, overnightCrossings);

                var stopInside = isLong ? bar.Low <= stop : bar.High >= stop;
                var targetInside = isLong ? bar.High >= target : bar.Low <= target;
                if (stopInside && targetInside)
                    return Complete(TradeLabelOutcome.StopLoss, true, stop, offset, overnightCrossings);
                if (stopInside)
                    return Complete(TradeLabelOutcome.StopLoss, false, stop, offset, overnightCrossings);
                if (targetInside)
                    return Complete(TradeLabelOutcome.TakeProfit, false, target, offset, overnightCrossings);
                if (offset == MaximumHoldingBars)
                    return Complete(TradeLabelOutcome.Timeout, false, bar.Close, offset, overnightCrossings);
            }

            return new TradeLabelResult(
                TradeLabelOutcome.DataInsufficient,
                false,
                entryPrice,
                stop,
                target,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                availableHoldingBars,
                overnightCrossings);

            TradeLabelResult Complete(
                TradeLabelOutcome outcome,
                bool sameBarConflict,
                double exitReference,
                int holdingBars,
                int crossings)
            {
                var exitExecution = isLong ? exitReference - sideFriction : exitReference + sideFriction;
                var grossPricePnl = isLong ? exitReference - entryBar.Open : entryBar.Open - exitReference;
                var netPricePnl = isLong ? exitExecution - entryPrice : entryPrice - exitExecution;
                var commission = (Math.Abs(entryPrice) + Math.Abs(exitExecution))
                    * CommissionUsdPerMillionPerSide / 1_000_000.0;
                var overnight = crossings * OvernightUsdPerUnit;
                return new TradeLabelResult(
                    outcome,
                    sameBarConflict,
                    entryPrice,
                    stop,
                    target,
                    exitReference,
                    exitExecution,
                    grossPricePnl / risk,
                    (netPricePnl - commission - overnight) / risk,
                    holdingBars,
                    crossings);
            }
        }

        /// <summary>验证使用窗口中的时间戳严格升序且 OHLC 有限合法。</summary>
        /// <param name="bars">输入行情。</param>
        /// <param name="startIndex">验证起始索引。</param>
        /// <param name="endIndex">验证结束索引。</param>
        private static void ValidateOrderedHistory(IReadOnlyList<HistoricalBar> bars, int startIndex, int endIndex)
        {
            for (var index = startIndex; index <= endIndex; index++)
            {
                var bar = bars[index] ?? throw new ArgumentException("History contains null.", nameof(bars));
                if (!IsFinite(bar.Open) || !IsFinite(bar.High) || !IsFinite(bar.Low) || !IsFinite(bar.Close)
                    || bar.High < bar.Low || bar.Open < bar.Low || bar.Open > bar.High || bar.Close < bar.Low || bar.Close > bar.High)
                {
                    throw new InvalidOperationException("History contains invalid OHLC values.");
                }
                if (index > startIndex && bar.OpenTimeUtc <= bars[index - 1].OpenTimeUtc)
                    throw new InvalidOperationException("History timestamps must be unique and strictly ascending.");
            }
        }

        /// <summary>建立未入场且没有价格水平的结果。</summary>
        /// <param name="outcome">未入场或规则错误结果。</param>
        /// <returns>价格和 R 字段为 NaN 的标签结果。</returns>
        private static TradeLabelResult Empty(TradeLabelOutcome outcome)
        {
            return new TradeLabelResult(
                outcome,
                false,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                0,
                0);
        }

        /// <summary>判断双精度值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
