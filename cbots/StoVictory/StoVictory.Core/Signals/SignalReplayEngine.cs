using System;
using System.Collections.Generic;
using System.Linq;
using StoVictory.Core.Domain;
using StoVictory.Core.Indicators;
using StoVictory.Core.Patterns;

namespace StoVictory.Core.Signals;

/// <summary>
/// 重放得到的一条已确认信号：包含信号 ID、方向、确认时间、计划入场时间与保护锚点。
/// </summary>
/// <param name="SignalId">信号的稳定标识。</param>
/// <param name="Direction">策略方向。</param>
/// <param name="ConfirmationTimeUtc">信号被确认的已收盘 K 线 UTC 开盘时间。</param>
/// <param name="PlannedEntryTimeUtc">计划执行入场的 UTC 时间。</param>
/// <param name="ProtectiveAnchor">用于硬止损的保护锚点价格。</param>
public sealed record SignalObservation(
    string SignalId,
    TrendDirection Direction,
    DateTime ConfirmationTimeUtc,
    DateTime PlannedEntryTimeUtc,
    double ProtectiveAnchor);

/// <summary>
/// 信号重放的结果：最终快照、观察到的信号列表与事件计数。
/// </summary>
/// <param name="FinalSnapshot">重放结束时的形态快照。</param>
/// <param name="Observations">重放期间确认的全部信号观察。</param>
/// <param name="EventCounts">各状态事件与确认次数的计数。</param>
public sealed record SignalReplayResult(
    SetupSnapshot FinalSnapshot,
    IReadOnlyList<SignalObservation> Observations,
    IReadOnlyDictionary<string, int> EventCounts);

/// <summary>
/// 信号重放引擎：启动时用历史已收盘 K 线重建状态机，输出与回测一致的信号序列，
/// 供 cBot 恢复状态和对比实时信号。
/// </summary>
public sealed class SignalReplayEngine
{
    /// <summary>判断重放观察是否由最近刚收盘的 K 线确认，防止历史信号延迟执行。</summary>
    /// <param name="observation">待检查的信号观察。</param>
    /// <param name="latestClosedBarOpenTimeUtc">最近已收盘 K 线的 UTC 开盘时间。</param>
    /// <returns>信号确认时间与最近已收盘 K 线一致时返回 true。</returns>
    public static bool IsCurrentClosedBarSignal(SignalObservation observation, DateTime latestClosedBarOpenTimeUtc)
    {
        if (observation is null) throw new ArgumentNullException(nameof(observation));
        if (latestClosedBarOpenTimeUtc.Kind != DateTimeKind.Utc) throw new ArgumentException("Latest closed bar time must be UTC.", nameof(latestClosedBarOpenTimeUtc));
        return observation.ConfirmationTimeUtc == latestClosedBarOpenTimeUtc;
    }

    /// <summary>
    /// 在给定数据上重放全部信号。
    /// </summary>
    /// <param name="bars">按时间升序排列的历史 K 线列表。</param>
    /// <param name="symbol">交易品种标识。</param>
    /// <param name="timeFrame">周期标识。</param>
    /// <param name="baseline">入场确认基线。</param>
    /// <param name="parameters">策略参数。</param>
    /// <returns>包含最终快照、信号观察与事件计数的重放结果。</returns>
    /// <exception cref="ArgumentNullException">bars 或 parameters 为 null 时抛出。</exception>
    /// <exception cref="ArgumentException">symbol/timeFrame 为空或 K 线未严格升序时抛出。</exception>
    public SignalReplayResult Replay(
        IReadOnlyList<MarketBar> bars,
        string symbol,
        string timeFrame,
        StrategyBaseline baseline,
        StrategyParameters parameters)
    {
        if (bars is null) throw new ArgumentNullException(nameof(bars));
        if (string.IsNullOrWhiteSpace(symbol)) throw new ArgumentException("Symbol is required.", nameof(symbol));
        if (string.IsNullOrWhiteSpace(timeFrame)) throw new ArgumentException("Timeframe is required.", nameof(timeFrame));
        if (parameters is null) throw new ArgumentNullException(nameof(parameters));
        parameters.Validate();
        if (bars.Count < 100)
        {
            return new SignalReplayResult(
                new SetupSnapshot(SetupState.Idle, "InsufficientBars", null, -1, null, null, null, 0),
                Array.Empty<SignalObservation>(),
                new Dictionary<string, int> { ["InsufficientBars"] = 1 });
        }
        for (var index = 1; index < bars.Count; index++)
            if (bars[index].OpenTimeUtc <= bars[index - 1].OpenTimeUtc)
                throw new ArgumentException("Bars must be strictly ascending.", nameof(bars));

        var atr = WilderAtrCalculator.Calculate(bars);
        var ema50 = EmaCalculator.Calculate(bars, 50);
        var stochastic = StochasticCalculator.Calculate(bars);
        var pivots = PivotDetector.Detect(bars);
        var machine = new SetupStateMachine(symbol, timeFrame, baseline, parameters);
        var registry = new SignalRegistry();
        var observations = new List<SignalObservation>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var index = 0; index < bars.Count; index++)
        {
            var trend = TrendQualifier.Evaluate(bars, atr, ema50, pivots, index, parameters);
            var activeTrend = machine.Snapshot.Trend ?? trend;
            var pullback = PullbackDetector.Evaluate(bars, stochastic.SlowK, activeTrend, index, parameters);
            var before = machine.Snapshot.State;
            var snapshot = machine.Process(index, bars[index], atr[index], trend, pullback);
            if (snapshot.State != before) Increment(snapshot.Reason);
            if (before != SetupState.FinalExtensionSeen || snapshot.State != SetupState.FinalExtensionSeen) continue;

            var decision = EntryRuleEvaluator.Evaluate(snapshot, baseline, parameters, bars, stochastic.SlowK, stochastic.PercentD, index, requireNextBar: false);
            if (!decision.IsConfirmed || snapshot.SignalId is null || !registry.TryRegister(snapshot.SignalId)) continue;
            machine.MarkEntryConfirmed(index);
            observations.Add(new SignalObservation(
                snapshot.SignalId,
                snapshot.Trend!.Direction,
                bars[index].OpenTimeUtc,
                decision.PlannedEntryIndex is null ? bars[index].OpenTimeUtc : bars[decision.PlannedEntryIndex.Value].OpenTimeUtc,
                decision.ProtectiveAnchor!.Value));
            Increment("EntriesConfirmed");
            machine.EnterCooldown(index, "SignalObserved");
        }

        return new SignalReplayResult(machine.Snapshot, observations, counts);

        // 事件计数：累计指定事件键的出现次数。
        void Increment(string key)
        {
            counts.TryGetValue(key, out var value);
            counts[key] = value + 1;
        }
    }
}
