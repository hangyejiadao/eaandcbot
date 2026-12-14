using System;
using System.Collections.Generic;

namespace MacdRsiCrossBot.Core
{
    /// <summary>
    /// RSI 超卖/超买 + 指定周期 MACD 金叉/死叉核心状态机（与 MQL5 CRsiMacdCrossStrategy 保持一致口径）。
    /// 本类只做纯状态推进与信号计算，不包含任何交易执行代码。
    /// </summary>
    public sealed class MacdRsiCrossEngine
    {
        private readonly double _oversoldLevel;
        private readonly double _overboughtLevel;

        private DateTime _lastProcessedRsiBarUtc = DateTime.MinValue;
        private DateTime _lastProcessedMacdBarUtc = DateTime.MinValue;
        private DateTime _currentRsiBarOpenUtc = DateTime.MinValue;
        private double _currentRsiValue;
        private RsiZone _currentRsiZone = RsiZone.Unknown;
        private RsiZone _lastZone = RsiZone.Unknown;
        private bool _hasLastZone;
        private PendingSignalDirection _pendingSignal = PendingSignalDirection.None;
        private DateTime _signalArmedBarOpenUtc = DateTime.MinValue;
        private DateTime _signalArmedCloseUtc = DateTime.MinValue;

        /// <summary>
        /// 初始化 RSI + MACD 交叉状态机。
        /// </summary>
        /// <param name="oversoldLevel">RSI 超卖阈值（RSI &lt;= 该值判为超卖）。</param>
        /// <param name="overboughtLevel">RSI 超买阈值（RSI &gt;= 该值判为超买）。</param>
        public MacdRsiCrossEngine(double oversoldLevel, double overboughtLevel)
        {
            if (oversoldLevel <= 0.0 || overboughtLevel >= 100.0 || oversoldLevel >= overboughtLevel)
                throw new ArgumentOutOfRangeException(nameof(oversoldLevel), "RSI 阈值必须满足 0 < 超卖阈值 < 超买阈值 < 100。");

            _oversoldLevel = oversoldLevel;
            _overboughtLevel = overboughtLevel;
        }

        /// <summary>当前等待确认的方向状态。</summary>
        public PendingSignalDirection PendingSignal => _pendingSignal;

        /// <summary>RSI 条件首次满足的图表 K 线开盘 UTC 时间。</summary>
        public DateTime SignalArmedBarOpenUtc => _signalArmedBarOpenUtc;

        /// <summary>RSI 条件确认生效的图表 K 线收盘 UTC 时间。</summary>
        public DateTime SignalArmedCloseUtc => _signalArmedCloseUtc;

        /// <summary>当前最近已处理图表 K 线的 RSI 区域。</summary>
        public RsiZone CurrentRsiZone => _currentRsiZone;

        /// <summary>当前最近已处理图表 K 线的 RSI 数值。</summary>
        public double CurrentRsiValue => _currentRsiValue;

        /// <summary>当前最近已处理图表 K 线的开盘 UTC 时间。</summary>
        public DateTime CurrentRsiBarOpenUtc => _currentRsiBarOpenUtc;

        /// <summary>最近一次已处理的图表 RSI 已收盘 K 线开盘 UTC 时间。</summary>
        public DateTime LastProcessedRsiBarUtc => _lastProcessedRsiBarUtc;

        /// <summary>最近一次已处理的 MACD 已收盘 K 线开盘 UTC 时间。</summary>
        public DateTime LastProcessedMacdBarUtc => _lastProcessedMacdBarUtc;

        /// <summary>
        /// 根据已收盘 RSI 数值判断所属区域（&lt;= 超卖为超卖，&gt;= 超买为超买，其余为中性）。
        /// </summary>
        /// <param name="rsiValue">已收盘 K 线的 RSI 数值。</param>
        /// <returns>对应的 <see cref="RsiZone"/>。</returns>
        public RsiZone DetermineRsiZone(double rsiValue)
        {
            if (rsiValue <= _oversoldLevel)
                return RsiZone.Oversold;
            if (rsiValue >= _overboughtLevel)
                return RsiZone.Overbought;
            return RsiZone.Neutral;
        }

        /// <summary>
        /// 清除当前等待确认的 RSI 信号状态，保留已处理 K 线时间戳防止同一 K 线重复触发。
        /// </summary>
        public void ResetPendingSignal()
        {
            _pendingSignal = PendingSignalDirection.None;
            _signalArmedBarOpenUtc = DateTime.MinValue;
            _signalArmedCloseUtc = DateTime.MinValue;
        }

