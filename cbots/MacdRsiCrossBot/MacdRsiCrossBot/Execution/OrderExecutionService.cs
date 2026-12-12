using System;
using cAlgo.API;
using cAlgo.Robots.MacdRsiCross.Logging;
using cAlgo.Robots.MacdRsiCross.MarketData;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots.MacdRsiCross.Execution
{
    /// <summary>
    /// 订单执行层，负责在风控门禁放行后发送市价单/市价范围单，并维护连续失败与严重错误的执行锁定。
    /// </summary>
    internal sealed class OrderExecutionService
    {
        private readonly Robot _robot;
        private readonly MacdRsiCrossSettings _settings;
        private readonly IndicatorMarketDataFeed _marketDataFeed;
        private readonly ExecutionGuard _executionGuard;
        private readonly OrderRiskGate _riskGate;
        private readonly StrategyLogger _logger;

        /// <summary>
        /// 初始化订单执行服务。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">当前生效的策略配置。</param>
        /// <param name="marketDataFeed">行情与指标数据层。</param>
        /// <param name="executionGuard">交易执行异常保护状态机。</param>
        /// <param name="riskGate">开仓前置风控门禁。</param>
        /// <param name="logger">策略日志输出器。</param>
        public OrderExecutionService(
            Robot robot,
            MacdRsiCrossSettings settings,
            IndicatorMarketDataFeed marketDataFeed,
            ExecutionGuard executionGuard,
            OrderRiskGate riskGate,
            StrategyLogger logger)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _marketDataFeed = marketDataFeed ?? throw new ArgumentNullException(nameof(marketDataFeed));
            _executionGuard = executionGuard ?? throw new ArgumentNullException(nameof(executionGuard));
            _riskGate = riskGate ?? throw new ArgumentNullException(nameof(riskGate));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 在完成全部前置风控校验后尝试提交市价开仓单，并根据结果更新连续失败计数与锁定状态。
        /// </summary>
        /// <param name="tradeType">开仓方向（Buy 或 Sell）。</param>
        /// <param name="signalBarOpenTimeUtc">触发 MACD 交叉的已收盘 K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘图表 K 线的 RSI 数值。</param>
        public void TryOpenPosition(TradeType tradeType, DateTime signalBarOpenTimeUtc, double rsiValue)
        {
            if (!_riskGate.TryPrepareOrder(tradeType, signalBarOpenTimeUtc, rsiValue, out var preparation))
                return;

            var basePrice = tradeType == TradeType.Buy ? _robot.Symbol.Ask : _robot.Symbol.Bid;
            var result = SubmitMarketOrder(tradeType, preparation, basePrice);

            if (result.IsSuccessful && result.Position != null)
            {
                _executionGuard.RecordSuccess();
                _logger.LogOrderSucceeded(
                    tradeType,
                    _marketDataFeed.MacdTimeFrameName,
                    result.Position,
                    _robot.Symbol.Digits,
                    signalBarOpenTimeUtc,
                    rsiValue);
                return;
            }

            var lockTriggered = _executionGuard.RecordFailure();
            _logger.LogOrderFailed(
                tradeType,
                _marketDataFeed.MacdTimeFrameName,
                result.Error,
                _executionGuard.ConsecutiveFailures,
                _executionGuard.MaxConsecutiveFailures,
                signalBarOpenTimeUtc,
                rsiValue);

            if (lockTriggered)
                _logger.LogConsecutiveFailureLock(_executionGuard.ConsecutiveFailures);
        }

        /// <summary>
        /// 处理 cTrader 回调的交易错误，并在命中严重资金或技术异常时锁定新开仓。
        /// </summary>
        /// <param name="error">cTrader 返回的交易错误对象。</param>
        public void HandleTradingError(Error error)
        {
            _logger.LogTradingError(error.Code);
            if (IsFatalErrorCode(error.Code))
            {
                _executionGuard.Lock();
                _logger.LogFatalErrorLock(error.Code);
            }
        }

        /// <summary>
        /// 按滑点参数配置选择市价范围单或普通市价单并发送至交易平台。
        /// </summary>
        /// <param name="tradeType">开仓方向。</param>
        /// <param name="preparation">通过风控校验的合规下单参数包。</param>
        /// <param name="basePrice">市价范围单参考基准价格。</param>
        /// <returns>cTrader 返回的交易执行结果。</returns>
        private TradeResult SubmitMarketOrder(
            TradeType tradeType,
            OrderPreparationResult preparation,
            double basePrice)
        {
            if (_settings.MaxSlippagePips > 0.0)
            {
                return _robot.ExecuteMarketRangeOrder(
                    tradeType,
                    _robot.SymbolName,
                    preparation.VolumeInUnits,
                    _settings.MaxSlippagePips,
                    basePrice,
                    _settings.Label,
                    preparation.StopLossPips,
                    preparation.TakeProfitPips);
            }

            return _robot.ExecuteMarketOrder(
                tradeType,
                _robot.SymbolName,
                preparation.VolumeInUnits,
                _settings.Label,
                preparation.StopLossPips,
                preparation.TakeProfitPips);
        }

        /// <summary>
        /// 判断交易错误码是否属于必须立即锁定新开仓的严重错误。
        /// </summary>
        /// <param name="errorCode">待判断的 cTrader 错误码。</param>
        /// <returns>属于资金不足、非法交易量或技术错误时返回 true。</returns>
        private static bool IsFatalErrorCode(ErrorCode errorCode)
        {
            return errorCode == ErrorCode.NoMoney ||
                   errorCode == ErrorCode.BadVolume ||
                   errorCode == ErrorCode.TechnicalError;
        }
    }
}
