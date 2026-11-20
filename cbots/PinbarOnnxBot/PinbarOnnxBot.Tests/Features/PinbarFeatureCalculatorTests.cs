using System;
using System.Collections.Generic;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Features;
using Xunit;

namespace PinbarOnnxBot.Tests.Features
{
    /// <summary>验证首版统一特征公式、顺序和已收盘边界。</summary>
    public sealed class PinbarFeatureCalculatorTests
    {
        /// <summary>确认固定上升序列产生可手算的 Wilder 与 MA20 特征。</summary>
        [Fact]
        public void Calculate_MatchesGoldenTrendingSeries()
        {
            var bars = CreateTrendingBars(28);

            var features = PinbarFeatureCalculator.Calculate(bars, 27).Values;

            Assert.Equal(12, features.Count);
            Assert.Equal(0.25, features[0], 12);
            Assert.Equal(1.0, features[1], 12);
            Assert.Equal(2.0, features[2], 12);
            Assert.Equal(0.0, features[3]);
            Assert.Equal(0.0, features[4]);
            Assert.Equal(2.0, features[5], 12);
            Assert.Equal(100.0, features[6], 12);
            Assert.Equal(100.0, features[7], 12);
            Assert.Equal(50.0, features[8], 12);
            Assert.Equal(0.0, features[9], 12);
            Assert.Equal(0.5, features[10], 12);
            Assert.Equal(4.75, features[11], 12);
        }

        /// <summary>确认追加未来 K 线不会改变历史索引的特征。</summary>
        [Fact]
        public void Calculate_DoesNotReadFutureBars()
        {
            var bars = CreateTrendingBars(28);
            var before = PinbarFeatureCalculator.Calculate(bars, 27).Values;
            bars.Add(new HistoricalBar(
                bars[27].OpenTimeUtc.AddHours(1),
                10000,
                20000,
                1,
                15000,
                1));

            var after = PinbarFeatureCalculator.Calculate(bars, 27).Values;

            Assert.Equal(before, after);
        }

        /// <summary>确认历史不足、逆序和无效 OHLC 均失败关闭。</summary>
        [Fact]
        public void Calculate_RejectsUnavailableOrInvalidHistory()
        {
            var shortHistory = CreateTrendingBars(27);
            Assert.Throws<InvalidOperationException>(() => PinbarFeatureCalculator.Calculate(shortHistory, 26));

            var invalid = CreateTrendingBars(28);
            invalid[10] = new HistoricalBar(invalid[10].OpenTimeUtc, 1, 0, 0, 0.5, 1);
            Assert.Throws<InvalidOperationException>(() => PinbarFeatureCalculator.Calculate(invalid, 27));

            var unordered = CreateTrendingBars(28);
            unordered[10] = new HistoricalBar(unordered[9].OpenTimeUtc, 10.5, 12, 10, 11, 1);
            Assert.Throws<InvalidOperationException>(() => PinbarFeatureCalculator.Calculate(unordered, 27));
        }

        /// <summary>确认 float32 输出遵守固定字段数量且保持有限。</summary>
        [Fact]
        public void ToFloat32_UsesFrozenOrder()
        {
            var vector = PinbarFeatureCalculator.Calculate(CreateTrendingBars(28), 27);

            var values = vector.ToFloat32();

            Assert.Equal(PinbarFeatureSchema.OrderedNames.Count, values.Length);
            Assert.Equal("body_atr", PinbarFeatureSchema.OrderedNames[0]);
            Assert.Equal("close_ma20_distance_atr", PinbarFeatureSchema.OrderedNames[11]);
            Assert.All(values, value => Assert.True(float.IsFinite(value)));
        }

        /// <summary>建立 High-Low 恒为 2、每根收盘上涨 1 的黄金序列。</summary>
        /// <param name="count">需要生成的 K 线数量。</param>
        /// <returns>UTC 严格升序的可手算行情。</returns>
        private static List<HistoricalBar> CreateTrendingBars(int count)
        {
            var bars = new List<HistoricalBar>();
            var start = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            for (var index = 0; index < count; index++)
            {
                bars.Add(new HistoricalBar(
                    start.AddHours(index),
                    index + 0.5,
                    index + 2.0,
                    index,
                    index + 1.0,
                    100));
            }

            return bars;
        }
    }
}
