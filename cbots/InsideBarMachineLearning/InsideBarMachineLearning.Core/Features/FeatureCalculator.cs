using System;
using System.Collections.Generic;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Patterns;

namespace InsideBarMachineLearning.Core.Features
{
    /// <summary>在第一根孕线收盘时计算 feature-schema-v2 的 30 个无未来数据特征。</summary>
    public sealed class FeatureCalculator
    {
        private const int EmaPeriod = 20;
        private const int EmaSlopeLookback = 5;
        private const int AtrMeanPeriod = 20;
        private const int BollingerPeriod = 20;
        private const double BollingerStdDev = 2.0;
        private const int InsideFrequencyLookback = 20;
        private const int LongEmaPeriod = 50;
        private const int LongEmaSlopeLookback = 10;
        private const int RsiPeriod = 14;
        private const int DirectionalEfficiencyPeriod = 14;
        private const int ReturnVolatilityPeriod = 20;
        private const int RangeMeanPeriod = 20;
        private const int RangePercentilePeriod = 50;

        private readonly InsideBarDetector _detector;
        private IReadOnlyList<BaselineBar>? _cachedBars;
        private double?[]? _cachedAtrValues;
        private double[]? _cachedEmaValues;
        private double[]? _cachedLongEmaValues;

        /// <summary>创建特征计算器。</summary>
        /// <param name="detector">用于历史孕线频率计算的严格孕线识别器。</param>
        public FeatureCalculator(InsideBarDetector detector)
        {
            _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        }

        /// <summary>尝试在指定第一根孕线索引计算完整特征向量。</summary>
        /// <param name="bars">按 UTC 时间升序排列的历史 H1 Bars。</param>
        /// <param name="insideBarIndex">第一根严格孕线索引。</param>
        /// <param name="features">计算成功时返回特征向量，否则返回 null。</param>
        /// <returns>历史充分且全部特征有限、合法时返回 true。</returns>
        public bool TryCalculate(
            IReadOnlyList<BaselineBar> bars,
            int insideBarIndex,
            out FeatureVector? features)
        {
            features = null;
            if (bars == null || insideBarIndex < 50 || insideBarIndex >= bars.Count)
                return false;

            var motherIndex = insideBarIndex - 1;
            var mother = bars[motherIndex].Candle;
            var inside = bars[insideBarIndex].Candle;
            if (!_detector.IsStrictlyInside(mother, inside))
                return false;

            EnsureCachedSeries(bars);
            var atrValues = _cachedAtrValues!;
            var atr = atrValues[insideBarIndex];
            if (atr == null || !IsPositiveFinite(atr.Value))
                return false;

            var emaValues = _cachedEmaValues!;
            var ema = emaValues[insideBarIndex];
            var priorEma = emaValues[insideBarIndex - EmaSlopeLookback];
            if (!IsFinite(ema) || !IsFinite(priorEma))
                return false;

            var longEmaValues = _cachedLongEmaValues!;
            var longEma = longEmaValues[insideBarIndex];
            var priorLongEma = longEmaValues[insideBarIndex - LongEmaSlopeLookback];
            if (!IsFinite(longEma) || !IsFinite(priorLongEma))
                return false;

            var atrMean = MeanNullable(atrValues, insideBarIndex - AtrMeanPeriod + 1, insideBarIndex);
            if (!IsPositiveFinite(atrMean))
                return false;

            if (!TryCalculateBollingerWidth(bars, insideBarIndex, out var bollingerWidth))
                return false;

            var motherRange = mother.High - mother.Low;
            var insideRange = inside.High - inside.Low;
            if (!IsPositiveFinite(motherRange) || !IsPositiveFinite(insideRange))
                return false;

            var hourRadians = 2.0 * Math.PI * inside.OpenTimeUtc.Hour / 24.0;
            var weekdayRadians = 2.0 * Math.PI * (int)inside.OpenTimeUtc.DayOfWeek / 7.0;
            var rsiCentered = CalculateRsiCentered(bars, insideBarIndex);
            var directionalEfficiency = CalculateDirectionalEfficiency(bars, insideBarIndex);
            var returnVolatility = CalculateReturnVolatility(bars, insideBarIndex);
            var rangeMean = CalculateRangeMean(bars, insideBarIndex);
            var rangePercentile = CalculateRangePercentile(bars, insideBarIndex, insideRange);
            var values = new[]
            {
                motherRange / atr.Value,
                insideRange / atr.Value,
                insideRange / motherRange,
                Math.Abs(mother.Close - mother.Open) / motherRange,
                Math.Abs(inside.Close - inside.Open) / insideRange,
                Direction(mother.Open, mother.Close),
                Direction(inside.Open, inside.Close),
                (inside.Close - mother.Low) / motherRange,
                (mother.Close - mother.Low) / motherRange,
                (inside.High - Math.Max(inside.Open, inside.Close)) / insideRange,
                (Math.Min(inside.Open, inside.Close) - inside.Low) / insideRange,
                (ema - priorEma) / atr.Value,
                (inside.Close - ema) / atr.Value,
                atr.Value / atrMean,
                bollingerWidth / atr.Value,
                (inside.Close - bars[insideBarIndex - 3].Candle.Close) / atr.Value,
                (inside.Close - bars[insideBarIndex - 10].Candle.Close) / atr.Value,
                CalculatePriorInsideFrequency(bars, insideBarIndex),
                Math.Sin(hourRadians),
                Math.Cos(hourRadians),
                (longEma - priorLongEma) / atr.Value,
                (inside.Close - longEma) / atr.Value,
                (ema - longEma) / atr.Value,
                rsiCentered,
                directionalEfficiency,
                returnVolatility / atr.Value,
                rangeMean / atr.Value,
                rangePercentile,
                Math.Sin(weekdayRadians),
                Math.Cos(weekdayRadians)
            };

            if (values.Length != FeatureSchema.Count || !AllFinite(values) || !ValidateBoundedValues(values))
                return false;

            features = new FeatureVector(values);
            return true;
        }

