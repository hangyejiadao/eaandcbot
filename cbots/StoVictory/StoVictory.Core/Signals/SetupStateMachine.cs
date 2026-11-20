using System;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;

namespace StoVictory.Core.Signals;

/// <summary>
/// 形态状态机：按已收盘 K 线驱动 Idle、趋势合格、回撤武装、最终延伸、入场确认、持仓、
/// 冷却与失效之间的确定性流转，并为每个形态生成稳定信号 ID。
/// </summary>
public sealed class SetupStateMachine
{
    private readonly string _symbol;
    private readonly string _timeFrame;
    private readonly StrategyBaseline _baseline;
    private readonly StrategyParameters _parameters;
    private SetupSnapshot _snapshot = new(SetupState.Idle, "Initial", null, -1, null, null, null, 0);

    /// <summary>
    /// 创建状态机实例。
    /// </summary>
    /// <param name="symbol">交易品种标识。</param>
    /// <param name="timeFrame">周期标识。</param>
    /// <param name="baseline">入场确认基线。</param>
    /// <param name="parameters">策略参数；为 null 时使用 V1 默认值。</param>
    /// <exception cref="ArgumentException">symbol 或 timeFrame 为空时抛出。</exception>
    public SetupStateMachine(string symbol, string timeFrame, StrategyBaseline baseline, StrategyParameters? parameters = null)
    {
        if (string.IsNullOrWhiteSpace(symbol)) throw new ArgumentException("Symbol is required.", nameof(symbol));
        if (string.IsNullOrWhiteSpace(timeFrame)) throw new ArgumentException("Timeframe is required.", nameof(timeFrame));
        _symbol = symbol; _timeFrame = timeFrame; _baseline = baseline; _parameters=parameters??StrategyParameters.V1;_parameters.Validate();
    }

    /// <summary>当前形态快照。</summary>
    public SetupSnapshot Snapshot => _snapshot;

    /// <summary>
    /// 用一根已收盘 K 线推进状态机。
    /// </summary>
    /// <param name="index">当前 K 线索引。</param>
    /// <param name="bar">当前已收盘 K 线。</param>
    /// <param name="atr">当前 ATR 值。</param>
    /// <param name="trend">当前趋势判定。</param>
    /// <param name="pullback">当前回撤评估。</param>
    /// <returns>推进后的形态快照。</returns>
    public SetupSnapshot Process(int index, MarketBar bar, double atr, TrendQualification trend, PullbackEvaluation pullback)
    {
        if (!bar.HasPositiveRange || !IsFinite(atr) || atr <= 0)
            return Expire(index, "InvalidInput");
        switch (_snapshot.State)
        {
            case SetupState.Idle:
                if (trend.IsQualified) _snapshot = new SetupSnapshot(SetupState.TrendQualified, "TrendQualified", trend, index, null, null, null, 0);
                break;
            case SetupState.TrendQualified:
                if (pullback.IsExpired) return Expire(index, pullback.Reason);
                if (pullback.IsArmed) _snapshot = _snapshot with { State=SetupState.CounterSwingArmed, Reason="CounterSwingArmed", StateEnteredIndex=index };
                break;
            case SetupState.CounterSwingArmed:
                if (pullback.IsExpired) return Expire(index, pullback.Reason);
                if (index - _snapshot.StateEnteredIndex > _parameters.FinalExtensionExpiryBars) return Expire(index, "FinalExtensionTimeout");
                var extreme = _snapshot.Trend!.Extreme!.Value;
                var isLong = _snapshot.Trend.Direction == TrendDirection.DowntrendForLong;
                var extensionPrice = _parameters.FinalExtensionMode == FinalExtensionMode.WickBreak
                    ? (isLong ? bar.Low : bar.High)
                    : bar.Close;
                var extended = isLong ? extensionPrice < extreme.Price - _parameters.FinalExtensionBufferAtr * atr : extensionPrice > extreme.Price + _parameters.FinalExtensionBufferAtr * atr;
                if (extended)
                {
                    var signalId = $"STOV1|{_symbol}|{_timeFrame}|{(isLong ? "Long" : "Short")}|{extreme.PivotTimeUtc:O}|{bar.OpenTimeUtc:O}|{_baseline}|{_parameters.FinalExtensionMode}|{_parameters.StochasticExtremeMode}";
                    _snapshot = _snapshot with { State=SetupState.FinalExtensionSeen, Reason="FinalExtensionSeen", StateEnteredIndex=index, FinalExtensionIndex=index, ProtectiveAnchor=isLong ? bar.Low : bar.High, SignalId=signalId };
                }
                break;
            case SetupState.FinalExtensionSeen:
                if (index - _snapshot.StateEnteredIndex > _parameters.EntryConfirmationExpiryBars) return Expire(index, "EntryConfirmationTimeout");
                var longSetup = _snapshot.Trend!.Direction == TrendDirection.DowntrendForLong;
                _snapshot = _snapshot with { ProtectiveAnchor = longSetup ? Math.Min(_snapshot.ProtectiveAnchor!.Value, bar.Low) : Math.Max(_snapshot.ProtectiveAnchor!.Value, bar.High) };
                break;
            case SetupState.Expired:
                _snapshot = new SetupSnapshot(SetupState.Idle, "ExpiredReset", null, index, null, null, null, 0);
                break;
            case SetupState.Cooldown:
                var remaining = _snapshot.CooldownBarsRemaining - 1;
                _snapshot = remaining <= 0
                    ? new SetupSnapshot(SetupState.Idle, "CooldownComplete", null, index, null, null, null, 0)
                    : _snapshot with { Reason="Cooldown", CooldownBarsRemaining=remaining };
                break;
        }
        return _snapshot;
    }

