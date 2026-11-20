using System;
using cAlgo.API;

namespace cAlgo.Robots.StochasticBollinger
{
    /// <summary>策略信号方向。</summary>
    internal enum SignalDirection
    {
        None,
        Long,
        Short
    }

    /// <summary>策略状态机状态。</summary>
    internal enum StrategyState
    {
        Idle,
        Armed,
        Confirmed,
        Open,
        Cooldown,
        Protection
    }

    /// <summary>等待布林带中轨确认的随机指标信号快照。</summary>
    internal sealed class SignalSnapshot
    {
        /// <summary>信号方向。</summary>
        public SignalDirection Direction { get; set; }

        /// <summary>随机交叉 K 线的 UTC 时间。</summary>
        public DateTime SignalBarTime { get; set; }

        /// <summary>随机交叉 K 线索引。</summary>
        public int SignalBarIndex { get; set; }

        /// <summary>信号允许等待确认的最后 K 线索引。</summary>
        public int ExpiresAfterBarIndex { get; set; }

        /// <summary>用于防止重复执行的信号唯一标识。</summary>
        public string Identity { get; set; }
    }

    /// <summary>中轨确认后冻结的交易计划。</summary>
    internal sealed class TradePlan
    {
        /// <summary>计划交易方向。</summary>
        public SignalDirection Direction { get; set; }

        /// <summary>中轨确认 K 线的 UTC 时间。</summary>
        public DateTime ConfirmationBarTime { get; set; }

        /// <summary>冻结的绝对止损价格。</summary>
        public double StopLossPrice { get; set; }

        /// <summary>冻结的绝对止盈价格。</summary>
        public double TakeProfitPrice { get; set; }

        /// <summary>来源信号的唯一标识。</summary>
        public string SignalIdentity { get; set; }

        /// <summary>将策略信号方向转换为 cTrader 交易方向。</summary>
        public TradeType TradeType
        {
            get { return Direction == SignalDirection.Long ? TradeType.Buy : TradeType.Sell; }
        }
    }
}
