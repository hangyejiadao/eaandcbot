using System;
using System.Globalization;
using cAlgo.API;
using GoldAsiaMomentumBot.Core;

namespace cAlgo.Robots.GoldAsiaMomentum.Logging
{
    /// <summary>
    /// 黄金亚盘动量延续策略标准化中文结构化日志输出器。
    /// </summary>
    internal sealed class StrategyLogger
    {
        private readonly Action<string> _sink;

        /// <summary>
        /// 初始化日志输出器。
        /// </summary>
        /// <param name="sink">底层日志打印委托。</param>
        public StrategyLogger(Action<string> sink)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        /// <summary>
        /// 输出策略启动成功及核心参数摘要。
        /// </summary>
        /// <param name="symbolName">品种名称。</param>
        /// <param name="timeFrameName">运行图表周期名称。</param>
        /// <param name="settings">策略配置。</param>
        public void LogStarted(string symbolName, string timeFrameName, GoldAsiaMomentumSettings settings)
        {
            _sink(string.Format(
                CultureInfo.InvariantCulture,
                "[GoldAsiaMomentumBot] 已启动 | 品种={0}, 周期={1}, 亚盘窗口={2:D2}-{3:D2} UTC, 入场={4:D2}:30 UTC, 阈值={5:F1} bps, H1VolGate={6}({7:F1} bps), SL={8:F1}*ATR, TP={9:F1}*ATR, EOD={10:D2}:00 UTC, Label={11}",
                symbolName,
                timeFrameName,
                settings.AsiaStartHourUtc,
                settings.AsiaEndHourUtc,
                settings.EntrySignalHourUtc,
                settings.MinAsiaReturnBps,
                settings.EnableH1VolGate,
                settings.MinH1AtrBps,
                settings.StopLossAtrMult,
                settings.TakeProfitAtrMult,
                settings.EodExitHourUtc,
                settings.Label));
        }

        /// <summary>
        /// 输出初始化失败中断原因。
        /// </summary>
        /// <param name="reason">具体错误信息。</param>
        public void LogInitializationAborted(string reason)
        {
            _sink("[GoldAsiaMomentumBot] 启动中止: " + reason);
        }

        /// <summary>
        /// 输出信号触发详情（含亚盘净动量、M30 ATR 与 H1 波动率）。
        /// </summary>
        /// <param name="decision">核心决策。</param>
        public void LogSignalTriggered(MomentumDecision decision)
        {
            _sink(string.Format(
                CultureInfo.InvariantCulture,
                "[GoldAsiaMomentumBot] 信号触发 | {0} | 柱时间={1:yyyy-MM-dd HH:mm} UTC | 亚盘动量={2:+0.0;-0.0} bps | M30_ATR={3:F2} | H1_ATR={4:F1} bps | SL={5:F2}, TP={6:F2}",
                decision.Action,
                decision.SignalBarOpenTimeUtc,
                decision.AsiaReturnBps,
                decision.M30AtrPrice,
                decision.H1AtrBps,
                decision.StopLossDistancePrice,
                decision.TakeProfitDistancePrice));
        }

        /// <summary>
        /// 输出下单被风控门禁拦截的原因。
        /// </summary>
        /// <param name="action">原始决策方向。</param>
        /// <param name="reason">拦截原因。</param>
        public void LogOrderRejectedByGate(MomentumActionType action, string reason)
        {
            _sink(string.Format(
                CultureInfo.InvariantCulture,
                "[GoldAsiaMomentumBot] 风控拦截 ({0}): {1}",
                action,
                reason));
        }

        /// <summary>
        /// 输出下单成交及止损止盈价格设置结果。
        /// </summary>
        /// <param name="pos">已开仓持仓对象。</param>
        /// <param name="digits">品种小数位数。</param>
        /// <param name="decision">核心决策快照。</param>
        public void LogOrderSucceeded(Position pos, int digits, MomentumDecision decision)
        {
            var fmt = "F" + digits.ToString(CultureInfo.InvariantCulture);
            _sink(string.Format(
                CultureInfo.InvariantCulture,
                "[GoldAsiaMomentumBot] 下单成交 | Id={0}, {1}, Units={2}, 均价={3}, SL={4}, TP={5}, AsiaRet={6:+0.0;-0.0} bps",
                pos.Id,
                pos.TradeType,
                pos.VolumeInUnits,
                pos.EntryPrice.ToString(fmt, CultureInfo.InvariantCulture),
                pos.StopLoss.HasValue ? pos.StopLoss.Value.ToString(fmt, CultureInfo.InvariantCulture) : "N/A",
                pos.TakeProfit.HasValue ? pos.TakeProfit.Value.ToString(fmt, CultureInfo.InvariantCulture) : "N/A",
                decision.AsiaReturnBps));
        }

        /// <summary>
        /// 输出下单失败告警与连续错误计数。
        /// </summary>
        /// <param name="tradeType">下单方向。</param>
        /// <param name="error">错误代码。</param>
        /// <param name="consecutiveErrors">当前连续失败次数。</param>
        /// <param name="maxErrors">最大容许连续失败次数。</param>
        public void LogOrderFailed(TradeType tradeType, ErrorCode? error, int consecutiveErrors, int maxErrors)
        {
            _sink(string.Format(
                CultureInfo.InvariantCulture,
                "[GoldAsiaMomentumBot] 下单失败 | {0}, Error={1}, 连续失败={2}/{3}",
                tradeType,
                error?.ToString() ?? "Unknown",
                consecutiveErrors,
                maxErrors));
        }

        /// <summary>
        /// 输出主动平仓（尾盘/时间止损/故障清仓）结果。
        /// </summary>
        /// <param name="posId">持仓编号。</param>
        /// <param name="reason">平仓原因。</param>
        /// <param name="success">是否平仓成功。</param>
        /// <param name="error">失败错误码（若有）。</param>
        public void LogPositionClosed(long posId, string reason, bool success, ErrorCode? error)
        {
            _sink(string.Format(
                CultureInfo.InvariantCulture,
                "[GoldAsiaMomentumBot] 平仓执行 | Id={0}, 原因={1}, 成功={2}, Error={3}",
                posId,
                reason,
                success,
                error?.ToString() ?? "None"));
        }

        /// <summary>
        /// 输出平台级错误回调。
        /// </summary>
        /// <param name="errorCode">错误码。</param>
        public void LogTradingError(ErrorCode errorCode)
        {
            _sink("[GoldAsiaMomentumBot] 平台交易错误: " + errorCode);
        }

        /// <summary>
        /// 输出断路保护触发告警。
        /// </summary>
        /// <param name="message">熔断原因。</param>
        public void LogCircuitBreakerTriggered(string message)
        {
            _sink("[GoldAsiaMomentumBot] 熔断锁定: " + message);
        }

        /// <summary>
        /// 输出实例停机日志。
        /// </summary>
        /// <param name="message">停机说明。</param>
        public void LogStopped(string message)
        {
            _sink("[GoldAsiaMomentumBot] 已停止: " + message);
        }
    }
}
