using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证基本面因子面板：FRED CSV 解析、同比与变化计算、序列缺失降级。</summary>
public sealed class FundamentalFactorsTests
{
    /// <summary>构造一段等差数列读数（日频，日期正序）。</summary>
    /// <param name="count">读数个数。</param>
    /// <param name="start">首个值。</param>
    /// <param name="step">每期增量。</param>
    /// <returns>读数列表。</returns>
    private static IReadOnlyList<(DateOnly Date, double Value)> Series(int count, double start, double step)
    {
        var points = new List<(DateOnly Date, double Value)>();
        var date = new DateOnly(2026, 1, 1);
        for (int i = 0; i < count; i++)
        {
            points.Add((date.AddDays(i), start + step * i));
        }

        return points;
    }

    /// <summary>解析应跳过表头与缺失值（“.”），并按日期正序返回。</summary>
    [Fact]
    public void ParseSeriesSkipsHeaderAndMissingValues()
    {
        const string csv = "observation_date,DFII10\n2026-11-19,2.88\n2026-11-20,.\n2026-11-21,2.77\n";
        IReadOnlyList<(DateOnly Date, double Value)> points = FundamentalFactors.ParseSeries(csv);
        Assert.Equal(2, points.Count);
        Assert.Equal(2.88, points[0].Value);
        Assert.Equal(2.77, points[1].Value);
        Assert.Equal(new DateOnly(2026, 11, 21), points[1].Date);
    }

    /// <summary>收益率上行时近 20 期变化应以正基点呈现；CPI 应给出同比。</summary>
    [Fact]
    public void BuildPanelTextRendersChanges()
    {
        var data = new Dictionary<string, IReadOnlyList<(DateOnly Date, double Value)>>
        {
            ["DFII10"] = Series(30, 2.00, 0.01),
            ["DGS10"] = Series(30, 4.00, 0.01),
            ["DTWEXBGS"] = Series(30, 120.0, 0.1),
            ["VIXCLS"] = Series(30, 20.0, 0.5),
            ["CPIAUCSL"] = Series(14, 300.0, 1.0),
        };
        string panel = FundamentalFactors.BuildPanelText(data);
        Assert.Contains("实际利率：2.29%", panel);
        Assert.Contains("近 20 期 +20bp", panel);
        Assert.Contains("通胀：CPI 同比", panel);
    }

    /// <summary>序列缺失时对应行标注不可用，其余行正常渲染。</summary>
    [Fact]
    public void BuildPanelTextMarksMissingSeriesUnavailable()
    {
        var data = new Dictionary<string, IReadOnlyList<(DateOnly Date, double Value)>>
        {
            ["DFII10"] = Series(30, 2.00, 0.01),
        };
        string panel = FundamentalFactors.BuildPanelText(data);
        Assert.Contains("名义利率：不可用", panel);
        Assert.Contains("美元：不可用", panel);
        Assert.Contains("通胀：不可用", panel);
    }
}
