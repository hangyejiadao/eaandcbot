using Microsoft.ML.Data;
using InsideBarMachineLearning.Core.Features;

namespace InsideBarMachineLearning.QualityTraining
{
    /// <summary>定义成本后盈利质量模型的输入。</summary>
    public sealed class QualityModelInput
    {
        /// <summary>交易扣除成本后是否盈利。</summary>
        public bool Label { get; set; }

        /// <summary>按当前 FeatureSchema 固定顺序排列的特征。</summary>
        [VectorType(FeatureSchema.Count)]
        public float[] Features { get; set; } = new float[FeatureSchema.Count];
    }

    /// <summary>定义成本后盈利质量模型的输出。</summary>
    public sealed class QualityPrediction
    {
        /// <summary>预测为成本后盈利交易的概率。</summary>
        [ColumnName("Probability")]
        public float Probability { get; set; }

        /// <summary>按 0.5 默认阈值生成的预测类别。</summary>
        [ColumnName("PredictedLabel")]
        public bool PredictedLabel { get; set; }
    }
}
