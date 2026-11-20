using System;
using System.Collections.Generic;
using System.Linq;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Features;
using InsideBarMachineLearning.Core.Patterns;

namespace InsideBarMachineLearning.Core.Dataset
{
    /// <summary>从 H1 Bars 生成当前 FeatureSchema 和 label-v2 孕线样本。</summary>
    public sealed class InsideBarDatasetGenerator
    {
        private readonly InsideBarDetector _detector;
        private readonly FeatureCalculator _featureCalculator;

        /// <summary>创建孕线样本生成器。</summary>
        /// <param name="detector">严格孕线识别器。</param>
        /// <param name="featureCalculator">固定特征计算器。</param>
        public InsideBarDatasetGenerator(InsideBarDetector detector, FeatureCalculator featureCalculator)
        {
            _detector = detector ?? throw new ArgumentNullException(nameof(detector));
            _featureCalculator = featureCalculator ?? throw new ArgumentNullException(nameof(featureCalculator));
        }

        /// <summary>生成全部原始事件记录，并关联规则基线资格和交易质量。</summary>
        /// <param name="symbolName">品种名称。</param>
        /// <param name="timeFrameName">周期名称。</param>
        /// <param name="bars">按 UTC 时间升序排列的 H1 Bars。</param>
        /// <param name="settings">pattern-v1/risk-v1 设置。</param>
        /// <returns>样本和排除统计。</returns>
        public DatasetGenerationResult Generate(
            string symbolName,
            string timeFrameName,
            IReadOnlyList<BaselineBar> bars,
            BaselineBacktestSettings settings)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var result = new DatasetGenerationResult();
            var atrValues = WilderAtrCalculator.Calculate(bars, settings.AtrPeriod);
            var baseline = new BaselineBacktestEngine(_detector).Run(symbolName, timeFrameName, bars, settings);
            var eligible = new HashSet<string>(baseline.EligibleSignalIdentities, StringComparer.Ordinal);
            var rejected = new HashSet<string>(baseline.RejectedSignalIdentities, StringComparer.Ordinal);
            var trades = baseline.Trades.ToDictionary(trade => trade.SignalIdentity, StringComparer.Ordinal);
            var barIndexes = bars
                .Select((bar, index) => new { bar.Candle.OpenTimeUtc, Index = index })
                .ToDictionary(item => item.OpenTimeUtc, item => item.Index);

            CandleSnapshot? activeMother = null;
            var activeEventExpiry = -1;

            for (var index = 1; index < bars.Count; index++)
            {
                var current = bars[index].Candle;
                if (activeMother != null)
                {
                    if (index <= activeEventExpiry && _detector.IsStrictlyInside(activeMother, current))
                        continue;

                    activeMother = null;
                    activeEventExpiry = -1;
                }

                if (!_detector.TryDetect(symbolName, timeFrameName, bars[index - 1].Candle, current, out var pattern))
                    continue;

                result.RawEventCount++;
                activeMother = pattern!.MotherBar;
                activeEventExpiry = index + settings.ValidBars;

                if (!_featureCalculator.TryCalculate(bars, index, out var features) || atrValues[index] == null)
                {
                    result.InvalidFeatureCount++;
                    continue;
                }

                var label = EvaluateDirectionLabel(bars, index, pattern, atrValues[index]!.Value, settings);
                var isEligible = eligible.Contains(pattern.Identity);
                var quality = BuildTradeQuality(pattern.Identity, isEligible, rejected, trades, barIndexes, bars, settings);

                result.AddSample(new InsideBarSample(
                    pattern.Identity,
                    pattern.MotherBar.OpenTimeUtc,
                    pattern.FirstInsideBar.OpenTimeUtc,
                    features!,
                    isEligible,
                    label.Direction,
                    label.Quality,
                    quality.Outcome,
                    quality.NetR,
                    quality.NetPips,
                    quality.IsProfitable,
                    label.BarsToBreakout,
                    quality.HoldingBars,
                    quality.MaxFavorableExcursionR,
                    quality.MaxAdverseExcursionR));
            }

            return result;
        }

