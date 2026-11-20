using System;
using StoVictory.Core.Domain;
using StoVictory.Core.Signals;

namespace StoVictory.Core.Configuration;

/// <summary>
/// 实验 cBot 的完整运行配置：策略参数、固定风险、点差/保证金/回撤/连亏门槛与回测重放窗口。
/// 使用前必须调用 <see cref="Validate"/>。
/// </summary>
/// <param name="Strategy">策略形态与入场退出参数。</param>
/// <param name="RiskPerTradePercent">单笔风险占账户权益的百分比，冻结上限 2%。</param>
/// <param name="MaximumSpreadPips">开仓允许的最大点差（pip）。</param>
/// <param name="DailyLossLimitPercent">每日亏损上限百分比，触发后停止新开仓。</param>
/// <param name="MaximumConsecutiveLosses">最大连续亏损笔数，触发后停止新开仓。</param>
/// <param name="MinimumMarginLevelPercent">开仓要求的最低保证金水平（百分比）。</param>
/// <param name="MaximumStopAtr">硬止损距离的 ATR 倍数上限。</param>
/// <param name="MaximumHoldingBars">最大持仓 K 线数，超过后触发时间退出。</param>
/// <param name="ReplayBars">启动时用于信号重放的历史 K 线数量。</param>
public sealed record ExperimentalBotSettings(
    StrategyParameters Strategy,
    double RiskPerTradePercent,
    double MaximumSpreadPips,
    double DailyLossLimitPercent,
    int MaximumConsecutiveLosses,
    double MinimumMarginLevelPercent,
    double MaximumStopAtr,
    int MaximumHoldingBars,
    int ReplayBars)
{
    /// <summary>H1 重放要求的最小历史 Bars 数量，覆盖约 100 个交易日的指标预热。</summary>
    public const int MinimumReplayBars = 2500;

    /// <summary>
    /// 校验全部配置边界；任一越界时抛出对应参数异常。
    /// </summary>
    /// <exception cref="ArgumentNullException">Strategy 为 null 时抛出。</exception>
    /// <exception cref="ArgumentOutOfRangeException">任一配置值超出冻结范围时抛出。</exception>
    public void Validate()
    {
        if (Strategy is null) throw new ArgumentNullException(nameof(Strategy));
        Strategy.Validate();
        if (RiskPerTradePercent < 0.01 || RiskPerTradePercent > 2.0) throw new ArgumentOutOfRangeException(nameof(RiskPerTradePercent));
        if (MaximumSpreadPips <= 0 || MaximumSpreadPips > 20) throw new ArgumentOutOfRangeException(nameof(MaximumSpreadPips));
        if (DailyLossLimitPercent < RiskPerTradePercent || DailyLossLimitPercent > 20) throw new ArgumentOutOfRangeException(nameof(DailyLossLimitPercent));
        if (MaximumConsecutiveLosses < 1 || MaximumConsecutiveLosses > 100) throw new ArgumentOutOfRangeException(nameof(MaximumConsecutiveLosses));
        if (MinimumMarginLevelPercent < 100 || MinimumMarginLevelPercent > 100000) throw new ArgumentOutOfRangeException(nameof(MinimumMarginLevelPercent));
        if (MaximumStopAtr <= 0 || MaximumStopAtr > 20) throw new ArgumentOutOfRangeException(nameof(MaximumStopAtr));
        if (MaximumHoldingBars < 1 || MaximumHoldingBars > 10000) throw new ArgumentOutOfRangeException(nameof(MaximumHoldingBars));
        if (ReplayBars < MinimumReplayBars || ReplayBars > 10000) throw new ArgumentOutOfRangeException(nameof(ReplayBars));
        if (ReplayBars < MaximumHoldingBars + 100) throw new ArgumentOutOfRangeException(nameof(ReplayBars));
    }

    /// <summary>
    /// 冻结的 H1 研究默认配置：对应 T6.2 部署检查使用的实验预设。
    /// </summary>
    public static ExperimentalBotSettings FrozenH1Defaults { get; } = new(
        new StrategyParameters(3.0, 0.786, 36, 75, 25, 30, 0.0, 20, 20, FinalExtensionMode.CloseBreak, StochasticExtremeMode.PostExtension),
        0.10,
        2.0,
        0.50,
        3,
        300,
        5.0,
        50,
        MinimumReplayBars);
}
