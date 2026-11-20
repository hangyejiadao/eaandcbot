namespace PinbarOnnxBot.Core.Models
{
    /// <summary>定义冻结特征向量到模型分数的本地推理边界。</summary>
    public interface IModelScorer
    {
        /// <summary>对固定顺序的单精度特征向量执行评分。</summary>
        /// <param name="features">按模型契约排列的单精度特征。</param>
        /// <returns>位于冻结输出范围内的模型分数。</returns>
        float Score(float[] features);
    }
}
