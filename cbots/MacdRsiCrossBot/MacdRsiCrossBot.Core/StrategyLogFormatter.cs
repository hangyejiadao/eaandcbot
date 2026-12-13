using System;
using System.Globalization;

namespace MacdRsiCrossBot.Core
{
    /// <summary>
    /// 策略运行日志的纯文本格式化辅助类。
    /// </summary>
    public static class StrategyLogFormatter
    {
        /// <summary>
        /// 将 RSI 区域枚举转换为中文日志名称。
        /// </summary>
        /// <param name="zone">待格式化的 RSI 区域枚举。</param>
        /// <returns>对应的中文区域名称。</returns>
        public static string FormatZoneName(RsiZone zone)
        {
            switch (zone)
            {
                case RsiZone.Oversold:
                    return "超卖";
                case RsiZone.Neutral:
                    return "中性";
                case RsiZone.Overbought:
                    return "超买";
                default:
                    return "未判断";
            }
        }

        /// <summary>
        /// 将 UTC 时间戳格式化为便于日志排查的标准时间字符串。
        /// </summary>
        /// <param name="timeUtc">待格式化的 UTC 时间。</param>
        /// <returns>格式为 yyyy-MM-dd HH:mm UTC 的文本；无效时间返回“无”。</returns>
        public static string FormatUtcTime(DateTime timeUtc)
        {
            return timeUtc == DateTime.MinValue
                ? "无"
                : timeUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
        }

        /// <summary>
        /// 按品种小数位数将价格格式化为文化无关字符串。
        /// </summary>
        /// <param name="price">待格式化的价格数值。</param>
        /// <param name="digits">品种小数位数。</param>
        /// <returns>按固定小数位格式化后的价格文本。</returns>
        public static string FormatPrice(double price, int digits)
        {
            var safeDigits = Math.Max(0, digits);
            return price.ToString("F" + safeDigits, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 按品种小数位数将可空价格格式化为文本；为空时返回“无”。
        /// </summary>
        /// <param name="price">待格式化的可空价格数值。</param>
        /// <param name="digits">品种小数位数。</param>
        /// <returns>格式化后的价格文本或“无”。</returns>
        public static string FormatOptionalPrice(double? price, int digits)
        {
            return price.HasValue ? FormatPrice(price.Value, digits) : "无";
        }

        /// <summary>
        /// 将 MACD 交叉方向枚举转换为中文描述。
        /// </summary>
        /// <param name="direction">MACD 交叉方向枚举。</param>
        /// <returns>“金叉”、“死叉”或“无”。</returns>
        public static string FormatCrossDirection(MacdCrossDirection direction)
        {
            switch (direction)
            {
                case MacdCrossDirection.GoldenCross:
                    return "金叉";
                case MacdCrossDirection.DeathCross:
                    return "死叉";
                default:
                    return "无";
            }
        }

        /// <summary>
        /// 将已收盘 MACD 的金叉/死叉/延续状态枚举转换为中文日志文案。
        /// </summary>
        /// <param name="state">MACD 状态枚举。</param>
        /// <returns>对应的中文状态描述。</returns>
        public static string FormatMacdState(MacdRelationState state)
        {
            switch (state)
            {
                case MacdRelationState.GoldenCross:
                    return "金叉(新交叉)";
                case MacdRelationState.DeathCross:
                    return "死叉(新交叉)";
                case MacdRelationState.BullishContinuation:
                    return "金叉延续(主线>信号线)";
                case MacdRelationState.BearishContinuation:
                    return "死叉延续(主线<信号线)";
                case MacdRelationState.Neutral:
                    return "粘合(主线=信号线)";
                default:
                    return "未知";
            }
        }

        /// <summary>
        /// 将 MACD 交叉未触发开仓的原因枚举转换为便于排查的中文说明。
        /// </summary>
        /// <param name="reason">未触发开仓的原因枚举。</param>
        /// <returns>对应的中文原因描述。</returns>
        public static string FormatCrossSkipReason(MacdCrossSkipReason reason)
        {
            switch (reason)
            {
                case MacdCrossSkipReason.NoPendingSignal:
                    return "当前无等待中的RSI超卖/超买状态";
                case MacdCrossSkipReason.PendingDirectionMismatch:
                    return "等待方向与当前MACD交叉方向相反";
                case MacdCrossSkipReason.ArmedNotBeforeMacdBar:
                    return "RSI登记收盘时间不早于本根MACD收盘时间";
                case MacdCrossSkipReason.OppositeRsiZone:
                    return "最新已收盘RSI已反转至对侧极值区";
                default:
                    return "未知";
            }
        }
    }
}
