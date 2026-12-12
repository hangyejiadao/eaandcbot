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
    }
}