        /// <summary>按 label-v1 五根观察窗口生成方向和质量状态。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="insideIndex">第一根孕线索引。</param>
        /// <param name="pattern">孕线事件。</param>
        /// <param name="atrSnapshot">孕线收盘时 ATR。</param>
        /// <param name="settings">冻结设置。</param>
        /// <returns>方向标签评估。</returns>
        private DirectionEvaluation EvaluateDirectionLabel(
            IReadOnlyList<BaselineBar> bars,
            int insideIndex,
            InsideBarPattern pattern,
            double atrSnapshot,
            BaselineBacktestSettings settings)
        {
            var upper = pattern.MotherBar.High + atrSnapshot * settings.BreakoutBufferAtr;
            var lower = pattern.MotherBar.Low - atrSnapshot * settings.BreakoutBufferAtr;
            var lastIndex = insideIndex + settings.ValidBars;

            for (var index = insideIndex + 1; index <= lastIndex; index++)
            {
                if (index >= bars.Count)
                    return new DirectionEvaluation(null, LabelQuality.InsufficientFuture, null);

                var current = bars[index].Candle;
                if (!_detector.IsValidClosedCandle(current))
                    return new DirectionEvaluation(null, LabelQuality.InvalidPrice, null);

                var gap = current.OpenTimeUtc - bars[index - 1].Candle.OpenTimeUtc;
                if (gap > TimeSpan.FromHours(72))
                    return new DirectionEvaluation(null, LabelQuality.GapUncertain, null);

                var up = current.High >= upper;
                var down = current.Low <= lower;
                if (up && down)
                    return new DirectionEvaluation(null, LabelQuality.Ambiguous, index - insideIndex);
                if (up)
                    return new DirectionEvaluation(DirectionLabel.Up, LabelQuality.Valid, index - insideIndex);
                if (down)
                    return new DirectionEvaluation(DirectionLabel.Down, LabelQuality.Valid, index - insideIndex);
            }

            return new DirectionEvaluation(DirectionLabel.None, LabelQuality.Valid, null);
        }

        /// <summary>把规则基线交易或拒绝结果映射为辅助质量标签。</summary>
        /// <param name="identity">孕线事件标识。</param>
        /// <param name="isEligible">规则状态机是否允许该事件。</param>
        /// <param name="rejected">被成本过滤拒绝的事件集合。</param>
        /// <param name="trades">完成交易映射。</param>
        /// <param name="barIndexes">UTC K 线时间到索引的映射。</param>
        /// <param name="bars">完整历史 H1 Bars。</param>
        /// <param name="settings">冻结回测设置。</param>
        /// <returns>辅助交易质量。</returns>
        private static TradeQuality BuildTradeQuality(
            string identity,
            bool isEligible,
            ISet<string> rejected,
            IReadOnlyDictionary<string, BaselineTrade> trades,
            IReadOnlyDictionary<DateTime, int> barIndexes,
            IReadOnlyList<BaselineBar> bars,
            BaselineBacktestSettings settings)
        {
            if (!isEligible)
                return TradeQuality.NotApplicable();

            if (rejected.Contains(identity))
                return new TradeQuality(TradeOutcomeLabel.Rejected, null, null, null, null, null, null);

            if (!trades.TryGetValue(identity, out var trade))
                return TradeQuality.NotApplicable();

            var outcome = trade.ExitReason == "TimeExit" || trade.ExitReason == "EndOfData"
                ? TradeOutcomeLabel.TimeExit
                : (trade.NetPips > 0 ? TradeOutcomeLabel.Win : TradeOutcomeLabel.Loss);
            int? holdingBars = null;
            double? maxFavorableExcursionR = null;
            double? maxAdverseExcursionR = null;
            if (barIndexes.TryGetValue(trade.EntryTimeUtc, out var entryIndex) &&
                barIndexes.TryGetValue(trade.ExitTimeUtc, out var exitIndex))
            {
                holdingBars = Math.Max(0, exitIndex - entryIndex);
                CalculateExcursions(
                    trade,
                    entryIndex,
                    exitIndex,
                    bars,
                    settings,
                    out maxFavorableExcursionR,
                    out maxAdverseExcursionR);
            }

            return new TradeQuality(
                outcome,
                trade.NetR,
                trade.NetPips,
                trade.NetPips > 0,
                holdingBars,
                maxFavorableExcursionR,
                maxAdverseExcursionR);
        }

        /// <summary>按保守 OHLC 顺序计算完成交易的最大有利和不利波动 R。</summary>
        /// <param name="trade">完成交易。</param>
        /// <param name="entryIndex">入场 K 线索引。</param>
        /// <param name="exitIndex">退出 K 线索引。</param>
        /// <param name="bars">完整历史 Bars。</param>
        /// <param name="settings">冻结回测设置。</param>
        /// <param name="maxFavorableExcursionR">返回最大有利波动 R。</param>
        /// <param name="maxAdverseExcursionR">返回最大不利波动 R。</param>
        private static void CalculateExcursions(
            BaselineTrade trade,
            int entryIndex,
            int exitIndex,
            IReadOnlyList<BaselineBar> bars,
            BaselineBacktestSettings settings,
            out double? maxFavorableExcursionR,
            out double? maxAdverseExcursionR)
        {
            var riskPrice = Math.Abs(trade.EntryPrice - trade.StopPrice);
            if (riskPrice <= 0 || entryIndex < 0 || exitIndex < entryIndex || exitIndex >= bars.Count)
            {
                maxFavorableExcursionR = null;
                maxAdverseExcursionR = null;
                return;
            }

            var favorable = 0.0;
            var adverse = 0.0;
            for (var index = entryIndex + 1; index < exitIndex; index++)
                AccumulateExcursion(trade, bars[index].Candle, riskPrice, ref favorable, ref adverse);

            if (trade.ExitReason == "StopLoss")
            {
                adverse = Math.Max(adverse, 1.0);
            }
            else if (trade.ExitReason == "TakeProfit")
            {
                favorable = Math.Max(favorable, settings.RewardRisk);
            }
            else if (exitIndex > entryIndex)
            {
                AccumulateExcursion(trade, bars[exitIndex].Candle, riskPrice, ref favorable, ref adverse);
            }

            maxFavorableExcursionR = favorable;
            maxAdverseExcursionR = adverse;
        }

