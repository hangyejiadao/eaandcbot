namespace StoVictory.Core.Signals;

/// <summary>
/// 形态状态机的全部状态，按 Idle 至 Expired/Cooldown 的冻结流程流转。
/// </summary>
public enum SetupState
{
    /// <summary>空闲：尚无合格趋势。</summary>
    Idle,
    /// <summary>趋势已合格。</summary>
    TrendQualified,
    /// <summary>小回撤与 Sto 极值已确认。</summary>
    CounterSwingArmed,
    /// <summary>价格已最终延伸并创新极值。</summary>
    FinalExtensionSeen,
    /// <summary>反转确认且风控通过。</summary>
    EntryConfirmed,
    /// <summary>策略仓位存在。</summary>
    PositionOpen,
    /// <summary>防止同一形态重复交易的冷却期。</summary>
    Cooldown,
    /// <summary>形态超时或失效。</summary>
    Expired
}

/// <summary>
/// 入场确认基线：最终延伸后的价格确认或 Sto 交叉确认，两者互斥并行研究。
/// </summary>
public enum StrategyBaseline
{
    /// <summary>价格确认：收盘突破前一根 K 线极值。</summary>
    PriceConfirmation,
    /// <summary>Sto 交叉确认：主线从极值区穿越信号线。</summary>
    StochasticCross
}

/// <summary>
/// 最终延伸的突破方式：收盘价突破或影线突破。
/// </summary>
public enum FinalExtensionMode
{
    /// <summary>已收盘 K 线收盘价突破前极值。</summary>
    CloseBreak,
    /// <summary>已收盘 K 线影线（最高/最低价）突破前极值。</summary>
    WickBreak
}

/// <summary>
/// Sto 极值判定时机：最终延伸后出现，或武装模式下在最终延伸前出现。
/// </summary>
public enum StochasticExtremeMode
{
    /// <summary>极值必须出现在最终延伸之后。</summary>
    PostExtension,
    /// <summary>极值在延伸前武装，延伸后只要求交叉。</summary>
    Armed
}
