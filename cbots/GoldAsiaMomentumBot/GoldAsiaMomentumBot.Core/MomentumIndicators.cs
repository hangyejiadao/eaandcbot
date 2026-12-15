using System;
using System.Collections.Generic;

namespace GoldAsiaMomentumBot.Core
{
    /// <summary>
    /// 与 Python 研究实验室 1:1 对齐的 Wilder ATR 与 H1 EMA 指标计算器。
    /// 全部输入假定为严格按时间升序排列的已收盘 K 线序列。
    /// </summary>
    public static class MomentumIndicators
    {
        /// <summary>
        /// 计算全序列 Wilder ATR，前期不足 period 根处为 double.NaN。
        /// </summary>
        /// <param name="bars">升序已收盘 K 线序列。</param>
        /// <param name="period">ATR 周期。</param>
        /// <returns>与输入等长的 ATR 数组。</returns>
        public static double[] ComputeAtrSeries(IReadOnlyList<ClosedBarSnapshot> bars, int period)
        {
            var n = bars.Count;
            var atr = new double[n];
            for (var i = 0; i < n; i++)
                atr[i] = double.NaN;

            if (n < period || period < 2)
                return atr;

            var tr = new double[n];
            tr[0] = Math.Max(0.0, bars[0].High - bars[0].Low);
            for (var i = 1; i < n; i++)
            {
                var hl = bars[i].High - bars[i].Low;
                var hc = Math.Abs(bars[i].High - bars[i - 1].Close);
                var lc = Math.Abs(bars[i].Low - bars[i - 1].Close);
                tr[i] = Math.Max(hl, Math.Max(hc, lc));
            }

            var sum = 0.0;
            for (var i = 0; i < period; i++)
                sum += tr[i];

            atr[period - 1] = sum / period;
            for (var i = period; i < n; i++)
                atr[i] = (atr[i - 1] * (period - 1) + tr[i]) / period;

            return atr;
        }

        /// <summary>
        /// 计算全序列标准 EMA（首值锚定第 0 根收盘价，alpha = 2 / (period + 1)）。
        /// </summary>
        /// <param name="values">输入数值序列。</param>
        /// <param name="period">EMA 周期。</param>
        /// <returns>与输入等长的 EMA 数组。</returns>
        public static double[] ComputeEmaSeries(IReadOnlyList<double> values, int period)
        {
            var n = values.Count;
            var ema = new double[n];
            if (n == 0) return ema;

            var alpha = 2.0 / (period + 1.0);
            ema[0] = values[0];
            for (var i = 1; i < n; i++)
                ema[i] = alpha * values[i] + (1.0 - alpha) * ema[i - 1];

            return ema;
        }

        /// <summary>
        /// 获取输入序列最后一根已收盘 K 线的 Wilder ATR 值。
        /// </summary>
        /// <param name="bars">已收盘 K 线窗口。</param>
        /// <param name="period">ATR 周期。</param>
        /// <param name="atrPrice">输出最新 ATR 价格差。</param>
        /// <returns>有效就绪返回 true。</returns>
        public static bool TryComputeLatestAtr(IReadOnlyList<ClosedBarSnapshot> bars, int period, out double atrPrice)
        {
            atrPrice = 0.0;
            if (bars.Count < period) return false;

            var series = ComputeAtrSeries(bars, period);
            var last = series[series.Length - 1];
            if (double.IsNaN(last) || double.IsInfinity(last) || last <= 0.0)
                return false;

            atrPrice = last;
            return true;
        }

        /// <summary>
        /// 基于严格已收盘的 H1 K 线窗口计算 H1 EMA 趋势方向与 ATR 基点比例。
        /// </summary>
        /// <param name="closedH1Bars">已收盘 H1 K 线序列。</param>
        /// <param name="fastEmaPeriod">H1 快线 EMA 周期。</param>
        /// <param name="slowEmaPeriod">H1 慢线 EMA 周期。</param>
        /// <param name="atrPeriod">H1 ATR 周期。</param>
        /// <param name="trendDirection">输出趋势方向（+1 多，-1 空，0 中性）。</param>
        /// <param name="atrBps">输出 H1 ATR 占收盘价基点（bps）。</param>
        /// <returns>数据充足且数值有效时返回 true。</returns>
        public static bool TryComputeH1Regime(
            IReadOnlyList<ClosedBarSnapshot> closedH1Bars,
            int fastEmaPeriod,
            int slowEmaPeriod,
            int atrPeriod,
            out int trendDirection,
            out double atrBps)
        {
            trendDirection = 0;
            atrBps = 0.0;

            var minReq = Math.Max(slowEmaPeriod, atrPeriod);
            if (closedH1Bars.Count < minReq)
                return false;

            var closes = new double[closedH1Bars.Count];
            for (var i = 0; i < closedH1Bars.Count; i++)
                closes[i] = closedH1Bars[i].Close;

            var fast = ComputeEmaSeries(closes, fastEmaPeriod);
            var slow = ComputeEmaSeries(closes, slowEmaPeriod);
            var atr = ComputeAtrSeries(closedH1Bars, atrPeriod);

            var last = closedH1Bars.Count - 1;
            var lastClose = closes[last];
            var lastAtr = atr[last];
            if (lastClose <= 0.0 || double.IsNaN(lastAtr) || double.IsInfinity(lastAtr))
                return false;

            trendDirection = fast[last] > slow[last] ? 1 : (fast[last] < slow[last] ? -1 : 0);
            atrBps = lastAtr / lastClose * 10000.0;
            return true;
        }
    }
}
