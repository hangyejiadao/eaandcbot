using System;
using PinbarOnnxBot.Core.Features;
using PinbarOnnxBot.Core.Patterns;
using Xunit;

namespace PinbarOnnxBot.Tests.Features
{
    /// <summary>验证 R3 方向特征顺序、公式和镜像语义。</summary>
    public sealed class DirectionalPinbarFeatureCalculatorTests
    {
        /// <summary>确认看涨派生值使用长下影线和正方向上下文。</summary>
        [Fact]
        public void Calculate_BullishUsesFrozenDirectionalFormulas()
        {
            var source = Source();
            var result = DirectionalPinbarFeatureCalculator.Calculate(source, PinbarClassification.Bullish);

            Assert.Equal(18, result.Values.Count);
            Assert.Equal(0.6, result.Values[12], 12);
            Assert.Equal(0.06, result.Values[13], 12);
            Assert.Equal(0.1, result.Values[14], 12);
            Assert.Equal(0.2, result.Values[15], 12);
            Assert.Equal(-0.4, result.Values[16], 12);
            Assert.Equal(0.06, result.Values[17], 12);
        }

        /// <summary>确认看跌方向交换主影线并镜像趋势、距离和 DI。</summary>
        [Fact]
        public void Calculate_BearishMirrorsDirectionalContext()
        {
            var result = DirectionalPinbarFeatureCalculator.Calculate(Source(), PinbarClassification.Bearish);

            Assert.Equal(0.06, result.Values[12], 12);
            Assert.Equal(0.6, result.Values[13], 12);
            Assert.Equal(-0.1, result.Values[14], 12);
            Assert.Equal(-0.2, result.Values[15], 12);
            Assert.Equal(0.4, result.Values[16], 12);
            Assert.Equal(-0.06, result.Values[17], 12);
        }

        /// <summary>确认字段版本、原值复制和非法方向失败关闭。</summary>
        [Fact]
        public void Calculate_PreservesV1AndRejectsInvalidDirection()
        {
            var source = Source();
            var result = DirectionalPinbarFeatureCalculator.Calculate(source, PinbarClassification.Bullish);

            Assert.Equal("pinbar-features-r3-v2", DirectionalPinbarFeatureSchema.Version);
            Assert.Equal(source.Values[0], result.Values[0]);
            Assert.Equal("adx_directional_slope", DirectionalPinbarFeatureSchema.OrderedNames[17]);
            Assert.Throws<ArgumentOutOfRangeException>(() => DirectionalPinbarFeatureCalculator.Calculate(source, PinbarClassification.NotPinbar));
        }

        private static PinbarFeatureVector Source()
        {
            return new PinbarFeatureVector(new[]
            {
                0.2, 3.0, 0.3, 1.0, 0.0, 2.0, 30.0, 55.0, 25.0, 15.0, 0.2, -0.4
            });
        }
    }
}
