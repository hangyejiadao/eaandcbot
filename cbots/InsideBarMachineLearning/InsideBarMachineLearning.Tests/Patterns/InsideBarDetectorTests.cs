using System;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Patterns;
using Xunit;

namespace InsideBarMachineLearning.Tests.Patterns
{
    /// <summary>验证 pattern-v1 严格孕线识别规则和边界条件。</summary>
    public sealed class InsideBarDetectorTests
    {
        private readonly InsideBarDetector _detector = new InsideBarDetector();

        /// <summary>验证高低点均严格位于母线内部时能够创建事件。</summary>
        [Fact]
        public void TryDetect_StrictInsideBar_ReturnsPattern()
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, 1.0990, 1.0910, 1.0970);

            var detected = _detector.TryDetect("EURUSD", "H1", mother, inside, out var pattern);

            Assert.True(detected);
            Assert.NotNull(pattern);
            Assert.Same(mother, pattern!.MotherBar);
            Assert.Same(inside, pattern.FirstInsideBar);
            Assert.Contains("EURUSD|H1", pattern.Identity);
            Assert.EndsWith("pattern-v1", pattern.Identity);
        }

        /// <summary>验证候选 K 线与母线等高时不属于严格孕线。</summary>
        [Fact]
        public void TryDetect_EqualHigh_ReturnsFalse()
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, 1.1000, 1.0910, 1.0970);

            Assert.False(_detector.TryDetect("EURUSD", "H1", mother, inside, out _));
        }

        /// <summary>验证候选 K 线与母线等低时不属于严格孕线。</summary>
        [Fact]
        public void TryDetect_EqualLow_ReturnsFalse()
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, 1.0990, 1.0900, 1.0970);

            Assert.False(_detector.TryDetect("EURUSD", "H1", mother, inside, out _));
        }

        /// <summary>验证候选 K 线突破母线高点时识别失败。</summary>
        [Fact]
        public void TryDetect_BreaksMotherHigh_ReturnsFalse()
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, 1.1010, 1.0910, 1.0970);

            Assert.False(_detector.TryDetect("EURUSD", "H1", mother, inside, out _));
        }

        /// <summary>验证候选 K 线跌破母线低点时识别失败。</summary>
        [Fact]
        public void TryDetect_BreaksMotherLow_ReturnsFalse()
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, 1.0990, 1.0890, 1.0970);

            Assert.False(_detector.TryDetect("EURUSD", "H1", mother, inside, out _));
        }

        /// <summary>验证候选 K 线时间不晚于母线时识别失败。</summary>
        [Fact]
        public void TryDetect_NonIncreasingTime_ReturnsFalse()
        {
            var mother = Candle(1, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(0, 1.0940, 1.0990, 1.0910, 1.0970);

            Assert.False(_detector.TryDetect("EURUSD", "H1", mother, inside, out _));
        }

        /// <summary>验证无效 OHLC 结构不能参与孕线识别。</summary>
        [Fact]
        public void TryDetect_InvalidOhlc_ReturnsFalse()
        {
            var mother = Candle(0, 1.1010, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, 1.0990, 1.0910, 1.0970);

            Assert.False(_detector.TryDetect("EURUSD", "H1", mother, inside, out _));
        }

        /// <summary>验证 NaN 价格不能参与孕线识别。</summary>
        [Fact]
        public void TryDetect_NonFinitePrice_ReturnsFalse()
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, double.NaN, 1.0910, 1.0970);

            Assert.False(_detector.TryDetect("EURUSD", "H1", mother, inside, out _));
        }

        /// <summary>验证连续孕线始终相对原始母线判断而不收缩边界。</summary>
        [Fact]
        public void IsStrictlyInside_ConsecutiveInsideBar_UsesOriginalMother()
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var firstInside = Candle(1, 1.0940, 1.0990, 1.0910, 1.0970);
            var nextInsideOriginalMother = Candle(2, 1.0950, 1.0995, 1.0905, 1.0960);

            Assert.True(_detector.IsStrictlyInside(mother, firstInside));
            Assert.True(_detector.IsStrictlyInside(mother, nextInsideOriginalMother));
            Assert.False(_detector.IsStrictlyInside(firstInside, nextInsideOriginalMother));
        }

        /// <summary>创建指定小时偏移的测试 K 线。</summary>
        /// <param name="hourOffset">相对测试起点的小时偏移。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <returns>测试使用的 K 线快照。</returns>
        private static CandleSnapshot Candle(int hourOffset, double open, double high, double low, double close)
        {
            return new CandleSnapshot(
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(hourOffset),
                open,
                high,
                low,
                close);
        }
    }
}
