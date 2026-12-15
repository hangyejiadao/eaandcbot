using System;
using System.Collections.Generic;

namespace GoldAsianBreakoutBot.Core
{
    /// <summary>
    /// 基于已收盘 1 小时 K 线序列的 Wilder ATR 及其基点波动率 (ATR / Close * 10000) 计算器。
    /// 与 Python 研究管线中的 compute_atr 保持完全一致的递推口径，且严格只读取已收盘 H1 K 线。
    /// </summary>
    public static class H1AtrCalculator
    {
        /// <summary>
        /// 计算已收盘 H1 K 线序列最新一根柱子的 ATR 基点波动率（bps）。
        /// </summary>
        /// <param name="closedH1Bars">按时间升序排列的已收盘 H1 K 线集合。</param>
        /// <param name="period">Wilder ATR 计算周期。</param>
        /// <param name="atrBps">成功时返回最新已收盘 H1 K 线的 ATR 基点值。</param>
        /// <returns>K 线数量足够且价格有效时返回 true，否则返回 false。</returns>
        public static bool TryComputeLatestAtrBps(
            IReadOnlyList<ClosedBarSnapshot> closedH1Bars,
            int period,
            out double atrBps)
        {
            atrBps = 0.0;
            if (closedH1Bars == null || period < 2 || closedH1Bars.Count < period)
                return false;

            var count = closedH1Bars.Count;
            double trSum = 0.0;
            for (var i = 0; i < period; i++)
            {
                var bar = closedH1Bars[i];
                var tr = i == 0
                    ? bar.High - bar.Low
                    : ComputeTrueRange(bar.High, bar.Low, closedH1Bars[i - 1].Close);
                if (!IsValidPositivePrice(bar.Close) || double.IsNaN(tr) || tr < 0.0)
                    return false;
                trSum += tr;
            }

            var atr = trSum / period;
            for (var i = period; i < count; i++)
            {
                var bar = closedH1Bars[i];
                if (!IsValidPositivePrice(bar.Close))
                    return false;
                var tr = ComputeTrueRange(bar.High, bar.Low, closedH1Bars[i - 1].Close);
                if (double.IsNaN(tr) || tr < 0.0)
                    return false;
                atr = (atr * (period - 1) + tr) / period;
            }

            var latestClose = closedH1Bars[count - 1].Close;
            if (!IsValidPositivePrice(latestClose) || double.IsNaN(atr) || double.IsInfinity(atr))
                return false;

            atrBps = atr / latestClose * 10000.0;
            return true;
        }

        /// <summary>
        /// 计算单根 K 线的真实波幅 (True Range)。
        /// </summary>
        /// <param name="high">当前 K 线最高价。</param>
        /// <param name="low">当前 K 线最低价。</param>
        /// <param name="previousClose">前一根 K 线收盘价。</param>
        /// <returns>真实波幅价格差。</returns>
        public static double ComputeTrueRange(double high, double low, double previousClose)
        {
            var hl = high - low;
            var hc = Math.Abs(high - previousClose);
            var lc = Math.Abs(low - previousClose);
            return Math.Max(hl, Math.Max(hc, lc));
        }

        /// <summary>
        /// 校验价格是否为正有限浮点数。
        /// </summary>
        /// <param name="price">待校验价格。</param>
        /// <returns>大于 0 且有限时返回 true。</returns>
        private static bool IsValidPositivePrice(double price)
        {
            return !double.IsNaN(price) && !double.IsInfinity(price) && price > 0.0;
        }
    }
}