        /// <summary>为同一历史 Bars 实例缓存 ATR 和 EMA 全序列。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        private void EnsureCachedSeries(IReadOnlyList<BaselineBar> bars)
        {
            if (ReferenceEquals(_cachedBars, bars) && _cachedAtrValues != null && _cachedEmaValues != null && _cachedLongEmaValues != null)
                return;

            _cachedBars = bars;
            _cachedAtrValues = WilderAtrCalculator.Calculate(bars, 14);
            _cachedEmaValues = CalculateEma(bars, EmaPeriod);
            _cachedLongEmaValues = CalculateEma(bars, LongEmaPeriod);
        }

        /// <summary>计算最近 14 根收盘变化的简单 RSI，并映射到 -1 到 1。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="index">信号 K 线索引。</param>
        /// <returns>中心化 RSI。</returns>
        private static double CalculateRsiCentered(IReadOnlyList<BaselineBar> bars, int index)
        {
            var gains = 0.0;
            var losses = 0.0;
            for (var item = index - RsiPeriod + 1; item <= index; item++)
            {
                var change = bars[item].Candle.Close - bars[item - 1].Candle.Close;
                if (change > 0)
                    gains += change;
                else
                    losses -= change;
            }
            if (gains == 0 && losses == 0)
                return 0.0;
            var rsi = losses == 0 ? 100.0 : 100.0 - (100.0 / (1.0 + gains / losses));
            return (rsi - 50.0) / 50.0;
        }

        /// <summary>计算 14 期净位移占累计绝对位移的比例。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="index">信号 K 线索引。</param>
        /// <returns>0 到 1 的方向效率。</returns>
        private static double CalculateDirectionalEfficiency(IReadOnlyList<BaselineBar> bars, int index)
        {
            var path = 0.0;
            for (var item = index - DirectionalEfficiencyPeriod + 1; item <= index; item++)
                path += Math.Abs(bars[item].Candle.Close - bars[item - 1].Candle.Close);
            if (path == 0)
                return 0.0;
            return Math.Abs(bars[index].Candle.Close - bars[index - DirectionalEfficiencyPeriod].Candle.Close) / path;
        }

        /// <summary>计算最近 20 个收盘变化的总体标准差。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="index">信号 K 线索引。</param>
        /// <returns>价格单位的收益波动。</returns>
        private static double CalculateReturnVolatility(IReadOnlyList<BaselineBar> bars, int index)
        {
            var changes = new double[ReturnVolatilityPeriod];
            var mean = 0.0;
            for (var offset = 0; offset < ReturnVolatilityPeriod; offset++)
            {
                var item = index - ReturnVolatilityPeriod + 1 + offset;
                changes[offset] = bars[item].Candle.Close - bars[item - 1].Candle.Close;
                mean += changes[offset];
            }
            mean /= changes.Length;
            var variance = 0.0;
            foreach (var change in changes)
                variance += (change - mean) * (change - mean);
            variance /= changes.Length;
            return Math.Sqrt(variance);
        }

        /// <summary>计算最近 20 根 K 线振幅均值。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="index">信号 K 线索引。</param>
        /// <returns>价格单位的平均振幅。</returns>
        private static double CalculateRangeMean(IReadOnlyList<BaselineBar> bars, int index)
        {
            var total = 0.0;
            for (var item = index - RangeMeanPeriod + 1; item <= index; item++)
                total += bars[item].Candle.High - bars[item].Candle.Low;
            return total / RangeMeanPeriod;
        }

        /// <summary>计算当前孕线振幅在最近 50 根 K 线中的经验分位。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="index">信号 K 线索引。</param>
        /// <param name="insideRange">当前孕线振幅。</param>
        /// <returns>0 到 1 的振幅分位。</returns>
        private static double CalculateRangePercentile(IReadOnlyList<BaselineBar> bars, int index, double insideRange)
        {
            var lessOrEqual = 0;
            for (var item = index - RangePercentilePeriod + 1; item <= index; item++)
            {
                if (bars[item].Candle.High - bars[item].Candle.Low <= insideRange)
                    lessOrEqual++;
            }
            return lessOrEqual / (double)RangePercentilePeriod;
        }