        /// <summary>把一根完整持仓 K 线的有利和不利价格极值累积为 R。</summary>
        /// <param name="trade">完成交易。</param>
        /// <param name="bar">完整持仓 K 线。</param>
        /// <param name="riskPrice">初始风险价格距离。</param>
        /// <param name="favorable">当前最大有利 R。</param>
        /// <param name="adverse">当前最大不利 R。</param>
        private static void AccumulateExcursion(
            BaselineTrade trade,
            CandleSnapshot bar,
            double riskPrice,
            ref double favorable,
            ref double adverse)
        {
            if (trade.Direction == BreakoutOutcome.Up)
            {
                favorable = Math.Max(favorable, Math.Max(0.0, bar.High - trade.EntryPrice) / riskPrice);
                adverse = Math.Max(adverse, Math.Max(0.0, trade.EntryPrice - bar.Low) / riskPrice);
            }
            else
            {
                favorable = Math.Max(favorable, Math.Max(0.0, trade.EntryPrice - bar.Low) / riskPrice);
                adverse = Math.Max(adverse, Math.Max(0.0, bar.High - trade.EntryPrice) / riskPrice);
            }
        }

        /// <summary>保存方向标签评估的内部结果。</summary>
        private sealed class DirectionEvaluation
        {
            /// <summary>创建方向标签评估。</summary>
            /// <param name="direction">有效方向标签。</param>
            /// <param name="quality">标签质量。</param>
            /// <param name="barsToBreakout">突破等待 K 线数。</param>
            public DirectionEvaluation(DirectionLabel? direction, LabelQuality quality, int? barsToBreakout)
            {
                Direction = direction;
                Quality = quality;
                BarsToBreakout = barsToBreakout;
            }

            /// <summary>有效方向标签。</summary>
            public DirectionLabel? Direction { get; }

            /// <summary>标签质量。</summary>
            public LabelQuality Quality { get; }

            /// <summary>突破等待 K 线数。</summary>
            public int? BarsToBreakout { get; }
        }

        /// <summary>保存辅助交易质量的内部结果。</summary>
        private sealed class TradeQuality
        {
            /// <summary>创建辅助交易质量。</summary>
            /// <param name="outcome">交易结果。</param>
            /// <param name="netR">净 R。</param>
            /// <param name="netPips">净 pip。</param>
            /// <param name="isProfitable">扣除成本后是否盈利。</param>
            /// <param name="holdingBars">持仓 K 线数量。</param>
            /// <param name="maxFavorableExcursionR">最大有利波动 R。</param>
            /// <param name="maxAdverseExcursionR">最大不利波动 R。</param>
            public TradeQuality(
                TradeOutcomeLabel outcome,
                double? netR,
                double? netPips,
                bool? isProfitable,
                int? holdingBars,
                double? maxFavorableExcursionR,
                double? maxAdverseExcursionR)
            {
                Outcome = outcome;
                NetR = netR;
                NetPips = netPips;
                IsProfitable = isProfitable;
                HoldingBars = holdingBars;
                MaxFavorableExcursionR = maxFavorableExcursionR;
                MaxAdverseExcursionR = maxAdverseExcursionR;
            }

            /// <summary>交易结果。</summary>
            public TradeOutcomeLabel Outcome { get; }

            /// <summary>净 R。</summary>
            public double? NetR { get; }

            /// <summary>净 pip。</summary>
            public double? NetPips { get; }

            /// <summary>扣除成本后是否盈利。</summary>
            public bool? IsProfitable { get; }

            /// <summary>持仓 K 线数量。</summary>
            public int? HoldingBars { get; }

            /// <summary>最大有利波动 R。</summary>
            public double? MaxFavorableExcursionR { get; }

            /// <summary>最大不利波动 R。</summary>
            public double? MaxAdverseExcursionR { get; }

            /// <summary>创建不适用的辅助交易质量。</summary>
            /// <returns>NotApplicable 结果。</returns>
            public static TradeQuality NotApplicable()
            {
                return new TradeQuality(TradeOutcomeLabel.NotApplicable, null, null, null, null, null, null);
            }
        }
    }
}
