using System.Collections.Generic;

namespace InsideBarMachineLearning.Core.Dataset
{
    /// <summary>汇总样本生成数量、排除原因和有效样本。</summary>
    public sealed class DatasetGenerationResult
    {
        private readonly List<InsideBarSample> _samples = new List<InsideBarSample>();

        /// <summary>按原始母线事件分组后的严格孕线事件数量。</summary>
        public int RawEventCount { get; internal set; }

        /// <summary>因特征历史不足或特征异常而排除的事件数量。</summary>
        public int InvalidFeatureCount { get; internal set; }

        /// <summary>成功生成特征和标签质量状态的样本。</summary>
        public IReadOnlyList<InsideBarSample> Samples
        {
            get { return _samples; }
        }

        /// <summary>向结果添加一个完整样本。</summary>
        /// <param name="sample">完整孕线样本。</param>
        internal void AddSample(InsideBarSample sample)
        {
            _samples.Add(sample);
        }
    }
}
