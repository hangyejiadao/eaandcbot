using System;

namespace MacdRsiCrossBot.Core
{
    /// <summary>
    /// 按 cTrader 标准时间周期名称计算 K 线理论收盘时间，用于跨周期比较事件先后顺序。
    /// </summary>
    public static class TimeFrameDuration
    {
        /// <summary>
        /// 计算指定周期某根 K 线的理论收盘 UTC 时间；月线按自然月边界推进。
        /// </summary>
        /// <param name="barOpenTimeUtc">K 线开盘 UTC 时间。</param>
        /// <param name="timeFrameName">cTrader TimeFrame.Name 或 ShortName（如 Minute15、Hour、Daily、Monthly、m15、h1）。</param>
        /// <returns>该根 K 线的理论收盘 UTC 时间；若开盘时间无效则返回 <see cref="DateTime.MinValue"/>。</returns>
        public static DateTime CalculateBarCloseTimeUtc(DateTime barOpenTimeUtc, string timeFrameName)
        {
            if (barOpenTimeUtc == DateTime.MinValue)
                return DateTime.MinValue;

            var normalized = (timeFrameName ?? string.Empty).Trim().ToLowerInvariant();
            if (normalized.StartsWith("heikin", StringComparison.Ordinal))
                normalized = normalized.Substring("heikin".Length);

            if (normalized is "monthly" or "mn1" or "month1" or "hmonth1")
            {
                var monthStart = new DateTime(barOpenTimeUtc.Year, barOpenTimeUtc.Month, 1, 0, 0, 0, barOpenTimeUtc.Kind);
                return monthStart.AddMonths(1);
            }

            if (TryGetDuration(normalized, out var duration))
                return barOpenTimeUtc.Add(duration);

            return barOpenTimeUtc;
        }

        /// <summary>
        /// 尝试将 cTrader 周期名称解析为固定时间跨度（不包含非固定长度的月线）。
        /// </summary>
        /// <param name="normalizedName">已转小写并去除首尾空白的周期名称。</param>
        /// <param name="duration">解析成功时输出对应时间跨度。</param>
        /// <returns>匹配到已知标准周期时返回 true，否则返回 false。</returns>
        public static bool TryGetDuration(string normalizedName, out TimeSpan duration)
        {
            switch (normalizedName)
            {
                case "minute":
                case "m1":
                    duration = TimeSpan.FromMinutes(1);
                    return true;
                case "minute2":
                case "m2":
                    duration = TimeSpan.FromMinutes(2);
                    return true;
                case "minute3":
                case "m3":
                    duration = TimeSpan.FromMinutes(3);
                    return true;
                case "minute4":
                case "m4":
                    duration = TimeSpan.FromMinutes(4);
                    return true;
                case "minute5":
                case "m5":
                    duration = TimeSpan.FromMinutes(5);
                    return true;
                case "minute6":
                case "m6":
                    duration = TimeSpan.FromMinutes(6);
                    return true;
                case "minute7":
                case "m7":
                    duration = TimeSpan.FromMinutes(7);
                    return true;
                case "minute8":
                case "m8":
                    duration = TimeSpan.FromMinutes(8);
                    return true;
                case "minute9":
                case "m9":
                    duration = TimeSpan.FromMinutes(9);
                    return true;
                case "minute10":
                case "m10":
                    duration = TimeSpan.FromMinutes(10);
                    return true;
                case "minute15":
                case "m15":
                    duration = TimeSpan.FromMinutes(15);
                    return true;
                case "minute20":
                case "m20":
                    duration = TimeSpan.FromMinutes(20);
                    return true;
                case "minute30":
                case "m30":
                    duration = TimeSpan.FromMinutes(30);
                    return true;
                case "minute45":
                case "m45":
                    duration = TimeSpan.FromMinutes(45);
                    return true;
                case "hour":
                case "h1":
                    duration = TimeSpan.FromHours(1);
                    return true;
                case "hour2":
                case "h2":
                    duration = TimeSpan.FromHours(2);
                    return true;
                case "hour3":
                case "h3":
                    duration = TimeSpan.FromHours(3);
                    return true;
                case "hour4":
                case "h4":
                    duration = TimeSpan.FromHours(4);
                    return true;
                case "hour6":
                case "h6":
                    duration = TimeSpan.FromHours(6);
                    return true;
                case "hour8":
                case "h8":
                    duration = TimeSpan.FromHours(8);
                    return true;
                case "hour12":
                case "h12":
                    duration = TimeSpan.FromHours(12);
                    return true;
                case "daily":
                case "d1":
                    duration = TimeSpan.FromDays(1);
                    return true;
                case "day2":
                case "d2":
                    duration = TimeSpan.FromDays(2);
                    return true;
                case "day3":
                case "d3":
                    duration = TimeSpan.FromDays(3);
                    return true;
                case "weekly":
                case "w1":
                    duration = TimeSpan.FromDays(7);
                    return true;
                default:
                    duration = TimeSpan.Zero;
                    return false;
            }
        }
    }
}
