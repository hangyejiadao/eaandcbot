using System;
using System.Collections.Generic;

namespace GoldTrendRsiScalperBot.Core
{
    /// <summary>
    /// 剥头皮策略所需的纯计算技术指标库（Wilder RSI、Wilder ATR、EMA），
    /// 与 Python 研究端保持完全一致的递推数学口径。
    /// </summary>
    public static class ScalperIndicators
    {
        /// <summary>
        /// 计算已收盘 K 线序列最新一根的 Wilder RSI 数值。
        /// </summary>
        /// <param name="bars">按时间升序排列的已收盘 K 线。</param>
        /// <param name="period">RSI 计算周期。</param>
        /// <param name="rsiValue">输出最新 RSI 值（0 到 100）。</param>
        /// <returns>样本足够且数据有效时返回 true。</returns>
        public static bool TryComputeLatestRsi(
            IReadOnlyList<ClosedBarSnapshot> bars,
            int period,
            out double rsiValue)
        {
            rsiValue = 50.0;
            if (bars == null || period < 2 || bars.Count <= period)
                return false;

            double gainSum = 0.0;
            double lossSum = 0.0;
            for (var i = 1; i <= period; i++)
            {
                var diff = bars[i].Close - bars[i - 1].Close;
                if (double.IsNaN(diff) || double.IsInfinity(diff))
                    return false;
                if (diff > 0.0) gainSum += diff;
                else lossSum += -diff;
            }

            var avgGain = gainSum / period;
            var avgLoss = lossSum / period;

            for (var i = period + 1; i < bars.Count; i++)
            {
                var diff = bars[i].Close - bars[i - 1].Close;
                if (double.IsNaN(diff) || double.IsInfinity(diff))
                    return false;
                var g = diff > 0.0 ? diff : 0.0;
                var l = diff < 0.0 ? -diff : 0.0;
                avgGain = (avgGain * (period - 1) + g) / period;
                avgLoss = (avgLoss * (period - 1) + l) / period;
            }

            var rs = avgGain / Math.Max(avgLoss, 1e-12);
            rsiValue = 100.0 - 100.0 / (1.0 + rs);
            return !double.IsNaN(rsiValue) && !double.IsInfinity(rsiValue);
        }

        /// <summary>
        /// 计算已收盘 K 线序列最新一根的 Wilder ATR 价格差。
        /// </summary>
        /// <param name="bars">按时间升序排列的已收盘 K 线。</param>
        /// <param name="period">ATR 周期。</param>
        /// <param name="atrPrice">输出最新 ATR 值。</param>
        /// <returns>样本足够且有效时返回 true。</returns>
        public static bool TryComputeLatestAtr(
            IReadOnlyList<ClosedBarSnapshot> bars,
            int period,
            out double atrPrice)
        {
            atrPrice = 0.0;
            if (bars == null || period < 2 || bars.Count < period)
                return false;

            double trSum = 0.0;
            for (var i = 0; i < period; i++)
            {
                var tr = i == 0
                    ? bars[0].High - bars[0].Low
                    : ComputeTrueRange(bars[i].High, bars[i].Low, bars[i - 1].Close);
                if (double.IsNaN(tr) || tr < 0.0)
                    return false;
                trSum += tr;
            }

            var atr = trSum / period;
            for (var i = period; i < bars.Count; i++)
            {
                var tr = ComputeTrueRange(bars[i].High, bars[i].Low, bars[i - 1].Close);
                if (double.IsNaN(tr) || tr < 0.0)
                    return false;
                atr = (atr * (period - 1) + tr) / period;
            }

            atrPrice = atr;
            return !double.IsNaN(atr) && !double.IsInfinity(atr) && atr > 0.0;
        }

        /// <summary>
        /// 基于已收盘 1 小时 K 线序列计算最新 H1 趋势方向（快慢 EMA）与 ATR 基点波动率。
        /// </summary>
        /// <param name="closedH1Bars">按时间升序排列的已收盘 1 小时 K 线。</param>
        /// <param name="fastPeriod">快线 EMA 周期。</param>
        /// <param name="slowPeriod">慢线 EMA 周期。</param>
        /// <param name="atrPeriod">H1 ATR 周期。</param>
        /// <param name="trendDirection">输出趋势方向（+1 多 / -1 空 / 0 中性）。</param>
        /// <param name="atrBps">输出 H1 ATR 基点比例。</param>
        /// <returns>成功计算两项指标时返回 true。</returns>
        public static bool TryComputeH1Regime(
            IReadOnlyList<ClosedBarSnapshot> closedH1Bars,
            int fastPeriod,
            int slowPeriod,
            int atrPeriod,
            out int trendDirection,
            out double atrBps)
        {
            trendDirection = 0;
            atrBps = 0.0;
            if (closedH1Bars == null || closedH1Bars.Count < Math.Max(slowPeriod, atrPeriod))
                return false;

            var alphaFast = 2.0 / (fastPeriod + 1.0);
            var alphaSlow = 2.0 / (slowPeriod + 1.0);
            var emaFast = closedH1Bars[0].Close;
            var emaSlow = closedH1Bars[0].Close;
            if (!IsValidPositive(emaFast))
                return false;

            for (var i = 1; i < closedH1Bars.Count; i++)
            {
                var c = closedH1Bars[i].Close;
                if (!IsValidPositive(c))
                    return false;
                emaFast = alphaFast * c + (1.0 - alphaFast) * emaFast;
                emaSlow = alphaSlow * c + (1.0 - alphaSlow) * emaSlow;
            }

            if (!TryComputeLatestAtr(closedH1Bars, atrPeriod, out var h1Atr))
                return false;

            var latestClose = closedH1Bars[closedH1Bars.Count - 1].Close;
            atrBps = h1Atr / latestClose * 10000.0;
            trendDirection = emaFast > emaSlow ? 1 : (emaFast < emaSlow ? -1 : 0);
            return !double.IsNaN(atrBps) && !double.IsInfinity(atrBps);
        }

        /// <summary>
        /// 计算单根 K 线真实波幅 (True Range)。
        /// </summary>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="previousClose">前收盘价。</param>
        /// <returns>真实波幅。</returns>
        public static double ComputeTrueRange(double high, double low, double previousClose)
        {
            return Math.Max(high - low, Math.Max(Math.Abs(high - previousClose), Math.Abs(low - previousClose)));
        }

        /// <summary>
        /// 校验正有限浮点数。
        /// </summary>
        /// <param name="v">输入数值。</param>
        /// <returns>大于 0 且有限返回 true。</returns>
        private static bool IsValidPositive(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v) && v > 0.0;
        }
    }
}
