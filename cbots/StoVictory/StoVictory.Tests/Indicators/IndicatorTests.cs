using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;
using StoVictory.Core.Indicators;
using Xunit;

namespace StoVictory.Tests.Indicators;

/// <summary>
/// 指标计算的单元测试：覆盖 EMA 启动、Wilder ATR 递推、零波幅失效与有效窗口重启。
/// </summary>
public sealed class IndicatorTests
{
    /// <summary>验证 EMA 预热期用简单平均启动，之后按指数权重更新。</summary>
    [Fact]
    public void EmaStartsWithSimpleAverageAndThenUsesExponentialUpdate()
    {
        var bars = Bars(1, 2, 3, 4);
        var ema = EmaCalculator.Calculate(bars, 3);
        Assert.True(double.IsNaN(ema[1]));
        Assert.Equal(2, ema[2], 12);
        Assert.Equal(3, ema[3], 12);
    }

    /// <summary>验证 Wilder ATR 首值取窗口平均，之后递归平滑。</summary>
    [Fact]
    public void WilderAtrUsesInitialAverageAndRecursiveSmoothing()
    {
        var bars = Bars(new double[] { 10, 11, 12, 13 }, 2);
        var atr = WilderAtrCalculator.Calculate(bars, 3);
        Assert.Equal(2, atr[2], 12);
        Assert.Equal(2, atr[3], 12);
    }

    /// <summary>验证零波幅 K 线使 ATR 从该点起失效。</summary>
    [Fact]
    public void ZeroRangeInvalidatesAtrFromThatPoint()
    {
        var bars = new List<MarketBar>(Bars(new double[] { 10, 11, 12 }, 2))
        {
            new(new DateTime(2020,1,1,3,0,0,DateTimeKind.Utc), 13, 13, 13, 13, 1)
        };
        var atr = WilderAtrCalculator.Calculate(bars, 3);
        Assert.True(double.IsNaN(atr[3]));
    }

    /// <summary>验证完整有效窗口出现后 ATR 与 EMA 均重新启动计算。</summary>
    [Fact]
    public void AtrAndEmaRestartAfterACompleteValidWindow()
    {
        var bars = new List<MarketBar>(Bars(new double[] { 10, 11, 12 }, 2))
        {
            new(new DateTime(2020,1,1,3,0,0,DateTimeKind.Utc),13,12,11,13,1),
            new(new DateTime(2020,1,1,4,0,0,DateTimeKind.Utc),14,15,13,14,100),
            new(new DateTime(2020,1,1,5,0,0,DateTimeKind.Utc),15,16,14,15,100),
            new(new DateTime(2020,1,1,6,0,0,DateTimeKind.Utc),16,17,15,16,100),
            new(new DateTime(2020,1,1,7,0,0,DateTimeKind.Utc),17,18,16,17,100)
        };
        var atr=WilderAtrCalculator.Calculate(bars,3);var ema=EmaCalculator.Calculate(bars,3);
        Assert.True(double.IsNaN(atr[6]));Assert.False(double.IsNaN(atr[7]));
        Assert.True(double.IsNaN(ema[5]));Assert.False(double.IsNaN(ema[6]));
    }

    /// <summary>
    /// 用收盘价序列创建默认波幅为 1 的合成 K 线。
    /// </summary>
    /// <param name="closes">收盘价序列。</param>
    /// <returns>合成的 K 线列表。</returns>
    private static IReadOnlyList<MarketBar> Bars(params double[] closes) => Bars(closes, 1);

    /// <summary>
    /// 用收盘价序列与指定波幅创建合成 K 线。
    /// </summary>
    /// <param name="closes">收盘价序列。</param>
    /// <param name="range">每根 K 线的高低价波幅。</param>
    /// <returns>合成的 K 线列表。</returns>
    private static IReadOnlyList<MarketBar> Bars(double[] closes, double range)
    {
        var result = new List<MarketBar>();
        for (var i = 0; i < closes.Length; i++) result.Add(new MarketBar(new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(i), closes[i], closes[i] + range / 2, closes[i] - range / 2, closes[i], 100));
        return result;
    }
}
