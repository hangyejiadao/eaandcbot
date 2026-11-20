using System;
using PinbarOnnxBot.Core.Patterns;
using Xunit;

namespace PinbarOnnxBot.Tests.Patterns
{
    /// <summary>验证 T0.2 冻结 Pinbar 几何和边界。</summary>
    public sealed class PinbarDetectorTests
    {
        /// <summary>确认看涨方向不依赖实体收涨或收跌。</summary>
        [Theory]
        [InlineData(2.0, 3.0)]
        [InlineData(3.0, 2.0)]
        public void Detect_RecognizesBullishAtShadowBoundaries(double open, double close)
        {
            var result = PinbarDetector.Detect(open, 3.3, 0, close, 1);

            Assert.Equal(PinbarClassification.Bullish, result.Classification);
            Assert.Equal(2.0, result.LowerShadowToBody, 12);
            Assert.Equal(0.3, result.UpperShadowToBody, 12);
        }

        /// <summary>确认看跌方向不依赖实体收涨或收跌。</summary>
        [Theory]
        [InlineData(0.3, 1.3)]
        [InlineData(1.3, 0.3)]
        public void Detect_RecognizesBearishAtShadowBoundaries(double open, double close)
        {
            var result = PinbarDetector.Detect(open, 3.4, 0, close, 1);

            Assert.Equal(PinbarClassification.Bearish, result.Classification);
            Assert.Equal(0.3, result.LowerShadowToBody, 12);
        }

        /// <summary>确认看跌长上影线 2.0 等号边界被接受。</summary>
        [Fact]
        public void Detect_AcceptsBearishLongShadowEquality()
        {
            var result = PinbarDetector.Detect(0.25, 3.25, 0, 1.25, 1);

            Assert.Equal(PinbarClassification.Bearish, result.Classification);
            Assert.Equal(2.0, result.UpperShadowToBody);
        }

        /// <summary>确认合法但影线比例不足的 K 线是非 Pinbar。</summary>
        [Fact]
        public void Detect_ReturnsNotPinbarForOrdinaryBar()
        {
            var result = PinbarDetector.Detect(4, 7, 2, 5, 1);

            Assert.Equal(PinbarClassification.NotPinbar, result.Classification);
            Assert.Equal(PinbarInvalidReason.None, result.InvalidReason);
        }

        /// <summary>确认零实体、极小实体、过大实体和零 ATR 分别无效。</summary>
        [Theory]
        [InlineData(5, 10, 0, 5, 1, PinbarInvalidReason.NonPositiveBody)]
        [InlineData(5, 10, 0, 5.4, 1, PinbarInvalidReason.BodyRatioTooSmall)]
        [InlineData(2, 10, 0, 6, 1, PinbarInvalidReason.BodyRatioTooLarge)]
        [InlineData(2, 3.3, 0, 3, 0, PinbarInvalidReason.NonPositiveAtr)]
        public void Detect_RejectsFrozenInvalidBoundaries(
            double open,
            double high,
            double low,
            double close,
            double atr,
            PinbarInvalidReason expectedReason)
        {
            var result = PinbarDetector.Detect(open, high, low, close, atr);

            Assert.Equal(PinbarClassification.InvalidBar, result.Classification);
            Assert.Equal(expectedReason, result.InvalidReason);
        }

        /// <summary>确认实体比例 0.05 与 0.35 等号均通过合法性门禁。</summary>
        [Theory]
        [InlineData(18.7, 20, 0, 19.7)]
        [InlineData(6, 20, 0, 13)]
        public void Detect_AcceptsBodyRatioEquality(double open, double high, double low, double close)
        {
            var result = PinbarDetector.Detect(open, high, low, close, 1);

            Assert.NotEqual(PinbarClassification.InvalidBar, result.Classification);
            Assert.Equal(PinbarInvalidReason.None, result.InvalidReason);
        }

        /// <summary>确认非有限值和非法 OHLC 被拒绝且不产生比率。</summary>
        [Theory]
        [InlineData(double.NaN, 3, 0, 2, 1, PinbarInvalidReason.NonFiniteValue)]
        [InlineData(2, 1, 0, 0.5, 1, PinbarInvalidReason.InvalidOhlc)]
        [InlineData(1, 1, 1, 1, 1, PinbarInvalidReason.NonPositiveRange)]
        public void Detect_RejectsNonFiniteAndInvalidOhlc(
            double open,
            double high,
            double low,
            double close,
            double atr,
            PinbarInvalidReason expectedReason)
        {
            var result = PinbarDetector.Detect(open, high, low, close, atr);

            Assert.Equal(expectedReason, result.InvalidReason);
            Assert.True(double.IsNaN(result.BodyRatio));
        }

        /// <summary>确认信号 ID 使用冻结 UTC 与方向格式。</summary>
        [Fact]
        public void BuildSignalId_UsesFrozenContract()
        {
            var time = new DateTime(2023, 1, 2, 3, 0, 0, DateTimeKind.Utc);

            var signalId = PinbarDetector.BuildSignalId("XAUUSD", "H1", time, PinbarClassification.Bullish);

            Assert.Equal("XAUUSD|H1|2023-01-02T03:00:00.0000000Z|BULL", signalId);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PinbarDetector.BuildSignalId("XAUUSD", "H1", time, PinbarClassification.NotPinbar));
        }
    }
}
