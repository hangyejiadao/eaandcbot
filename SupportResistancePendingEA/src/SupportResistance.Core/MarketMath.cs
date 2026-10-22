using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SupportResistance.Core;

/// <summary>
/// 提供价格对齐、指标、时间窗口和稳定标识所需的纯计算函数。
/// </summary>
public static class MarketMath
{
    /// <summary>
    /// 判断价格 K 线是否具有有限且有效的 OHLC 数值。
    /// </summary>
    /// <param name="bar">待验证 K 线。</param>
    /// <returns>所有价格有限且满足高不低于低时返回 true。</returns>
    public static bool IsValidBar(PriceBar? bar)
    {
        return bar is not null
            && IsFinite(bar.Open)
            && IsFinite(bar.High)
            && IsFinite(bar.Low)
            && IsFinite(bar.Close)
            && bar.High >= bar.Low;
    }

    /// <summary>
    /// 判断数值为有限值。
    /// </summary>
    /// <param name="value">待检查数值。</param>
    /// <returns>数值不是 NaN 且不是正负无穷时返回 true。</returns>
    public static bool IsFinite(double value)
    {
        return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>
    /// 将时间规范为 UTC；未指定时区时按 UTC 解释。
    /// </summary>
    /// <param name="value">原时间。</param>
    /// <returns>Kind 为 UTC 的时间。</returns>
    public static DateTime AsUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    /// <summary>
    /// 将价格向下对齐到整数 tick。
    /// </summary>
    /// <param name="price">原始价格。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <returns>不大于原价格的对齐价格。</returns>
    public static double AlignPriceDown(double price, double tickSize)
    {
        EnsurePositiveTick(tickSize);
        return Math.Floor((price / tickSize) + 1e-10) * tickSize;
    }

    /// <summary>
    /// 将价格向上对齐到整数 tick。
    /// </summary>
    /// <param name="price">原始价格。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <returns>不小于原价格的对齐价格。</returns>
    public static double AlignPriceUp(double price, double tickSize)
    {
        EnsurePositiveTick(tickSize);
        return Math.Ceiling((price / tickSize) - 1e-10) * tickSize;
    }

    /// <summary>
    /// 将价格四舍五入到最近整数 tick。
    /// </summary>
    /// <param name="price">原始价格。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <returns>按最近 tick 对齐的价格。</returns>
    public static double AlignPriceNearest(double price, double tickSize)
    {
        EnsurePositiveTick(tickSize);
        return Math.Round(price / tickSize, MidpointRounding.AwayFromZero) * tickSize;
    }

    /// <summary>
    /// 判断两个价格按 tick 规范后是否相同。
    /// </summary>
    /// <param name="left">第一个价格。</param>
    /// <param name="right">第二个价格。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <returns>换算成整数 tick 后相等时返回 true。</returns>
    public static bool AreSameTick(double left, double right, double tickSize)
    {
        EnsurePositiveTick(tickSize);
        return ToTicks(left, tickSize) == ToTicks(right, tickSize);
    }

    /// <summary>
    /// 将价格换算为整数 tick。
    /// </summary>
    /// <param name="price">价格。</param>
    /// <param name="tickSize">最小价格步长。</param>
    /// <returns>四舍五入后的 tick 数。</returns>
    public static long ToTicks(double price, double tickSize)
    {
        EnsurePositiveTick(tickSize);
        return checked((long)Math.Round(price / tickSize, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// 计算数值中位数。
    /// </summary>
    /// <param name="values">输入序列。</param>
    /// <returns>偶数个元素时返回中间两数的平均数。</returns>
    public static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            throw new ArgumentException("至少需要一个数值。", nameof(values));
        }

        double[] ordered = values.OrderBy(static value => value).ToArray();
        int middle = ordered.Length / 2;
        return ordered.Length % 2 == 0
            ? (ordered[middle - 1] + ordered[middle]) / 2.0
            : ordered[middle];
    }

    /// <summary>
    /// 使用 Wilder 平滑计算 ATR。
    /// </summary>
    /// <param name="bars">按时间升序排列的已收盘 K 线。</param>
    /// <param name="period">ATR 周期。</param>
    /// <returns>与输入等长的数组，预热位置为 NaN。</returns>
    public static double[] CalculateAtr(IReadOnlyList<PriceBar> bars, int period)
    {
        if (bars is null)
        {
            throw new ArgumentNullException(nameof(bars));
        }

        if (period < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(period));
        }

        double[] result = new double[bars.Count];
        Array.Fill(result, double.NaN);
        if (bars.Count < period || bars.Count == 0)
        {
            return result;
        }

        double[] trueRanges = new double[bars.Count];
        for (int index = 0; index < bars.Count; index++)
        {
            PriceBar current = bars[index];
            double trueRange = current.High - current.Low;
            if (index > 0)
            {
                double previousClose = bars[index - 1].Close;
                trueRange = Math.Max(trueRange, Math.Abs(current.High - previousClose));
                trueRange = Math.Max(trueRange, Math.Abs(current.Low - previousClose));
            }

            trueRanges[index] = trueRange;
        }

        double seed = 0;
        for (int index = 0; index < period; index++)
        {
            seed += trueRanges[index];
        }

        result[period - 1] = seed / period;
        for (int index = period; index < bars.Count; index++)
        {
            result[index] = ((result[index - 1] * (period - 1)) + trueRanges[index]) / period;
        }

        return result;
    }

    /// <summary>
    /// 计算指数移动平均线，使用首周期收盘均值作为种子。
    /// </summary>
    /// <param name="bars">按时间升序排列的已收盘 K 线。</param>
    /// <param name="period">EMA 周期。</param>
    /// <returns>与输入等长的数组，预热位置为 NaN。</returns>
    public static double[] CalculateEma(IReadOnlyList<PriceBar> bars, int period)
    {
        if (bars is null)
        {
            throw new ArgumentNullException(nameof(bars));
        }

        if (period < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(period));
        }

        double[] result = new double[bars.Count];
        Array.Fill(result, double.NaN);
        if (bars.Count < period)
        {
            return result;
        }

        double seed = 0;
        for (int index = 0; index < period; index++)
        {
            seed += bars[index].Close;
        }

        double alpha = 2.0 / (period + 1);
        result[period - 1] = seed / period;
        for (int index = period; index < bars.Count; index++)
        {
            result[index] = (bars[index].Close * alpha) + (result[index - 1] * (1 - alpha));
        }

        return result;
    }

