using System;

namespace GoldAsianBreakoutBot.Core
{
    /// <summary>
    /// 黄金亚盘箱体突破与 H1 波动率门控核心状态机。
    /// 本类只处理已收盘 K 线的状态推进、箱体累计、门控过滤与决策输出，不包含任何平台下单或 IO 代码。
    /// </summary>
    public sealed class GoldAsianBreakoutEngine
    {
        private readonly GoldAsianBreakoutSettings _settings;

        private DateTime _currentUtcDate = DateTime.MinValue;
        private DateTime _lastProcessedBarOpenUtc = DateTime.MinValue;
        private double _boxHigh = double.NegativeInfinity;
        private double _boxLow = double.PositiveInfinity;
        private int _boxBarsCount;
        private int _tradesToday;
        private bool _eodTriggeredToday;

        /// <summary>
        /// 使用已校验的配置初始化状态机。
        /// </summary>
        /// <param name="settings">策略配置对象，必须已通过 <see cref="GoldAsianBreakoutSettings.Validate"/>。</param>
        public GoldAsianBreakoutEngine(GoldAsianBreakoutSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (!settings.Validate(out var error))
                throw new ArgumentException(error, nameof(settings));
        }

        /// <summary>当前跟踪的 UTC 自然日。</summary>
        public DateTime CurrentUtcDate => _currentUtcDate;

        /// <summary>最近一根已处理的图表 K 线开盘 UTC 时间。</summary>
        public DateTime LastProcessedBarOpenUtc => _lastProcessedBarOpenUtc;

        /// <summary>当日已累计的亚盘箱体最高价；尚未形成箱体时为负无穷。</summary>
        public double BoxHigh => _boxHigh;

        /// <summary>当日已累计的亚盘箱体最低价；尚未形成箱体时为正无穷。</summary>
        public double BoxLow => _boxLow;

        /// <summary>当日已累计的亚盘箱体 K 线根数。</summary>
        public int BoxBarsCount => _boxBarsCount;

        /// <summary>当日累计已触发或记录的开仓次数。</summary>
        public int TradesToday => _tradesToday;

        /// <summary>
        /// 在机器人启动或跨日恢复后同步当日已有交易计数，防止重启后同日重复开仓。
        /// </summary>
        /// <param name="utcDate">要同步的 UTC 日期（Date 部分有效）。</param>
        /// <param name="existingTradesCount">当日已经执行过的本策略开仓笔数。</param>
        public void SyncTradesToday(DateTime utcDate, int existingTradesCount)
        {
            var dateOnly = utcDate.Date;
            EnsureUtcDate(dateOnly);
            if (existingTradesCount > _tradesToday)
                _tradesToday = existingTradesCount;
        }

        /// <summary>
        /// 仅用于启动预热阶段回放当日早先已收盘的历史 K 线，重建当日亚盘箱体而不触发开仓或平仓信号。
        /// </summary>
        /// <param name="bar">历史已收盘 K 线。</param>
        public void WarmupClosedBar(ClosedBarSnapshot bar)
        {
            var barUtc = EnsureUtcKind(bar.OpenTimeUtc);
            if (barUtc <= _lastProcessedBarOpenUtc)
                return;

            EnsureUtcDate(barUtc.Date);
            _lastProcessedBarOpenUtc = barUtc;

            var hour = barUtc.Hour;
            if (hour >= _settings.BoxStartHourUtc && hour <= _settings.BoxEndHourUtc)
                AccumulateBox(bar);
        }

