using System;
using System.Collections.Generic;
using System.Linq;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Features;
using PinbarOnnxBot.Core.Labels;
using PinbarOnnxBot.Core.Patterns;

namespace PinbarOnnxBot.Core.Datasets
{
    /// <summary>定义模型开发允许使用的时间切分。</summary>
    public enum DatasetSplit
    {
        /// <summary>2018-2022 训练区。</summary>
        Train,

        /// <summary>2023 验证区。</summary>
        Validation,

        /// <summary>模型冻结后的一次性确认区。</summary>
        Confirmation
    }

    /// <summary>保存一条无未来特征且已完成退出的 Pinbar 样本。</summary>
    public sealed class PinbarDatasetSample
    {
        /// <summary>初始化不可变数据集样本。</summary>
        /// <param name="signalId">冻结 Pinbar 信号 ID。</param>
        /// <param name="signalTimeUtc">信号 K 线 UTC 开盘时间。</param>
        /// <param name="eventEndTimeUtc">退出 K 线 UTC 开盘时间。</param>
        /// <param name="direction">看涨或看跌方向。</param>
        /// <param name="split">训练或验证切分。</param>
        /// <param name="features">信号收盘时可用的固定顺序特征。</param>
        /// <param name="outcome">确定性交易结果。</param>
        /// <param name="netR">基础成本后净 R。</param>
        public PinbarDatasetSample(
            string signalId,
            DateTime signalTimeUtc,
            DateTime eventEndTimeUtc,
            PinbarClassification direction,
            DatasetSplit split,
            PinbarFeatureVector features,
            TradeLabelOutcome outcome,
            double netR)
        {
            SignalId = signalId;
            SignalTimeUtc = signalTimeUtc;
            EventEndTimeUtc = eventEndTimeUtc;
            Direction = direction;
            Split = split;
            Features = features;
            Outcome = outcome;
            NetR = netR;
            IsProfitable = netR > 0;
        }

        /// <summary>冻结 Pinbar 信号 ID。</summary>
        public string SignalId { get; }

        /// <summary>信号 K 线 UTC 开盘时间。</summary>
        public DateTime SignalTimeUtc { get; }

        /// <summary>退出 K 线 UTC 开盘时间。</summary>
        public DateTime EventEndTimeUtc { get; }

        /// <summary>看涨或看跌方向。</summary>
        public PinbarClassification Direction { get; }

        /// <summary>训练或验证切分。</summary>
        public DatasetSplit Split { get; }

        /// <summary>信号收盘时可用的固定顺序特征。</summary>
        public PinbarFeatureVector Features { get; }

        /// <summary>确定性交易结果。</summary>
        public TradeLabelOutcome Outcome { get; }

        /// <summary>基础成本后净 R。</summary>
        public double NetR { get; }

        /// <summary>净 R 大于零时为正类。</summary>
        public bool IsProfitable { get; }
    }

    /// <summary>汇总数据集生成期间被保留或排除的事件数量。</summary>
    public sealed class PinbarDatasetGenerationResult
    {
        /// <summary>初始化不可变生成结果。</summary>
        /// <param name="samples">进入训练或验证的样本。</param>
        /// <param name="candidateCount">识别到的 Pinbar 候选数。</param>
        /// <param name="trainCandidateCount">训练区 Pinbar 候选数。</param>
        /// <param name="validationCandidateCount">验证区 Pinbar 候选数。</param>
        /// <param name="excludedNonEntryCount">未入场、无效或规则冲突数。</param>
        /// <param name="excludedInsufficientCount">观察窗口不足数。</param>
        /// <param name="excludedBoundaryCrossingCount">退出窗口跨切分边界数。</param>
        /// <param name="excludedContaminationCount">信号或标签事件与永久排除窗口相交数。</param>
        /// <param name="bullishCandidateCount">看涨候选数。</param>
        /// <param name="bearishCandidateCount">看跌候选数。</param>
        public PinbarDatasetGenerationResult(
            IReadOnlyList<PinbarDatasetSample> samples,
            int candidateCount,
            int trainCandidateCount,
            int validationCandidateCount,
            int excludedNonEntryCount,
            int excludedInsufficientCount,
            int excludedBoundaryCrossingCount,
            int excludedContaminationCount = 0,
            int bullishCandidateCount = 0,
            int bearishCandidateCount = 0)
        {
            Samples = samples;
            CandidateCount = candidateCount;
            TrainCandidateCount = trainCandidateCount;
            ValidationCandidateCount = validationCandidateCount;
            ExcludedNonEntryCount = excludedNonEntryCount;
            ExcludedInsufficientCount = excludedInsufficientCount;
            ExcludedBoundaryCrossingCount = excludedBoundaryCrossingCount;
            ExcludedContaminationCount = excludedContaminationCount;
            BullishCandidateCount = bullishCandidateCount;
            BearishCandidateCount = bearishCandidateCount;
        }