    /// <summary>
    /// 判断 UTC 时间是否位于半开交易时段内。
    /// </summary>
    /// <param name="timeUtc">待判断 UTC 时间。</param>
    /// <param name="start">开始时间，包含边界。</param>
    /// <param name="end">结束时间，不包含边界。</param>
    /// <returns>处于允许时段时返回 true。</returns>
    public static bool IsWithinSession(DateTime timeUtc, TimeSpan start, TimeSpan end)
    {
        TimeSpan current = AsUtc(timeUtc).TimeOfDay;
        if (start == end)
        {
            return true;
        }

        return start < end
            ? current >= start && current < end
            : current >= start || current < end;
    }

    /// <summary>
    /// 统计两个 UTC 时间之间完整的固定周期 K 线根数。
    /// </summary>
    /// <param name="laterUtc">较晚时间。</param>
    /// <param name="earlierUtc">较早时间。</param>
    /// <param name="timeframeMinutes">固定周期分钟数。</param>
    /// <returns>不早于较早时间的完整周期整数根数。</returns>
    public static int CompletedBarsBetween(DateTime laterUtc, DateTime earlierUtc, int timeframeMinutes)
    {
        if (timeframeMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeframeMinutes));
        }

        double elapsedMinutes = (AsUtc(laterUtc) - AsUtc(earlierUtc)).TotalMinutes;
        return elapsedMinutes <= 0 ? 0 : (int)Math.Floor(elapsedMinutes / timeframeMinutes);
    }

    /// <summary>
    /// 验证 K 线序列按时间严格升序、时间有效且 OHLC 完整。
    /// </summary>
    /// <param name="bars">待验证 K 线序列。</param>
    /// <param name="failureReason">失败时返回说明。</param>
    /// <returns>序列可用时返回 true。</returns>
    public static bool TryValidateBars(IReadOnlyList<PriceBar>? bars, out string failureReason)
    {
        if (bars is null || bars.Count == 0)
        {
            failureReason = "K 线序列为空。";
            return false;
        }

        DateTime previous = DateTime.MinValue;
        for (int index = 0; index < bars.Count; index++)
        {
            PriceBar bar = bars[index];
            if (!IsValidBar(bar))
            {
                failureReason = string.Create(CultureInfo.InvariantCulture, $"第 {index} 根 K 线价格无效。");
                return false;
            }

            DateTime current = AsUtc(bar.OpenTimeUtc);
            if (index > 0 && current <= previous)
            {
                failureReason = string.Create(CultureInfo.InvariantCulture, $"第 {index} 根 K 线时间未严格递增。");
                return false;
            }

            previous = current;
        }

        failureReason = string.Empty;
        return true;
    }

    /// <summary>
    /// 根据稳定字段生成 FNV-1a 32 位十六进制标识。
    /// </summary>
    /// <param name="parts">参与哈希的按顺序排列的字段。</param>
    /// <returns>8 位大写十六进制字符串。</returns>
    public static string StableId(params string[] parts)
    {
        const uint offsetBasis = 2166136261;
        const uint prime = 16777619;
        uint hash = offsetBasis;
        string joined = string.Join("|", parts ?? Array.Empty<string>());
        byte[] bytes = Encoding.UTF8.GetBytes(joined);
        foreach (byte value in bytes)
        {
            hash ^= value;
            hash *= prime;
        }

        return hash.ToString("X8", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 将价格按十进制精度输出，避免科学计数法影响审计。
    /// </summary>
    /// <param name="value">价格。</param>
    /// <param name="digits">小数位。</param>
    /// <returns>固定小数位文本。</returns>
    public static string FormatPrice(double value, int digits)
    {
        return value.ToString("F" + Math.Max(0, digits).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 校验 tick 为正有限值。
    /// </summary>
    /// <param name="tickSize">tick 大小。</param>
    private static void EnsurePositiveTick(double tickSize)
    {
        if (!IsFinite(tickSize) || tickSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tickSize), "tickSize 必须为正有限值。");
        }
    }
}
