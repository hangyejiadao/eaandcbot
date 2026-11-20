using System;
using System.Collections.Generic;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Patterns;

namespace PinbarOnnxBot.Core.Features
{
    /// <summary>定义首版 Pinbar 模型特征的版本与固定顺序。</summary>
    public static class PinbarFeatureSchema
    {
        /// <summary>首版特征合同版本。</summary>
        public const string Version = "pinbar-features-v1";

        /// <summary>ONNX 输入使用的固定字段顺序。</summary>
        public static readonly IReadOnlyList<string> OrderedNames = new[]
        {
            "body_atr",
            "lower_shadow_ratio",
            "upper_shadow_ratio",
            "is_bull_pin",
            "is_bear_pin",
            "atr14",
            "adx14",
            "rsi14",
            "plus_di_14",
            "minus_di_14",
            "ma20_slope_atr",
            "close_ma20_distance_atr"
        };
    }

    /// <summary>表示单根已收盘 K 线的固定顺序特征。</summary>
    public sealed class PinbarFeatureVector
    {
        /// <summary>初始化不可变特征向量。</summary>
        /// <param name="values">按 PinbarFeatureSchema.OrderedNames 排列的双精度值。</param>
        public PinbarFeatureVector(IReadOnlyList<double> values)
        {
            Values = values ?? throw new ArgumentNullException(nameof(values));
            if (values.Count != PinbarFeatureSchema.OrderedNames.Count)
                throw new ArgumentException("Feature count does not match the frozen schema.", nameof(values));
        }

        /// <summary>按冻结顺序保存的双精度特征。</summary>
        public IReadOnlyList<double> Values { get; }

        /// <summary>将有限双精度特征转换为 ONNX 使用的 float32。</summary>
        /// <returns>按冻结顺序排列的新 float32 数组。</returns>
        public float[] ToFloat32()
        {
            var result = new float[Values.Count];
            for (var index = 0; index < Values.Count; index++)
            {
                if (!IsFinite(Values[index]))
                    throw new InvalidOperationException("Feature vector contains a non-finite value.");

                result[index] = checked((float)Values[index]);
                if (float.IsNaN(result[index]) || float.IsInfinity(result[index]))
                    throw new InvalidOperationException("Feature cannot be represented as float32.");
            }

            return result;
        }

        /// <summary>判断双精度值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }

    /// <summary>按冻结 Wilder 和 MA20 公式计算已收盘 Pinbar 候选特征。</summary>
    public static class PinbarFeatureCalculator
    {
        private const int WilderPeriod = 14;
        private const int MovingAveragePeriod = 20;
        private const int FirstAdxIndex = WilderPeriod * 2 - 1;

        /// <summary>只使用目标索引及更早 K 线计算固定顺序特征。</summary>
        /// <param name="bars">按 UTC 升序且开盘时间唯一的已收盘行情。</param>
        /// <param name="index">需要计算特征的目标 K 线索引。</param>
        /// <returns>全部预热和数值门禁通过时返回特征向量。</returns>
        public static PinbarFeatureVector Calculate(IReadOnlyList<HistoricalBar> bars, int index)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));
            if (index < 0 || index >= bars.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (index < FirstAdxIndex)
                throw new InvalidOperationException("At least 28 closed bars are required for ADX14.");

            ValidateHistory(bars, index);
            var trueRange = new double[index + 1];
            var plusDm = new double[index + 1];
            var minusDm = new double[index + 1];
            for (var current = 1; current <= index; current++)
            {
                var bar = bars[current];
                var previous = bars[current - 1];
                trueRange[current] = Math.Max(
                    bar.High - bar.Low,
                    Math.Max(Math.Abs(bar.High - previous.Close), Math.Abs(bar.Low - previous.Close)));

                var upMove = bar.High - previous.High;
                var downMove = previous.Low - bar.Low;
                plusDm[current] = upMove > downMove && upMove > 0 ? upMove : 0;
                minusDm[current] = downMove > upMove && downMove > 0 ? downMove : 0;
            }

            var atr14 = CalculateAtr(trueRange, index);
            var directional = CalculateDirectionalIndicators(trueRange, plusDm, minusDm, index);
            var rsi14 = CalculateRsi(bars, index);
            var ma20 = CalculateSimpleMovingAverage(bars, index);
            var previousMa20 = CalculateSimpleMovingAverage(bars, index - 1);
            var pattern = PinbarDetector.Detect(
                bars[index].Open,
                bars[index].High,
                bars[index].Low,
                bars[index].Close,
                atr14);

            if (pattern.Classification == PinbarClassification.InvalidBar
                || pattern.Classification == PinbarClassification.RuleConflict)
            {
                throw new InvalidOperationException("Target bar is invalid under the frozen Pinbar contract.");
            }

            var values = new[]
            {
                pattern.Body / atr14,
                pattern.LowerShadowToBody,
                pattern.UpperShadowToBody,
                pattern.Classification == PinbarClassification.Bullish ? 1.0 : 0.0,
                pattern.Classification == PinbarClassification.Bearish ? 1.0 : 0.0,
                atr14,
                directional.Adx,
                rsi14,
                directional.PlusDi,
                directional.MinusDi,
                (ma20 - previousMa20) / atr14,
                (bars[index].Close - ma20) / atr14
            };

            for (var featureIndex = 0; featureIndex < values.Length; featureIndex++)
            {
                if (!IsFinite(values[featureIndex]))
                    throw new InvalidOperationException("Feature calculation produced a non-finite value.");
            }

            return new PinbarFeatureVector(values);
        }