        /// <summary>
        /// 按收盘时间先后顺序合并评估最新已收盘图表 RSI 快照与一批未处理的已收盘 MACD 快照。
        /// 先评估早于 RSI 收盘的 MACD K 线（避免未来函数与跨周期漏柱），再合并评估同一时刻或更晚收盘的 MACD K 线。
        /// </summary>
        /// <param name="rsiSnapshot">图表周期最近已收盘 K 线的 RSI 快照。</param>
        /// <param name="macdSnapshots">按开盘时间升序排列的未处理已收盘 MACD 快照集合。</param>
        /// <returns>按时间顺序产生的有效评估结果列表。</returns>
        public IReadOnlyList<EvaluationOutcome> EvaluateBatch(
            ClosedRsiBarSnapshot rsiSnapshot,
            IReadOnlyList<ClosedMacdBarSnapshot> macdSnapshots)
        {
            var outcomes = new List<EvaluationOutcome>();
            var hasUnprocessedRsi = rsiSnapshot.IsAvailable &&
                                    rsiSnapshot.BarOpenTimeUtc > DateTime.MinValue &&
                                    rsiSnapshot.BarOpenTimeUtc != _lastProcessedRsiBarUtc &&
                                    IsValidNumber(rsiSnapshot.RsiValue);

            if (macdSnapshots == null || macdSnapshots.Count == 0)
            {
                var singleOutcome = Evaluate(rsiSnapshot, ClosedMacdBarSnapshot.Unavailable);
                if (singleOutcome.HasActivity)
                    outcomes.Add(singleOutcome);
                return outcomes;
            }

            var rsiConsumed = !hasUnprocessedRsi;
            for (var i = 0; i < macdSnapshots.Count; i++)
            {
                var macdSnapshot = macdSnapshots[i];
                if (!macdSnapshot.IsAvailable)
                    continue;

                if (!rsiConsumed && macdSnapshot.BarCloseTimeUtc >= rsiSnapshot.BarCloseTimeUtc)
                {
                    var mergedOutcome = Evaluate(rsiSnapshot, macdSnapshot);
                    rsiConsumed = true;
                    if (mergedOutcome.HasActivity)
                        outcomes.Add(mergedOutcome);
                    continue;
                }

                var macdOnlyOutcome = Evaluate(ClosedRsiBarSnapshot.Unavailable, macdSnapshot);
                if (macdOnlyOutcome.HasActivity)
                    outcomes.Add(macdOnlyOutcome);
            }

            if (!rsiConsumed)
            {
                var trailingRsiOutcome = Evaluate(rsiSnapshot, ClosedMacdBarSnapshot.Unavailable);
                if (trailingRsiOutcome.HasActivity)
                    outcomes.Add(trailingRsiOutcome);
            }

            return outcomes;
        }