        /// <summary>进入训练或验证的样本。</summary>
        public IReadOnlyList<PinbarDatasetSample> Samples { get; }

        /// <summary>识别到的 Pinbar 候选数。</summary>
        public int CandidateCount { get; }

        /// <summary>训练区 Pinbar 候选数。</summary>
        public int TrainCandidateCount { get; }

        /// <summary>验证区 Pinbar 候选数。</summary>
        public int ValidationCandidateCount { get; }

        /// <summary>未入场、无效或规则冲突数。</summary>
        public int ExcludedNonEntryCount { get; }

        /// <summary>观察窗口不足数。</summary>
        public int ExcludedInsufficientCount { get; }

        /// <summary>退出窗口跨切分边界数。</summary>
        public int ExcludedBoundaryCrossingCount { get; }

        /// <summary>信号或标签事件与永久排除窗口相交数。</summary>
        public int ExcludedContaminationCount { get; }

        /// <summary>看涨 Pinbar 候选数。</summary>
        public int BullishCandidateCount { get; }

        /// <summary>看跌 Pinbar 候选数。</summary>
        public int BearishCandidateCount { get; }
    }

    /// <summary>从规范历史行情生成无最终测试访问的数据集。</summary>
    public static class PinbarDatasetGenerator
    {
        private static readonly DateTime ValidationStartUtc = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime FinalTestStartUtc = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>生成 2018-2022 训练与 2023 验证样本。</summary>
        /// <param name="bars">按 UTC 唯一升序的已收盘行情。</param>
        /// <param name="pipSize">经纪商 GOLD 的冻结 pip 大小。</param>
        /// <returns>样本和各排除原因计数。</returns>
        public static PinbarDatasetGenerationResult Generate(IReadOnlyList<HistoricalBar> bars, double pipSize)
        {
            return Generate(bars, pipSize, ValidationStartUtc, FinalTestStartUtc);
        }

