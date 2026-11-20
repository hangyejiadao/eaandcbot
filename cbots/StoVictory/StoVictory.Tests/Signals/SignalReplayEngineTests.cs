using System;
using System.Collections.Generic;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;
using Xunit;

namespace StoVictory.Tests.Signals;

/// <summary>
/// 信号重放引擎的单元测试：覆盖确定性、历史不足、乱序拒绝与实时信号筛选。
/// </summary>
public sealed class SignalReplayEngineTests
{
    /// <summary>验证相同已收盘 K 线两次重放的结果完全一致。</summary>
    [Fact]
    public void ReplayIsDeterministicForSameClosedBars()
    {
        var bars = CreateBars(300);
        var engine = new SignalReplayEngine();
        var first = engine.Replay(bars, "EURUSD", "h1", StrategyBaseline.StochasticCross, StrategyParameters.V1);
        var second = engine.Replay(bars, "EURUSD", "h1", StrategyBaseline.StochasticCross, StrategyParameters.V1);
        Assert.Equal(first.FinalSnapshot, second.FinalSnapshot);
        Assert.Equal(first.Observations, second.Observations);
        Assert.Equal(first.EventCounts, second.EventCounts);
    }

    /// <summary>验证历史不足时返回显式的 InsufficientBars 状态。</summary>
    [Fact]
    public void ReplayReturnsExplicitInsufficientBarsState()
    {
        var result = new SignalReplayEngine().Replay(CreateBars(99), "EURUSD", "h1", StrategyBaseline.StochasticCross, StrategyParameters.V1);
        Assert.Equal(SetupState.Idle, result.FinalSnapshot.State);
        Assert.Equal("InsufficientBars", result.FinalSnapshot.Reason);
        Assert.Empty(result.Observations);
        Assert.Equal(1, result.EventCounts["InsufficientBars"]);
    }

    /// <summary>验证乱序 K 线会抛出参数异常。</summary>
    [Fact]
    public void ReplayRejectsOutOfOrderBars()
    {
        var bars = CreateBars(120);
        bars[60] = bars[59];
        Assert.Throws<ArgumentException>(() => new SignalReplayEngine().Replay(bars, "EURUSD", "h1", StrategyBaseline.StochasticCross, StrategyParameters.V1));
    }

    /// <summary>验证实时模式只接受最近已收盘 K 线确认的信号，拒绝陈旧重放信号。</summary>
    [Fact]
    public void CurrentClosedBarSelectionRejectsStaleReplaySignals()
    {
        var latest = new DateTime(2023, 7, 21, 13, 0, 0, DateTimeKind.Utc);
        var current = new SignalObservation("current", TrendDirection.DowntrendForLong, latest, latest, 1.0);
        var stale = current with { SignalId = "stale", ConfirmationTimeUtc = latest.AddHours(-1) };

        Assert.True(SignalReplayEngine.IsCurrentClosedBarSignal(current, latest));
        Assert.False(SignalReplayEngine.IsCurrentClosedBarSignal(stale, latest));
        Assert.Throws<ArgumentException>(() => SignalReplayEngine.IsCurrentClosedBarSignal(current, DateTime.SpecifyKind(latest, DateTimeKind.Local)));
    }

    /// <summary>
    /// 构造指定数量的合成 H1 K 线。
    /// </summary>
    /// <param name="count">需要生成的 K 线数量。</param>
    /// <returns>按时间升序排列的合成 K 线列表。</returns>
    private static List<MarketBar> CreateBars(int count)
    {
        var result = new List<MarketBar>();
        for (var index = 0; index < count; index++)
        {
            var center = 100 + Math.Sin(index / 8.0) * 5 + index * 0.002;
            result.Add(new MarketBar(new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(index), center, center + 1, center - 1, center + 0.2, 100));
        }
        return result;
    }
}
