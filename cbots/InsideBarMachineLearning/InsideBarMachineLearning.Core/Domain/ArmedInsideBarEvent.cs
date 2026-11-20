namespace InsideBarMachineLearning.Core.Domain
{
    /// <summary>表示已经冻结突破边界和失效索引的活动孕线事件。</summary>
    public sealed class ArmedInsideBarEvent
    {
        /// <summary>创建等待突破的孕线事件。</summary>
        /// <param name="pattern">孕线结构。</param>
        /// <param name="upperTriggerPrice">冻结的向上突破触发价。</param>
        /// <param name="lowerTriggerPrice">冻结的向下突破触发价。</param>
        /// <param name="armedBarIndex">第一根孕线索引。</param>
        /// <param name="expiresAfterBarIndex">最后允许评估突破的 K 线索引。</param>
        internal ArmedInsideBarEvent(
            InsideBarPattern pattern,
            double upperTriggerPrice,
            double lowerTriggerPrice,
            int armedBarIndex,
            int expiresAfterBarIndex)
        {
            Pattern = pattern;
            UpperTriggerPrice = upperTriggerPrice;
            LowerTriggerPrice = lowerTriggerPrice;
            ArmedBarIndex = armedBarIndex;
            ExpiresAfterBarIndex = expiresAfterBarIndex;
        }

        /// <summary>事件对应的孕线结构。</summary>
        public InsideBarPattern Pattern { get; }

        /// <summary>冻结的向上突破触发价。</summary>
        public double UpperTriggerPrice { get; }

        /// <summary>冻结的向下突破触发价。</summary>
        public double LowerTriggerPrice { get; }

        /// <summary>第一根孕线索引。</summary>
        public int ArmedBarIndex { get; }

        /// <summary>最后允许评估突破的 K 线索引。</summary>
        public int ExpiresAfterBarIndex { get; }
    }
}
