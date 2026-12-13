using cAlgo.API;
using cAlgo.Robots.MacdRsiCross.Application;
using cAlgo.Robots.MacdRsiCross.Execution;
using cAlgo.Robots.MacdRsiCross.Logging;
using cAlgo.Robots.MacdRsiCross.MarketData;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// RSI 超卖/超买 + 自定义周期 MACD 金叉/死叉交易 cBot（移植自 MQL5 MacdRsiDivergenceAlgo.mq5）。
    /// 本文件仅作为 cTrader Robot 宿主入口，负责生命周期回调与各分层模块的组装。
    /// </summary>
    [Robot(TimeZone = TimeZones.ChinaStandardTime, AccessRights = AccessRights.FullAccess)]
    public sealed partial class MacdRsiCrossBot : Robot
    {
        private StrategyLogger? _logger;
        private TradingSessionCoordinator? _coordinator;

        /// <summary>
        /// 校验全部参数、组装行情/策略/风控/执行各分层服务，并输出启动配置摘要。
        /// 任一参数非法或跨周期序列不可用时立即停止实例，避免带病运行。
        /// </summary>
        protected override void OnStart()
        {
            _logger = new StrategyLogger(WriteLog);

            var settings = BuildSettings();
            if (!settings.Validate(out var validationError))
            {
                _logger.LogInitializationAborted(validationError);
                Stop();
                return;
            }

            if (!IndicatorMarketDataFeed.TryCreate(
                    this,
                    settings,
                    UseCustomMacdTimeFrame,
                    MacdTimeFrame,
                    RsiAppliedPrice,
                    MacdAppliedPrice,
                    out var marketDataFeed,
                    out var initError))
            {
                _logger.LogInitializationAborted(initError);
                Stop();
                return;
            }

            var engine = new MacdRsiCrossEngine(settings.OversoldLevel, settings.OverboughtLevel);
            var executionGuard = new ExecutionGuard();
            var riskGate = new OrderRiskGate(this, settings, marketDataFeed!, executionGuard, _logger);
            var orderExecutor = new OrderExecutionService(this, settings, marketDataFeed!, executionGuard, riskGate, _logger);
            var trailingStopService = new TrailingStopService(this, settings, _logger);

            _coordinator = new TradingSessionCoordinator(
                this,
                settings,
                marketDataFeed!,
                engine,
                executionGuard,
                orderExecutor,
                trailingStopService,
                _logger);

            _coordinator.LogStarted();
        }

        /// <summary>
        /// 在图表周期 K 线收盘时推进已收盘信号状态机。
        /// </summary>
        protected override void OnBarClosed()
        {
            _coordinator?.ProcessClosedBars();
        }

        /// <summary>
        /// 在每个报价 tick 检查跨周期 MACD 已收盘信号并维护分档移动止损。
        /// </summary>
        protected override void OnTick()
        {
            _coordinator?.ProcessTick();
        }

        /// <summary>
        /// 记录交易平台回调错误并在严重资金或账户异常时锁定新开仓。
        /// </summary>
        /// <param name="error">cTrader 返回的交易错误对象。</param>
        protected override void OnError(Error error)
        {
            if (_coordinator == null)
            {
                (_logger ?? new StrategyLogger(WriteLog)).LogTradingError(error.Code);
                return;
            }

            _coordinator.HandleTradingError(error);
        }

        /// <summary>
        /// 在实例停止时输出收尾运行摘要，便于容器日志排查。
        /// </summary>
        protected override void OnStop()
        {
            if (_coordinator == null)
            {
                (_logger ?? new StrategyLogger(WriteLog)).LogStoppedBeforeInitialization();
                return;
            }

            _coordinator.LogStopped();
        }

        /// <summary>
        /// 将已完成格式化的日志文本安全输出至 cTrader 平台日志。
        /// </summary>
        /// <param name="message">待输出的完整日志内容。</param>
        private void WriteLog(string message)
        {
            Print("{0}", message);
        }
    }
}
