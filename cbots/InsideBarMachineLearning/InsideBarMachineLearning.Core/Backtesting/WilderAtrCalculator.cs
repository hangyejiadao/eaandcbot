using System;
using System.Collections.Generic;

namespace InsideBarMachineLearning.Core.Backtesting
{
    /// <summary>使用已收盘 K 线计算不引用未来数据的 Wilder ATR。</summary>
    public static class WilderAtrCalculator
    {
        /// <summary>计算每根回测 K 线对应的 Wilder ATR。</summary>
        /// <param name="bars">按时间升序排列的回测 K 线。</param>
        /// <param name="period">ATR 周期。</param>
        /// <returns>与输入等长的 ATR 数组，预热位置为 null。</returns>
        public static double?[] Calculate(IReadOnlyList<BaselineBar> bars, int period)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));
            if (period < 1)
                throw new ArgumentOutOfRangeException(nameof(period));

            var result = new double?[bars.Count];
            if (bars.Count == 0)
                return result;

            var trueRanges = new double[bars.Count];
            for (var index = 0; index < bars.Count; index++)
            {
                var candle = bars[index].Candle;
                if (index == 0)
                {
                    trueRanges[index] = candle.High - candle.Low;
                    continue;
                }

                var previousClose = bars[index - 1].Candle.Close;
                trueRanges[index] = Math.Max(
                    candle.High - candle.Low,
                    Math.Max(Math.Abs(candle.High - previousClose), Math.Abs(candle.Low - previousClose)));
            }

            if (bars.Count < period)
                return result;

            var seed = 0.0;
            for (var index = 0; index < period; index++)
                seed += trueRanges[index];

            var atr = seed / period;
            result[period - 1] = atr;
            for (var index = period; index < bars.Count; index++)
            {
                atr = ((atr * (period - 1)) + trueRanges[index]) / period;
                result[index] = atr;
            }

            return result;
        }
    }
}
