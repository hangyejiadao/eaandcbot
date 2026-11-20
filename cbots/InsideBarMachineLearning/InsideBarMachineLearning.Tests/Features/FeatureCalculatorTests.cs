using System;
using System.Collections.Generic;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Features;
using InsideBarMachineLearning.Core.Patterns;
using Xunit;

namespace InsideBarMachineLearning.Tests.Features
{
    /// <summary>验证 feature-schema-v2 顺序、历史要求和数值边界。</summary>
    public sealed class FeatureCalculatorTests
    {
        private readonly FeatureCalculator _calculator = new FeatureCalculator(new InsideBarDetector());

        /// <summary>验证固定字段数量、顺序和版本。</summary>
        [Fact]
        public void FeatureSchema_HasFrozenVersionAndOrder()
        {
            var names = FeatureSchema.GetNames();

            Assert.Equal("feature-schema-v2", FeatureSchema.Version);
            Assert.Equal(30, FeatureSchema.Count);
            Assert.Equal(30, names.Count);
            Assert.Equal("mother_range_atr", names[0]);
            Assert.Equal("prior_inside_frequency_20", names[17]);
            Assert.Equal("utc_hour_cos", names[19]);
            Assert.Equal("ema50_slope_10_atr", names[20]);
            Assert.Equal("utc_weekday_cos", names[29]);
        }

        /// <summary>验证历史充分的严格孕线能够生成 30 个有限特征。</summary>
        [Fact]
        public void TryCalculate_ValidHistory_ReturnsFiniteVector()
        {
            var bars = CreateHistory();

            var calculated = _calculator.TryCalculate(bars, bars.Count - 1, out var vector);

            Assert.True(calculated);
            Assert.NotNull(vector);
            Assert.Equal(FeatureSchema.Count, vector!.Values.Count);
            foreach (var value in vector.Values)
                Assert.True(!double.IsNaN(value) && !double.IsInfinity(value));
            Assert.True(vector[2] > 0 && vector[2] < 1);
            Assert.True(vector[17] >= 0 && vector[17] <= 1);
            Assert.True(vector[23] >= -1 && vector[23] <= 1);
            Assert.True(vector[24] >= 0 && vector[24] <= 1);
            Assert.True(vector[27] >= 0 && vector[27] <= 1);
        }

        /// <summary>验证少于 50 根历史时拒绝生成特征。</summary>
        [Fact]
        public void TryCalculate_InsufficientHistory_ReturnsFalse()
        {
            var bars = CreateHistory(30);

            Assert.False(_calculator.TryCalculate(bars, bars.Count - 1, out _));
        }

        /// <summary>验证最后一根不是严格孕线时拒绝生成特征。</summary>
        [Fact]
        public void TryCalculate_NotInsideBar_ReturnsFalse()
        {
            var bars = CreateHistory();
            var lastTime = bars[bars.Count - 1].Candle.OpenTimeUtc;
            bars[bars.Count - 1] = new BaselineBar(
                new CandleSnapshot(lastTime, 1.1050, 1.1200, 1.0800, 1.1000),
                0.8);

            Assert.False(_calculator.TryCalculate(bars, bars.Count - 1, out _));
        }

        /// <summary>创建带最终母线和严格孕线的平稳测试历史。</summary>
        /// <param name="count">总 K 线数量。</param>
        /// <returns>按 UTC 时间升序排列的测试 Bars。</returns>
        private static List<BaselineBar> CreateHistory(int count = 60)
        {
            var bars = new List<BaselineBar>();
            var start = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            for (var index = 0; index < count - 2; index++)
            {
                var center = 1.1000 + index * 0.00005;
                bars.Add(new BaselineBar(
                    new CandleSnapshot(start.AddHours(index), center - 0.0001, center + 0.0006, center - 0.0006, center + 0.0001),
                    0.8));
            }

            var motherIndex = count - 2;
            bars.Add(new BaselineBar(
                new CandleSnapshot(start.AddHours(motherIndex), 1.1020, 1.1040, 1.1000, 1.1030),
                0.8));
            bars.Add(new BaselineBar(
                new CandleSnapshot(start.AddHours(motherIndex + 1), 1.1025, 1.1035, 1.1005, 1.1028),
                0.8));
            return bars;
        }
    }
}
