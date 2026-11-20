using System;

namespace PinbarOnnxBot.Core.Data
{
    /// <summary>表示从 cTrader 导出的单根 UTC 已收盘行情。</summary>
    public sealed class HistoricalBar
    {
        /// <summary>初始化不可变历史 K 线。</summary>
        /// <param name="openTimeUtc">K 线开盘 UTC 时间。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <param name="tickVolume">平台 Tick Volume。</param>
        public HistoricalBar(DateTime openTimeUtc, double open, double high, double low, double close, long tickVolume)
        {
            OpenTimeUtc = openTimeUtc.Kind == DateTimeKind.Utc
                ? openTimeUtc
                : DateTime.SpecifyKind(openTimeUtc, DateTimeKind.Utc);
            Open = open;
            High = high;
            Low = low;
            Close = close;
            TickVolume = tickVolume;
        }

        /// <summary>K 线开盘 UTC 时间。</summary>
        public DateTime OpenTimeUtc { get; }

        /// <summary>开盘价。</summary>
        public double Open { get; }

        /// <summary>最高价。</summary>
        public double High { get; }

        /// <summary>最低价。</summary>
        public double Low { get; }

        /// <summary>收盘价。</summary>
        public double Close { get; }

        /// <summary>平台 Tick Volume。</summary>
        public long TickVolume { get; }
    }
}
