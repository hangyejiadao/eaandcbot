namespace MacdRsiDivergence.Core
{
    /// <summary>
    /// 核心层·摆动点检测：判断某根 K 线是否为摆动高点/低点。
    /// 判定口径：严格大于（高点）/严格小于（低点）左右两侧全部 K 线，
    /// 出现相等值按非摆动点处理；调用方保证下标的左右邻域完整且均为已收盘 K 线。
    /// </summary>
    public static class PivotDetector
    {
        /// <summary>判断指定下标是否为摆动高点。</summary>
        /// <param name="data">数据源。</param>
        /// <param name="index">待判断的 K 线下标。</param>
        /// <param name="leftBars">左侧确认根数。</param>
        /// <param name="rightBars">右侧确认根数。</param>
        /// <returns>是摆动高点返回 true。</returns>
        public static bool IsPivotHigh(IDivergenceDataSource data, int index, int leftBars, int rightBars)
        {
            double center = data.GetHigh(index);
            for (int i = 1; i <= leftBars; i++)
            {
                if (data.GetHigh(index - i) >= center)
                    return false;
            }
            for (int i = 1; i <= rightBars; i++)
            {
                if (data.GetHigh(index + i) >= center)
                    return false;
            }
            return true;
        }

        /// <summary>判断指定下标是否为摆动低点。</summary>
        /// <param name="data">数据源。</param>
        /// <param name="index">待判断的 K 线下标。</param>
        /// <param name="leftBars">左侧确认根数。</param>
        /// <param name="rightBars">右侧确认根数。</param>
        /// <returns>是摆动低点返回 true。</returns>
        public static bool IsPivotLow(IDivergenceDataSource data, int index, int leftBars, int rightBars)
        {
            double center = data.GetLow(index);
            for (int i = 1; i <= leftBars; i++)
            {
                if (data.GetLow(index - i) <= center)
                    return false;
            }
            for (int i = 1; i <= rightBars; i++)
            {
                if (data.GetLow(index + i) <= center)
                    return false;
            }
            return true;
        }
    }
}
