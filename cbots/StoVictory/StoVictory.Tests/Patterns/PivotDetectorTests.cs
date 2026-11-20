using System;
using System.Linq;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using Xunit;

namespace StoVictory.Tests.Patterns;

/// <summary>
/// 摆动点检测的单元测试：覆盖严格极值、平台期与无效窗口。
/// </summary>
public sealed class PivotDetectorTests
{
    /// <summary>验证严格高点被识别并在两根本后 K 线确认。</summary>
    [Fact]
    public void DetectsStrictHighAndExposesItTwoBarsLater()
    {
        var bars = new[] { Bar(1, 3), Bar(2, 4), Bar(3, 6), Bar(2, 4), Bar(1, 3) };
        var pivot = Assert.Single(PivotDetector.Detect(bars));
        Assert.Equal(PivotType.High, pivot.Type);
        Assert.Equal(2, pivot.PivotIndex);
        Assert.Equal(4, pivot.ConfirmedIndex);
    }

    /// <summary>验证相等价格平台期不产生摆动点。</summary>
    [Fact]
    public void EqualHighPlateauDoesNotCreatePivot()
    {
        var bars = new[] { Bar(1, 3), Bar(2, 4), Bar(3, 6), Bar(3, 6), Bar(1, 3), Bar(0, 2) };
        Assert.DoesNotContain(PivotDetector.Detect(bars), p => p.Type == PivotType.High);
    }

    /// <summary>验证无效或零波幅窗口不产生摆动点。</summary>
    [Fact]
    public void InvalidOrZeroRangeWindowDoesNotCreatePivot()
    {
        var bars = new[] { Bar(1, 3), Bar(2, 4), Bar(5, 5), Bar(2, 4), Bar(1, 3) };
        Assert.Empty(PivotDetector.Detect(bars));
    }

    /// <summary>
    /// 构造一根指定高低价的合成 K 线。
    /// </summary>
    /// <param name="low">最低价。</param>
    /// <param name="high">最高价。</param>
    /// <returns>合成的 K 线。</returns>
    private static MarketBar Bar(double low, double high)
    {
        var index = _index++;
        var close = (low + high) / 2;
        return new MarketBar(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(index), close, high, low, close, 100);
    }

    /// <summary>生成 K 线时使用的递增时间索引。</summary>
    private static int _index;
}
