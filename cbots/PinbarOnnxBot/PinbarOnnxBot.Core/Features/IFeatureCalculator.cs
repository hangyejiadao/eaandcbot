namespace PinbarOnnxBot.Core.Features
{
    /// <summary>定义已收盘行情到冻结特征向量的计算边界。</summary>
    public interface IFeatureCalculator<in TInput>
    {
        /// <summary>从不包含未来数据的输入计算固定顺序特征。</summary>
        /// <param name="input">信号 K 线及此前可用数据。</param>
        /// <returns>按模型契约排列的单精度特征。</returns>
        float[] Calculate(TInput input);
    }
}
