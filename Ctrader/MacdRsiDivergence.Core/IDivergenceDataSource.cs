namespace MacdRsiDivergence.Core
{
    /// <summary>
    /// 核心层的数据入口：核心算法只通过本接口按下标读取价格与指标值，
    /// 不依赖任何交易平台类型。平台侧（指标/机器人）负责提供实现（见 DataSeriesDataSource）。
    /// 全部序列使用平台的自然下标（0 = 最早一根 K 线），且调用方保证只读已收盘 K 线区间。
    /// </summary>
    public interface IDivergenceDataSource
    {
        /// <summary>读取指定下标 K 线的最高价。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>最高价。</returns>
        double GetHigh(int index);

        /// <summary>读取指定下标 K 线的最低价。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>最低价。</returns>
        double GetLow(int index);

        /// <summary>读取指定下标的 MACD 主线值（未就绪时为 NaN）。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>MACD 主线值。</returns>
        double GetMacd(int index);

        /// <summary>读取指定下标的 RSI 值（未就绪时为 NaN）。</summary>
        /// <param name="index">K 线下标。</param>
        /// <returns>RSI 值。</returns>
        double GetRsi(int index);
    }
}
