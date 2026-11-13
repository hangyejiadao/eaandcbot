using cAlgo.API;

namespace MacdRsiDivergence.Core
{
    /// <summary>
    /// 适配层：把 cTrader 的四条 DataSeries（高、低、MACD 主线、RSI）适配为核心层的数据接口。
    /// 指标与机器人共用本类，各自传入自己创建的指标输出序列即可。
    /// </summary>
    public sealed class DataSeriesDataSource : IDivergenceDataSource
    {
        private readonly DataSeries _high;
        private readonly DataSeries _low;
        private readonly DataSeries _macd;
        private readonly DataSeries _rsi;

        /// <summary>用四条平台序列构造数据源。</summary>
        /// <param name="high">最高价序列（Bars.HighPrices）。</param>
        /// <param name="low">最低价序列（Bars.LowPrices）。</param>
        /// <param name="macd">MACD 主线输出序列。</param>
        /// <param name="rsi">RSI 输出序列。</param>
        public DataSeriesDataSource(DataSeries high, DataSeries low, DataSeries macd, DataSeries rsi)
        {
            _high = high;
            _low = low;
            _macd = macd;
            _rsi = rsi;
        }

        /// <summary>读取指定下标 K 线的最高价。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>最高价。</returns>
        public double GetHigh(int index)
        {
            return _high[index];
        }

        /// <summary>读取指定下标 K 线的最低价。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>最低价。</returns>
        public double GetLow(int index)
        {
            return _low[index];
        }

        /// <summary>读取指定下标的 MACD 主线值。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>MACD 主线值。</returns>
        public double GetMacd(int index)
        {
            return _macd[index];
        }

        /// <summary>读取指定下标的 RSI 值。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>RSI 值。</returns>
        public double GetRsi(int index)
        {
            return _rsi[index];
        }
    }
}
