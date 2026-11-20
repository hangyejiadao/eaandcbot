using System;
using InsideBarMachineLearning.Core.Features;

namespace InsideBarMachineLearning.Core.Dataset
{
    /// <summary>表示一个带固定特征、方向标签和辅助交易质量的孕线样本。</summary>
    public sealed class InsideBarSample
    {
        /// <summary>创建完整孕线研究样本。</summary>
        /// <param name="signalIdentity">孕线事件唯一标识。</param>
        /// <param name="motherTimeUtc">母线 UTC 时间。</param>
        /// <param name="insideTimeUtc">第一根孕线 UTC 时间。</param>
        /// <param name="features">当前冻结 FeatureSchema 特征。</param>
        /// <param name="isBaselineEligible">规则状态机是否允许建立该事件。</param>
        /// <param name="directionLabel">有效三分类标签；无效质量时为 null。</param>
        /// <param name="labelQuality">方向标签质量。</param>
        /// <param name="tradeOutcome">辅助交易质量结果。</param>
        /// <param name="netR">基线交易净 R。</param>
        /// <param name="netPips">基线交易净 pip。</param>
        /// <param name="isProfitableAfterCost">扣除成本后是否盈利。</param>
        /// <param name="barsToBreakout">突破等待 K 线数量。</param>
        /// <param name="holdingBars">基线交易持仓 K 线数量。</param>
        /// <param name="maxFavorableExcursionR">持仓期间保守最大有利波动 R。</param>
        /// <param name="maxAdverseExcursionR">持仓期间保守最大不利波动 R。</param>
        public InsideBarSample(
            string signalIdentity,
            DateTime motherTimeUtc,
            DateTime insideTimeUtc,
            FeatureVector features,
            bool isBaselineEligible,
            DirectionLabel? directionLabel,
            LabelQuality labelQuality,
            TradeOutcomeLabel tradeOutcome,
            double? netR,
            double? netPips,
            bool? isProfitableAfterCost,
            int? barsToBreakout,
            int? holdingBars,
            double? maxFavorableExcursionR,
            double? maxAdverseExcursionR)
        {
            SignalIdentity = signalIdentity;
            MotherTimeUtc = motherTimeUtc;
            InsideTimeUtc = insideTimeUtc;
            Features = features;
            IsBaselineEligible = isBaselineEligible;
            DirectionLabel = directionLabel;
            LabelQuality = labelQuality;
            TradeOutcome = tradeOutcome;
            NetR = netR;
            NetPips = netPips;
            IsProfitableAfterCost = isProfitableAfterCost;
            BarsToBreakout = barsToBreakout;
            HoldingBars = holdingBars;
            MaxFavorableExcursionR = maxFavorableExcursionR;
            MaxAdverseExcursionR = maxAdverseExcursionR;
        }

        /// <summary>标签模式版本。</summary>
        public const string LabelVersion = "label-v2";

        /// <summary>孕线事件唯一标识。</summary>
        public string SignalIdentity { get; }

        /// <summary>母线 UTC 时间。</summary>
        public DateTime MotherTimeUtc { get; }

        /// <summary>第一根孕线 UTC 时间。</summary>
        public DateTime InsideTimeUtc { get; }

        /// <summary>固定顺序的特征向量。</summary>
        public FeatureVector Features { get; }

        /// <summary>规则状态机是否允许建立该事件。</summary>
        public bool IsBaselineEligible { get; }

        /// <summary>有效的三分类方向标签。</summary>
        public DirectionLabel? DirectionLabel { get; }

        /// <summary>标签数据质量状态。</summary>
        public LabelQuality LabelQuality { get; }

        /// <summary>辅助交易质量结果。</summary>
        public TradeOutcomeLabel TradeOutcome { get; }

        /// <summary>基线交易净 R。</summary>
        public double? NetR { get; }

        /// <summary>基线交易净 pip。</summary>
        public double? NetPips { get; }

        /// <summary>扣除成本后的盈利标记。</summary>
        public bool? IsProfitableAfterCost { get; }

        /// <summary>突破等待 K 线数量。</summary>
        public int? BarsToBreakout { get; }

        /// <summary>基线交易持仓 K 线数量。</summary>
        public int? HoldingBars { get; }

        /// <summary>持仓期间按保守 OHLC 顺序确认的最大有利波动 R。</summary>
        public double? MaxFavorableExcursionR { get; }

        /// <summary>持仓期间按保守 OHLC 顺序确认的最大不利波动 R。</summary>
        public double? MaxAdverseExcursionR { get; }
    }
}
