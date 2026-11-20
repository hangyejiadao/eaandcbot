using System;

namespace InsideBarMachineLearning.Core.Domain
{
    /// <summary>表示一根已经收盘且可安全用于规则计算的 K 线快照。</summary>
    public sealed class CandleSnapshot
    {
        /// <summary>创建不可变的已收盘 K 线快照。</summary>
        /// <param name="openTimeUtc">K 线 UTC 开盘时间。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        public CandleSnapshot(DateTime openTimeUtc, double open, double high, double low, double close)
        {
            OpenTimeUtc = openTimeUtc;
            Open = open;
            High = high;
            Low = low;
            Close = close;
        }

        /// <summary>K 线 UTC 开盘时间。</summary>
        public DateTime OpenTimeUtc { get; }

        /// <summary>开盘价。</summary>
        public double Open { get; }

        /// <summary>最高价。</summary>
        public double High { get; }

        /// <summary>最低价。</summary>
        public double Low { get; }

        /// <summary>收盘价。</summary>
        public double Close { get; }
    }
}
