using VsCodeDebugBot.Core;
using Xunit;

namespace VsCodeDebugBot.Tests;

/// <summary>
/// 验证已收盘均线交叉的边界，不连接 cTrader，也不下单。
/// </summary>
public sealed class ClosedBarSignalTests
{
    /// <summary>
    /// 前一根快线不高于慢线、当前快线高于慢线时，必须判为金叉。
    /// </summary>
    [Fact]
    public void EvaluateCross_ReturnsBullish_WhenFastCrossesAboveSlow()
    {
        var signal = ClosedBarSignal.EvaluateCross(10, 11, 12, 11);

        Assert.Equal(SignalDirection.Bullish, signal);
    }

    /// <summary>
    /// 前一根快线不低于慢线、当前快线低于慢线时，必须判为死叉。
    /// </summary>
    [Fact]
    public void EvaluateCross_ReturnsBearish_WhenFastCrossesBelowSlow()
    {
        var signal = ClosedBarSignal.EvaluateCross(12, 11, 10, 11);

        Assert.Equal(SignalDirection.Bearish, signal);
    }

    /// <summary>
    /// 两根均线相等时不得判成交叉。
    /// </summary>
    [Fact]
    public void EvaluateCross_ReturnsNeutral_WhenValuesAreEqual()
    {
        var signal = ClosedBarSignal.EvaluateCross(10, 10, 10, 10);

        Assert.Equal(SignalDirection.Neutral, signal);
    }

    /// <summary>
    /// 已经处于多头关系时，不得把持续关系重复标成金叉。
    /// </summary>
    [Fact]
    public void EvaluateCross_ReturnsNeutral_WhenBullishRelationContinues()
    {
        var signal = ClosedBarSignal.EvaluateCross(12, 10, 13, 10);

        Assert.Equal(SignalDirection.Neutral, signal);
    }

    /// <summary>
    /// NaN 或无穷大必须视为数据不可用，返回中性。
    /// </summary>
    [Fact]
    public void EvaluateCross_ReturnsNeutral_WhenAnyValueIsNotFinite()
    {
        Assert.Equal(SignalDirection.Neutral, ClosedBarSignal.EvaluateCross(double.NaN, 1, 2, 1));
        Assert.Equal(SignalDirection.Neutral, ClosedBarSignal.EvaluateCross(1, double.PositiveInfinity, 2, 1));
    }
}