        /// <summary>
        /// 评估最新一根已收盘图表 K 线并输出交易决策。
        /// 同一根 K 线重复调用会被幂等忽略；入场条件严格依赖封闭后的亚盘箱体与已收盘 H1 ATR。
        /// </summary>
        /// <param name="bar">最新已收盘图表 K 线（UTC 开盘时间）。</param>
        /// <param name="hasValidH1Atr">是否成功获取到足够数量的已收盘 H1 ATR 数值。</param>
        /// <param name="h1AtrBps">最新已收盘 H1 K 线的 ATR 占收盘价比例（bps）。</param>
        /// <param name="hasOpenPosition">当前账户上本策略是否已持有未平仓位。</param>
        /// <returns>本根 K 线的决策结果 <see cref="EngineDecision"/>。</returns>
        public EngineDecision EvaluateClosedBar(
            ClosedBarSnapshot bar,
            bool hasValidH1Atr,
            double h1AtrBps,
            bool hasOpenPosition)
        {
            var barUtc = EnsureUtcKind(bar.OpenTimeUtc);
            if (barUtc <= _lastProcessedBarOpenUtc)
            {
                return NoAction(barUtc, h1AtrBps, "Duplicate or stale closed bar ignored.");
            }

            EnsureUtcDate(barUtc.Date);
            _lastProcessedBarOpenUtc = barUtc;

            if (!IsValidBar(bar))
            {
                return NoAction(barUtc, h1AtrBps, "Invalid OHLC values on closed bar.");
            }

            var hour = barUtc.Hour;

            // 1. 亚盘箱体统计窗口（例如 00:00–05:59 UTC）
            if (hour >= _settings.BoxStartHourUtc && hour <= _settings.BoxEndHourUtc)
            {
                AccumulateBox(bar);
                return NoAction(barUtc, h1AtrBps, "Accumulating Asian box.");
            }

            // 2. 日内强平窗口（例如 >= 16:00 UTC）
            if (_settings.EnableEodClose && hour >= _settings.EodCloseHourUtc)
            {
                if (hasOpenPosition && !_eodTriggeredToday)
                {
                    _eodTriggeredToday = true;
                    return BuildDecision(
                        EngineActionType.CloseEndOfDay,
                        barUtc,
                        h1AtrBps,
                        0.0,
                        0.0,
                        "EOD close window reached.");
                }

                return NoAction(barUtc, h1AtrBps, "After EOD close hour.");
            }

            // 3. 突破入场窗口（例如 06:00–15:59 UTC）
            if (hour < _settings.EntryStartHourUtc || hour > _settings.EntryEndHourUtc)
            {
                return NoAction(barUtc, h1AtrBps, "Outside breakout entry window.");
            }

            if (_boxBarsCount <= 0 || !(_boxHigh > _boxLow))
            {
                return NoAction(barUtc, h1AtrBps, "Asian box unavailable or empty.");
            }

            var boxRange = _boxHigh - _boxLow;
            var boxRangeBps = boxRange / bar.Close * 10000.0;

            if (_tradesToday >= _settings.MaxTradesPerDay)
            {
                return NoAction(barUtc, h1AtrBps, "Daily max trades limit reached.");
            }

            if (hasOpenPosition)
            {
                return NoAction(barUtc, h1AtrBps, "Strategy already holds an open position.");
            }

            if (boxRangeBps < _settings.MinBoxRangeBps || boxRangeBps > _settings.MaxBoxRangeBps)
            {
                return NoAction(barUtc, h1AtrBps, "Asian box range bps outside valid bounds.");
            }

            if (_settings.EnableH1VolGate)
            {
                if (!hasValidH1Atr || double.IsNaN(h1AtrBps) || double.IsInfinity(h1AtrBps))
                {
                    return NoAction(barUtc, h1AtrBps, "H1 ATR unavailable for volatility gate.");
                }

                if (h1AtrBps < _settings.MinH1AtrBps)
                {
                    return NoAction(barUtc, h1AtrBps, "H1 ATR bps below minimum volatility gate.");
                }
            }

            var slDistance = _settings.StopLossBoxRatio * boxRange;
            var tpDistance = _settings.TakeProfitBoxRatio * boxRange;

            if (bar.Close > _boxHigh)
            {
                return BuildDecision(
                    EngineActionType.OpenLong,
                    barUtc,
                    h1AtrBps,
                    slDistance,
                    tpDistance,
                    "Closed bar broke above Asian box high.");
            }

            if (bar.Close < _boxLow)
            {
                return BuildDecision(
                    EngineActionType.OpenShort,
                    barUtc,
                    h1AtrBps,
                    slDistance,
                    tpDistance,
                    "Closed bar broke below Asian box low.");
            }

            return NoAction(barUtc, h1AtrBps, "Close remains inside Asian box.");
        }

        /// <summary>
        /// 在实际市价单成交并确认开仓后递增当日开仓计数。
        /// </summary>
        public void RecordTradeOpened()
        {
            _tradesToday++;
        }