    /// <summary>
    /// 将状态标记为入场已确认。
    /// </summary>
    /// <param name="index">确认发生的 K 线索引。</param>
    /// <returns>更新后的快照。</returns>
    /// <exception cref="InvalidOperationException">当前状态不是 FinalExtensionSeen 时抛出。</exception>
    public SetupSnapshot MarkEntryConfirmed(int index) { if (_snapshot.State != SetupState.FinalExtensionSeen) throw new InvalidOperationException(); _snapshot = _snapshot with { State=SetupState.EntryConfirmed, Reason="EntryConfirmed", StateEnteredIndex=index }; return _snapshot; }

    /// <summary>
    /// 将状态标记为持仓已建立。
    /// </summary>
    /// <param name="index">建立仓位的 K 线索引。</param>
    /// <returns>更新后的快照。</returns>
    /// <exception cref="InvalidOperationException">当前状态不是 EntryConfirmed 时抛出。</exception>
    public SetupSnapshot MarkPositionOpen(int index) { if (_snapshot.State != SetupState.EntryConfirmed) throw new InvalidOperationException(); _snapshot = _snapshot with { State=SetupState.PositionOpen, Reason="PositionOpen", StateEnteredIndex=index }; return _snapshot; }

    /// <summary>
    /// 进入冷却状态，阻止同一形态重复交易。
    /// </summary>
    /// <param name="index">进入冷却的 K 线索引。</param>
    /// <param name="reason">进入冷却的原因标识。</param>
    /// <param name="bars">冷却持续 K 线数，默认 10。</param>
    /// <returns>更新后的快照。</returns>
    /// <exception cref="ArgumentOutOfRangeException">bars 小于 1 时抛出。</exception>
    public SetupSnapshot EnterCooldown(int index, string reason, int bars = 10) { if (bars < 1) throw new ArgumentOutOfRangeException(nameof(bars)); _snapshot = new SetupSnapshot(SetupState.Cooldown, reason, null, index, null, null, _snapshot.SignalId, bars); return _snapshot; }

    /// <summary>
    /// 将状态置为失效；下一根 K 线自动复位到 Idle。
    /// </summary>
    /// <param name="index">失效发生的 K 线索引。</param>
    /// <param name="reason">失效原因标识。</param>
    /// <returns>更新后的快照。</returns>
    private SetupSnapshot Expire(int index, string reason) { _snapshot = new SetupSnapshot(SetupState.Expired, reason, _snapshot.Trend, index, _snapshot.FinalExtensionIndex, _snapshot.ProtectiveAnchor, _snapshot.SignalId, 0); return _snapshot; }

    /// <summary>
    /// 判断数值是否为有限值（非 NaN、非无穷）。
    /// </summary>
    /// <param name="value">待检查的数值。</param>
    /// <returns>有限时返回 true。</returns>
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
