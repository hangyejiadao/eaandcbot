using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using Xunit;

namespace StoVictory.Tests.Patterns;

/// <summary>
/// 趋势判定的单元测试：覆盖多空对称合格、摆动未确认、无效输入与趋势占比门槛。
/// </summary>
public sealed class TrendQualifierTests
{
    /// <summary>验证下跌趋势在确认更低高低点后为多单合格。</summary>
    [Fact]
    public void QualifiesDowntrendForLongWithConfirmedLowerPivots()
    {
        var fixture = CreateFixture(down: true);
        var result = TrendQualifier.Evaluate(fixture.Bars, fixture.Atr, fixture.Ema, fixture.Pivots, 69);
        Assert.Equal(TrendDirection.DowntrendForLong, result.Direction);
        Assert.Equal(PivotType.Low, result.Extreme!.Value.Type);
    }

    /// <summary>验证上涨趋势镜像为空单合格。</summary>
    [Fact]
    public void QualifiesMirroredUptrendForShort()
    {
        var fixture = CreateFixture(down: false);
        var result = TrendQualifier.Evaluate(fixture.Bars, fixture.Atr, fixture.Ema, fixture.Pivots, 69);
        Assert.Equal(TrendDirection.UptrendForShort, result.Direction);
        Assert.Equal(PivotType.High, result.Extreme!.Value.Type);
    }

    /// <summary>验证摆动点尚未全部确认时不判为合格。</summary>
    [Fact]
    public void RejectsBeforeAllPivotsAreConfirmed()
    {
        var fixture = CreateFixture(down: true);
        var result = TrendQualifier.Evaluate(fixture.Bars, fixture.Atr, fixture.Ema, fixture.Pivots, 66);
        Assert.False(result.IsQualified);
    }

    /// <summary>验证零 ATR 与历史不足分别返回对应拒绝原因。</summary>
    [Fact]
    public void RejectsZeroAtrAndInsufficientHistory()
    {
        var fixture = CreateFixture(down: true);
        fixture.Atr[69] = 0;
        Assert.Equal("InvalidInput", TrendQualifier.Evaluate(fixture.Bars, fixture.Atr, fixture.Ema, fixture.Pivots, 69).Reason);
        Assert.Equal("InsufficientHistory", TrendQualifier.Evaluate(fixture.Bars, fixture.Atr, fixture.Ema, fixture.Pivots, 40).Reason);
    }

    /// <summary>验证趋势侧收盘占比低于 33 根时不判为合格。</summary>
    [Fact]
    public void RejectsWhenFewerThanThirtyThreeClosesAreOnTrendSide()
    {
        var fixture = CreateFixture(down: true);
        for (var i = 20; i <= 39; i++) fixture.Bars[i] = fixture.Bars[i] with { Close = fixture.Ema[i] + 0.1, High = fixture.Ema[i] + 0.2 };
        Assert.False(TrendQualifier.Evaluate(fixture.Bars, fixture.Atr, fixture.Ema, fixture.Pivots, 69).IsQualified);
    }

    /// <summary>
    /// 构造多空方向的趋势判定测试夹具。
    /// </summary>
    /// <param name="down">true 构造下跌趋势夹具，false 构造上涨趋势夹具。</param>
    /// <returns>包含 K 线、ATR、EMA 与摆动点的夹具。</returns>
    private static Fixture CreateFixture(bool down)
    {
        var bars = new MarketBar[70]; var atr = new double[70]; var ema = new double[70];
        for (var i = 0; i < 70; i++)
        {
            var center = down ? 120 - i : 80 + i;
            bars[i] = new MarketBar(new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(i), center, center + 1, center - 1, center, 100);
            atr[i] = 1; ema[i] = down ? center + 2 : center - 2;
        }
        var pivots = down
            ? new List<ConfirmedPivot> { P(PivotType.High, 40, 115), P(PivotType.Low, 45, 105), P(PivotType.High, 55, 100), P(PivotType.Low, 65, 90) }
            : new List<ConfirmedPivot> { P(PivotType.Low, 40, 85), P(PivotType.High, 45, 95), P(PivotType.Low, 55, 100), P(PivotType.High, 65, 110) };
        return new Fixture(bars, atr, ema, pivots);
    }

    /// <summary>
    /// 构造一根已确认摆动点。
    /// </summary>
    /// <param name="type">摆动点类型。</param>
    /// <param name="index">摆动点 K 线索引。</param>
    /// <param name="price">摆动点价格。</param>
    /// <returns>已确认的摆动点。</returns>
    private static ConfirmedPivot P(PivotType type, int index, double price) => new(type, index, index + 2, new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(index), price);

    /// <summary>
    /// 趋势判定测试夹具：K 线、ATR、EMA 与摆动点列表。
    /// </summary>
    /// <param name="Bars">合成 K 线数组。</param>
    /// <param name="Atr">ATR 序列。</param>
    /// <param name="Ema">EMA50 序列。</param>
    /// <param name="Pivots">已确认摆动点列表。</param>
    private sealed record Fixture(MarketBar[] Bars, double[] Atr, double[] Ema, IReadOnlyList<ConfirmedPivot> Pivots);
}
