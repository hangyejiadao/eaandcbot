using System;
using System.Collections.Generic;
using PinbarOnnxBot.Core.Patterns;

namespace PinbarOnnxBot.Core.Features
{
    /// <summary>定义 R3 方向分离模型的固定 18 项特征合同。</summary>
    public static class DirectionalPinbarFeatureSchema
    {
        /// <summary>R3 特征版本。</summary>
        public const string Version = "pinbar-features-r3-v2";

        /// <summary>原 v1 之后追加六项方向派生值的固定字段顺序。</summary>
        public static readonly IReadOnlyList<string> OrderedNames = new[]
        {
            "body_atr", "lower_shadow_ratio", "upper_shadow_ratio", "is_bull_pin", "is_bear_pin", "atr14",
            "adx14", "rsi14", "plus_di_14", "minus_di_14", "ma20_slope_atr", "close_ma20_distance_atr",
            "dominant_shadow_atr", "opposite_shadow_atr", "directional_di_spread", "directional_ma20_slope",
            "directional_ma20_distance", "adx_directional_slope"
        };
    }

    /// <summary>保存 R3 固定顺序的 18 项有限特征。</summary>
    public sealed class DirectionalPinbarFeatureVector
    {
        /// <summary>初始化并验证 R3 特征数量。</summary>
        /// <param name="values">按 `DirectionalPinbarFeatureSchema` 排列的值。</param>
        public DirectionalPinbarFeatureVector(IReadOnlyList<double> values)
        {
            Values = values ?? throw new ArgumentNullException(nameof(values));
            if (values.Count != DirectionalPinbarFeatureSchema.OrderedNames.Count)
                throw new ArgumentException("Feature count does not match pinbar-features-r3-v2.", nameof(values));
        }

        /// <summary>固定顺序的特征值。</summary>
        public IReadOnlyList<double> Values { get; }
    }

    /// <summary>从 v1 向量生成不读取行情或未来数据的 R3 方向特征。</summary>
    public static class DirectionalPinbarFeatureCalculator
    {
        /// <summary>计算与 Pinbar 方向对齐的 18 项模型输入。</summary>
        /// <param name="source">同一信号时点的 `pinbar-features-v1` 向量。</param>
        /// <param name="direction">必须为看涨或看跌 Pinbar。</param>
        /// <returns>包含原 12 项和六项固定派生值的新向量。</returns>
        public static DirectionalPinbarFeatureVector Calculate(PinbarFeatureVector source, PinbarClassification direction)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (direction != PinbarClassification.Bullish && direction != PinbarClassification.Bearish)
                throw new ArgumentOutOfRangeException(nameof(direction), "Directional features require a Pinbar direction.");
            if (source.Values.Count != PinbarFeatureSchema.OrderedNames.Count)
                throw new ArgumentException("Source vector does not match pinbar-features-v1.", nameof(source));

            for (var index = 0; index < source.Values.Count; index++)
            {
                if (!IsFinite(source.Values[index]))
                    throw new InvalidOperationException("Source feature contains a non-finite value.");
            }

            var bullish = direction == PinbarClassification.Bullish;
            var sign = bullish ? 1.0 : -1.0;
            var bodyAtr = source.Values[0];
            var lowerShadowRatio = source.Values[1];
            var upperShadowRatio = source.Values[2];
            var dominantShadowAtr = bodyAtr * (bullish ? lowerShadowRatio : upperShadowRatio);
            var oppositeShadowAtr = bodyAtr * (bullish ? upperShadowRatio : lowerShadowRatio);
            var directionalDiSpread = sign * (source.Values[8] - source.Values[9]) / 100.0;
            var directionalSlope = sign * source.Values[10];
            var directionalDistance = sign * source.Values[11];
            var adxDirectionalSlope = source.Values[6] / 100.0 * directionalSlope;

            var values = new double[DirectionalPinbarFeatureSchema.OrderedNames.Count];
            for (var index = 0; index < source.Values.Count; index++)
                values[index] = source.Values[index];
            values[12] = dominantShadowAtr;
            values[13] = oppositeShadowAtr;
            values[14] = directionalDiSpread;
            values[15] = directionalSlope;
            values[16] = directionalDistance;
            values[17] = adxDirectionalSlope;

            for (var index = 12; index < values.Length; index++)
            {
                if (!IsFinite(values[index]))
                    throw new InvalidOperationException("Derived feature is non-finite.");
            }

            return new DirectionalPinbarFeatureVector(values);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