        /// <summary>验证计算窗口内的时间顺序、唯一性和 OHLC 数值。</summary>
        /// <param name="bars">输入历史行情。</param>
        /// <param name="index">目标 K 线索引。</param>
        private static void ValidateHistory(IReadOnlyList<HistoricalBar> bars, int index)
        {
            for (var current = 0; current <= index; current++)
            {
                var bar = bars[current] ?? throw new ArgumentException("History contains null.", nameof(bars));
                if (!IsFinite(bar.Open) || !IsFinite(bar.High) || !IsFinite(bar.Low) || !IsFinite(bar.Close))
                    throw new InvalidOperationException("History contains non-finite OHLC values.");
                if (bar.High < bar.Low || bar.Open < bar.Low || bar.Open > bar.High || bar.Close < bar.Low || bar.Close > bar.High)
                    throw new InvalidOperationException("History contains invalid OHLC values.");
                if (current > 0 && bar.OpenTimeUtc <= bars[current - 1].OpenTimeUtc)
                    throw new InvalidOperationException("History timestamps must be unique and strictly ascending.");
            }
        }

        /// <summary>使用 14 个完整变化周期初始化并递推 Wilder ATR14。</summary>
        /// <param name="trueRange">索引 1 开始的真实波幅。</param>
        /// <param name="index">目标索引。</param>
        /// <returns>目标 K 线可用的 ATR14。</returns>
        private static double CalculateAtr(IReadOnlyList<double> trueRange, int index)
        {
            var atr = 0.0;
            for (var current = 1; current <= WilderPeriod; current++)
                atr += trueRange[current];
            atr /= WilderPeriod;

            for (var current = WilderPeriod + 1; current <= index; current++)
                atr = (atr * (WilderPeriod - 1) + trueRange[current]) / WilderPeriod;

            if (!IsFinite(atr) || atr <= 0)
                throw new InvalidOperationException("ATR14 is not finite and positive.");
            return atr;
        }

