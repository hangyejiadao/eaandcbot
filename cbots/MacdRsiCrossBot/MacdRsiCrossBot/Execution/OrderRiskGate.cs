using System;
using cAlgo.API;
using cAlgo.Robots.MacdRsiCross.Logging;
using cAlgo.Robots.MacdRsiCross.MarketData;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots.MacdRsiCross.Execution
{
    /// <summary>
    /// 通过开仓风控门禁后生成的合规下单参数包。
    /// </summary>
    internal readonly struct OrderPreparationResult
    {
        /// <summary>
        /// 初始化合规下单参数包。
        /// </summary>
        /// <param name="volumeInUnits">标准化后的合法交易量（单位：Units）。</param>
        /// <param name="stopLossPips">可选的相对止损距离（单位：pip）。</param>
        /// <param name="takeProfitPips">可选的相对止盈距离（单位：pip）。</param>
        public OrderPreparationResult(double volumeInUnits, double? stopLossPips, double? takeProfitPips)
        {
            VolumeInUnits = volumeInUnits;
            StopLossPips = stopLossPips;
            TakeProfitPips = takeProfitPips;
        }

        /// <summary>
        /// 标准化后的合法交易量（单位：Units）。
        /// </summary>
        public double VolumeInUnits { get; }

        /// <summary>
        /// 可选的相对止损距离（单位：pip）。
        /// </summary>
        public double? StopLossPips { get; }

        /// <summary>
        /// 可选的相对止盈距离（单位：pip）。
        /// </summary>
        public double? TakeProfitPips { get; }
    }

    /// <summary>
    /// 开仓前置风控门禁层，按固定顺序执行下单开关、执行锁、持仓上限、点差过滤、手数规范化与 ATR 保护校验。
    /// </summary>
    internal sealed class OrderRiskGate
    {
        private readonly Robot _robot;
        private readonly MacdRsiCrossSettings _settings;
        private readonly IndicatorMarketDataFeed _marketDataFeed;
        private readonly ExecutionGuard _executionGuard;
        private readonly StrategyLogger _logger;

        /// <summary>
        /// 初始化开仓前置风控门禁。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">当前生效的策略配置。</param>
        /// <param name="marketDataFeed">行情与 ATR 指标数据层。</param>
        /// <param name="executionGuard">交易执行异常保护状态机。</param>
        /// <param name="logger">策略日志输出器。</param>
        public OrderRiskGate(
            Robot robot,
            MacdRsiCrossSettings settings,
            IndicatorMarketDataFeed marketDataFeed,
            ExecutionGuard executionGuard,
            StrategyLogger logger)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _marketDataFeed = marketDataFeed ?? throw new ArgumentNullException(nameof(marketDataFeed));
            _executionGuard = executionGuard ?? throw new ArgumentNullException(nameof(executionGuard));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 依次校验全部开仓前置风控条件，并在通过时输出合规交易量与 ATR 止盈止损距离。
        /// </summary>
        /// <param name="tradeType">拟开仓方向。</param>
        /// <param name="signalBarOpenTimeUtc">触发 MACD 交叉的已收盘 K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘图表 K 线的 RSI 数值。</param>
        /// <param name="preparation">风控通过时输出合规下单参数包。</param>
        /// <returns>全部风控条件满足时返回 true，任一条件拦截时记录日志并返回 false。</returns>
        public bool TryPrepareOrder(
            TradeType tradeType,
            DateTime signalBarOpenTimeUtc,
            double rsiValue,
            out OrderPreparationResult preparation)
        {
            preparation = default;

            if (!_settings.EnableTrading)
            {
                _logger.LogSignalBlockedTradingDisabled(
                    tradeType,
                    _marketDataFeed.MacdTimeFrameName,
                    signalBarOpenTimeUtc,
                    rsiValue);
                return false;
            }

            if (_executionGuard.IsLocked)
            {
                _logger.LogSignalBlockedExecutionLocked(
                    tradeType,
                    _marketDataFeed.MacdTimeFrameName,
                    signalBarOpenTimeUtc);
                return false;
            }

            var ownPositions = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName);
            if (ownPositions.Length >= _settings.MaxPositions)
            {
                _logger.LogSignalBlockedMaxPositions(
                    tradeType,
                    ownPositions.Length,
                    _settings.MaxPositions,
                    _marketDataFeed.MacdTimeFrameName,
                    signalBarOpenTimeUtc,
                    rsiValue);
                return false;
            }

            if (!IsSpreadAllowed(out var currentSpreadPips))
            {
                _logger.LogSignalBlockedSpread(tradeType, currentSpreadPips, _settings.MaxSpreadPips);
                return false;
            }

            if (!TryNormalizeOrderVolume(out var volumeInUnits))
            {
                _logger.LogOrderCancelledInvalidVolume(
                    tradeType,
                    _marketDataFeed.MacdTimeFrameName,
                    _settings.LotSize);
                return false;
            }

            if (!_marketDataFeed.TryCalculateAtrProtection(out var protection))
            {
                _logger.LogOrderCancelledAtrUnavailable(
                    tradeType,
                    _marketDataFeed.MacdTimeFrameName,
                    signalBarOpenTimeUtc,
                    rsiValue);
                return false;
            }

            if (_settings.UseAtrStopLoss && !protection.StopLossPips.HasValue)
            {
                _logger.LogOrderCancelledMissingStopLoss(tradeType, _marketDataFeed.MacdTimeFrameName);
                return false;
            }

            preparation = new OrderPreparationResult(
                volumeInUnits,
                protection.StopLossPips,
                protection.TakeProfitPips);
            return true;
        }

        /// <summary>
        /// 检查当前品种点差是否满足最大点差风控上限。
        /// </summary>
        /// <param name="currentSpreadPips">输出当前实时点差（单位：pip）。</param>
        /// <returns>未启用点差过滤或当前点差不超过上限时返回 true。</returns>
        private bool IsSpreadAllowed(out double currentSpreadPips)
        {
            currentSpreadPips = _robot.Symbol.PipSize > 0.0
                ? (_robot.Symbol.Ask - _robot.Symbol.Bid) / _robot.Symbol.PipSize
                : double.PositiveInfinity;

            if (_settings.MaxSpreadPips <= 0.0)
                return true;

            return currentSpreadPips <= _settings.MaxSpreadPips;
        }

        /// <summary>
        /// 按品种步进与最小/最大限制将配置手数转换为合规的交易量（单位：Units）。
        /// </summary>
        /// <param name="volumeInUnits">输出标准化后的合法交易量（Units）。</param>
        /// <returns>标准化后处于品种允许区间内时返回 true，否则返回 false。</returns>
        private bool TryNormalizeOrderVolume(out double volumeInUnits)
        {
            var requestedUnits = _robot.Symbol.QuantityToVolumeInUnits(_settings.LotSize);
            volumeInUnits = _robot.Symbol.NormalizeVolumeInUnits(requestedUnits, RoundingMode.Down);
            return volumeInUnits >= _robot.Symbol.VolumeInUnitsMin &&
                   volumeInUnits <= _robot.Symbol.VolumeInUnitsMax &&
                   volumeInUnits > 0.0;
        }
    }
}
