using System;
using System.Collections.Generic;
using StoVictory.Core.Backtesting;
using StoVictory.Core.Domain;
using StoVictory.Core.Signals;
using Xunit;

namespace StoVictory.Tests.Backtesting;

/// <summary>
/// 规则回测引擎的单元测试：覆盖确定性、乱序拒绝与历史不足的显式结果。
/// </summary>
public sealed class RuleBacktestEngineTests
{
    /// <summary>验证相同输入两次运行的结果完全一致（确定性门禁）。</summary>
    [Fact]
    public void SameInputProducesIdenticalResult()
    {
        var bars=CreateBars(300); var settings=new BacktestSettings("EURUSD","h1",StrategyBaseline.PriceConfirmation,bars[0].OpenTimeUtc,bars[^1].OpenTimeUtc.AddHours(1)); var engine=new RuleBacktestEngine();
        var first=engine.Run(bars,settings); var second=engine.Run(bars,settings);
        Assert.Equal(first.TotalR,second.TotalR); Assert.Equal(first.MaximumDrawdownR,second.MaximumDrawdownR); Assert.Equal(first.Trades,second.Trades); Assert.Equal(first.EventCounts,second.EventCounts);
    }

    /// <summary>验证乱序 K 线会抛出参数异常。</summary>
    [Fact]
    public void RejectsOutOfOrderBars()
    {
        var bars=CreateBars(120); bars[60]=bars[59]; var settings=new BacktestSettings("EURUSD","h1",StrategyBaseline.PriceConfirmation,bars[0].OpenTimeUtc,bars[^1].OpenTimeUtc.AddHours(1));
        Assert.Throws<ArgumentException>(()=>new RuleBacktestEngine().Run(bars,settings));
    }

    /// <summary>验证历史不足时返回显式的 InsufficientBars 事件且无成交。</summary>
    [Fact]
    public void ShortRangeReturnsExplicitInsufficientCount()
    {
        var bars=CreateBars(50); var result=new RuleBacktestEngine().Run(bars,new BacktestSettings("EURUSD","h1",StrategyBaseline.PriceConfirmation,bars[0].OpenTimeUtc,bars[^1].OpenTimeUtc.AddHours(1)));
        Assert.Equal(1,result.EventCounts["InsufficientBars"]); Assert.Empty(result.Trades);
    }

    /// <summary>
    /// 构造指定数量的合成 H1 K 线，用于回测引擎测试。
    /// </summary>
    /// <param name="count">需要生成的 K 线数量。</param>
    /// <returns>按时间升序排列的合成 K 线列表。</returns>
    private static List<MarketBar> CreateBars(int count){var result=new List<MarketBar>();for(var i=0;i<count;i++){var center=100+Math.Sin(i/8.0)*5+i*0.002;result.Add(new MarketBar(new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc).AddHours(i),center,center+1,center-1,center+0.2,100));}return result;}
}
