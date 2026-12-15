using System;
using System.Globalization;
using cAlgo.API;
using GoldAsianBreakoutBot.Core;

namespace cAlgo.Robots.GoldAsianBreakout.Logging
{
    /// <summary>
    /// 策略结构化日志输出器，记录启动参数、信号原因、下单结果、平仓原因、风控熔断与交易异常。
    /// </summary>
    internal sealed class StrategyLogger
    {
        private readonly Action<string> _print;

        /// <summary>
        /// 使用平台打印委托初始化日志输出器。
        /// </summary>
        /// <param name="print">cTrader Robot 的日志打印回调。</param>
        public StrategyLogger(Action<string> print)
        {
            _print = print ?? throw new ArgumentNullException(nameof(print));
        }

        /// <summary>
        /// 记录初始化失败并中止运行的原因。
        /// </summary>
        /// <param name="reason">校验或行情初始化失败说明。</param>
        public void LogInitializationAborted(string reason)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[INIT_ABORT] {0}", reason));
        }

        /// <summary>
        /// 记录策略成功启动时的核心参数与默认运行周期建议。
        /// </summary>
        /// <param name="symbolName">当前交易品种名称。</param>
        /// <param name="chartTimeFrameName">当前图表时间周期名称。</param>
        /// <param name="settings">当前生效的策略配置。</param>
        public void LogStarted(string symbolName, string chartTimeFrameName, GoldAsianBreakoutSettings settings)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[START] Label={0}, Symbol={1}, TimeFrame={2} (Recommended=Minute15), BoxUtc={3:D2}-{4:D2}, EntryUtc={5:D2}-{6:D2}, EodClose={7}({8:D2}:00 UTC), BoxRangeBps=[{9:F1},{10:F1}], H1VolGate={11}(P={12},MinBps={13:F1}), SL={14:F2}x, TP={15:F2}x, Risk={16:F2}%, MaxSpread={17:F1}pip, EnableTrading={18}",
                settings.Label,
                symbolName,
                chartTimeFrameName,
                settings.BoxStartHourUtc,
                settings.BoxEndHourUtc,
                settings.EntryStartHourUtc,
                settings.EntryEndHourUtc,
                settings.EnableEodClose,
                settings.EodCloseHourUtc,
                settings.MinBoxRangeBps,
                settings.MaxBoxRangeBps,
                settings.EnableH1VolGate,
                settings.H1AtrPeriod,
                settings.MinH1AtrBps,
                settings.StopLossBoxRatio,
                settings.TakeProfitBoxRatio,
                settings.RiskPerTradePercent,
                settings.MaxSpreadPips,
                settings.EnableTrading));

            if (!string.Equals(chartTimeFrameName, "Minute15", StringComparison.OrdinalIgnoreCase))
            {
                _print(string.Format(
                    CultureInfo.InvariantCulture,
                    "[WARN] 当前图表周期为 {0}；经过样本内外及 M1 逐分钟复核的默认推荐运行周期为 Minute15 (M15)。",
                    chartTimeFrameName));
            }
        }

        /// <summary>
        /// 记录策略触发有效突破信号。
        /// </summary>
        /// <param name="decision">状态机生成的突破决策。</param>
        public void LogSignalTriggered(EngineDecision decision)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[SIGNAL] Action={0}, BarUtc={1:yyyy-MM-dd HH:mm}, Box=[{2:F2},{3:F2}], Range={4:F2}({5:F1}bps), H1Atr={6:F1}bps, SL_Dist={7:F2}, TP_Dist={8:F2}, Reason={9}",
                decision.Action,
                decision.SignalBarOpenTimeUtc,
                decision.BoxLow,
                decision.BoxHigh,
                decision.BoxRange,
                decision.BoxRangeBps,
                decision.H1AtrBps,
                decision.StopLossDistancePrice,
                decision.TakeProfitDistancePrice,
                decision.Reason));
        }

        /// <summary>
        /// 记录因前置风控或下单开关限制而拒绝执行开仓的原因。
        /// </summary>
        /// <param name="action">拟执行动作。</param>
        /// <param name="reason">拒绝开仓的具体风控原因。</param>
        public void LogOrderRejectedByGate(EngineActionType action, string reason)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[GATE_REJECT] Action={0}, Reason={1}",
                action,
                reason));
        }

        /// <summary>
        /// 记录市价单开仓成交及保护价设置结果。
        /// </summary>
        /// <param name="position">成交持仓对象。</param>
        /// <param name="digits">品种价格小数位数。</param>
        /// <param name="decision">触发该交易的状态机决策。</param>
        public void LogOrderSucceeded(Position position, int digits, EngineDecision decision)
        {
            _print(string.Format(
                CultureInfo.InvariantCulture,
                "[OPEN_OK] PosId={0}, Dir={1}, Vol={2}, Entry={3}, SL={4}, TP={5}, BoxRange={6:F2}, H1Atr={7:F1}bps",
                position.Id,
                position.TradeType,
                position.VolumeInUnits,
                position.EntryPrice.ToString("F" + digits, CultureInfo.InvariantCulture),
                position.StopLoss?.ToString("F" + digits, CultureInfo.InvariantCulture) ?? "null",
                position.TakeProfit?.ToString("F" + digits, CultureInfo.InvariantCulture) ?? "null",
                decision.BoxRange,
                decision.H1AtrBps));
        }

        /// <summary>
        /// 记录市价下单失败与当前连续错误计数。
        /// </summary>
        /// <param name="tradeType">下单方向。</param>
        /// <param name="errorCode">cTrader 返回的错误码。</param>
        /// <param name="consecutiveErrors">当前累计连续错误次数。</param>
        /// <param name="maxErrors">触发锁定保护的错误阈值。</param>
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
        /// 记录日内定时强平或保护性平仓的执行结果。
        /// </summary>
        /// <param name="positionId">平仓持仓编号。</param>
        /// <param name="reason">平仓触发原因。</param>
        /// <param name="success">平仓是否成功。</param>
        /// <param name="errorCode">失败时的错误码。</param>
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
        /// 记录触发熔断保护并停止新开仓的原因。
        /// </summary>
        /// <param name="reason">熔断触发详情。</param>
        public void LogCircuitBreakerTriggered(string reason)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[CIRCUIT_BREAKER] {0}", reason));
        }

        /// <summary>
        /// 记录 cTrader 平台返回的交易错误。
        /// </summary>
        /// <param name="errorCode">交易错误码。</param>
        public void LogTradingError(ErrorCode errorCode)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[TRADE_ERROR] Code={0}", errorCode));
        }

        /// <summary>
        /// 记录实例停止时的状态摘要。
        /// </summary>
        /// <param name="summary">停止摘要说明。</param>
        public void LogStopped(string summary)
        {
            _print(string.Format(CultureInfo.InvariantCulture, "[STOP] {0}", summary));
        }
    }
}
