using System;
using StoVictory.Core.Configuration;
using Xunit;

namespace StoVictory.Tests.Configuration;

/// <summary>
/// 实验 cBot 配置的单元测试：覆盖冻结默认值与参数边界校验。
/// </summary>
public sealed class ExperimentalBotSettingsTests
{
    /// <summary>验证冻结默认值合法且保持实验级风险水平。</summary>
    [Fact]
    public void FrozenDefaultsAreValidAndRemainExperimentalRiskLevel()
    {
        var settings = ExperimentalBotSettings.FrozenH1Defaults;
        settings.Validate();
        Assert.Equal(0.10, settings.RiskPerTradePercent);
        Assert.Equal(2.0, settings.MaximumSpreadPips);
        Assert.Equal(ExperimentalBotSettings.MinimumReplayBars, settings.ReplayBars);
    }

    /// <summary>验证单笔风险超过冻结上限 2% 时校验失败。</summary>
    [Fact]
    public void RejectsRiskAboveFrozenMaximum()
    {
        var settings = ExperimentalBotSettings.FrozenH1Defaults with { RiskPerTradePercent = 2.01 };
        Assert.Throws<ArgumentOutOfRangeException>(() => settings.Validate());
    }

    /// <summary>验证日亏上限低于单笔风险、重放窗口不足与持仓窗口冲突时校验失败。</summary>
    [Fact]
    public void RejectsDailyLossBelowSingleTradeRiskAndInsufficientReplay()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => (ExperimentalBotSettings.FrozenH1Defaults with { DailyLossLimitPercent = 0.05 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (ExperimentalBotSettings.FrozenH1Defaults with { ReplayBars = ExperimentalBotSettings.MinimumReplayBars - 1 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (ExperimentalBotSettings.FrozenH1Defaults with { MaximumHoldingBars = ExperimentalBotSettings.MinimumReplayBars, ReplayBars = ExperimentalBotSettings.MinimumReplayBars }).Validate());
    }
}