        /// <summary>
        /// 切换到新的 UTC 自然日时重置当日箱体与计数状态。
        /// </summary>
        /// <param name="utcDate">当前 K 线所属的 UTC 日期。</param>
        private void EnsureUtcDate(DateTime utcDate)
        {
            if (_currentUtcDate == utcDate)
                return;

            _currentUtcDate = utcDate;
            _boxHigh = double.NegativeInfinity;
            _boxLow = double.PositiveInfinity;
            _boxBarsCount = 0;
            _tradesToday = 0;
            _eodTriggeredToday = false;
        }

        /// <summary>
        /// 将亚盘时段已收盘 K 线的高低点纳入当日箱体区间。
        /// </summary>
        /// <param name="bar">亚盘时段已收盘 K 线。</param>
        private void AccumulateBox(ClosedBarSnapshot bar)
        {
            if (!IsValidBar(bar))
                return;

            _boxHigh = Math.Max(_boxHigh, bar.High);
            _boxLow = Math.Min(_boxLow, bar.Low);
            _boxBarsCount++;
        }

        /// <summary>
        /// 构造无动作的空决策对象，附带当前箱体上下文便于日志追踪。
        /// </summary>
        /// <param name="barUtc">当前 K 线开盘 UTC 时间。</param>
        /// <param name="h1AtrBps">当前 H1 ATR 基点值。</param>
        /// <param name="reason">无动作原因说明。</param>
        /// <returns>Action 为 None 的 <see cref="EngineDecision"/>。</returns>
        private EngineDecision NoAction(DateTime barUtc, double h1AtrBps, string reason)
        {
            return BuildDecision(EngineActionType.None, barUtc, h1AtrBps, 0.0, 0.0, reason);
        }

        /// <summary>
        /// 根据当前箱体状态和动作参数组装 <see cref="EngineDecision"/>。
        /// </summary>
        /// <param name="action">决策动作类型。</param>
        /// <param name="barUtc">当前 K 线开盘 UTC 时间。</param>
        /// <param name="h1AtrBps">当前 H1 ATR 基点值。</param>
        /// <param name="slDistance">止损距离（价格）。</param>
        /// <param name="tpDistance">止盈距离（价格）。</param>
        /// <param name="reason">决策原因。</param>
        /// <returns>完整填充字段的 <see cref="EngineDecision"/>。</returns>
        private EngineDecision BuildDecision(
            EngineActionType action,
            DateTime barUtc,
            double h1AtrBps,
            double slDistance,
            double tpDistance,
            string reason)
        {
            var hasBox = _boxBarsCount > 0 && _boxHigh > _boxLow;
            var boxHigh = hasBox ? _boxHigh : 0.0;
            var boxLow = hasBox ? _boxLow : 0.0;
            var boxRange = hasBox ? (_boxHigh - _boxLow) : 0.0;
            var mid = hasBox ? 0.5 * (_boxHigh + _boxLow) : 0.0;
            var boxRangeBps = (hasBox && mid > 0.0) ? (boxRange / mid * 10000.0) : 0.0;

            return new EngineDecision(
                action,
                barUtc,
                boxHigh,
                boxLow,
                boxRange,
                boxRangeBps,
                h1AtrBps,
                slDistance,
                tpDistance,
                reason);
        }

        /// <summary>
        /// 将时间规范化为 UTC Kind，避免本地时区干扰小时和日期判定。
        /// </summary>
        /// <param name="dt">输入时间。</param>
        /// <returns>Kind 为 UTC 的 <see cref="DateTime"/>。</returns>
        private static DateTime EnsureUtcKind(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc
                ? dt
                : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }

        /// <summary>
        /// 校验单根 K 线的 OHLC 价格逻辑与有限性。
        /// </summary>
        /// <param name="bar">待校验 K 线。</param>
        /// <returns>所有价格有效且 High >= Low 时返回 true。</returns>
        private static bool IsValidBar(ClosedBarSnapshot bar)
        {
            return IsFinitePositive(bar.Open)
                && IsFinitePositive(bar.High)
                && IsFinitePositive(bar.Low)
                && IsFinitePositive(bar.Close)
                && bar.High >= bar.Low;
        }

        /// <summary>
        /// 判断浮点数是否为大于 0 的有限值。
        /// </summary>
        /// <param name="v">待校验数值。</param>
        /// <returns>大于 0 且有限时返回 true。</returns>
        private static bool IsFinitePositive(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v) && v > 0.0;
        }
    }
}
