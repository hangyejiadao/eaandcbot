using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证多因子面板计算器：趋势判定、数据不足降级与读数方向。</summary>
public sealed class AutoTradeFactorsTests
{
    /// <summary>构造一段匀速上涨的 K 线序列。</summary>
    /// <param name="count">K 线根数。</param>
    /// <param name="step">每根涨幅（价格单位）。</param>
    /// <returns>按时间正序的 K 线列表。</returns>
    private static List<AutoTradeFactors.Bar> RisingBars(int count, double step)
    {
        var bars = new List<AutoTradeFactors.Bar>();
        double price = 1000.0;
        for (int i = 0; i < count; i++)
        {
            price += step;
            bars.Add(new AutoTradeFactors.Bar(price - step, price + 1.0, price - step - 1.0, price));
        }

        return bars;
    }

    /// <summary>持续上涨 320 根时面板应给出 uptrend 背景与正动量。</summary>
    [Fact]
    public void RisingSeriesYieldsUptrendPanel()
    {
        string? panel = AutoTradeFactors.BuildPanelText("H4", RisingBars(320, 1.0));
        Assert.NotNull(panel);
        Assert.Contains("regime=uptrend", panel);
        Assert.Contains("ROC168=+", panel);
        Assert.Contains("RSI14=100.0", panel);
    }

    /// <summary>持续下跌 320 根时面板应给出 downtrend 背景与负动量。</summary>
    [Fact]
    public void FallingSeriesYieldsDowntrendPanel()
    {
        string? panel = AutoTradeFactors.BuildPanelText("H4", RisingBars(320, -1.0));
        Assert.NotNull(panel);
        Assert.Contains("regime=downtrend", panel);
        Assert.Contains("ROC168=-", panel);
    }

    /// <summary>K 线不足 60 根时不生成面板。</summary>
    [Fact]
    public void InsufficientBarsYieldNoPanel()
    {
        Assert.Null(AutoTradeFactors.BuildPanelText("H4", RisingBars(30, 1.0)));
    }

    /// <summary>根数够生成面板但不足 200 根时，MA200 与 ROC168 应标注不可用、regime 为 unknown。</summary>
    [Fact]
    public void ShortSeriesMarksLongFactorsUnavailable()
    {
        string? panel = AutoTradeFactors.BuildPanelText("H4", RisingBars(100, 1.0));
        Assert.NotNull(panel);
        Assert.Contains("MA200=不可用", panel);
        Assert.Contains("regime=unknown", panel);
    }

    /// <summary>结构化快照应与文本面板同口径：持续上涨时动量与偏离为正、趋势为 uptrend。</summary>
    [Fact]
    public void BuildSnapshotMatchesPanelForRisingSeries()
    {
        AutoTradeFactors.FactorSnapshot? snapshot = AutoTradeFactors.BuildSnapshot(RisingBars(320, 1.0));
        Assert.NotNull(snapshot);
        Assert.True(snapshot!.Roc168Percent > 0);
        Assert.True(snapshot.Ma200DeviationPercent > 0);
        Assert.Equal("uptrend", snapshot.Regime);
        Assert.Equal(100.0, snapshot.Rsi14);
    }

    /// <summary>结构化快照在 K 线不足 60 根时应返回 null。</summary>
    [Fact]
    public void BuildSnapshotReturnsNullBelowMinimumBars()
    {
        Assert.Null(AutoTradeFactors.BuildSnapshot(RisingBars(30, 1.0)));
    }
}
