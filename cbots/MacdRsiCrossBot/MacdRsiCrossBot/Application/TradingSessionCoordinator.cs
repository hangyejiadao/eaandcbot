using System;
using cAlgo.API;
using cAlgo.Robots.MacdRsiCross.Execution;
using cAlgo.Robots.MacdRsiCross.Logging;
using cAlgo.Robots.MacdRsiCross.MarketData;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots.MacdRsiCross.Application
{
    /// <summary>
    /// 策略应用编排层，串联行情数据层、核心信号状态机、下单执行层、移动止损管理层与日志输出。
    /// </summary>
    internal sealed class TradingSessionCoordinator
    {
        private readonly Robot _robot;
        private readonly MacdRsiCrossSettings _settings;
        private readonly IndicatorMarketDataFeed _marketDataFeed;
        private readonly MacdRsiCrossEngine _engine;
        private readonly ExecutionGuard _executionGuard;
        private readonly OrderExecutionService _orderExecutionService;
        private readonly TrailingStopService _trailingStopService;
        private readonly StrategyLogger _logger;

        /// <summary>
        /// 初始化交易会话编排器。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">当前生效的策略配置。</param>
        /// <param name="marketDataFeed">行情与指标数据层。</param>
        /// <param name="engine">RSI+MACD 信号状态机。</param>
        /// <param name="executionGuard">执行异常保护状态机。</param>
        /// <param name="orderExecutionService">订单执行服务。</param>
        /// <param name="trailingStopService">分档移动止损管理服务。</param>
        /// <param name="logger">策略日志输出器。</param>
        public TradingSessionCoordinator(
            Robot robot,
            MacdRsiCrossSettings settings,
            IndicatorMarketDataFeed marketDataFeed,
            MacdRsiCrossEngine engine,
            ExecutionGuard executionGuard,
            OrderExecutionService orderExecutionService,
            TrailingStopService trailingStopService,
            StrategyLogger logger)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _marketDataFeed = marketDataFeed ?? throw new ArgumentNullException(nameof(marketDataFeed));
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _executionGuard = executionGuard ?? throw new ArgumentNullException(nameof(executionGuard));
            _orderExecutionService = orderExecutionService ?? throw new ArgumentNullException(nameof(orderExecutionService));
            _trailingStopService = trailingStopService ?? throw new ArgumentNullException(nameof(trailingStopService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 输出启动完成后的运行配置摘要日志。
        /// </summary>
        public void LogStarted()
        {
            _logger.LogStartupSummary(
                _settings,
                _robot.SymbolName,
                _marketDataFeed.ChartTimeFrameName,
                _marketDataFeed.RsiAppliedPrice,
                _marketDataFeed.MacdTimeFrameName,
                _marketDataFeed.MacdAppliedPrice);
        }

        /// <summary>
        /// 在图表周期收盘时读取最新已收盘快照并推进信号状态机与开仓流程。
        /// </summary>
        public void ProcessClosedBars()
        {
            var rsiSnapshot = _marketDataFeed.ReadClosedRsiSnapshot();
            var macdSnapshot = _marketDataFeed.ReadClosedMacdSnapshot();
            var outcome = _engine.Evaluate(rsiSnapshot, macdSnapshot);

            LogEvaluationOutcome(outcome);
            DispatchEntrySignal(outcome);
        }

        /// <summary>
        /// 在报价 tick 到来时推进跨周期已收盘信号检查，并在启用时维护分档移动止损。
        /// </summary>
        public void ProcessTick()
        {
            ProcessClosedBars();

            if (_settings.UseTrailingStop)
                _trailingStopService.ManageTrailingStops();
        }

        /// <summary>
        /// 转发平台交易错误至订单执行层以执行日志记录和严重错误保护锁定。
        /// </summary>
        /// <param name="error">cTrader 回调返回的交易错误对象。</param>
        public void HandleTradingError(Error error)
        {
            _orderExecutionService.HandleTradingError(error);
        }

        /// <summary>
        /// 输出策略停止时的持仓与状态机收尾摘要日志。
        /// </summary>
        public void LogStopped()
        {
            var openCount = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName).Length;
            _logger.LogStopSummary(
                _settings.Label,
                _robot.SymbolName,
                openCount,
                _engine.PendingSignal,
                _executionGuard.IsLocked);
        }

        /// <summary>
        /// 记录状态机输出的 RSI 区域切换与等待交叉状态日志。
        /// </summary>
        /// <param name="outcome">本次已收盘评估结果。</param>
        private void LogEvaluationOutcome(EvaluationOutcome outcome)
        {
            if (outcome.RsiZoneChanged)
            {
                _logger.LogRsiZoneChanged(
                    outcome.PreviousRsiZone,
                    outcome.CurrentRsiZone,
                    outcome.RsiValue,
                    outcome.RsiBarOpenTimeUtc);
            }

            if (outcome.NewlyArmedDirection != PendingSignalDirection.None)
            {
                _logger.LogPendingSignalArmed(
                    outcome.NewlyArmedDirection,
                    _marketDataFeed.MacdTimeFrameName,
                    outcome.RsiBarOpenTimeUtc,
                    outcome.RsiValue);
            }
        }

        /// <summary>
        /// 若状态机产生开仓信号，则将其分派至订单执行层处理。
        /// </summary>
        /// <param name="outcome">本次已收盘评估结果。</param>
        private void DispatchEntrySignal(EvaluationOutcome outcome)
        {
            if (outcome.Signal == EntrySignalType.Buy)
            {
                _orderExecutionService.TryOpenPosition(TradeType.Buy, outcome.SignalBarOpenTimeUtc, outcome.RsiValue);
            }
            else if (outcome.Signal == EntrySignalType.Sell)
            {
                _orderExecutionService.TryOpenPosition(TradeType.Sell, outcome.SignalBarOpenTimeUtc, outcome.RsiValue);
            }
        }
    }
}
