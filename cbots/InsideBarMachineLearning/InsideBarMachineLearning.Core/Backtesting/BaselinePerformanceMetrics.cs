using System;
using System.Collections.Generic;

namespace InsideBarMachineLearning.Core.Backtesting
{
    /// <summary>汇总规则基线完成交易的净收益和风险指标。</summary>
    public sealed class BaselinePerformanceMetrics
    {
        /// <summary>创建规则基线表现指标。</summary>
        /// <param name="tradeCount">完成交易数量。</param>
        /// <param name="winningTrades">净盈利交易数量。</param>
        /// <param name="totalNetPips">总净 pip。</param>
        /// <param name="averageNetPips">平均每笔净 pip。</param>
        /// <param name="averageNetR">平均每笔净 R。</param>
        /// <param name="profitFactor">Profit Factor。</param>
        /// <param name="maximumDrawdownPips">按交易序列计算的最大回撤 pip。</param>
        public BaselinePerformanceMetrics(
            int tradeCount,
            int winningTrades,
            double totalNetPips,
            double averageNetPips,
            double averageNetR,
            double profitFactor,
            double maximumDrawdownPips)
        {
            TradeCount = tradeCount;
            WinningTrades = winningTrades;
            TotalNetPips = totalNetPips;
            AverageNetPips = averageNetPips;
            AverageNetR = averageNetR;
            ProfitFactor = profitFactor;
            MaximumDrawdownPips = maximumDrawdownPips;
        }

        /// <summary>完成交易数量。</summary>
        public int TradeCount { get; }

        /// <summary>净盈利交易数量。</summary>
        public int WinningTrades { get; }

        /// <summary>胜率百分比。</summary>
        public double WinRatePercent
        {
            get { return TradeCount == 0 ? 0 : WinningTrades * 100.0 / TradeCount; }
        }

        /// <summary>总净 pip。</summary>
        public double TotalNetPips { get; }

        /// <summary>平均每笔净 pip。</summary>
        public double AverageNetPips { get; }

        /// <summary>平均每笔净 R。</summary>
        public double AverageNetR { get; }

        /// <summary>总盈利除以总亏损绝对值。</summary>
        public double ProfitFactor { get; }

        /// <summary>按完成交易序列计算的最大回撤 pip。</summary>
        public double MaximumDrawdownPips { get; }

        /// <summary>从完成交易列表计算表现指标。</summary>
        /// <param name="trades">按退出时间排序的完成交易。</param>
        /// <returns>规则基线表现指标。</returns>
        public static BaselinePerformanceMetrics Calculate(IReadOnlyList<BaselineTrade> trades)
        {
            if (trades == null)
                throw new ArgumentNullException(nameof(trades));

            var wins = 0;
            var totalPips = 0.0;
            var totalR = 0.0;
            var grossProfit = 0.0;
            var grossLoss = 0.0;
            var equityPips = 0.0;
            var peakPips = 0.0;
            var maximumDrawdown = 0.0;

            foreach (var trade in trades)
            {
                totalPips += trade.NetPips;
                totalR += trade.NetR;
                equityPips += trade.NetPips;

                if (trade.NetPips > 0)
                {
                    wins++;
                    grossProfit += trade.NetPips;
                }
                else if (trade.NetPips < 0)
                {
                    grossLoss += -trade.NetPips;
                }

                peakPips = Math.Max(peakPips, equityPips);
                maximumDrawdown = Math.Max(maximumDrawdown, peakPips - equityPips);
            }

            var count = trades.Count;
            var profitFactor = grossLoss == 0
                ? (grossProfit > 0 ? double.PositiveInfinity : 0)
                : grossProfit / grossLoss;

            return new BaselinePerformanceMetrics(
                count,
                wins,
                totalPips,
                count == 0 ? 0 : totalPips / count,
                count == 0 ? 0 : totalR / count,
                profitFactor,
                maximumDrawdown);
        }
    }
}
