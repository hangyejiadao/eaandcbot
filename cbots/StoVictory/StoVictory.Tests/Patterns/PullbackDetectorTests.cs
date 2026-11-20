using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using Xunit;

namespace StoVictory.Tests.Patterns;

/// <summary>
/// 回撤检测的单元测试：覆盖多空对称武装、等待条件与失效条件。
/// </summary>
public sealed class PullbackDetectorTests
{
    /// <summary>验证多单回撤在三根 K 线内达到超买阈值后武装。</summary>
    [Fact]
    public void ArmsLongPullbackAtThreeBarsWithOverboughtK()
    {
        var fixture = Create(true, new[] { 81.0, 70.0, 60.0 });
        var result = PullbackDetector.Evaluate(fixture.Bars, fixture.K, fixture.Trend, 13);
        Assert.True(result.IsArmed); Assert.Equal(0.3, result.Ratio, 12); Assert.Equal(11, result.StochasticExtremeIndex);
    }

    /// <summary>验证空单回撤镜像武装（超卖阈值）。</summary>
    [Fact]
    public void ArmsMirroredShortPullbackWithOversoldK()
    {
        var fixture = Create(false, new[] { 19.0, 30.0, 40.0 });
        Assert.True(PullbackDetector.Evaluate(fixture.Bars, fixture.K, fixture.Trend, 13).IsArmed);
    }

    /// <summary>验证回撤过短或 Sto 极值缺失时保持等待状态。</summary>
    [Fact]
    public void WaitsWhenTooShortOrStochasticExtremeMissing()
    {
        var fixture = Create(true, new[] { 70.0, 70.0, 70.0 });
        Assert.Equal("PullbackTooShort", PullbackDetector.Evaluate(fixture.Bars, fixture.K, fixture.Trend, 12).Reason);
        Assert.Equal("StochasticExtremeMissing", PullbackDetector.Evaluate(fixture.Bars, fixture.K, fixture.Trend, 13).Reason);
    }

    /// <summary>验证回撤过深或推进段起点被突破时判为失效。</summary>
    [Fact]
    public void ExpiresWhenTooDeepOrImpulseStartBroken()
    {
        var fixture = Create(true, new[] { 81.0, 70.0, 60.0 });
        fixture.Bars[13] = fixture.Bars[13] with { High = 96, Close = 95 };
        Assert.Equal("PullbackTooDeep", PullbackDetector.Evaluate(fixture.Bars, fixture.K, fixture.Trend, 13).Reason);
        fixture.Bars[13] = fixture.Bars[13] with { High = 101, Close = 100 };
        Assert.Equal("ImpulseStartBroken", PullbackDetector.Evaluate(fixture.Bars, fixture.K, fixture.Trend, 13).Reason);
    }

    /// <summary>
    /// 构造多空方向的回撤测试夹具。
    /// </summary>
    /// <param name="longDirection">true 构造多单（下跌趋势）夹具，false 构造空单（上涨趋势）夹具。</param>
    /// <param name="k">回撤期间使用的 Sto 值序列。</param>
    /// <returns>包含 K 线、Sto 序列与趋势判定的夹具。</returns>
    private static Fixture Create(bool longDirection, double[] k)
    {
        var bars = new MarketBar[14]; var values = new double[14];
        for (var i = 0; i < bars.Length; i++) { var c = longDirection ? 100 - i : 80 + i; bars[i] = new MarketBar(new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(i), c, c + 1, c - 1, c, 100); values[i] = 50; }
        if (longDirection) { bars[10] = bars[10] with { Open=90, High=91, Low=90, Close=90.5 }; bars[11]=bars[11] with { Open=91,High=92,Low=90.5,Close=91.5 }; bars[12]=bars[12] with { Open=92,High=92.5,Low=91,Close=92 }; bars[13]=bars[13] with { Open=92,High=93,Low=91.5,Close=92.5 }; }
        else { bars[10] = bars[10] with { Open=90, High=90, Low=89, Close=89.5 }; bars[11]=bars[11] with { Open=89,High=89.5,Low=88,Close=88.5 }; bars[12]=bars[12] with { Open=88,High=89,Low=87.5,Close=88 }; bars[13]=bars[13] with { Open=88,High=88.5,Low=87,Close=87.5 }; }
        for (var i = 0; i < k.Length; i++) values[11 + i] = k[i];
        var start = new ConfirmedPivot(longDirection ? PivotType.High : PivotType.Low, 5, 7, bars[5].OpenTimeUtc, longDirection ? 100 : 80);
        var extreme = new ConfirmedPivot(longDirection ? PivotType.Low : PivotType.High, 10, 12, bars[10].OpenTimeUtc, 90);
        var trend = new TrendQualification(longDirection ? TrendDirection.DowntrendForLong : TrendDirection.UptrendForShort, "Qualified", extreme, start);
        return new Fixture(bars, values, trend);
    }

    /// <summary>
    /// 回撤测试夹具：合成 K 线、Sto 主线与趋势判定。
    /// </summary>
    /// <param name="Bars">合成 K 线数组。</param>
    /// <param name="K">Sto 主线值数组。</param>
    /// <param name="Trend">趋势判定结果。</param>
    private sealed record Fixture(MarketBar[] Bars, double[] K, TrendQualification Trend);
}
