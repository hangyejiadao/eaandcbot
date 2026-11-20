using Microsoft.ML.Data;
using InsideBarMachineLearning.Core.Features;

namespace InsideBarMachineLearning.Training
{
    /// <summary>定义 ML.NET 三分类逻辑回归的训练输入。</summary>
    public sealed class ModelInput
    {
        /// <summary>label-v1 字符串标签。</summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>按当前 FeatureSchema 固定顺序排列的特征。</summary>
        [VectorType(FeatureSchema.Count)]
        public float[] Features { get; set; } = new float[FeatureSchema.Count];
    }

    /// <summary>定义 ML.NET 逻辑回归预测输出。</summary>
    public sealed class ModelPrediction
    {
        /// <summary>映射回字符串的预测标签。</summary>
        public string PredictedLabel { get; set; } = string.Empty;

        /// <summary>各类别原始分数。</summary>
        [VectorType(3)]
        public float[] Score { get; set; } = System.Array.Empty<float>();
    }
}
