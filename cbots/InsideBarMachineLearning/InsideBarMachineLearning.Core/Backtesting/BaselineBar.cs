using InsideBarMachineLearning.Core.Domain;

namespace InsideBarMachineLearning.Core.Backtesting
{
    /// <summary>表示带历史点差信息的回测 K 线。</summary>
    public sealed class BaselineBar
    {
        /// <summary>创建规则基线回测 K 线。</summary>
        /// <param name="candle">已收盘 K 线快照。</param>
        /// <param name="spreadPips">该 K 线用于入场过滤的历史点差。</param>
        public BaselineBar(CandleSnapshot candle, double spreadPips)
        {
            Candle = candle;
            SpreadPips = spreadPips;
        }

        /// <summary>已收盘 K 线快照。</summary>
        public CandleSnapshot Candle { get; }

        /// <summary>历史点差，单位为 pip。</summary>
        public double SpreadPips { get; }
    }
}