        /// <summary>计算 Wilder +DI14、-DI14 和 ADX14。</summary>
        /// <param name="trueRange">索引 1 开始的真实波幅。</param>
        /// <param name="plusDm">索引 1 开始的正向移动。</param>
        /// <param name="minusDm">索引 1 开始的负向移动。</param>
        /// <param name="index">目标索引。</param>
        /// <returns>目标 K 线的方向指标。</returns>
        private static DirectionalIndicators CalculateDirectionalIndicators(
            IReadOnlyList<double> trueRange,
            IReadOnlyList<double> plusDm,
            IReadOnlyList<double> minusDm,
            int index)
        {
            var smoothedTr = 0.0;
            var smoothedPlusDm = 0.0;
            var smoothedMinusDm = 0.0;
            for (var current = 1; current <= WilderPeriod; current++)
            {
                smoothedTr += trueRange[current];
                smoothedPlusDm += plusDm[current];
                smoothedMinusDm += minusDm[current];
            }

            var dxValues = new List<double>();
            var plusDi = 0.0;
            var minusDi = 0.0;
            for (var current = WilderPeriod; current <= index; current++)
            {
                if (current > WilderPeriod)
                {
                    smoothedTr = smoothedTr - smoothedTr / WilderPeriod + trueRange[current];
                    smoothedPlusDm = smoothedPlusDm - smoothedPlusDm / WilderPeriod + plusDm[current];
                    smoothedMinusDm = smoothedMinusDm - smoothedMinusDm / WilderPeriod + minusDm[current];
                }

                if (smoothedTr <= 0)
                    throw new InvalidOperationException("Directional indicator true range is not positive.");

                plusDi = 100.0 * smoothedPlusDm / smoothedTr;
                minusDi = 100.0 * smoothedMinusDm / smoothedTr;
                var denominator = plusDi + minusDi;
                var dx = denominator == 0 ? 0 : 100.0 * Math.Abs(plusDi - minusDi) / denominator;
                dxValues.Add(dx);
            }

            var adx = 0.0;
            for (var current = 0; current < WilderPeriod; current++)
                adx += dxValues[current];
            adx /= WilderPeriod;
            for (var current = WilderPeriod; current < dxValues.Count; current++)
                adx = (adx * (WilderPeriod - 1) + dxValues[current]) / WilderPeriod;

            return new DirectionalIndicators(plusDi, minusDi, adx);
        }

        /// <summary>使用 14 个收盘变化初始化并递推 Wilder RSI14。</summary>
        /// <param name="bars">输入历史行情。</param>
        /// <param name="index">目标索引。</param>
        /// <returns>0 至 100 的 RSI14。</returns>
        private static double CalculateRsi(IReadOnlyList<HistoricalBar> bars, int index)
        {
            var averageGain = 0.0;
            var averageLoss = 0.0;
            for (var current = 1; current <= WilderPeriod; current++)
            {
                var change = bars[current].Close - bars[current - 1].Close;
                if (change > 0)
                    averageGain += change;
                else
                    averageLoss -= change;
            }
            averageGain /= WilderPeriod;
            averageLoss /= WilderPeriod;

            for (var current = WilderPeriod + 1; current <= index; current++)
            {
                var change = bars[current].Close - bars[current - 1].Close;
                var gain = change > 0 ? change : 0;
                var loss = change < 0 ? -change : 0;
                averageGain = (averageGain * (WilderPeriod - 1) + gain) / WilderPeriod;
                averageLoss = (averageLoss * (WilderPeriod - 1) + loss) / WilderPeriod;
            }

            if (averageLoss == 0)
                return averageGain == 0 ? 50.0 : 100.0;
            var relativeStrength = averageGain / averageLoss;
            return 100.0 - 100.0 / (1.0 + relativeStrength);
        }

        /// <summary>计算目标索引结束的 20 根简单收盘均线。</summary>
        /// <param name="bars">输入历史行情。</param>
        /// <param name="index">均线结束索引。</param>
        /// <returns>20 根收盘价算术平均。</returns>
        private static double CalculateSimpleMovingAverage(IReadOnlyList<HistoricalBar> bars, int index)
        {
            if (index < MovingAveragePeriod - 1)
                throw new InvalidOperationException("At least 20 bars are required for MA20.");

            var sum = 0.0;
            for (var current = index - MovingAveragePeriod + 1; current <= index; current++)
                sum += bars[current].Close;
            return sum / MovingAveragePeriod;
        }

        /// <summary>判断双精度值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>保存目标 K 线的方向指标。</summary>
        private sealed class DirectionalIndicators
        {
            /// <summary>初始化不可变方向指标。</summary>
            /// <param name="plusDi">正向方向指标。</param>
            /// <param name="minusDi">负向方向指标。</param>
            /// <param name="adx">平均方向指数。</param>
            public DirectionalIndicators(double plusDi, double minusDi, double adx)
            {
                PlusDi = plusDi;
                MinusDi = minusDi;
                Adx = adx;
            }

            /// <summary>正向方向指标。</summary>
            public double PlusDi { get; }

            /// <summary>负向方向指标。</summary>
            public double MinusDi { get; }

            /// <summary>平均方向指数。</summary>
            public double Adx { get; }
        }
    }
}
