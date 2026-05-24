using System.Globalization;

namespace HedgeMartin.Src.Common;

/// <summary>
/// 提供策略配置字符串解析相关的辅助方法。
/// </summary>
public static class ParsingExtensions
{
    /// <summary>
    /// 将逗号、分号或竖线分隔的字符串解析为正数数组。
    /// </summary>
    /// <param name="value">需要解析的配置字符串。</param>
    /// <returns>解析成功且大于 0 的数字数组。</returns>
    public static double[] ParseDoubles(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<double>();
        }

        return value
            .Split(',', ';', '|')
            .Select(part => double.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : double.NaN)
            .Where(number => !double.IsNaN(number) && number > 0)
            .ToArray();
    }

    /// <summary>
    /// 从分层数组中读取指定层级的数值。
    /// </summary>
    /// <param name="values">分层配置数值数组。</param>
    /// <param name="layerIndex">从 0 开始的层级索引。</param>
    /// <returns>指定层级的配置值；如果不存在则返回 0。</returns>
    public static double GetLayerValue(double[] values, int layerIndex)
    {
        if (values.Length == 0 || layerIndex < 0 || layerIndex >= values.Length)
        {
            return 0;
        }

        return values[layerIndex];
    }
}
