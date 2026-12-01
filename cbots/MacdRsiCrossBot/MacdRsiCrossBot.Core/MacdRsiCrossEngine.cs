using System;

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
        /// 使用最新已收盘的图表 RSI 快照与指定周期 MACD 快照推进策略状态机。
        /// 支持 MACD 周期小于、等于或大于图表周期；严格要求 RSI 确认收盘时间早于 MACD 交叉收盘时间。
        /// </summary>
        /// <param name="rsiSnapshot">图表周期最近已收盘 K 线（shift=1）的 RSI 快照。</param>
        /// <param name="macdSnapshot">MACD 应用周期最近两根已收盘 K 线（shift=1 与 shift=2）的快照。</param>
        /// <returns>本轮状态推进结果，包含是否触发入场信号、RSI 区域变化及新登记等待方向。</returns>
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

            if (hasNewMacdBar)
            {
                _lastProcessedMacdBarUtc = macdSnapshot.BarOpenTimeUtc;

                var goldenCross = macdSnapshot.MainPrevious <= macdSnapshot.SignalPrevious &&
                                  macdSnapshot.MainCurrent > macdSnapshot.SignalCurrent;
                var deathCross = macdSnapshot.MainPrevious >= macdSnapshot.SignalPrevious &&
                                 macdSnapshot.MainCurrent < macdSnapshot.SignalCurrent;
                var armedBeforeCurrentBar = _signalArmedCloseUtc > DateTime.MinValue &&
                                            _signalArmedCloseUtc < macdSnapshot.BarCloseTimeUtc;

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
                        PendingSignalDirection.None);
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
                        PendingSignalDirection.None);
                }
            }

            if (!hasNewRsiBar)
            {
                return new EvaluationOutcome(
                    EntrySignalType.None,
                    macdSnapshot.BarOpenTimeUtc,
                    _currentRsiBarOpenUtc,
                    _currentRsiValue,
                    previousZone,
                    _currentRsiZone,
                    rsiZoneChanged,
                    PendingSignalDirection.None);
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
                DateTime.MinValue,
                _currentRsiBarOpenUtc,
                _currentRsiValue,
                previousZone,
                _currentRsiZone,
                rsiZoneChanged,
                newlyArmed);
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
