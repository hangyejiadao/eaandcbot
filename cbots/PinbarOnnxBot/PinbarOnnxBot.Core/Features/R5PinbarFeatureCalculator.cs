using System;
using System.Collections.Generic;
using PinbarOnnxBot.Core.Patterns;

namespace PinbarOnnxBot.Core.Features
{
    /// <summary>定义 R5 Net-R 模型固定的 26 项特征合同。</summary>
    public static class R5PinbarFeatureSchema
    {
        /// <summary>R5 特征版本。</summary>
        public const string Version = "pinbar-features-r5-v3";

        /// <summary>R3 方向特征之后追加八项时间与上下文派生值的固定字段顺序。</summary>
        public static readonly IReadOnlyList<string> OrderedNames = new[]
        {
            "body_atr", "lower_shadow_ratio", "upper_shadow_ratio", "is_bull_pin", "is_bear_pin", "atr14",
            "adx14", "rsi14", "plus_di_14", "minus_di_14", "ma20_slope_atr", "close_ma20_distance_atr",
            "dominant_shadow_atr", "opposite_shadow_atr", "directional_di_spread", "directional_ma20_slope",
            "directional_ma20_distance", "adx_directional_slope", "hour_sin", "hour_cos", "day_of_week_sin",
            "day_of_week_cos", "directional_rsi", "trend_alignment", "shadow_quality", "adx_normalized"
        };
    }

    /// <summary>保存 R5 固定顺序且可转换为 ONNX float32 输入的 26 项特征。</summary>
    public sealed class R5PinbarFeatureVector
    {
        /// <summary>初始化并验证 R5 特征数量。</summary>
        /// <param name="values">按 `R5PinbarFeatureSchema` 排列的有限值。</param>
        public R5PinbarFeatureVector(IReadOnlyList<double> values)
        {
            Values = values ?? throw new ArgumentNullException(nameof(values));
            if (values.Count != R5PinbarFeatureSchema.OrderedNames.Count)
                throw new ArgumentException("Feature count does not match pinbar-features-r5-v3.", nameof(values));
        }

        /// <summary>固定顺序的双精度特征值。</summary>
        public IReadOnlyList<double> Values { get; }

        /// <summary>将全部有限特征转换为 ONNX 使用的 float32。</summary>
        /// <returns>按冻结顺序排列的新 float32 数组。</returns>
        public float[] ToFloat32()
        {
            var result = new float[Values.Count];
            for (var index = 0; index < Values.Count; index++)
            {
                if (!R5PinbarFeatureCalculator.IsFinite(Values[index]))
                    throw new InvalidOperationException("R5 feature vector contains a non-finite value.");
                result[index] = checked((float)Values[index]);
                if (!float.IsFinite(result[index]))
                    throw new InvalidOperationException("R5 feature cannot be represented as float32.");
            }

            return result;
        }
    }

    /// <summary>从同一已收盘信号的 v1 特征、方向和 UTC 时间生成 R5 特征。</summary>
    public static class R5PinbarFeatureCalculator
    {
        /// <summary>计算固定 26 项时间与方向上下文特征。</summary>
        /// <param name="source">同一信号时点的 `pinbar-features-v1` 向量。</param>
        /// <param name="direction">必须为看涨或看跌 Pinbar。</param>
        /// <param name="signalTimeUtc">信号 K 线 UTC 开盘时间。</param>
        /// <returns>可直接转换为 ONNX 输入的 R5 特征向量。</returns>
        public static R5PinbarFeatureVector Calculate(
            PinbarFeatureVector source,
            PinbarClassification direction,
            DateTime signalTimeUtc)
        {
            if (signalTimeUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("R5 signal time must be UTC.", nameof(signalTimeUtc));

            var directional = DirectionalPinbarFeatureCalculator.Calculate(source, direction);
            var values = new double[R5PinbarFeatureSchema.OrderedNames.Count];
            for (var index = 0; index < directional.Values.Count; index++)
                values[index] = directional.Values[index];

            var hourAngle = 2.0 * Math.PI * signalTimeUtc.TimeOfDay.TotalHours / 24.0;
            var dayAngle = 2.0 * Math.PI * (int)signalTimeUtc.DayOfWeek / 7.0;
            var sign = direction == PinbarClassification.Bullish ? 1.0 : -1.0;
            values[18] = Math.Sin(hourAngle);
            values[19] = Math.Cos(hourAngle);
            values[20] = Math.Sin(dayAngle);
            values[21] = Math.Cos(dayAngle);
            values[22] = sign * (source.Values[7] - 50.0) / 50.0;
            values[23] = directional.Values[14] + directional.Values[15];
            values[24] = directional.Values[12] - directional.Values[13] - source.Values[0];
            values[25] = source.Values[6] / 100.0;

            for (var index = 0; index < values.Length; index++)
            {
                if (!IsFinite(values[index]))
                    throw new InvalidOperationException("R5 feature calculation produced a non-finite value.");
            }

            return new R5PinbarFeatureVector(values);
        }

        /// <summary>判断数值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        internal static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
