using System;
using StoVictory.Core.Backtesting;
using Xunit;

namespace StoVictory.Tests.Backtesting;

/// <summary>
/// 风控模型的单元测试：覆盖交易量合法化、点差/保证金拒绝、紧止损策略与日内风控守卫。
/// </summary>
public sealed class RiskModelTests
{
    /// <summary>验证交易量向下取整到 1000 步进且计划风险不超预算。</summary>
    [Fact]
    public void PositionSizerRoundsDownAndKeepsRiskWithinBudget()
    {
        var result=PositionSizer.Calculate(10000,1.10008,1.098,1.2);
        Assert.True(result.IsAllowed);Assert.Equal(4000,result.VolumeUnits);Assert.InRange(result.PlannedRiskUsd,0,10.1);Assert.True(result.MarginLevelPercent>=300);
    }

    /// <summary>验证点差占比过高与保证金不足分别返回对应拒绝原因。</summary>
    [Fact]
    public void PositionSizerRejectsCostDominatedStopAndLowMargin()
    {
        Assert.Equal("SpreadRatioExceeded",PositionSizer.Calculate(10000,1.10008,1.0995,1.2).Reason);
        Assert.Equal("MarginLevelTooLow",PositionSizer.Calculate(10000,1.1,1.0999,0).Reason);
    }

    /// <summary>验证 Widen 策略只向外移动多单止损并保持风险在预算内。</summary>
    [Fact]
    public void WidenPolicyMovesLongStopOutwardAndKeepsRiskWithinBudget()
    {
        var entry=1.10008;var original=1.0995;
        var adjusted=StopLossPlanner.Apply(entry,original,true,1.2,TightStopPolicy.WidenToCostFloor);
        var sizing=PositionSizer.Calculate(10000,entry,adjusted,1.2);
        Assert.True(adjusted<original);Assert.True(sizing.IsAllowed);Assert.True(sizing.PlannedRiskUsd<=10.1);
        Assert.True(1.2*ExecutionCostModel.PipSize/Math.Abs(entry-adjusted)<=0.15+1e-12);
    }

    /// <summary>验证空单 Widen 策略镜像对称，Reject 策略保持原始止损不变。</summary>
    [Fact]
    public void WidenPolicyIsMirroredAndRejectPolicyIsUnchanged()
    {
        Assert.Equal(1.1005,StopLossPlanner.Apply(1.1,1.1005,false,1.2,TightStopPolicy.Reject));
        Assert.True(StopLossPlanner.Apply(1.1,1.1005,false,1.2,TightStopPolicy.WidenToCostFloor)>1.1005);
    }

    /// <summary>验证连续三笔亏损锁定新开仓，并在下一个 UTC 日重置。</summary>
    [Fact]
    public void DailyGuardLocksThreeLossesAndResetsNextUtcDay()
    {
        var start=new DateTime(2026,7,19,1,0,0,DateTimeKind.Utc);var guard=new DailyRiskGuard(start,10000);
        guard.RecordClosedTrade(start,9990,-10);guard.RecordClosedTrade(start,9980,-10);guard.RecordClosedTrade(start,9970,-10);
        Assert.False(guard.CanOpen(start,9970,out var reason));Assert.Equal("ConsecutiveLossLocked",reason);
        Assert.True(guard.CanOpen(start.AddDays(1),9970,out _));
    }

    /// <summary>验证当日回撤达到 0.50% 后禁止新开仓。</summary>
    [Fact]
    public void DailyGuardLocksAtHalfPercentDrawdown()
    {
        var start=new DateTime(2026,7,19,1,0,0,DateTimeKind.Utc);var guard=new DailyRiskGuard(start,10000);
        Assert.False(guard.CanOpen(start,9950,out var reason));Assert.Equal("DailyLossLocked",reason);
    }
}