        /// <summary>使用显式时间边界生成独立研究版本的数据集。</summary>
        /// <param name="bars">按 UTC 唯一升序的已收盘行情。</param>
        /// <param name="pipSize">经纪商 GOLD 的冻结 pip 大小。</param>
        /// <param name="validationStartUtc">验证区首个 UTC 时点。</param>
        /// <param name="finalTestStartUtc">封存最终测试区首个 UTC 时点。</param>
        /// <returns>样本和各排除原因计数。</returns>
        public static PinbarDatasetGenerationResult Generate(
            IReadOnlyList<HistoricalBar> bars,
            double pipSize,
            DateTime validationStartUtc,
            DateTime finalTestStartUtc)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));
            if (validationStartUtc.Kind != DateTimeKind.Utc || finalTestStartUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("Dataset boundaries must be UTC.");
            if (validationStartUtc >= finalTestStartUtc)
                throw new ArgumentException("Validation must start before final test.");

            var samples = new List<PinbarDatasetSample>();
            var candidates = 0;
            var trainCandidates = 0;
            var validationCandidates = 0;
            var nonEntry = 0;
            var insufficient = 0;
            var boundary = 0;

            for (var index = 27; index < bars.Count; index++)
            {
                var signalTime = bars[index].OpenTimeUtc;
                if (signalTime >= finalTestStartUtc)
                    break;

                PinbarFeatureVector features;
                try
                {
                    features = PinbarFeatureCalculator.Calculate(bars, index);
                }
                catch (InvalidOperationException)
                {
                    continue;
                }

                var direction = features.Values[3] == 1.0
                    ? PinbarClassification.Bullish
                    : features.Values[4] == 1.0
                        ? PinbarClassification.Bearish
                        : PinbarClassification.NotPinbar;
                if (direction == PinbarClassification.NotPinbar)
                    continue;

                candidates++;
                if (signalTime < validationStartUtc)
                    trainCandidates++;
                else
                    validationCandidates++;
                var label = TradeLabelGenerator.Generate(bars, index, features.Values[5], direction, pipSize);
                if (label.Outcome == TradeLabelOutcome.DataInsufficient)
                {
                    insufficient++;
                    continue;
                }
                if (label.Outcome != TradeLabelOutcome.TakeProfit
                    && label.Outcome != TradeLabelOutcome.StopLoss
                    && label.Outcome != TradeLabelOutcome.Timeout)
                {
                    nonEntry++;
                    continue;
                }

                var endIndex = index + label.HoldingBars;
                var eventEnd = bars[endIndex].OpenTimeUtc;
                var split = signalTime < validationStartUtc ? DatasetSplit.Train : DatasetSplit.Validation;
                var splitEnd = split == DatasetSplit.Train ? validationStartUtc : finalTestStartUtc;
                if (eventEnd >= splitEnd)
                {
                    boundary++;
                    continue;
                }

                samples.Add(new PinbarDatasetSample(
                    PinbarDetector.BuildSignalId("XAUUSD", "H1", signalTime, direction),
                    signalTime,
                    eventEnd,
                    direction,
                    split,
                    features,
                    label.Outcome,
                    label.NetR));
            }

            return new PinbarDatasetGenerationResult(
                samples,
                candidates,
                trainCandidates,
                validationCandidates,
                nonEntry,
                insufficient,
                boundary);
        }

        /// <summary>使用更早历史预热指标，只生成指定确认区且永久排除污染窗口。</summary>
        /// <param name="bars">按 UTC 唯一升序的预热历史与确认行情。</param>
        /// <param name="pipSize">经纪商 GOLD 的冻结 pip 大小。</param>
        /// <param name="confirmationStartUtc">确认区首个 UTC 时点。</param>
        /// <param name="confirmationEndExclusiveUtc">确认区结束 UTC 时点，不包含该时点。</param>
        /// <param name="excludedStartUtc">永久排除窗口首个 UTC 时点。</param>
        /// <param name="excludedEndExclusiveUtc">永久排除窗口结束 UTC 时点，不包含该时点。</param>
        /// <returns>只含确认样本及各排除原因计数的结果。</returns>
        public static PinbarDatasetGenerationResult GenerateConfirmation(
            IReadOnlyList<HistoricalBar> bars,
            double pipSize,
            DateTime confirmationStartUtc,
            DateTime confirmationEndExclusiveUtc,
            DateTime excludedStartUtc,
            DateTime excludedEndExclusiveUtc)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));
            if (confirmationStartUtc.Kind != DateTimeKind.Utc
                || confirmationEndExclusiveUtc.Kind != DateTimeKind.Utc
                || excludedStartUtc.Kind != DateTimeKind.Utc
                || excludedEndExclusiveUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("Confirmation boundaries must be UTC.");
            if (confirmationStartUtc >= confirmationEndExclusiveUtc)
                throw new ArgumentException("Confirmation start must precede its end.");
            if (excludedStartUtc >= excludedEndExclusiveUtc
                || excludedStartUtc < confirmationStartUtc
                || excludedEndExclusiveUtc > confirmationEndExclusiveUtc)
                throw new ArgumentException("Excluded window must be inside the confirmation range.");

            var samples = new List<PinbarDatasetSample>();
            var candidates = 0;
            var nonEntry = 0;
            var insufficient = 0;
            var boundary = 0;
            var contamination = 0;
            var bullishCandidates = 0;
            var bearishCandidates = 0;

            for (var index = 27; index < bars.Count; index++)
            {
                var signalTime = bars[index].OpenTimeUtc;
                if (signalTime < confirmationStartUtc)
                    continue;
                if (signalTime >= confirmationEndExclusiveUtc)
                    break;

                PinbarFeatureVector features;
                try
                {
                    features = PinbarFeatureCalculator.Calculate(bars, index);
                }
                catch (InvalidOperationException)
                {
                    continue;
                }

                var direction = features.Values[3] == 1.0
                    ? PinbarClassification.Bullish
                    : features.Values[4] == 1.0
                        ? PinbarClassification.Bearish
                        : PinbarClassification.NotPinbar;
                if (direction == PinbarClassification.NotPinbar)
                    continue;

                candidates++;
                if (direction == PinbarClassification.Bullish)
                    bullishCandidates++;
                else
                    bearishCandidates++;
                if (signalTime >= excludedStartUtc && signalTime < excludedEndExclusiveUtc)
                {
                    contamination++;
                    continue;
                }

                var label = TradeLabelGenerator.Generate(bars, index, features.Values[5], direction, pipSize);
                if (label.Outcome == TradeLabelOutcome.DataInsufficient)
                {
                    insufficient++;
                    continue;
                }
                if (label.Outcome != TradeLabelOutcome.TakeProfit
                    && label.Outcome != TradeLabelOutcome.StopLoss
                    && label.Outcome != TradeLabelOutcome.Timeout)
                {
                    nonEntry++;
                    continue;
                }

                var eventEnd = bars[index + label.HoldingBars].OpenTimeUtc;
                if (signalTime < excludedEndExclusiveUtc && eventEnd >= excludedStartUtc)
                {
                    contamination++;
                    continue;
                }
                if (eventEnd >= confirmationEndExclusiveUtc)
                {
                    boundary++;
                    continue;
                }

                samples.Add(new PinbarDatasetSample(
                    PinbarDetector.BuildSignalId("XAUUSD", "H1", signalTime, direction),
                    signalTime,
                    eventEnd,
                    direction,
                    DatasetSplit.Confirmation,
                    features,
                    label.Outcome,
                    label.NetR));
            }

            return new PinbarDatasetGenerationResult(
                samples,
                candidates,
                0,
                candidates,
                nonEntry,
                insufficient,
                boundary,
                contamination,
                bullishCandidates,
                bearishCandidates);
        }
    }

    /// <summary>汇总数据集泄漏、重复、非有限值、零方差和覆盖统计。</summary>
    public sealed class PinbarDatasetAuditResult
    {
        /// <summary>初始化不可变审计结果。</summary>
        /// <param name="duplicateSignalCount">重复信号 ID 数。</param>
        /// <param name="nonFiniteSampleCount">含非有限特征或净 R 的样本数。</param>
        /// <param name="splitBoundaryViolationCount">事件跨切分边界数。</param>
        /// <param name="overlappingEventCount">同切分事件窗口重叠数。</param>
        /// <param name="zeroVarianceFeatureIndexes">训练区零方差特征索引。</param>
        public PinbarDatasetAuditResult(
            int duplicateSignalCount,
            int nonFiniteSampleCount,
            int splitBoundaryViolationCount,
            int overlappingEventCount,
            IReadOnlyList<int> zeroVarianceFeatureIndexes)
        {
            DuplicateSignalCount = duplicateSignalCount;
            NonFiniteSampleCount = nonFiniteSampleCount;
            SplitBoundaryViolationCount = splitBoundaryViolationCount;
            OverlappingEventCount = overlappingEventCount;
            ZeroVarianceFeatureIndexes = zeroVarianceFeatureIndexes;
        }

        /// <summary>重复信号 ID 数。</summary>
        public int DuplicateSignalCount { get; }

        /// <summary>含非有限特征或净 R 的样本数。</summary>
        public int NonFiniteSampleCount { get; }

        /// <summary>事件跨切分边界数。</summary>
        public int SplitBoundaryViolationCount { get; }

        /// <summary>同切分事件窗口重叠数。</summary>
        public int OverlappingEventCount { get; }

        /// <summary>训练区零方差特征索引。</summary>
        public IReadOnlyList<int> ZeroVarianceFeatureIndexes { get; }
    }

    /// <summary>对已生成样本执行结构与时序泄漏审计。</summary>
    public static class PinbarDatasetAuditor
    {
        /// <summary>审计重复、非有限值、切分边界、事件重叠和训练区零方差。</summary>
        /// <param name="samples">数据集样本。</param>
        /// <returns>不修改样本的审计统计。</returns>
        public static PinbarDatasetAuditResult Audit(IReadOnlyList<PinbarDatasetSample> samples)
        {
            if (samples == null)
                throw new ArgumentNullException(nameof(samples));

            var duplicateCount = samples.Count - samples.Select(sample => sample.SignalId).Distinct().Count();
            var nonFiniteCount = samples.Count(sample =>
                !IsFinite(sample.NetR) || sample.Features.Values.Any(value => !IsFinite(value)));
            var boundaryCount = samples.Count(sample =>
                sample.Split == DatasetSplit.Train && sample.EventEndTimeUtc >= new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                || sample.Split == DatasetSplit.Validation && sample.EventEndTimeUtc >= new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            var overlapCount = 0;
            foreach (var split in new[] { DatasetSplit.Train, DatasetSplit.Validation, DatasetSplit.Confirmation })
            {
                var ordered = samples.Where(sample => sample.Split == split).OrderBy(sample => sample.SignalTimeUtc).ToArray();
                for (var index = 1; index < ordered.Length; index++)
                {
                    if (ordered[index].SignalTimeUtc <= ordered[index - 1].EventEndTimeUtc)
                        overlapCount++;
                }
            }

            var train = samples.Where(sample => sample.Split == DatasetSplit.Train).ToArray();
            var zeroVariance = new List<int>();
            if (train.Length > 0)
            {
                for (var featureIndex = 0; featureIndex < PinbarFeatureSchema.OrderedNames.Count; featureIndex++)
                {
                    var first = train[0].Features.Values[featureIndex];
                    if (train.All(sample => sample.Features.Values[featureIndex] == first))
                        zeroVariance.Add(featureIndex);
                }
            }

            return new PinbarDatasetAuditResult(
                duplicateCount,
                nonFiniteCount,
                boundaryCount,
                overlapCount,
                zeroVariance);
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
