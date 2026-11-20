using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GoldShortMlBot
{
    /// <summary>
    /// 标准化参数契约：解析训练端导出的 scaler.json，并在推理时原样复用训练集均值/方差。
    /// 格式与 Research 训练链输出完全一致：{"feature_order": [...], "stats": {名: {mean, std}}}。
    /// </summary>
    public sealed class ScalerContract
    {
        /// <summary>单个特征的均值与标准差（训练集口径，总体标准差 ddof=0）。</summary>
        public sealed class FeatureStat
        {
            /// <summary>训练集均值。</summary>
            [JsonPropertyName("mean")]
            public double Mean { get; set; }

            /// <summary>训练集总体标准差。</summary>
            [JsonPropertyName("std")]
            public double Std { get; set; }
        }

        /// <summary>冻结的特征顺序（必须与 config.py 的 FEATURE_ORDER 一致）。</summary>
        [JsonPropertyName("feature_order")]
        public List<string> FeatureOrder { get; set; }

        /// <summary>特征名 -> 均值/标准差。</summary>
        [JsonPropertyName("stats")]
        public Dictionary<string, FeatureStat> Stats { get; set; }

        /// <summary>
        /// 从 scaler.json 文本解析契约。
        /// </summary>
        /// <param name="json">文件全文。</param>
        /// <returns>解析后的契约对象。</returns>
        /// <exception cref="JsonException">JSON 结构非法时抛出。</exception>
        public static ScalerContract Parse(string json)
        {
            return JsonSerializer.Deserialize<ScalerContract>(json);
        }

        /// <summary>
        /// 校验文件中的特征顺序与代码冻结顺序一致（不一致禁止交易，防止模型张量错位）。
        /// </summary>
        /// <param name="expectedOrder">代码冻结的特征顺序。</param>
        /// <returns>完全一致返回 true。</returns>
        public bool ValidateOrder(IList<string> expectedOrder)
        {
            if (FeatureOrder == null || FeatureOrder.Count != expectedOrder.Count)
            {
                return false;
            }

            for (int i = 0; i < expectedOrder.Count; i++)
            {
                if (FeatureOrder[i] != expectedOrder[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 按冻结顺序对原始特征做标准化：(x - mean) / std，输出 float64 数组。
        /// </summary>
        /// <param name="names">特征名列表（与 FeatureOrder 对齐）。</param>
        /// <param name="raw">原始特征值列表（与 names 对齐）。</param>
        /// <returns>标准化后的特征数组。</returns>
        /// <exception cref="InvalidOperationException">契约缺失或特征名找不到时抛出。</exception>
        public double[] Standardize(IList<string> names, IList<double> raw)
        {
            if (Stats == null || FeatureOrder == null)
            {
                throw new InvalidOperationException("scaler.json 契约未加载。");
            }

            var result = new double[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                if (!Stats.TryGetValue(names[i], out var stat))
                {
                    throw new InvalidOperationException("契约中缺少特征：" + names[i]);
                }

                result[i] = (raw[i] - stat.Mean) / stat.Std;
            }

            return result;
        }
    }

    /// <summary>
    /// 冻结特征顺序常量：与 Research/gold_short_ml/config.py 的 FEATURE_ORDER 逐项一致。
    /// 任何变更都会破坏已导出的 ONNX 模型契约，必须先重训模型再修改这里。
    /// </summary>
    public static class FeatureContract
    {
        /// <summary>冻结特征数量；任何变更都要求重新训练、导出并做双端一致性验证。</summary>
        public const int Count = 28;

        /// <summary>冻结特征顺序；顺序就是 ONNX 输入张量的列顺序。</summary>
        public static readonly string[] Names =
        {
            "body_range_ratio",
            "upper_wick_ratio",
            "lower_wick_ratio",
            "return_1",
            "return_3",
            "distance_high20_atr",
            "distance_low20_atr",
            "ema20_dist_atr",
            "rsi14",
            "macd_atr",
            "macd_signal_atr",
            "macd_hist_atr",
            "atr14_close",
            "atr_change5",
            "bb_position",
            "bb_width",
            "volume_ratio20",
            "volume_change5",
            "obv_slope5_norm",
            "vwap20_dist_atr",
            "bull_pin",
            "bear_pin",
            "bull_engulf",
            "bear_engulf",
            "inside_bar",
            "m15_ema20_50_atr",
            "m15_close_ema200_atr",
            "m15_trend",
        };
    }
}
