using System;
using StoVictory.Core.Backtesting;
using Xunit;

namespace StoVictory.Tests.Backtesting;

/// <summary>
/// 成交成本模型的单元测试：覆盖 Bid/Ask、滑点、跳空止损、佣金、周三掉期与成本场景倍率。
/// </summary>
public sealed class ExecutionCostModelTests
{
    /// <summary>验证多空入场/出场价格按不利方向施加半个点差与滑点。</summary>
    [Fact]
    public void BaselineMapsMidToAdverseBidAskAndSlippage()
    {
        var model=new ExecutionCostModel(CostProfile.For(CostScenario.Baseline));
        Assert.Equal(1.00008,model.EntryPrice(1.0,true),8);
        Assert.Equal(0.99992,model.EntryPrice(1.0,false),8);
        Assert.Equal(0.99992,model.ExitPrice(1.0,true),8);
        Assert.Equal(1.00008,model.ExitPrice(1.0,false),8);
    }

    /// <summary>验证跳空穿越止损时按更不利的开盘价成交并叠加出场滑点。</summary>
    [Fact]
    public void GapStopUsesWorseOpenAndAddsExitSlippage()
    {
        var model=new ExecutionCostModel(CostProfile.For(CostScenario.Baseline));
        Assert.Equal(0.98998,model.StopFill(0.995,true,0.99),8);
        Assert.Equal(1.01002,model.StopFill(1.005,false,1.01),8);
    }

    /// <summary>验证佣金按交易量线性计费，周三跨越换息点按三倍掉期。</summary>
    [Fact]
    public void CommissionAndWednesdayTripleSwapScaleByVolume()
    {
        var model=new ExecutionCostModel(CostProfile.For(CostScenario.Baseline));
        Assert.Equal(7,model.Commission(100000),12);
        var entry=new DateTime(2026,7,15,20,0,0,DateTimeKind.Utc); var exit=new DateTime(2026,7,15,23,0,0,DateTimeKind.Utc);
        Assert.Equal(24,model.Swap(100000,entry,exit),12);
    }

    /// <summary>验证成本压力场景使用冻结的 1.5 倍/2 倍倍率。</summary>
    [Fact]
    public void CostScenariosUseFrozenMultipliers()
    {
        Assert.Equal(1.8,CostProfile.For(CostScenario.OnePointFive).SpreadPips,12);
        Assert.Equal(14,CostProfile.For(CostScenario.Double).RoundTurnCommissionPer100k,12);
    }
}
