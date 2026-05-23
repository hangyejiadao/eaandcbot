using System.Globalization;

namespace HedgeMartin.Src.Common;

public static class ParsingExtensions
{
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

    public static double GetLayerValue(double[] values, int layerIndex)
    {
        if (values.Length == 0 || layerIndex < 0 || layerIndex >= values.Length)
        {
            return 0;
        }

        return values[layerIndex];
    }
}
