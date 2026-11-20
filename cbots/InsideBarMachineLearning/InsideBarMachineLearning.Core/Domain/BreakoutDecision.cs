namespace InsideBarMachineLearning.Core.Domain
{
    /// <summary>表示状态机对一根已收盘 K 线的突破评估结果。</summary>
    public sealed class BreakoutDecision
    {
        /// <summary>创建突破评估结果。</summary>
        /// <param name="outcome">突破结果类型。</param>
        /// <param name="signalIdentity">关联的孕线事件标识；没有活动事件时为 null。</param>
        /// <param name="reason">用于日志和测试的确定性原因。</param>
        public BreakoutDecision(BreakoutOutcome outcome, string? signalIdentity, string reason)
        {
            Outcome = outcome;
            SignalIdentity = signalIdentity;
            Reason = reason;
        }

        /// <summary>突破结果类型。</summary>
        public BreakoutOutcome Outcome { get; }

        /// <summary>关联的孕线事件唯一标识。</summary>
        public string? SignalIdentity { get; }

        /// <summary>结果产生原因。</summary>
        public string Reason { get; }
    }
}
