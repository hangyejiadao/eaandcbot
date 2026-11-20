using System.Collections.Generic;

namespace InsideBarMachineLearning.Core.Backtesting
{
    /// <summary>汇总规则基线回测的信号、拒绝和交易结果。</summary>
    public sealed class BaselineBacktestResult
    {
        private readonly List<BaselineTrade> _trades = new List<BaselineTrade>();
        private readonly List<string> _eligibleSignalIdentities = new List<string>();
        private readonly List<string> _rejectedSignalIdentities = new List<string>();

        /// <summary>不考虑状态机是否可交易而检测到的全部严格孕线数量。</summary>
        public int RawPatternCount { get; internal set; }

        /// <summary>状态机空闲且 ATR 已预热时成功建立的孕线事件数量。</summary>
        public int PatternCount { get; internal set; }

        /// <summary>单向突破事件数量。</summary>
        public int DirectionalBreakoutCount { get; internal set; }

        /// <summary>同根双向突破事件数量。</summary>
        public int AmbiguousBreakoutCount { get; internal set; }

        /// <summary>等待窗口过期事件数量。</summary>
        public int ExpiredEventCount { get; internal set; }

        /// <summary>由于点差或净盈亏比不满足而拒绝的交易数量。</summary>
        public int RejectedTradeCount { get; internal set; }

        /// <summary>已经完成的规则基线交易。</summary>
        public IReadOnlyList<BaselineTrade> Trades
        {
            get { return _trades; }
        }

        /// <summary>状态机成功建立的基线可交易事件标识。</summary>
        public IReadOnlyList<string> EligibleSignalIdentities
        {
            get { return _eligibleSignalIdentities; }
        }

        /// <summary>方向突破后被点差或净盈亏比拒绝的事件标识。</summary>
        public IReadOnlyList<string> RejectedSignalIdentities
        {
            get { return _rejectedSignalIdentities; }
        }

        /// <summary>向结果中添加一笔已完成交易。</summary>
        /// <param name="trade">已完成交易。</param>
        internal void AddTrade(BaselineTrade trade)
        {
            _trades.Add(trade);
        }

        /// <summary>记录一个状态机可建立的孕线事件。</summary>
        /// <param name="signalIdentity">孕线事件唯一标识。</param>
        internal void AddEligibleSignal(string signalIdentity)
        {
            _eligibleSignalIdentities.Add(signalIdentity);
        }

        /// <summary>记录一个被交易成本或风控拒绝的方向事件。</summary>
        /// <param name="signalIdentity">孕线事件唯一标识。</param>
        internal void AddRejectedSignal(string signalIdentity)
        {
            _rejectedSignalIdentities.Add(signalIdentity);
        }
    }
}
