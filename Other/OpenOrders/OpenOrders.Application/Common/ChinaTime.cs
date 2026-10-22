using System.Globalization;

namespace OpenOrders.Application.Common;

/// <summary>将数据库保存的 UTC 时间统一转换为中国上海时间供界面展示。</summary>
public static class ChinaTime
{
    /// <summary>中国上海时区的 IANA 标识。</summary>
    public const string TimeZoneId = "Asia/Shanghai";

    /// <summary>中国标准时间相对 UTC 的固定偏移，中国不实行夏令时。</summary>
    public static readonly TimeSpan Offset = TimeSpan.FromHours(8);

    /// <summary>用于转换的时区；系统缺少时区数据时退化为固定 UTC+8。</summary>
    private static readonly TimeZoneInfo Zone = ResolveTimeZone();

    /// <summary>将数据库中的 UTC 时间转换为中国上海时间。</summary>
    /// <param name="utc">UTC 时间；未指定类型时按 UTC 处理。</param>
    /// <returns>中国上海时间。</returns>
    public static DateTime FromUtc(DateTime utc)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
    }

    /// <summary>按中国上海时间格式化 UTC 时间。</summary>
    /// <param name="utc">UTC 时间；未指定类型时按 UTC 处理。</param>
    /// <param name="format">日期时间格式。</param>
    /// <returns>格式化后的中国上海时间文本。</returns>
    public static string Format(DateTime utc, string format = "yyyy-MM-dd HH:mm:ss")
    {
        return FromUtc(utc).ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>解析中国上海时区，缺失时使用固定 UTC+8 规则。</summary>
    /// <returns>可用的时区信息。</returns>
    private static TimeZoneInfo ResolveTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "China Standard Time (UTC+08:00)",
            Offset,
            "中国标准时间",
            "中国标准时间");
    }
}
