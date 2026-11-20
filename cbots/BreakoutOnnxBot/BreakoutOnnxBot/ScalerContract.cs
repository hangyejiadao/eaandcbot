using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace BreakoutOnnxBot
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
            public double Mean { get; set; }

            /// <summary>训练集总体标准差。</summary>
            public double Std { get; set; }
        }

        /// <summary>冻结的特征顺序（必须与 config.py 的 FEATURE_ORDER 一致）。</summary>
        public List<string> FeatureOrder { get; set; }

        /// <summary>特征名 -> 均值/标准差。</summary>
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
    /// 冻结特征顺序常量：与 Research/breakout_ml/config.py 的 FEATURE_ORDER 逐项一致。
    /// 任何变更都会破坏已导出的 ONNX 模型契约，必须先重训模型再修改这里。
    /// </summary>
    public static class FeatureContract
    {
        /// <summary>特征数量（冻结）。</summary>
        public const int Count = 22;

        /// <summary>冻结的特征顺序（名称仅用于 scaler 校验与日志，数值按此顺序进入张量）。</summary>
        public static readonly string[] Names =
        {
            "close_ema50_dist",     //  1 价格相对 EMA50 位置（ATR 单位）
            "ema20_ema50_dist",     //  2 短长均线差（ATR 单位）
            "adx_14",               //  3 趋势强度
            "di_diff",              //  4 方向强度差
            "donchian_position",    //  5 价格在 N 周期通道内位置
            "linreg_slope",         //  6 近 10 根收盘回归斜率（ATR 单位）
            "atr_ratio",            //  7 相对波动率
            "ret_std",              //  8 近 10 根对数收益标准差
            "range_expansion",      //  9 突破K线区间/近10根平均区间
            "atr_slope",            // 10 波动变化率
            "body_range_ratio",     // 11 实体占K线区间比
            "breakout_atr_margin",  // 12 突破穿透深度（ATR 单位，方向归一化）
            "consolidation_len",    // 13 突破前震荡时长（K线数）
            "range_width",          // 14 突破前通道宽度（ATR 单位）
            "direction",            // 15 突破方向（+1/-1）
            "entity_break",         // 16 突破模式（实体=1，收盘=0）
            "touch_count",          // 17 假突破前科计数
            "break_streak",         // 18 连续刷新极值根数
            "break_close_loc",      // 19 突破K线收盘位置
            "session_hour",         // 20 服务器小时（UTC）
            "day_of_week",          // 21 星期（周一=0 ... 周日=6）
            "hours_to_friday_close",// 22 距周五收盘小时数（截断 [0,120]）
        };
    }
}
