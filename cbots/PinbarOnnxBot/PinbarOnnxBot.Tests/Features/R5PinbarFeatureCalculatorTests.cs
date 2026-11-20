using System;
using PinbarOnnxBot.Core.Features;
using PinbarOnnxBot.Core.Patterns;
using Xunit;

namespace PinbarOnnxBot.Tests.Features
{
    /// <summary>验证 R5 时间、方向和上下文特征的固定公式与输入门禁。</summary>
    public sealed class R5PinbarFeatureCalculatorTests
    {
        /// <summary>确认看涨信号生成固定顺序的时间和趋势派生值。</summary>
        [Fact]
        public void Calculate_BullishMatchesFrozenFormulas()
        {
            var time = new DateTime(2024, 1, 1, 6, 0, 0, DateTimeKind.Utc);

            var result = R5PinbarFeatureCalculator.Calculate(Source(), PinbarClassification.Bullish, time);

            Assert.Equal(26, result.Values.Count);
            Assert.Equal(1.0, result.Values[18], 12);
            Assert.Equal(0.0, result.Values[19], 12);
            Assert.Equal(Math.Sin(2.0 * Math.PI / 7.0), result.Values[20], 12);
            Assert.Equal(Math.Cos(2.0 * Math.PI / 7.0), result.Values[21], 12);
            Assert.Equal(0.1, result.Values[22], 12);
            Assert.Equal(0.3, result.Values[23], 12);
            Assert.Equal(0.34, result.Values[24], 12);
            Assert.Equal(0.3, result.Values[25], 12);
        }

        /// <summary>确认看跌信号镜像 RSI、趋势和影线质量语义。</summary>
        [Fact]
        public void Calculate_BearishMirrorsDirectionalDerivations()
        {
            var result = R5PinbarFeatureCalculator.Calculate(
                Source(),
                PinbarClassification.Bearish,
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            Assert.Equal(-0.1, result.Values[22], 12);
            Assert.Equal(-0.3, result.Values[23], 12);
            Assert.Equal(-0.74, result.Values[24], 12);
            Assert.Equal(0.3, result.Values[25], 12);
        }

        /// <summary>确认版本、原字段复制和 float32 转换保持冻结顺序。</summary>
        [Fact]
        public void Calculate_PreservesSchemaAndConvertsToFloat32()
        {
            var source = Source();
            var result = R5PinbarFeatureCalculator.Calculate(
                source,
                PinbarClassification.Bullish,
                new DateTime(2024, 6, 1, 12, 0, 0, DateTimeKind.Utc));

            var values = result.ToFloat32();

            Assert.Equal("pinbar-features-r5-v3", R5PinbarFeatureSchema.Version);
            Assert.Equal("adx_normalized", R5PinbarFeatureSchema.OrderedNames[25]);
            Assert.Equal(source.Values[0], result.Values[0]);
            Assert.Equal(26, values.Length);
            Assert.All(values, value => Assert.True(float.IsFinite(value)));
        }

        /// <summary>确认非 UTC 时间和非 Pinbar 方向均失败关闭。</summary>
        [Fact]
        public void Calculate_RejectsInvalidTimeOrDirection()
        {
            Assert.Throws<ArgumentException>(() => R5PinbarFeatureCalculator.Calculate(
                Source(),
                PinbarClassification.Bullish,
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)));
            Assert.Throws<ArgumentOutOfRangeException>(() => R5PinbarFeatureCalculator.Calculate(
                Source(),
                PinbarClassification.NotPinbar,
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        }

        /// <summary>建立与 R3 黄金测试一致的固定 v1 输入。</summary>
        /// <returns>包含有限行情与方向上下文的 12 项向量。</returns>
        private static PinbarFeatureVector Source()
        {
            return new PinbarFeatureVector(new[]
            {
                0.2, 3.0, 0.3, 1.0, 0.0, 2.0, 30.0, 55.0, 25.0, 15.0, 0.2, -0.4
            });
        }
    }
}