        /// <summary>计算从第一根 K 线开始的标准 EMA 序列。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="period">EMA 周期。</param>
        /// <returns>与输入等长的 EMA 数组。</returns>
        private static double[] CalculateEma(IReadOnlyList<BaselineBar> bars, int period)
        {
            var values = new double[bars.Count];
            if (bars.Count == 0)
                return values;

            var multiplier = 2.0 / (period + 1.0);
            values[0] = bars[0].Candle.Close;
            for (var index = 1; index < bars.Count; index++)
                values[index] = ((bars[index].Candle.Close - values[index - 1]) * multiplier) + values[index - 1];

            return values;
        }

        /// <summary>计算指定范围内非空 ATR 值的算术平均。</summary>
        /// <param name="values">ATR 数组。</param>
        /// <param name="startIndex">包含的开始索引。</param>
        /// <param name="endIndex">包含的结束索引。</param>
        /// <returns>全部值存在时返回平均值，否则返回 NaN。</returns>
        private static double MeanNullable(double?[] values, int startIndex, int endIndex)
        {
            if (startIndex < 0 || endIndex >= values.Length || startIndex > endIndex)
                return double.NaN;

            var total = 0.0;
            for (var index = startIndex; index <= endIndex; index++)
            {
                if (values[index] == null || !IsFinite(values[index]!.Value))
                    return double.NaN;

                total += values[index]!.Value;
            }

            return total / (endIndex - startIndex + 1);
        }

        /// <summary>计算 SMA(20) 加减两倍总体标准差对应的布林带宽度。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="index">信号 K 线索引。</param>
        /// <param name="width">成功时返回布林带宽度。</param>
        /// <returns>历史充分且宽度有限时返回 true。</returns>
        private static bool TryCalculateBollingerWidth(IReadOnlyList<BaselineBar> bars, int index, out double width)
        {
            width = double.NaN;
            var start = index - BollingerPeriod + 1;
            if (start < 0)
                return false;

            var mean = 0.0;
            for (var item = start; item <= index; item++)
                mean += bars[item].Candle.Close;
            mean /= BollingerPeriod;

            var variance = 0.0;
            for (var item = start; item <= index; item++)
            {
                var difference = bars[item].Candle.Close - mean;
                variance += difference * difference;
            }

            variance /= BollingerPeriod;
            width = 2.0 * BollingerStdDev * Math.Sqrt(variance);
            return IsFinite(width) && width >= 0;
        }

        /// <summary>计算最近 20 个相邻关系中严格孕线关系的比例。</summary>
        /// <param name="bars">历史 H1 Bars。</param>
        /// <param name="insideBarIndex">当前第一根孕线索引。</param>
        /// <returns>位于 0 到 1 的历史孕线频率。</returns>
        private double CalculatePriorInsideFrequency(IReadOnlyList<BaselineBar> bars, int insideBarIndex)
        {
            var count = 0;
            var firstRelationshipIndex = insideBarIndex - InsideFrequencyLookback + 1;
            for (var index = firstRelationshipIndex; index <= insideBarIndex; index++)
            {
                if (_detector.IsStrictlyInside(bars[index - 1].Candle, bars[index].Candle))
                    count++;
            }

            return count / (double)InsideFrequencyLookback;
        }

        /// <summary>把 K 线开收方向编码为 -1、0 或 1。</summary>
        /// <param name="open">开盘价。</param>
        /// <param name="close">收盘价。</param>
        /// <returns>阳线为 1，阴线为 -1，十字为 0。</returns>
        private static double Direction(double open, double close)
        {
            if (close > open)
                return 1;
            if (close < open)
                return -1;
            return 0;
        }

        /// <summary>判断数组中的全部数值是否有限。</summary>
        /// <param name="values">待检查特征数组。</param>
        /// <returns>全部数值有限时返回 true。</returns>
        private static bool AllFinite(IEnumerable<double> values)
        {
            foreach (var value in values)
            {
                if (!IsFinite(value))
                    return false;
            }

            return true;
        }

        /// <summary>检查比例和周期编码字段是否处于理论边界。</summary>
        /// <param name="values">完整特征数组。</param>
        /// <returns>全部受限字段合法时返回 true。</returns>
        private static bool ValidateBoundedValues(IReadOnlyList<double> values)
        {
            const double epsilon = 1e-10;
            if (values[2] <= 0 || values[2] >= 1)
                return false;

            var zeroToOneIndexes = new[] { 3, 4, 7, 8, 9, 10, 17, 24, 27 };
            foreach (var index in zeroToOneIndexes)
            {
                if (values[index] < -epsilon || values[index] > 1 + epsilon)
                    return false;
            }

            var minusOneToOneIndexes = new[] { 18, 19, 23, 28, 29 };
            foreach (var index in minusOneToOneIndexes)
            {
                if (values[index] < -1 - epsilon || values[index] > 1 + epsilon)
                    return false;
            }

            return true;
        }

        /// <summary>判断数值是否为有限值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>不是 NaN 或无穷值时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>判断数值是否为有限正数。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>有限且大于 0 时返回 true。</returns>
        private static bool IsPositiveFinite(double value)
        {
            return IsFinite(value) && value > 0;
        }
    }
}
