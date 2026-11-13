using System;

namespace MacdRsiDivergence.Core
{
    /// <summary>
    /// 核心层·背离判定：评估一对同类摆动点是否构成背离（全部为严格比较，相等一律按不背离处理）：
    /// 常规底背离 = 价格新低更低且指标新低抬高；常规顶背离 = 价格新高更高且指标新高降低；
    /// 隐藏底背离 = 价格新低抬高且指标新低降低；隐藏顶背离 = 价格新高降低且指标新高抬高。
    /// 纯函数：不持有状态，同样的输入永远得到同样的类型码。
    /// </summary>
    public static class DivergenceEvaluator
    {
        /// <summary>评估一对同类摆动点是否构成背离。</summary>
        /// <param name="data">数据源。</param>
        /// <param name="bullish">true = 在摆动低点上找底背离；false = 在摆动高点上找顶背离。</param>
        /// <param name="newerPivot">较新的摆动点下标（信号位置）。</param>
        /// <param name="olderPivot">较旧的摆动点下标。</param>
        /// <param name="settings">背离检测参数。</param>
        /// <returns>类型码：0 = 无背离；1 = 仅 MACD；2 = 仅 RSI；3 = 双指标共振；隐藏背离加 10；要求共振时非 3（或 13）返回 0。</returns>
        public static int EvaluatePair(IDivergenceDataSource data, bool bullish, int newerPivot, int olderPivot, DivergenceSettings settings)
        {
            double macdNewer = data.GetMacd(newerPivot);
            double macdOlder = data.GetMacd(olderPivot);
            double rsiNewer = data.GetRsi(newerPivot);
            double rsiOlder = data.GetRsi(olderPivot);
            if (double.IsNaN(macdNewer) || double.IsNaN(macdOlder) || double.IsNaN(rsiNewer) || double.IsNaN(rsiOlder))
                return 0;

            bool macdDiverges = false;
            bool rsiDiverges = false;
            bool hidden = false;
            if (bullish)
            {
                double priceNewer = data.GetLow(newerPivot);
                double priceOlder = data.GetLow(olderPivot);
                if (priceNewer < priceOlder)
                {
                    macdDiverges = macdNewer > macdOlder;
                    rsiDiverges = rsiNewer > rsiOlder;
                }
                else if (priceNewer > priceOlder && settings.IncludeHidden)
                {
                    hidden = true;
                    macdDiverges = macdNewer < macdOlder;
                    rsiDiverges = rsiNewer < rsiOlder;
                }
            }
            else
            {
                double priceNewer = data.GetHigh(newerPivot);
                double priceOlder = data.GetHigh(olderPivot);
                if (priceNewer > priceOlder)
                {
                    macdDiverges = macdNewer < macdOlder;
                    rsiDiverges = rsiNewer < rsiOlder;
                }
                else if (priceNewer < priceOlder && settings.IncludeHidden)
                {
                    hidden = true;
                    macdDiverges = macdNewer > macdOlder;
                    rsiDiverges = rsiNewer > rsiOlder;
                }
            }

            int code = 0;
            if (macdDiverges)
                code += 1;
            if (rsiDiverges)
                code += 2;
            if (code == 0)
                return 0;
            if (settings.RequireBoth && code != 3)
                return 0;
            if (hidden)
                code += 10;
            return code;
        }
    }
}
