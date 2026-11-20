namespace InsideBarMachineLearning.Core.Domain
{
    /// <summary>规则基线从孕线候选到平仓冷却的确定性状态。</summary>
    public enum BaselineState
    {
        /// <summary>没有活动事件或仓位。</summary>
        Idle,

        /// <summary>孕线事件已经建立，正在等待突破。</summary>
        WaitingForBreakout,

        /// <summary>已经得到唯一方向突破，等待订单执行结果。</summary>
        BreakoutReady,

        /// <summary>策略仓位已经确认建立。</summary>
        PositionOpen,

        /// <summary>事件结束后等待至少一根完整 K 线。</summary>
        Cooldown
    }

    /// <summary>孕线事件的突破评估结果。</summary>
    public enum BreakoutOutcome
    {
        /// <summary>当前 K 线没有形成事件结果。</summary>
        None,

        /// <summary>只触及向上突破边界。</summary>
        Up,

        /// <summary>只触及向下突破边界。</summary>
        Down,

        /// <summary>同一根 OHLC K 线同时覆盖上下边界。</summary>
        Ambiguous,

        /// <summary>事件超过最大等待窗口。</summary>
        Expired,

        /// <summary>输入数据或调用状态不合法。</summary>
        Invalid
    }
}
