using System;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;
using Xunit;

namespace StoVictory.Tests.Signals;

/// <summary>
/// 入场/退出规则与信号去重的单元测试：覆盖价格确认、Sto 交叉、镜像、阈值配置与实时模式。
/// </summary>
public sealed class EntryExitRuleTests
{
    /// <summary>验证价格确认基线要求收盘突破前一 K 线高点且只在下一根执行。</summary>
    [Fact]
    public void PriceConfirmationIsStrictAndUsesNextBar()
    {
        var bars = Bars(15); var setup = Setup(true, 10, 88);
        bars[11] = bars[11] with { Open=90, High=91, Low=89, Close=90 };
        bars[12] = bars[12] with { Open=90, High=92, Low=88, Close=91 };
        Assert.False(EntryRuleEvaluator.Evaluate(setup,StrategyBaseline.PriceConfirmation,StrategyParameters.V1,bars,Values(15,50),Values(15,50),12).IsConfirmed);
        bars[12] = bars[12] with { Close=91.1 };
        var decision=EntryRuleEvaluator.Evaluate(setup,StrategyBaseline.PriceConfirmation,StrategyParameters.V1,bars,Values(15,50),Values(15,50),12);
        Assert.True(decision.IsConfirmed); Assert.Equal(13,decision.PlannedEntryIndex); Assert.Equal(88,decision.ProtectiveAnchor);
    }

    /// <summary>验证 Sto 交叉多单要求延伸后先到超卖区再向上穿越。</summary>
    [Fact]
    public void StochasticLongRequiresPostExtensionOversoldThenCross()
    {
        var bars=Bars(15); var k=Values(15,30); var d=Values(15,35); var setup=Setup(true,10,88);
        k[11]=20; d[11]=25; k[12]=31; d[12]=30;
        Assert.True(EntryRuleEvaluator.Evaluate(setup,StrategyBaseline.StochasticCross,StrategyParameters.V1,bars,k,d,12).IsConfirmed);
        k[11]=21;
        Assert.False(EntryRuleEvaluator.Evaluate(setup,StrategyBaseline.StochasticCross,StrategyParameters.V1,bars,k,d,12).IsConfirmed);
    }

    /// <summary>验证空单 Sto 交叉完全镜像（超买后向下穿越）。</summary>
    [Fact]
    public void StochasticShortIsMirrored()
    {
        var bars=Bars(15); var k=Values(15,70); var d=Values(15,65); var setup=Setup(false,10,102);
        k[11]=80; d[11]=75; k[12]=69; d[12]=70;
        Assert.True(EntryRuleEvaluator.Evaluate(setup,StrategyBaseline.StochasticCross,StrategyParameters.V1,bars,k,d,12).IsConfirmed);
    }

    /// <summary>验证 Sto 交叉使用配置的阈值而非硬编码 80/20。</summary>
    [Fact]
    public void StochasticConfirmationUsesConfiguredThresholdsForBothDirections()
    {
        var parameters = StrategyParameters.V1 with { Overbought = 75, Oversold = 25 };
        var bars = Bars(15);
        var k = Values(15, 30);
        var d = Values(15, 35);

        k[11] = 25; d[11] = 27; k[12] = 31; d[12] = 30;
        Assert.True(EntryRuleEvaluator.Evaluate(Setup(true,10,88),StrategyBaseline.StochasticCross,parameters,bars,k,d,12).IsConfirmed);

        k[11] = 75; d[11] = 73; k[12] = 69; d[12] = 70;
        Assert.True(EntryRuleEvaluator.Evaluate(Setup(false,10,102),StrategyBaseline.StochasticCross,parameters,bars,k,d,12).IsConfirmed);
    }

    /// <summary>验证 Armed 极值模式只要求延伸后的交叉，不要求延伸后再次到极值。</summary>
    [Fact]
    public void ArmedExtremeModeRequiresOnlyPostExtensionCross()
    {
        var parameters = StrategyParameters.V1 with { StochasticExtremeMode = StochasticExtremeMode.Armed };
        var bars = Bars(15);
        var k = Values(15, 30);
        var d = Values(15, 35);
        k[11] = 29; d[11] = 31;
        k[12] = 31; d[12] = 30;

        Assert.True(EntryRuleEvaluator.Evaluate(Setup(true,10,88),StrategyBaseline.StochasticCross,parameters,bars,k,d,12).IsConfirmed);
        Assert.False(EntryRuleEvaluator.Evaluate(Setup(true,10,88),StrategyBaseline.StochasticCross,StrategyParameters.V1,bars,k,d,12).IsConfirmed);
    }

