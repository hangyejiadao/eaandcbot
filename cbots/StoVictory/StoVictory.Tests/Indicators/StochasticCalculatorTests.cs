using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;
using StoVictory.Core.Indicators;
using Xunit;

namespace StoVictory.Tests.Indicators;

/// <summary>
/// 随机指标计算的单元测试：覆盖慢化平均与预热边界。
/// </summary>
public sealed class StochasticCalculatorTests
{
    /// <summary>验证 SlowK 与 PercentD 按简单平均计算。</summary>
    [Fact]
    public void CalculatesRawSlowAndSignalUsingSimpleAverages()
    {
        var bars = CreateBars(18);
        var actual = StochasticCalculator.Calculate(bars);
        Assert.Equal((actual.RawK[13] + actual.RawK[14] + actual.RawK[15]) / 3.0, actual.SlowK[15], 12);
        Assert.Equal((actual.SlowK[15] + actual.SlowK[16] + actual.SlowK[17]) / 3.0, actual.PercentD[17], 12);
    }

    /// <summary>验证三线各自的预热边界：数据不足处保持 NaN。</summary>
    [Fact]
    public void RespectsWarmupBoundaries()
    {
        var series = StochasticCalculator.Calculate(CreateBars(18));
        Assert.True(double.IsNaN(series.RawK[12])); Assert.False(double.IsNaN(series.RawK[13]));
        Assert.True(double.IsNaN(series.SlowK[14])); Assert.False(double.IsNaN(series.SlowK[15]));
        Assert.True(double.IsNaN(series.PercentD[16])); Assert.False(double.IsNaN(series.PercentD[17]));
    }

    /// <summary>
    /// 构造指定数量的合成 H1 K 线，用于随机指标测试。
    /// </summary>
    /// <param name="count">需要生成的 K 线数量。</param>
    /// <returns>合成的 K 线列表。</returns>
    private static List<MarketBar> CreateBars(int count) { var result = new List<MarketBar>(); for (var i = 0; i < count; i++) result.Add(new MarketBar(new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(i), i + 1, i + 2, i, i + 1.5, 100)); return result; }
}
