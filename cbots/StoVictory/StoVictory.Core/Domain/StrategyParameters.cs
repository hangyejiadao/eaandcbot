using System;
using System.Globalization;
using StoVictory.Core.Signals;

namespace StoVictory.Core.Domain;

/// <summary>
/// 冻结的策略参数集合：趋势、回撤、Sto 极值、最终延伸、入场确认与退出相关维度。
/// 任何研究运行必须以唯一 <see cref="BuildId"/> 系列标识配置，禁止事后修改已冻结口径。
/// </summary>
/// <param name="MinimumTrendAtr">长趋势要求的净波动最小 ATR 倍数。</param>
/// <param name="MaximumPullbackRatio">逆趋势回撤相对于前推进段的最大比例。</param>
/// <param name="MaximumPullbackBars">回撤持续的最大 K 线数。</param>
/// <param name="Overbought">Sto 超买阈值。</param>
/// <param name="Oversold">Sto 超卖阈值。</param>
/// <param name="FinalExtensionExpiryBars">最终延伸的形态有效 K 线数。</param>
/// <param name="FinalExtensionBufferAtr">创新高低所需的 ATR 缓冲。</param>
/// <param name="EntryConfirmationExpiryBars">入场确认阶段的有效 K 线数。</param>
/// <param name="ExitEmaPeriod">均线退出的 EMA 周期。</param>
/// <param name="FinalExtensionMode">最终延伸的突破方式：收盘突破或影线突破。</param>
/// <param name="StochasticExtremeMode">Sto 极值判定时机：延伸后或武装模式。</param>
public sealed record StrategyParameters(double MinimumTrendAtr, double MaximumPullbackRatio, int MaximumPullbackBars, double Overbought, double Oversold, int FinalExtensionExpiryBars, double FinalExtensionBufferAtr = 0.05, int EntryConfirmationExpiryBars = 10, int ExitEmaPeriod = 20, FinalExtensionMode FinalExtensionMode = FinalExtensionMode.CloseBreak, StochasticExtremeMode StochasticExtremeMode = StochasticExtremeMode.PostExtension)
{
    /// <summary>首版冻结的 V1 默认参数（2018-2023 研究基线）。</summary>
    public static StrategyParameters V1 { get; } = new(3.0,0.382,12,80,20,20);

    /// <summary>
    /// 校验所有参数边界；任一越界时抛出异常。
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">任一参数超出冻结范围时抛出。</exception>
    public void Validate(){if(MinimumTrendAtr<=0||MaximumPullbackRatio<=0||MaximumPullbackRatio>=1||MaximumPullbackBars<3||Overbought<=50||Overbought>=100||Oversold<=0||Oversold>=50||FinalExtensionExpiryBars<1||FinalExtensionBufferAtr<0||EntryConfirmationExpiryBars<1||ExitEmaPeriod<2)throw new ArgumentOutOfRangeException(nameof(StrategyParameters));}

    /// <summary>
    /// 构建 V2 配置的稳定标识，用于研究结果去重与跨运行追溯。
    /// </summary>
    /// <param name="baseline">入场确认基线。</param>
    /// <returns>格式为 STOV2 的配置标识字符串。</returns>
    public string BuildId(StrategyBaseline baseline)=>string.Format(CultureInfo.InvariantCulture,"STOV2|TrendAtr={0:F1}|Pullback={1:F3}|PullbackBars={2}|OB={3:F0}|OS={4:F0}|ExtensionBars={5}|Baseline={6}",MinimumTrendAtr,MaximumPullbackRatio,MaximumPullbackBars,Overbought,Oversold,FinalExtensionExpiryBars,baseline);

    /// <summary>
    /// 构建 V3 配置的稳定标识，覆盖 v0.3 冻结的新维度（缓冲、确认窗口与退出 EMA）。
    /// </summary>
    /// <param name="baseline">入场确认基线。</param>
    /// <returns>格式为 STOV3 的配置标识字符串。</returns>
    public string BuildV3Id(StrategyBaseline baseline)=>string.Format(CultureInfo.InvariantCulture,"STOV3|Pullback={0:F3}|PullbackBars={1}|OB={2:F0}|OS={3:F0}|ExtensionBuffer={4:F2}|ExtensionBars={5}|ConfirmBars={6}|ExitEma={7}|Baseline={8}",MaximumPullbackRatio,MaximumPullbackBars,Overbought,Oversold,FinalExtensionBufferAtr,FinalExtensionExpiryBars,EntryConfirmationExpiryBars,ExitEmaPeriod,baseline);

    /// <summary>
    /// 构建 V4 结构变体的稳定标识，覆盖延伸模式、确认模式与 Sto 极值模式。
    /// </summary>
    /// <param name="baseline">入场确认基线。</param>
    /// <returns>格式为 STOV4 的配置标识字符串。</returns>
    public string BuildV4Id(StrategyBaseline baseline)=>string.Format(CultureInfo.InvariantCulture,"STOV4|Extension={0}|Confirmation={1}|StoExtreme={2}|Baseline={3}",FinalExtensionMode,baseline==StrategyBaseline.PriceConfirmation?"PriceBreak":"StochasticCross",baseline==StrategyBaseline.PriceConfirmation?"NotApplicable":StochasticExtremeMode,baseline);
}