    /// <summary>验证实时入场模式在最近已收盘 K 线确认且不要求未来 K 线。</summary>
    [Fact]
    public void LiveEntryModeConfirmsAtLatestClosedBarWithoutFutureBar()
    {
        var bars=Bars(13);var k=Values(13,30);var d=Values(13,35);var setup=Setup(true,10,88);
        k[11]=20;d[11]=25;k[12]=31;d[12]=30;
        Assert.False(EntryRuleEvaluator.Evaluate(setup,StrategyBaseline.StochasticCross,StrategyParameters.V1,bars,k,d,12).IsConfirmed);
        var live=EntryRuleEvaluator.Evaluate(setup,StrategyBaseline.StochasticCross,StrategyParameters.V1,bars,k,d,12,requireNextBar:false);
        Assert.True(live.IsConfirmed);Assert.Null(live.PlannedEntryIndex);
    }

    /// <summary>验证实时退出模式在最近已收盘 K 线返回决策且不要求未来 K 线。</summary>
    [Fact]
    public void LiveExitModeReturnsDecisionAtLatestClosedBar()
    {
        var bars=Bars(51);var ema=Values(51,100);bars[49]=bars[49] with{Close=99};bars[50]=bars[50] with{Close=101};
        Assert.False(ExitRuleEvaluator.Evaluate(TrendDirection.DowntrendForLong,bars,ema,0,50).ShouldExit);
        var live=ExitRuleEvaluator.Evaluate(TrendDirection.DowntrendForLong,bars,ema,0,50,50,requireNextBar:false);
        Assert.True(live.ShouldExit);Assert.Equal(ExitReason.EmaAndTime,live.Reason);Assert.Null(live.PlannedExitIndex);
    }

    /// <summary>验证退出规则分别识别 EMA 穿越、时间退出与两者同时成立。</summary>
    [Fact]
    public void ExitDetectsEmaCrossTimeAndCombinedReason()
    {
        var bars=Bars(60); var ema=Values(60,100); bars[49]=bars[49] with { Close=99 }; bars[50]=bars[50] with { Close=101 };
        Assert.Equal(ExitReason.EmaAndTime,ExitRuleEvaluator.Evaluate(TrendDirection.DowntrendForLong,bars,ema,0,50).Reason);
        bars[50]=bars[50] with { Close=99 };
        Assert.Equal(ExitReason.Time,ExitRuleEvaluator.Evaluate(TrendDirection.DowntrendForLong,bars,ema,0,50).Reason);
        bars[40]=bars[40] with { Close=99 }; bars[41]=bars[41] with { Close=101 };
        Assert.Equal(ExitReason.EmaCross,ExitRuleEvaluator.Evaluate(TrendDirection.DowntrendForLong,bars,ema,0,41).Reason);
    }

    /// <summary>验证信号注册表拒绝重复信号 ID。</summary>
    [Fact]
    public void SignalRegistryRejectsDuplicateId()
    {
        var registry=new SignalRegistry(); Assert.True(registry.TryRegister("id")); Assert.False(registry.TryRegister("id")); Assert.True(registry.Contains("id"));
    }

    /// <summary>
    /// 构造处于 FinalExtensionSeen 状态的形态快照。
    /// </summary>
    /// <param name="isLong">是否为多单形态。</param>
    /// <param name="finalIndex">最终延伸 K 线索引。</param>
    /// <param name="anchor">保护锚点价格。</param>
    /// <returns>最终延伸已确认的形态快照。</returns>
    private static SetupSnapshot Setup(bool isLong,int finalIndex,double anchor) { var e=new ConfirmedPivot(isLong?PivotType.Low:PivotType.High,8,10,Time(8),isLong?90:100); var s=new ConfirmedPivot(isLong?PivotType.High:PivotType.Low,3,5,Time(3),isLong?100:90); var t=new TrendQualification(isLong?TrendDirection.DowntrendForLong:TrendDirection.UptrendForShort,"Qualified",e,s); return new SetupSnapshot(SetupState.FinalExtensionSeen,"Final",t,finalIndex,finalIndex,anchor,"id",0); }

    /// <summary>
    /// 构造指定数量的合成 K 线。
    /// </summary>
    /// <param name="count">K 线数量。</param>
    /// <returns>合成的 K 线数组。</returns>
    private static MarketBar[] Bars(int count) { var b=new MarketBar[count]; for(var i=0;i<count;i++) b[i]=new MarketBar(Time(i),100,101,99,100,100); return b; }

    /// <summary>
    /// 构造全部为指定值的指标序列。
    /// </summary>
    /// <param name="count">序列长度。</param>
    /// <param name="value">填充值。</param>
    /// <returns>指标值数组。</returns>
    private static double[] Values(int count,double value) { var a=new double[count]; for(var i=0;i<count;i++)a[i]=value; return a; }

    /// <summary>
    /// 构造指定索引对应的 UTC 时间。
    /// </summary>
    /// <param name="index">小时偏移索引。</param>
    /// <returns>UTC 时间。</returns>
    private static DateTime Time(int index)=>new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(index);
}
