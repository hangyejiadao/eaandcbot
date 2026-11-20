using System;
using InsideBarMachineLearning.Core.Domain;

namespace InsideBarMachineLearning.Core.Backtesting
{
    /// <summary>表示规则基线回测产生的一笔已完成交易。</summary>
    public sealed class BaselineTrade
    {
        /// <summary>创建已完成回测交易。</summary>
        /// <param name="signalIdentity">来源孕线事件标识。</param>
        /// <param name="direction">突破方向。</param>
        /// <param name="entryTimeUtc">入场 UTC 时间。</param>
        /// <param name="exitTimeUtc">退出 UTC 时间。</param>
        /// <param name="entryPrice">入场价格。</param>
        /// <param name="stopPrice">冻结止损价格。</param>
        /// <param name="targetPrice">固定目标价格。</param>
        /// <param name="exitPrice">实际回测退出价格。</param>
        /// <param name="netPips">扣除成本后的净 pip。</param>
        /// <param name="netR">扣除成本后的净 R 倍数。</param>
        /// <param name="exitReason">退出原因。</param>
        public BaselineTrade(
            string signalIdentity,
            BreakoutOutcome direction,
            DateTime entryTimeUtc,
            DateTime exitTimeUtc,
            double entryPrice,
            double stopPrice,
            double targetPrice,
            double exitPrice,
            double netPips,
            double netR,
            string exitReason)
        {
            SignalIdentity = signalIdentity;
            Direction = direction;
            EntryTimeUtc = entryTimeUtc;
            ExitTimeUtc = exitTimeUtc;
            EntryPrice = entryPrice;
            StopPrice = stopPrice;
            TargetPrice = targetPrice;
            ExitPrice = exitPrice;
            NetPips = netPips;
            NetR = netR;
            ExitReason = exitReason;
        }

        /// <summary>来源孕线事件标识。</summary>
        public string SignalIdentity { get; }

        /// <summary>交易方向。</summary>
        public BreakoutOutcome Direction { get; }

        /// <summary>入场 UTC 时间。</summary>
        public DateTime EntryTimeUtc { get; }

        /// <summary>退出 UTC 时间。</summary>
        public DateTime ExitTimeUtc { get; }

        /// <summary>入场价格。</summary>
        public double EntryPrice { get; }

        /// <summary>冻结止损价格。</summary>
        public double StopPrice { get; }

        /// <summary>固定目标价格。</summary>
        public double TargetPrice { get; }

        /// <summary>退出价格。</summary>
        public double ExitPrice { get; }

        /// <summary>扣除点差、佣金和滑点后的净 pip。</summary>
        public double NetPips { get; }

        /// <summary>扣除成本后的净 R 倍数。</summary>
        public double NetR { get; }

        /// <summary>止损、目标或时间退出原因。</summary>
        public string ExitReason { get; }
    }
}
