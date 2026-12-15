using System;

namespace GoldTrendRsiScalperBot.Core
{
    /// <summary>
    /// 黄金 M5 顺 H1 趋势回调 RSI(5) 剥头皮核心状态机。
    /// 负责在每根已收盘 M5 K 线上执行趋势、波动率、时段过滤、开仓信号与持仓时间止损推进。
    /// </summary>
    public sealed class GoldTrendRsiScalperEngine
    {
        private readonly GoldTrendRsiScalperSettings _settings;
        private DateTime _lastProcessedBarOpenUtc = DateTime.MinValue;
        private long _barSequence;
        private long _lastClosedPositionBarSeq = -1000;
        private long _positionEntryBarSeq = -1;
        private bool _wasOpenLastBar;

        /// <summary>
        /// 使用已校验的配置初始化状态机。
        /// </summary>
        /// <param name="settings">策略配置。</param>
        public GoldTrendRsiScalperEngine(GoldTrendRsiScalperSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (!settings.Validate(out var err))
                throw new ArgumentException(err, nameof(settings));
        }

        /// <summary>最近一根已处理的图表 K 线开盘 UTC 时间。</summary>
        public DateTime LastProcessedBarOpenUtc => _lastProcessedBarOpenUtc;

        /// <summary>
        /// 启动或恢复时同步当前持仓的已持仓柱数，防止重启后丢失时间止损进度。
        /// </summary>
        /// <param name="hasOpenPosition">当前是否存在策略持仓。</param>
        /// <param name="barsHeldAlready">已完整收盘经历的 K 线根数。</param>
        public void SyncOpenPositionState(bool hasOpenPosition, int barsHeldAlready)
        {
            if (hasOpenPosition)
            {
                _wasOpenLastBar = true;
                _positionEntryBarSeq = _barSequence - Math.Max(0, barsHeldAlready);
            }
            else
            {
                _wasOpenLastBar = false;
                _positionEntryBarSeq = -1;
            }
        }

        /// <summary>
        /// 评估最新已收盘 M5 K 线并输出开仓、时间止损平仓或空动作决策。
        /// </summary>
        /// <param name="closedBar">最新已收盘 M5 K 线。</param>
        /// <param name="hasRsi">RSI(5) 是否就绪。</param>
        /// <param name="rsiValue">RSI(5) 数值。</param>
        /// <param name="hasM5Atr">M5 ATR(14) 是否就绪。</param>
        /// <param name="m5AtrPrice">M5 ATR(14) 价格差。</param>
        /// <param name="hasH1Regime">H1 趋势与波动率是否就绪。</param>
        /// <param name="h1TrendDirection">H1 EMA 趋势方向（+1 / -1 / 0）。</param>
        /// <param name="h1AtrBps">H1 ATR 基点比例。</param>
        /// <param name="hasOpenPosition">当前是否持有本策略仓位。</param>
        /// <returns>状态机决策结果。</returns>
        public ScalpDecision EvaluateClosedBar(
            ClosedBarSnapshot closedBar,
            bool hasRsi,
            double rsiValue,
            bool hasM5Atr,
            double m5AtrPrice,
            bool hasH1Regime,
            int h1TrendDirection,
            double h1AtrBps,
            bool hasOpenPosition)
        {
            var barUtc = closedBar.OpenTimeUtc.Kind == DateTimeKind.Utc
                ? closedBar.OpenTimeUtc
                : DateTime.SpecifyKind(closedBar.OpenTimeUtc, DateTimeKind.Utc);

            if (barUtc <= _lastProcessedBarOpenUtc)
            {
                return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "Duplicate closed bar ignored.");
            }

            _lastProcessedBarOpenUtc = barUtc;
            _barSequence++;

            if (_wasOpenLastBar && !hasOpenPosition)
            {
                // 仓位在上一柱或本柱内已被 SL/TP 平掉，记录冷却起点
                _lastClosedPositionBarSeq = _barSequence;
                _positionEntryBarSeq = -1;
            }
            else if (!_wasOpenLastBar && hasOpenPosition && _positionEntryBarSeq < 0)
            {
                // 上一柱触发下单后刚刚开仓并经历完第 1 根收盘柱
                _positionEntryBarSeq = _barSequence - 1;
            }
            _wasOpenLastBar = hasOpenPosition;

