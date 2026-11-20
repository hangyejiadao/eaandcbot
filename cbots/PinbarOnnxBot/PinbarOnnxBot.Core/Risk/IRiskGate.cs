namespace PinbarOnnxBot.Core.Risk
{
    /// <summary>定义模型无法绕过的确定性风险门禁。</summary>
    public interface IRiskGate<in TContext>
    {
        /// <summary>检查当前上下文是否允许创建一笔新策略仓位。</summary>
        /// <param name="context">点差、权益、保证金和策略状态上下文。</param>
        /// <returns>全部冻结风险条件通过时返回 true。</returns>
        bool CanOpen(TContext context);
    }
}
