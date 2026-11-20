using StoVictory.Core.Domain;
using StoVictory.Core.Signals;
using Xunit;

namespace StoVictory.Tests.Domain;

/// <summary>
/// 策略参数的单元测试：覆盖 V1 冻结默认值及各版本配置 ID 的稳定性。
/// </summary>
public sealed class StrategyParametersTests
{
    /// <summary>验证 V1 默认值保持冻结的数值。</summary>
    [Fact]
    public void V1DefaultsPreserveFrozenValues(){var p=StrategyParameters.V1;Assert.Equal(3,p.MinimumTrendAtr);Assert.Equal(0.382,p.MaximumPullbackRatio);Assert.Equal(12,p.MaximumPullbackBars);Assert.Equal(80,p.Overbought);Assert.Equal(20,p.Oversold);Assert.Equal(20,p.FinalExtensionExpiryBars);}
    /// <summary>验证 V2 配置 ID 稳定且与冻结格式一致。</summary>
    [Fact]
    public void ConfigIdIsStableAndInvariant(){var p=new StrategyParameters(2.5,0.5,18,75,25,30);Assert.Equal("STOV2|TrendAtr=2.5|Pullback=0.500|PullbackBars=18|OB=75|OS=25|ExtensionBars=30|Baseline=PriceConfirmation",p.BuildId(StrategyBaseline.PriceConfirmation));}
    /// <summary>验证 V3 配置 ID 包含新冻结维度。</summary>
    [Fact]
    public void V3ConfigIdIncludesNewFrozenDimensions(){var p=new StrategyParameters(3,0.786,36,80,20,40,0,20,50);Assert.Equal("STOV3|Pullback=0.786|PullbackBars=36|OB=80|OS=20|ExtensionBuffer=0.00|ExtensionBars=40|ConfirmBars=20|ExitEma=50|Baseline=StochasticCross",p.BuildV3Id(StrategyBaseline.StochasticCross));}
    /// <summary>验证 V4 配置 ID 包含结构模式维度。</summary>
    [Fact]
    public void V4ConfigIdIncludesStructuralModes(){var p=StrategyParameters.V1 with{FinalExtensionMode=FinalExtensionMode.WickBreak,StochasticExtremeMode=StochasticExtremeMode.Armed};Assert.Equal("STOV4|Extension=WickBreak|Confirmation=StochasticCross|StoExtreme=Armed|Baseline=StochasticCross",p.BuildV4Id(StrategyBaseline.StochasticCross));}
}