        /// <summary>
        /// 使用最新已收盘的图表 RSI 快照与指定周期 MACD 快照推进策略状态机。
        /// 支持 MACD 周期小于、等于或大于图表周期；严格要求 RSI 确认收盘时间早于 MACD 交叉收盘时间。
        /// </summary>
        /// <param name="rsiSnapshot">图表周期最近已收盘 K 线（shift=1）的 RSI 快照。</param>
        /// <param name="macdSnapshot">MACD 应用周期最近两根已收盘 K 线（shift=1 与 shift=2）的快照。</param>
        /// <returns>本轮状态推进结果，包含是否触发入场信号、RSI 区域变化、新登记等待方向及交叉诊断信息。</returns>
        public EvaluationOutcome Evaluate(ClosedRsiBarSnapshot rsiSnapshot, ClosedMacdBarSnapshot macdSnapshot)
        {
            var hasNewRsiBar = false;
            var rsiZoneChanged = false;
            var previousZone = _lastZone;

            if (rsiSnapshot.IsAvailable &&
                rsiSnapshot.BarOpenTimeUtc > DateTime.MinValue &&
                rsiSnapshot.BarOpenTimeUtc != _lastProcessedRsiBarUtc &&
                IsValidNumber(rsiSnapshot.RsiValue))
            {
                var zone = DetermineRsiZone(rsiSnapshot.RsiValue);
                _lastProcessedRsiBarUtc = rsiSnapshot.BarOpenTimeUtc;
                _currentRsiBarOpenUtc = rsiSnapshot.BarOpenTimeUtc;
                _currentRsiValue = rsiSnapshot.RsiValue;
                _currentRsiZone = zone;

                if (!_hasLastZone || zone != _lastZone)
                    rsiZoneChanged = true;

                _lastZone = zone;
                _hasLastZone = true;
                hasNewRsiBar = true;
            }

            var hasNewMacdBar = macdSnapshot.IsAvailable &&
                                macdSnapshot.BarOpenTimeUtc > DateTime.MinValue &&
                                macdSnapshot.BarOpenTimeUtc != _lastProcessedMacdBarUtc &&
                                IsValidNumber(macdSnapshot.MainCurrent) &&
                                IsValidNumber(macdSnapshot.MainPrevious) &&
                                IsValidNumber(macdSnapshot.SignalCurrent) &&
                                IsValidNumber(macdSnapshot.SignalPrevious);

            if (!hasNewRsiBar && !hasNewMacdBar)
                return EvaluationOutcome.Empty;

            var observedCross = MacdCrossDirection.None;
            var crossSkipReason = MacdCrossSkipReason.None;
            var pendingAtCross = _pendingSignal;
            var observedMacdBarOpenUtc = DateTime.MinValue;
            var macdState = MacdRelationState.Unknown;
            var macdMainPrevious = 0.0;
            var macdSignalPrevious = 0.0;
            var macdMainCurrent = 0.0;
            var macdSignalCurrent = 0.0;

            if (hasNewMacdBar)
            {
                _lastProcessedMacdBarUtc = macdSnapshot.BarOpenTimeUtc;
                observedMacdBarOpenUtc = macdSnapshot.BarOpenTimeUtc;
                macdMainPrevious = macdSnapshot.MainPrevious;
                macdSignalPrevious = macdSnapshot.SignalPrevious;
                macdMainCurrent = macdSnapshot.MainCurrent;
                macdSignalCurrent = macdSnapshot.SignalCurrent;

                var goldenCross = macdSnapshot.MainPrevious <= macdSnapshot.SignalPrevious &&
                                  macdSnapshot.MainCurrent > macdSnapshot.SignalCurrent;
                var deathCross = macdSnapshot.MainPrevious >= macdSnapshot.SignalPrevious &&
                                 macdSnapshot.MainCurrent < macdSnapshot.SignalCurrent;
                var armedBeforeCurrentBar = _signalArmedCloseUtc > DateTime.MinValue &&
                                            _signalArmedCloseUtc < macdSnapshot.BarCloseTimeUtc;

                if (goldenCross)
                {
                    observedCross = MacdCrossDirection.GoldenCross;
                    macdState = MacdRelationState.GoldenCross;
                }
                else if (deathCross)
                {
                    observedCross = MacdCrossDirection.DeathCross;
                    macdState = MacdRelationState.DeathCross;
                }
                else if (macdSnapshot.MainCurrent > macdSnapshot.SignalCurrent)
                {
                    macdState = MacdRelationState.BullishContinuation;
                }
                else if (macdSnapshot.MainCurrent < macdSnapshot.SignalCurrent)
                {
                    macdState = MacdRelationState.BearishContinuation;
                }
                else
                {
                    macdState = MacdRelationState.Neutral;
                }

                var longSignal = armedBeforeCurrentBar &&
                                 _pendingSignal == PendingSignalDirection.Long &&
                                 _currentRsiZone != RsiZone.Overbought &&
                                 goldenCross;
                var shortSignal = armedBeforeCurrentBar &&
                                  _pendingSignal == PendingSignalDirection.Short &&
                                  _currentRsiZone != RsiZone.Oversold &&
                                  deathCross;

                if (longSignal)
                {
                    ResetPendingSignal();
                    return new EvaluationOutcome(
                        EntrySignalType.Buy,
                        macdSnapshot.BarOpenTimeUtc,
                        _currentRsiBarOpenUtc,
                        _currentRsiValue,
                        previousZone,
                        _currentRsiZone,
                        rsiZoneChanged,
                        PendingSignalDirection.None,
                        observedCross,
                        MacdCrossSkipReason.None,
                        pendingAtCross,
                        true,
                        macdState,
                        macdMainPrevious,
                        macdSignalPrevious,
                        macdMainCurrent,
                        macdSignalCurrent);
                }

                if (shortSignal)
                {
                    ResetPendingSignal();
                    return new EvaluationOutcome(
                        EntrySignalType.Sell,
                        macdSnapshot.BarOpenTimeUtc,
                        _currentRsiBarOpenUtc,
                        _currentRsiValue,
                        previousZone,
                        _currentRsiZone,
                        rsiZoneChanged,
                        PendingSignalDirection.None,
                        observedCross,
                        MacdCrossSkipReason.None,
                        pendingAtCross,
                        true,
                        macdState,
                        macdMainPrevious,
                        macdSignalPrevious,
                        macdMainCurrent,
                        macdSignalCurrent);
                }

                if (observedCross != MacdCrossDirection.None)
                {
                    crossSkipReason = ClassifyCrossSkipReason(
                        observedCross,
                        _pendingSignal,
                        armedBeforeCurrentBar,
                        _currentRsiZone);
                }
            }

            if (!hasNewRsiBar)
            {
                return new EvaluationOutcome(
                    EntrySignalType.None,
                    observedMacdBarOpenUtc,
                    _currentRsiBarOpenUtc,
                    _currentRsiValue,
                    previousZone,
                    _currentRsiZone,
                    rsiZoneChanged,
                    PendingSignalDirection.None,
                    observedCross,
                    crossSkipReason,
                    pendingAtCross,
                    hasNewMacdBar,
                    macdState,
                    macdMainPrevious,
                    macdSignalPrevious,
                    macdMainCurrent,
                    macdSignalCurrent);
            }

            var newlyArmed = PendingSignalDirection.None;
            if (_currentRsiZone == RsiZone.Oversold && _pendingSignal != PendingSignalDirection.Long)
            {
                _pendingSignal = PendingSignalDirection.Long;
                _signalArmedBarOpenUtc = rsiSnapshot.BarOpenTimeUtc;
                _signalArmedCloseUtc = rsiSnapshot.BarCloseTimeUtc;
                newlyArmed = PendingSignalDirection.Long;
            }
            else if (_currentRsiZone == RsiZone.Overbought && _pendingSignal != PendingSignalDirection.Short)
            {
                _pendingSignal = PendingSignalDirection.Short;
                _signalArmedBarOpenUtc = rsiSnapshot.BarOpenTimeUtc;
                _signalArmedCloseUtc = rsiSnapshot.BarCloseTimeUtc;
                newlyArmed = PendingSignalDirection.Short;
            }

            return new EvaluationOutcome(
                EntrySignalType.None,
                observedMacdBarOpenUtc,
                _currentRsiBarOpenUtc,
                _currentRsiValue,
                previousZone,
                _currentRsiZone,
                rsiZoneChanged,
                newlyArmed,
                observedCross,
                crossSkipReason,
                pendingAtCross,
                hasNewMacdBar,
                macdState,
                macdMainPrevious,
                macdSignalPrevious,
                macdMainCurrent,
                macdSignalCurrent);
        }

