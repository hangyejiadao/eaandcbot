using System;
using System.Collections.Generic;

namespace InsideBarMachineLearning.Core.Features
{
    /// <summary>定义 feature-schema-v2 的固定字段顺序和版本元数据。</summary>
    public static class FeatureSchema
    {
        private static readonly string[] Names =
        {
            "mother_range_atr",
            "inside_range_atr",
            "compression_ratio",
            "mother_body_ratio",
            "inside_body_ratio",
            "mother_direction",
            "inside_direction",
            "inside_close_in_mother",
            "mother_close_location",
            "inside_upper_wick_ratio",
            "inside_lower_wick_ratio",
            "ema20_slope_5_atr",
            "close_to_ema20_atr",
            "atr14_to_atr_mean20",
            "bollinger_width_atr",
            "momentum_3_atr",
            "momentum_10_atr",
            "prior_inside_frequency_20",
            "utc_hour_sin",
            "utc_hour_cos",
            "ema50_slope_10_atr",
            "close_to_ema50_atr",
            "ema20_minus_ema50_atr",
            "rsi14_centered",
            "directional_efficiency_14",
            "return_volatility_20_atr",
            "range_mean_20_atr",
            "inside_range_percentile_50",
            "utc_weekday_sin",
            "utc_weekday_cos"
        };

        /// <summary>特征模式版本。</summary>
        public const string Version = "feature-schema-v2";

        /// <summary>固定特征数量。</summary>
        public const int Count = 30;

        /// <summary>按模型输入索引返回不可变字段名称列表。</summary>
        /// <returns>固定字段名称列表。</returns>
        public static IReadOnlyList<string> GetNames()
        {
            return Array.AsReadOnly(Names);
        }
    }
}
