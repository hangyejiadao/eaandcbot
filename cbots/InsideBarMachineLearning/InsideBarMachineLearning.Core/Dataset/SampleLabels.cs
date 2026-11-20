namespace InsideBarMachineLearning.Core.Dataset
{
    /// <summary>label-v1 三分类方向编码。</summary>
    public enum DirectionLabel
    {
        /// <summary>观察窗口内先触及向下边界。</summary>
        Down = 0,

        /// <summary>观察窗口内没有触及任何边界。</summary>
        None = 1,

        /// <summary>观察窗口内先触及向上边界。</summary>
        Up = 2
    }

    /// <summary>方向标签的数据质量状态。</summary>
    public enum LabelQuality
    {
        /// <summary>标签唯一且数据完整。</summary>
        Valid,

        /// <summary>同一根 H1 同时覆盖上下边界。</summary>
        Ambiguous,

        /// <summary>数据结束前不足完整观察窗口。</summary>
        InsufficientFuture,

        /// <summary>观察窗口包含无效价格。</summary>
        InvalidPrice,

        /// <summary>异常时间缺口导致顺序不可靠。</summary>
        GapUncertain
    }

    /// <summary>risk-v1 辅助交易质量结果。</summary>
    public enum TradeOutcomeLabel
    {
        /// <summary>固定规则交易净盈利且不是时间退出。</summary>
        Win,

        /// <summary>固定规则交易净亏损且不是时间退出。</summary>
        Loss,

        /// <summary>达到最大持仓 K 线后退出。</summary>
        TimeExit,

        /// <summary>方向触发后被成本或风控拒绝。</summary>
        Rejected,

        /// <summary>样本没有可比较的基线交易。</summary>
        NotApplicable
    }
}