            if (hasOpenPosition)
            {
                var barsHeld = _barSequence - _positionEntryBarSeq;
                if (barsHeld >= _settings.MaxHoldBars)
                {
                    return BuildDecision(
                        ScalpActionType.CloseTimeExit,
                        barUtc,
                        rsiValue,
                        m5AtrPrice,
                        h1TrendDirection,
                        h1AtrBps,
                        0.0,
                        0.0,
                        "MaxHoldBars time stop reached.");
                }

                return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "Holding active scalp position.");
            }

            if (_barSequence - _lastClosedPositionBarSeq < _settings.CooldownBars)
            {
                return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "Post-exit cooldown active.");
            }

            if (!hasRsi || !hasM5Atr || m5AtrPrice <= 0.0 || double.IsNaN(rsiValue))
            {
                return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "M5 indicators warming up.");
            }

            if (!hasH1Regime || double.IsNaN(h1AtrBps) || double.IsInfinity(h1AtrBps))
            {
                return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "H1 regime indicators unavailable.");
            }

            if (_settings.EnableH1VolGate && h1AtrBps < _settings.MinH1AtrBps)
            {
                return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "H1 ATR bps below volatility gate.");
            }

            var hour = barUtc.Hour;
            var inSession1 = hour >= _settings.Session1StartHourUtc && hour <= _settings.Session1EndHourUtc;
            var inSession2 = hour >= _settings.Session2StartHourUtc && hour <= _settings.Session2EndHourUtc;
            if (!inSession1 && !inSession2)
            {
                return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "Outside peak liquidity scalp windows.");
            }

            var slDist = _settings.StopLossAtrMult * m5AtrPrice;
            var tpDist = _settings.TakeProfitAtrMult * m5AtrPrice;

            if (h1TrendDirection > 0 && rsiValue <= _settings.OversoldLevel)
            {
                return BuildDecision(
                    ScalpActionType.OpenLong,
                    barUtc,
                    rsiValue,
                    m5AtrPrice,
                    h1TrendDirection,
                    h1AtrBps,
                    slDist,
                    tpDist,
                    "H1 uptrend + M5 RSI5 oversold pullback scalp.");
            }

            if (h1TrendDirection < 0 && rsiValue >= _settings.OverboughtLevel)
            {
                return BuildDecision(
                    ScalpActionType.OpenShort,
                    barUtc,
                    rsiValue,
                    m5AtrPrice,
                    h1TrendDirection,
                    h1AtrBps,
                    slDist,
                    tpDist,
                    "H1 downtrend + M5 RSI5 overbought pullback scalp.");
            }

            return BuildDecision(ScalpActionType.None, barUtc, rsiValue, m5AtrPrice, h1TrendDirection, h1AtrBps, 0.0, 0.0, "No scalp entry signal.");
        }

        /// <summary>
        /// 在实际成交开仓后标记当前持仓起点及冷却重置。
        /// </summary>
        public void RecordTradeOpened()
        {
            _positionEntryBarSeq = _barSequence;
            _wasOpenLastBar = true;
        }

        /// <summary>
        /// 组装不可变状态机决策结构体。
        /// </summary>
        /// <param name="action">决策动作。</param>
        /// <param name="barUtc">K 线时间。</param>
        /// <param name="rsi">RSI 数值。</param>
        /// <param name="m5Atr">M5 ATR 数值。</param>
        /// <param name="h1Dir">H1 方向。</param>
        /// <param name="h1AtrBps">H1 ATR 基点值。</param>
        /// <param name="slDist">止损距离。</param>
        /// <param name="tpDist">止盈距离。</param>
        /// <param name="reason">原因。</param>
        /// <returns>完整决策记录。</returns>
        private static ScalpDecision BuildDecision(
            ScalpActionType action,
            DateTime barUtc,
            double rsi,
            double m5Atr,
            int h1Dir,
            double h1AtrBps,
            double slDist,
            double tpDist,
            string reason)
        {
            return new ScalpDecision(action, barUtc, rsi, m5Atr, h1Dir, h1AtrBps, slDist, tpDist, reason);
        }
    }
}
