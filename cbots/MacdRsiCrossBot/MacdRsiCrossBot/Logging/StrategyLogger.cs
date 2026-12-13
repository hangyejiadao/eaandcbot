using System;
using System.Globalization;
using cAlgo.API;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots.MacdRsiCross.Logging
{
    /// <summary>
    /// 策略运行日志输出层，统一封装启动、信号状态变化、风控拦截、下单及移动止损的结构化中文日志。
    /// </summary>
    internal sealed class StrategyLogger
    {
        private readonly Action<string> _writeLine;

        /// <summary>
        /// 初始化策略日志器。
        /// </summary>
        /// <param name="writeLine">底层日志输出委托（通常绑定至 cTrader Robot 的 Print 方法）。</param>
        public StrategyLogger(Action<string> writeLine)
        {
            _writeLine = writeLine ?? throw new ArgumentNullException(nameof(writeLine));
        }

        /// <summary>
        /// 输出初始化中止日志。
        /// </summary>
        /// <param name="reason">初始化失败的具体原因。</param>
        public void LogInitializationAborted(string reason)
        {
            WriteFormatted("初始化中止：{0}", reason);
        }

        /// <summary>
        /// 输出策略启动完成后的配置摘要日志。
        /// </summary>
        /// <param name="settings">当前生效的策略配置对象。</param>
        /// <param name="symbolName">当前交易品种名称。</param>
        /// <param name="chartTimeFrameName">当前图表时间周期名称。</param>
        /// <param name="rsiAppliedPrice">RSI 计算价格口径。</param>
        /// <param name="macdTimeFrameName">实际生效的 MACD 时间周期名称。</param>
        /// <param name="macdAppliedPrice">MACD 计算价格口径。</param>
        public void LogStartupSummary(
            MacdRsiCrossSettings settings,
            string symbolName,
            string chartTimeFrameName,
            AppliedPriceMode rsiAppliedPrice,
            string macdTimeFrameName,
            AppliedPriceMode macdAppliedPrice)
        {
            WriteFormatted(
                "RSI+MACD cBot 启动完成：Label={0}，品种={1}，RSI({2},{3},{4})，MACD({5},{6},{7},{8},{9})，手数={10:F2}，最大持仓={11}，实际下单={12}，ATR止损={13}({14:F2}x)，ATR止盈={15}({16:F2}x)，移动止损={17}。",
                settings.Label,
                symbolName,
                chartTimeFrameName,
                settings.RsiPeriod,
                rsiAppliedPrice,
                macdTimeFrameName,
                settings.MacdFastPeriod,
                settings.MacdSlowPeriod,
                settings.MacdSignalPeriod,
                macdAppliedPrice,
                settings.LotSize,
                settings.MaxPositions,
                settings.EnableTrading ? "开启" : "关闭(仅日志)",
                settings.UseAtrStopLoss ? "开启" : "关闭",
                settings.AtrStopMultiplier,
                settings.UseAtrTakeProfit ? "开启" : "关闭",
                settings.AtrTakeProfitMultiplier,
                settings.UseTrailingStop ? "开启" : "关闭");
        }

        /// <summary>
        /// 输出未完成初始化时的实例停止日志。
        /// </summary>
        public void LogStoppedBeforeInitialization()
        {
            _writeLine("RSI+MACD cBot 已停止（未完成初始化）。");
        }

        /// <summary>
        /// 输出策略停止时的运行状态摘要日志。
        /// </summary>
        /// <param name="label">策略持仓隔离标签。</param>
        /// <param name="symbolName">当前交易品种名称。</param>
        /// <param name="openPositionCount">当前本策略在该品种上的持仓数量。</param>
        /// <param name="pendingSignal">停止时状态机所处的等待信号方向。</param>
        /// <param name="isExecutionLocked">停止时是否处于执行保护锁定状态。</param>
        public void LogStopSummary(
            string label,
            string symbolName,
            int openPositionCount,
            PendingSignalDirection pendingSignal,
            bool isExecutionLocked)
        {
            WriteFormatted(
                "RSI+MACD cBot 已停止：Label={0}，品种={1}，当前策略持仓数={2}，等待方向={3}，执行锁定={4}。",
                label,
                symbolName,
                openPositionCount,
                pendingSignal,
                isExecutionLocked ? "是" : "否");
        }

        /// <summary>
        /// 输出 RSI 区域切换日志。
        /// </summary>
        /// <param name="previousZone">切换前的 RSI 区域。</param>
        /// <param name="currentZone">切换后的 RSI 区域。</param>
        /// <param name="rsiValue">已收盘 K 线的 RSI 数值。</param>
        /// <param name="barOpenTimeUtc">已收盘图表 K 线的开盘 UTC 时间。</param>
        public void LogRsiZoneChanged(
            RsiZone previousZone,
            RsiZone currentZone,
            double rsiValue,
            DateTime barOpenTimeUtc)
        {
            WriteFormatted(
                "RSI 区域变化：{0} -> {1}，RSI={2:F2}，K线={3}。",
                StrategyLogFormatter.FormatZoneName(previousZone),
                StrategyLogFormatter.FormatZoneName(currentZone),
                rsiValue,
                StrategyLogFormatter.FormatUtcTime(barOpenTimeUtc));
        }

        /// <summary>
        /// 输出 RSI 触发超卖或超买后进入 MACD 交叉等待状态的日志。
        /// </summary>
        /// <param name="direction">新进入等待的方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="barOpenTimeUtc">触发等待的已收盘图表 K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发等待时的 RSI 数值。</param>
        public void LogPendingSignalArmed(
            PendingSignalDirection direction,
            string macdTimeFrameName,
            DateTime barOpenTimeUtc,
            double rsiValue)
        {
            if (direction == PendingSignalDirection.Long)
            {
                WriteFormatted(
                    "RSI 出现超卖，等待后续 MACD({0}) 金叉。K线={1}，RSI={2:F2}。",
                    macdTimeFrameName,
                    StrategyLogFormatter.FormatUtcTime(barOpenTimeUtc),
                    rsiValue);
            }
            else if (direction == PendingSignalDirection.Short)
            {
                WriteFormatted(
                    "RSI 出现超买，等待后续 MACD({0}) 死叉。K线={1}，RSI={2:F2}。",
                    macdTimeFrameName,
                    StrategyLogFormatter.FormatUtcTime(barOpenTimeUtc),
                    rsiValue);
            }
        }

        /// <summary>
        /// 输出每根已收盘 MACD K 线的金叉/死叉/延续状态及主线与信号线数值，便于与图表指标核对。
        /// </summary>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="macdState">当前已收盘 MACD 状态（新金叉、新死叉、金叉延续、死叉延续或粘合）。</param>
        /// <param name="mainPrevious">前一根已收盘 MACD 主线数值。</param>
        /// <param name="signalPrevious">前一根已收盘 MACD 信号线数值。</param>
        /// <param name="mainCurrent">当前已收盘 MACD 主线数值。</param>
        /// <param name="signalCurrent">当前已收盘 MACD 信号线数值。</param>
        /// <param name="macdBarOpenTimeUtc">当前已收盘 MACD K 线开盘时间。</param>
        /// <param name="pendingDirection">此时状态机中的等待方向。</param>
        public void LogMacdBarStatus(
            string macdTimeFrameName,
            MacdRelationState macdState,
            double mainPrevious,
            double signalPrevious,
            double mainCurrent,
            double signalCurrent,
            DateTime macdBarOpenTimeUtc,
            PendingSignalDirection pendingDirection)
        {
            WriteFormatted(
                "MACD({0}) 状态：{1}，前柱(Main={2:F5}, Signal={3:F5}) -> 当前柱(Main={4:F5}, Signal={5:F5})，K线={6}，当前等待={7}。",
                macdTimeFrameName,
                StrategyLogFormatter.FormatMacdState(macdState),
                mainPrevious,
                signalPrevious,
                mainCurrent,
                signalCurrent,
                StrategyLogFormatter.FormatUtcTime(macdBarOpenTimeUtc),
                pendingDirection);
        }

        /// <summary>
        /// 输出已收盘 MACD 发生金叉/死叉但未满足状态机条件而跳过开仓的诊断日志。
        /// </summary>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="crossDirection">观测到的 MACD 交叉方向。</param>
        /// <param name="skipReason">未触发开仓的具体原因。</param>
        /// <param name="pendingDirection">交叉检查时状态机中的等待方向。</param>
        /// <param name="rsiValue">当前最新已收盘图表 K 线的 RSI 数值。</param>
        /// <param name="rsiZone">当前最新已收盘图表 K 线的 RSI 区域。</param>
        /// <param name="macdBarOpenTimeUtc">发生交叉的 MACD K 线开盘时间。</param>
        public void LogMacdCrossSkipped(
            string macdTimeFrameName,
            MacdCrossDirection crossDirection,
            MacdCrossSkipReason skipReason,
            PendingSignalDirection pendingDirection,
            double rsiValue,
            RsiZone rsiZone,
            DateTime macdBarOpenTimeUtc)
        {
            WriteFormatted(
                "检测到 MACD({0}) {1}，未触发开仓：原因={2}，当前等待={3}，RSI={4:F2}({5})，MACD K线={6}。",
                macdTimeFrameName,
                StrategyLogFormatter.FormatCrossDirection(crossDirection),
                StrategyLogFormatter.FormatCrossSkipReason(skipReason),
                pendingDirection,
                rsiValue,
                StrategyLogFormatter.FormatZoneName(rsiZone),
                StrategyLogFormatter.FormatUtcTime(macdBarOpenTimeUtc));
        }

        /// <summary>
        /// 输出信号触发但实际下单开关关闭的日志。
        /// </summary>
        /// <param name="tradeType">信号方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="signalBarOpenTimeUtc">触发信号的 MACD K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘 RSI 数值。</param>
        public void LogSignalBlockedTradingDisabled(
            TradeType tradeType,
            string macdTimeFrameName,
            DateTime signalBarOpenTimeUtc,
            double rsiValue)
        {
            WriteFormatted(
                "出现{0}信号，但实际下单已关闭。MACD周期={1}，K线={2}，RSI={3:F2}。",
                FormatDirectionText(tradeType),
                macdTimeFrameName,
                StrategyLogFormatter.FormatUtcTime(signalBarOpenTimeUtc),
                rsiValue);
        }

        /// <summary>
        /// 输出因执行保护锁定而跳过下单的日志。
        /// </summary>
        /// <param name="tradeType">信号方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="signalBarOpenTimeUtc">触发信号的 MACD K 线开盘 UTC 时间。</param>
        public void LogSignalBlockedExecutionLocked(
            TradeType tradeType,
            string macdTimeFrameName,
            DateTime signalBarOpenTimeUtc)
        {
            WriteFormatted(
                "出现{0}信号，但执行保护已锁定新开仓，跳过下单。MACD周期={1}，K线={2}。",
                FormatDirectionText(tradeType),
                macdTimeFrameName,
                StrategyLogFormatter.FormatUtcTime(signalBarOpenTimeUtc));
        }

        /// <summary>
        /// 输出因达到最大同时持仓上限而跳过下单的日志。
        /// </summary>
        /// <param name="tradeType">信号方向。</param>
        /// <param name="openCount">当前策略已持仓笔数。</param>
        /// <param name="maxPositions">允许的最大同时持仓笔数。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="signalBarOpenTimeUtc">触发信号的 MACD K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘 RSI 数值。</param>
        public void LogSignalBlockedMaxPositions(
            TradeType tradeType,
            int openCount,
            int maxPositions,
            string macdTimeFrameName,
            DateTime signalBarOpenTimeUtc,
            double rsiValue)
        {
            WriteFormatted(
                "出现{0}信号，但本策略已有 {1}/{2} 笔持仓，跳过下单。MACD周期={3}，K线={4}，RSI={5:F2}。",
                FormatDirectionText(tradeType),
                openCount,
                maxPositions,
                macdTimeFrameName,
                StrategyLogFormatter.FormatUtcTime(signalBarOpenTimeUtc),
                rsiValue);
        }

        /// <summary>
        /// 输出因手数标准化后超出范围而取消下单的日志。
        /// </summary>
        /// <param name="tradeType">信号方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="lotSize">配置的手数数值。</param>
        public void LogOrderCancelledInvalidVolume(
            TradeType tradeType,
            string macdTimeFrameName,
            double lotSize)
        {
            WriteFormatted(
                "MACD({0}) {1}{2}已取消：手数 {3:F2} 标准化后超出该品种允许范围。",
                macdTimeFrameName,
                FormatCrossText(tradeType),
                FormatDirectionText(tradeType),
                lotSize);
        }

        /// <summary>
        /// 输出因无法读取有效已收盘 ATR 而取消下单的日志。
        /// </summary>
        /// <param name="tradeType">信号方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="signalBarOpenTimeUtc">触发信号的 MACD K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘 RSI 数值。</param>
        public void LogOrderCancelledAtrUnavailable(
            TradeType tradeType,
            string macdTimeFrameName,
            DateTime signalBarOpenTimeUtc,
            double rsiValue)
        {
            WriteFormatted(
                "MACD({0}) {1}{2}已取消：无法读取有效已收盘 ATR 止盈止损。K线={3}，RSI={4:F2}。",
                macdTimeFrameName,
                FormatCrossText(tradeType),
                FormatDirectionText(tradeType),
                StrategyLogFormatter.FormatUtcTime(signalBarOpenTimeUtc),
                rsiValue);
        }

        /// <summary>
        /// 输出因风控要求必须带有效止损而取消下单的日志。
        /// </summary>
        /// <param name="tradeType">信号方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        public void LogOrderCancelledMissingStopLoss(
            TradeType tradeType,
            string macdTimeFrameName)
        {
            WriteFormatted(
                "MACD({0}) {1}{2}已取消：风控要求每笔订单必须带有效止损。",
                macdTimeFrameName,
                FormatCrossText(tradeType),
                FormatDirectionText(tradeType));
        }

        /// <summary>
        /// 输出市价单开仓成功日志。
        /// </summary>
        /// <param name="tradeType">开仓方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="position">成交后生成的持仓对象。</param>
        /// <param name="symbolDigits">交易品种小数位数。</param>
        /// <param name="signalBarOpenTimeUtc">触发信号的 MACD K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘 RSI 数值。</param>
        public void LogOrderSucceeded(
            TradeType tradeType,
            string macdTimeFrameName,
            Position position,
            int symbolDigits,
            DateTime signalBarOpenTimeUtc,
            double rsiValue)
        {
            WriteFormatted(
                "MACD({0}) {1}{2}成功：持仓ID={3}，成交价={4}，交易量={5:F0}，SL={6}，TP={7}，K线={8}，RSI={9:F2}。",
                macdTimeFrameName,
                FormatCrossText(tradeType),
                FormatDirectionText(tradeType),
                position.Id,
                StrategyLogFormatter.FormatPrice(position.EntryPrice, symbolDigits),
                position.VolumeInUnits,
                StrategyLogFormatter.FormatOptionalPrice(position.StopLoss, symbolDigits),
                StrategyLogFormatter.FormatOptionalPrice(position.TakeProfit, symbolDigits),
                StrategyLogFormatter.FormatUtcTime(signalBarOpenTimeUtc),
                rsiValue);
        }

        /// <summary>
        /// 输出市价单开仓失败日志。
        /// </summary>
        /// <param name="tradeType">开仓方向。</param>
        /// <param name="macdTimeFrameName">MACD 应用时间周期名称。</param>
        /// <param name="error">cTrader 返回的交易错误码。</param>
        /// <param name="consecutiveFailures">当前累计连续失败次数。</param>
        /// <param name="maxConsecutiveFailures">连续失败锁定阈值。</param>
        /// <param name="signalBarOpenTimeUtc">触发信号的 MACD K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘 RSI 数值。</param>
        public void LogOrderFailed(
            TradeType tradeType,
            string macdTimeFrameName,
            ErrorCode? error,
            int consecutiveFailures,
            int maxConsecutiveFailures,
            DateTime signalBarOpenTimeUtc,
            double rsiValue)
        {
            WriteFormatted(
                "MACD({0}) {1}{2}失败：Error={3}（连续失败 {4}/{5} 次），K线={6}，RSI={7:F2}。",
                macdTimeFrameName,
                FormatCrossText(tradeType),
                FormatDirectionText(tradeType),
                error.HasValue ? error.Value.ToString() : string.Empty,
                consecutiveFailures,
                maxConsecutiveFailures,
                StrategyLogFormatter.FormatUtcTime(signalBarOpenTimeUtc),
                rsiValue);
        }

        /// <summary>
        /// 输出连续下单失败达到阈值后触发执行锁定的日志。
        /// </summary>
        /// <param name="consecutiveFailures">触发锁定时的连续失败次数。</param>
        public void LogConsecutiveFailureLock(int consecutiveFailures)
        {
            WriteFormatted(
                "风控保护已触发：连续 {0} 次下单失败，已锁定新开仓，请人工排查后重启。",
                consecutiveFailures);
        }

        /// <summary>
        /// 输出平台回调错误日志。
        /// </summary>
        /// <param name="errorCode">cTrader 回调返回的错误码。</param>
        public void LogTradingError(ErrorCode errorCode)
        {
            WriteFormatted("cTrader 交易错误：Code={0}", errorCode);
        }

        /// <summary>
        /// 输出因严重平台错误触发执行锁定的日志。
        /// </summary>
        /// <param name="errorCode">导致锁定的严重错误码。</param>
        public void LogFatalErrorLock(ErrorCode errorCode)
        {
            WriteFormatted(
                "风控保护已触发：因严重交易错误 {0} 锁定新开仓，请人工检查账户与参数后重启。",
                errorCode);
        }

        /// <summary>
        /// 输出分档移动止损修改成功日志。
        /// </summary>
        /// <param name="positionId">持仓编号。</param>
        /// <param name="reachedTier">命中的移动止损档位（1/2/3）。</param>
        /// <param name="profitPerLot">当前每手浮盈金额（账户货币）。</param>
        /// <param name="targetLockPerLot">当前档位目标锁利金额（账户货币）。</param>
        /// <param name="targetStopLossPrice">修改后的目标止损价格。</param>
        /// <param name="symbolDigits">交易品种小数位数。</param>
        public void LogTrailingStopSucceeded(
            long positionId,
            int reachedTier,
            double profitPerLot,
            double targetLockPerLot,
            double targetStopLossPrice,
            int symbolDigits)
        {
            WriteFormatted(
                "移动止损成功：持仓ID={0}，第{1}档，每手盈利={2:F2}，目标锁利={3:F2}，新止损={4}。",
                positionId,
                reachedTier,
                profitPerLot,
                targetLockPerLot,
                StrategyLogFormatter.FormatPrice(targetStopLossPrice, symbolDigits));
        }

        /// <summary>
        /// 输出分档移动止损修改失败日志。
        /// </summary>
        /// <param name="positionId">持仓编号。</param>
        /// <param name="reachedTier">命中的移动止损档位（1/2/3）。</param>
        /// <param name="error">cTrader 返回的修改错误码。</param>
        /// <param name="targetStopLossPrice">尝试修改的目标止损价格。</param>
        /// <param name="symbolDigits">交易品种小数位数。</param>
        public void LogTrailingStopFailed(
            long positionId,
            int reachedTier,
            ErrorCode? error,
            double targetStopLossPrice,
            int symbolDigits)
        {
            WriteFormatted(
                "移动止损失败：持仓ID={0}，第{1}档，Error={2}，目标止损={3}。",
                positionId,
                reachedTier,
                error.HasValue ? error.Value.ToString() : string.Empty,
                StrategyLogFormatter.FormatPrice(targetStopLossPrice, symbolDigits));
        }

        /// <summary>
        /// 使用文化无关格式将模板与参数组装为文本并写入日志。
        /// </summary>
        /// <param name="format">复合格式模板字符串。</param>
        /// <param name="args">模板对应的格式化参数列表。</param>
        private void WriteFormatted(string format, params object[] args)
        {
            _writeLine(string.Format(CultureInfo.InvariantCulture, format, args));
        }

        /// <summary>
        /// 将交易方向转换为中文方向描述。
        /// </summary>
        /// <param name="tradeType">交易方向。</param>
        /// <returns>“做多”或“做空”。</returns>
        private static string FormatDirectionText(TradeType tradeType)
        {
            return tradeType == TradeType.Buy ? "做多" : "做空";
        }

        /// <summary>
        /// 将交易方向转换为对应的 MACD 交叉形态描述。
        /// </summary>
        /// <param name="tradeType">交易方向。</param>
        /// <returns>“金叉”或“死叉”。</returns>
        private static string FormatCrossText(TradeType tradeType)
        {
            return tradeType == TradeType.Buy ? "金叉" : "死叉";
        }
    }
}
