using System;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;
using Xunit;

namespace StoVictory.Tests.Signals;

/// <summary>
/// 形态状态机的单元测试：覆盖状态推进、镜像、超时、冷却、信号 ID 稳定性与影线突破。
/// </summary>
public sealed class SetupStateMachineTests
{
    /// <summary>验证每根 K 线最多推进一个状态，并生成稳定的多单信号 ID。</summary>
    [Fact]
    public void AdvancesAtMostOneStatePerBarAndBuildsStableLongId()
    {
        var machine = new SetupStateMachine("EURUSD", "h1", StrategyBaseline.PriceConfirmation); var trend = Trend(true); var armed = new PullbackEvaluation(true,false,"Armed",10,3,0.3,5);
        Assert.Equal(SetupState.TrendQualified, machine.Process(10, Bar(10, 90), 1, trend, armed).State);
        Assert.Equal(SetupState.CounterSwingArmed, machine.Process(11, Bar(11, 90), 1, trend, armed).State);
        var final = machine.Process(12, Bar(12, 88, low:87), 1, trend, armed);
        Assert.Equal(SetupState.FinalExtensionSeen, final.State);
        Assert.Contains("|Long|", final.SignalId);
        Assert.Contains("PriceConfirmation", final.SignalId);
    }

    /// <summary>验证空单最终延伸镜像并持续更新保护高点。</summary>
    [Fact]
    public void MirrorsShortExtensionAndUpdatesProtectiveHigh()
    {
        var machine = ArmedMachine(false); var trend = Trend(false); var armed = Armed();
        var final = machine.Process(12, Bar(12, 102, high:103), 1, trend, armed);
        Assert.Equal(103, final.ProtectiveAnchor);
        var updated = machine.Process(13, Bar(13, 101, high:105), 1, trend, armed);
        Assert.Equal(105, updated.ProtectiveAnchor);
    }

    /// <summary>验证 20 根 K 线内未延伸则失效，并在下一根复位到 Idle。</summary>
    [Fact]
    public void ExpiresAfterTwentyBarsWithoutExtensionAndResetsNextBar()
    {
        var machine = ArmedMachine(true); var trend = Trend(true); var armed = Armed();
        Assert.Equal(SetupState.Expired, machine.Process(32, Bar(32, 90), 1, trend, armed).State);
        Assert.Equal(SetupState.Idle, machine.Process(33, Bar(33, 90), 1, trend, armed).State);
    }

    /// <summary>验证最终延伸后 10 根确认窗口内未确认则失效。</summary>
    [Fact]
    public void FinalExtensionExpiresAfterTenConfirmationBars()
    {
        var machine = ArmedMachine(true); var trend = Trend(true); var armed = Armed();
        machine.Process(12, Bar(12, 88, low:87), 1, trend, armed);
        Assert.Equal(SetupState.Expired, machine.Process(23, Bar(23, 89, low:86), 1, trend, armed).State);
    }

    /// <summary>验证冷却状态消耗完整的 10 根 K 线后复位。</summary>
    [Fact]
    public void CooldownConsumesTenFullBars()
    {
        var machine = ArmedMachine(true); machine.EnterCooldown(12, "Rejected");
        for (var i = 13; i < 22; i++) Assert.Equal(SetupState.Cooldown, machine.Process(i, Bar(i,90),1,Trend(true),Armed()).State);
        Assert.Equal(SetupState.Idle, machine.Process(22, Bar(22,90),1,Trend(true),Armed()).State);
    }

    /// <summary>验证跨 UTC 日边界重放产生相同的信号 ID。</summary>
    [Fact]
    public void ReplayProducesSameSignalIdAcrossUtcDayBoundary()
    {
        var first = ArmedMachine(true); var second = ArmedMachine(true); var trend = Trend(true); var armed = Armed();
        var a = first.Process(12, Bar(12,88,low:87),1,trend,armed).SignalId;
        var b = second.Process(12, Bar(12,88,low:87),1,trend,armed).SignalId;
        Assert.Equal(a,b);
    }

    /// <summary>验证影线突破在收盘未突破时仍可延伸，且保持下一根确认。</summary>
    [Fact]
    public void WickBreakExtendsWithoutCloseBreakAndRemainsNextBarConfirmed()
    {
        var parameters = StrategyParameters.V1 with { FinalExtensionMode = FinalExtensionMode.WickBreak };
        var machine = new SetupStateMachine("EURUSD","h1",StrategyBaseline.PriceConfirmation,parameters);
        var trend = Trend(true);
        machine.Process(10,Bar(10,90),1,trend,Armed());
        machine.Process(11,Bar(11,90),1,trend,Armed());

        var final = machine.Process(12,Bar(12,91,low:89),1,trend,Armed());

        Assert.Equal(SetupState.FinalExtensionSeen, final.State);
        Assert.Equal(89, final.ProtectiveAnchor);
        Assert.Contains("WickBreak", final.SignalId);
    }

    /// <summary>
    /// 构造已处于回撤武装状态的状态机。
    /// </summary>
    /// <param name="isLong">是否为多单形态。</param>
    /// <returns>已武装的状态机实例。</returns>
    private static SetupStateMachine ArmedMachine(bool isLong) { var m=new SetupStateMachine("EURUSD","h1",StrategyBaseline.PriceConfirmation); var t=Trend(isLong); m.Process(10,Bar(10,90),1,t,Armed()); m.Process(11,Bar(11,90),1,t,Armed()); return m; }

    /// <summary>
    /// 构造已武装的回撤评估。
    /// </summary>
    /// <returns>武装状态的回撤评估。</returns>
    private static PullbackEvaluation Armed() => new(true,false,"Armed",10,3,0.3,5);

    /// <summary>
    /// 构造多空方向的合格趋势判定。
    /// </summary>
    /// <param name="isLong">是否为多单（下跌）趋势。</param>
    /// <returns>合格趋势判定。</returns>
    private static TrendQualification Trend(bool isLong) { var e=new ConfirmedPivot(isLong?PivotType.Low:PivotType.High,8,10,Time(8),isLong?90:100); var s=new ConfirmedPivot(isLong?PivotType.High:PivotType.Low,3,5,Time(3),isLong?100:90); return new TrendQualification(isLong?TrendDirection.DowntrendForLong:TrendDirection.UptrendForShort,"Qualified",e,s); }

    /// <summary>
    /// 构造指定价格的合成 K 线。
    /// </summary>
    /// <param name="index">K 线时间索引。</param>
    /// <param name="close">收盘价。</param>
    /// <param name="low">最低价；缺省为 close-1。</param>
    /// <param name="high">最高价；缺省为 close+1。</param>
    /// <returns>合成的 K 线。</returns>
    private static MarketBar Bar(int index,double close,double? low=null,double? high=null) { var l=low??close-1; var h=high??close+1; return new MarketBar(Time(index),close,h,l,close,100); }

    /// <summary>
    /// 构造指定索引对应的 UTC 时间。
    /// </summary>
    /// <param name="index">小时偏移索引。</param>
    /// <returns>UTC 时间。</returns>
    private static DateTime Time(int index)=>new DateTime(2020,1,1,20,0,0,DateTimeKind.Utc).AddHours(index);
}
