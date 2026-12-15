using System;
using System.Globalization;
using cAlgo.API;
using GoldTrendRsiScalperBot.Core;

namespace cAlgo.Robots.GoldTrendRsiScalper.Logging
{
    /// <summary>
    /// 剥头皮 cBot 结构化日志输出器，负责记录启动参数、信号触发、执行结果、时间止损平仓与异常熔断。
    /// </summary>
    internal sealed class StrategyLogger
    {
        private readonly Action<string> _print;

        /// <summary>
        /// 使用平台打印回调初始化日志输出器。
        /// </summary>
        /// <param name="print">cTrader 日志输出委托。</param>
        public StrategyLogger(Action<string> print)
        {
            _print = print ?? throw new ArgumentNullException(nameof(print));
        }

        /// <summary>
        /// 记录初始化失败导致停机原因。
        /// </summary>
        /// <param name="reason">错误说明。</param>
        public void LogInitializationAborted(string reason)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[INIT_ABORT] {0}", reason));
        }

        /// <summary>
        /// 记录实例启动时的默认周期与关键配置摘要。
        /// </summary>
        /// <param name="symbolName">交易品种。</param>
        /// <param name="chartTimeFrameName">当前图表周期。</param>
        /// <param name="settings">策略配置。</param>
        public void LogStarted(string symbolName, string chartTimeFrameName, GoldTrendRsiScalperSettings settings)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[START] Label={0}, Symbol={1}, TimeFrame={2} (Recommended=Minute5), RSI({3})=[{4:F1},{5:F1}], H1_EMA=({6},{7}), H1VolGate={8}(MinBps={9:F1}), Sess1={10:D2}-{11:D2}UTC, Sess2={12:D2}-{13:D2}UTC, SL={14:F2}ATR, TP={15:F2}ATR, MaxHold={16}bars, Risk={17:F2}%, MaxSpread={18:F1}pip, EnableTrading={19}",
                settings.Label,
                symbolName,
                chartTimeFrameName,
                settings.RsiPeriod,
                settings.OversoldLevel,
                settings.OverboughtLevel,
                settings.H1FastEmaPeriod,
                settings.H1SlowEmaPeriod,
                settings.EnableH1VolGate,
                settings.MinH1AtrBps,
                settings.Session1StartHourUtc,
                settings.Session1EndHourUtc,
                settings.Session2StartHourUtc,
                settings.Session2EndHourUtc,
                settings.StopLossAtrMult,
                settings.TakeProfitAtrMult,
                settings.MaxHoldBars,
                settings.RiskPerTradePercent,
                settings.MaxSpreadPips,
                settings.EnableTrading));

            if (!string.Equals(chartTimeFrameName, "Minute5", StringComparison.OrdinalIgnoreCase))
            {
                _print(string.Format(
                    CultureInfo.InvariantCulture,
                    "[WARN] 当前图表周期为 {0}；本剥头皮策略的默认推荐运行周期为 Minute5 (M5)。",
                    chartTimeFrameName));
            }
        }

        /// <summary>
        /// 记录剥头皮入场信号详情。
        /// </summary>
        /// <param name="decision">状态机决策。</param>
        public void LogSignalTriggered(ScalpDecision decision)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[SIGNAL] Action={0}, BarUtc={1:yyyy-MM-dd HH:mm}, RSI={2:F2}, M5_ATR={3:F2}, H1Dir={4}, H1Atr={5:F1}bps, SL_Dist={6:F2}, TP_Dist={7:F2}, Reason={8}",
                decision.Action,
                decision.SignalBarOpenTimeUtc,
                decision.RsiValue,
                decision.M5AtrPrice,
                decision.H1TrendDirection,
                decision.H1AtrBps,
                decision.StopLossDistancePrice,
                decision.TakeProfitDistancePrice,
                decision.Reason));
        }

        /// <summary>
        /// 记录前置风控拒绝下单的原因。
        /// </summary>
        /// <param name="action">拟执行动作。</param>
        /// <param name="reason">拒绝原因。</param>
        public void LogOrderRejectedByGate(ScalpActionType action, string reason)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[GATE_REJECT] Action={0}, Reason={1}", action, reason));
        }

        /// <summary>
        /// 记录市价开仓成功及绝对保护价格。
        /// </summary>
        /// <param name="position">成交持仓。</param>
        /// <param name="digits">小数位数。</param>
        /// <param name="decision">触发信号。</param>
        public void LogOrderSucceeded(Position position, int digits, ScalpDecision decision)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[OPEN_OK] PosId={0}, Dir={1}, Vol={2}, Entry={3}, SL={4}, TP={5}, RSI={6:F2}, H1Atr={7:F1}bps",
                position.Id,
                position.TradeType,
                position.VolumeInUnits,
                position.EntryPrice.ToString("F" + digits, CultureInfo.InvariantCulture),
                position.StopLoss?.ToString("F" + digits, CultureInfo.InvariantCulture) ?? "null",
                position.TakeProfit?.ToString("F" + digits, CultureInfo.InvariantCulture) ?? "null",
                decision.RsiValue,
                decision.H1AtrBps));
        }

        /// <summary>
        /// 记录下单失败详情。
        /// </summary>
        /// <param name="tradeType">下单方向。</param>
        /// <param name="errorCode">错误码。</param>
        /// <param name="consecutiveErrors">连续错误次数。</param>
        /// <param name="maxErrors">最大错误上限。</param>
        public void LogOrderFailed(TradeType tradeType, ErrorCode? errorCode, int consecutiveErrors, int maxErrors)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[OPEN_FAIL] Dir={0}, Error={1}, ConsecutiveErrors={2}/{3}",
                tradeType,
                errorCode?.ToString() ?? "Unknown",
                consecutiveErrors,
                maxErrors));
        }

        /// <summary>
        /// 记录平仓执行结果。
        /// </summary>
        /// <param name="positionId">持仓编号。</param>
        /// <param name="reason">平仓原因。</param>
        /// <param name="success">是否成功。</param>
        /// <param name="errorCode">错误码。</param>
        public void LogPositionClosed(long positionId, string reason, bool success, ErrorCode? errorCode)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[CLOSE] PosId={0}, Reason={1}, Success={2}, Error={3}",
                positionId,
                reason,
                success,
                errorCode?.ToString() ?? "None"));
        }

        /// <summary>
        /// 记录触发保护锁或日内熔断的原因。
        /// </summary>
        /// <param name="reason">熔断原因。</param>
        public void LogCircuitBreakerTriggered(string reason)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[CIRCUIT_BREAKER] {0}", reason));
        }

        /// <summary>
        /// 记录平台交易错误。
        /// </summary>
        /// <param name="errorCode">错误码。</param>
        public void LogTradingError(ErrorCode errorCode)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[TRADE_ERROR] Code={0}", errorCode));
        }

        /// <summary>
        /// 记录停止日志。
        /// </summary>
        /// <param name="summary">停止描述。</param>
        public void LogStopped(string summary)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[STOP] {0}", summary));
        }
    }
}