        /// <summary>
        /// 当已收盘 MACD 出现金叉/死叉却未触发开仓时，归类具体的状态机拦截原因以便日志诊断。
        /// </summary>
        /// <param name="observedCross">观测到的 MACD 交叉方向。</param>
        /// <param name="pendingSignal">交叉检查时状态机中的等待方向。</param>
        /// <param name="armedBeforeCurrentBar">RSI 登记收盘时间是否严格早于当前 MACD K 线收盘时间。</param>
        /// <param name="currentRsiZone">当前最新已收盘图表 K 线的 RSI 区域。</param>
        /// <returns>对应的 <see cref="MacdCrossSkipReason"/> 原因枚举。</returns>
        private static MacdCrossSkipReason ClassifyCrossSkipReason(
            MacdCrossDirection observedCross,
            PendingSignalDirection pendingSignal,
            bool armedBeforeCurrentBar,
            RsiZone currentRsiZone)
        {
            if (pendingSignal == PendingSignalDirection.None)
                return MacdCrossSkipReason.NoPendingSignal;

            var expectedPending = observedCross == MacdCrossDirection.GoldenCross
                ? PendingSignalDirection.Long
                : PendingSignalDirection.Short;
            if (pendingSignal != expectedPending)
                return MacdCrossSkipReason.PendingDirectionMismatch;

            if (!armedBeforeCurrentBar)
                return MacdCrossSkipReason.ArmedNotBeforeMacdBar;

            if ((observedCross == MacdCrossDirection.GoldenCross && currentRsiZone == RsiZone.Overbought) ||
                (observedCross == MacdCrossDirection.DeathCross && currentRsiZone == RsiZone.Oversold))
            {
                return MacdCrossSkipReason.OppositeRsiZone;
            }

            return MacdCrossSkipReason.None;
        }

        /// <summary>
        /// 判断浮点数是否为有限有效数字（排除 NaN 与无穷大）。
        /// </summary>
        /// <param name="value">待检测数值。</param>
        /// <returns>数值既非 NaN 也非无穷大时返回 true。</returns>
        private static bool IsValidNumber(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
