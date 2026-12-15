using System;
using cAlgo.API;
using cAlgo.Robots.GoldTrendRsiScalper.Logging;
using cAlgo.Robots.GoldTrendRsiScalper.Risk;
using GoldTrendRsiScalperBot.Core;

namespace cAlgo.Robots.GoldTrendRsiScalper.Execution
{
    /// <summary>
    /// 剥头皮订单执行层，负责市价单提交、绝对保护价格修正、时间止损平仓与异常锁定。
    /// 严格按照 Label 与 SymbolName 隔离管理持仓。
    /// </summary>
    internal sealed class OrderExecutionService
    {
        private readonly Robot _robot;
        private readonly GoldTrendRsiScalperSettings _settings;
        private readonly GoldTrendRsiScalperEngine _engine;
        private readonly OrderRiskGate _riskGate;
        private readonly StrategyLogger _logger;

        private int _consecutiveErrors;
        private bool _executionLocked;

        /// <summary>
        /// 初始化订单执行服务。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">策略配置。</param>
        /// <param name="engine">核心状态机。</param>
        /// <param name="riskGate">前置风控门禁。</param>
        /// <param name="logger">日志输出器。</param>
        public OrderExecutionService(
            Robot robot,
            GoldTrendRsiScalperSettings settings,
            GoldTrendRsiScalperEngine engine,
            OrderRiskGate riskGate,
            StrategyLogger logger)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _riskGate = riskGate ?? throw new ArgumentNullException(nameof(riskGate));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 判断账户上是否存在本策略标签与品种的未平仓持仓。
        /// </summary>
        /// <returns>存在持仓时返回 true。</returns>
        public bool HasOpenStrategyPosition()
        {
            return _robot.Positions.FindAll(_settings.Label, _robot.SymbolName).Length > 0;
        }

        /// <summary>
        /// 获取本策略最早一笔未平仓持仓的开仓 UTC 时间（用于重启时间止损同步）。
        /// </summary>
        /// <param name="entryTimeUtc">输出开仓 UTC 时间。</param>
        /// <returns>存在本策略持仓时返回 true。</returns>
        public bool TryGetOpenPositionEntryTimeUtc(out DateTime entryTimeUtc)
        {
            var ownPositions = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName);
            if (ownPositions.Length == 0)
            {
                entryTimeUtc = DateTime.MinValue;
                return false;
            }

            var dt = ownPositions[0].EntryTime;
            entryTimeUtc = dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
            return true;
        }

        /// <summary>
        /// 执行状态机在已收盘柱上生成的决策（开仓或时间止损平仓）。
        /// </summary>
        /// <param name="decision">状态机决策结果。</param>
        public void ExecuteDecision(ScalpDecision decision)
        {
            if (decision.Action == ScalpActionType.None)
                return;

            if (decision.Action == ScalpActionType.CloseTimeExit)
            {
                CloseAllStrategyPositions("MaxHoldBars time stop reached");
                return;
            }

            _logger.LogSignalTriggered(decision);

            if (!_riskGate.TryPrepareOrder(decision, _executionLocked, out var plan, out var rejectReason))
            {
                _logger.LogOrderRejectedByGate(decision.Action, rejectReason);
                return;
            }

            var result = _robot.ExecuteMarketOrder(
                plan.TradeType,
                _robot.SymbolName,
                plan.VolumeInUnits,
                _settings.Label,
                plan.StopLossPips,
                plan.TakeProfitPips);

            if (!result.IsSuccessful || result.Position == null)
            {
                _consecutiveErrors++;
                _logger.LogOrderFailed(plan.TradeType, result.Error, _consecutiveErrors, _settings.MaxConsecutiveTradeErrors);
                if (_consecutiveErrors >= _settings.MaxConsecutiveTradeErrors)
                {
                    _executionLocked = true;
                    _logger.LogCircuitBreakerTriggered("连续下单失败达到阈值，已激活执行保护锁。");
                }
                return;
            }

            _consecutiveErrors = 0;
            _engine.RecordTradeOpened();

            var pos = result.Position;
            var digits = _robot.Symbol.Digits;
            var actualSl = pos.TradeType == TradeType.Buy
                ? Math.Round(pos.EntryPrice - decision.StopLossDistancePrice, digits)
                : Math.Round(pos.EntryPrice + decision.StopLossDistancePrice, digits);
            var actualTp = pos.TradeType == TradeType.Buy
                ? Math.Round(pos.EntryPrice + decision.TakeProfitDistancePrice, digits)
                : Math.Round(pos.EntryPrice - decision.TakeProfitDistancePrice, digits);

            var modResult = _robot.ModifyPosition(pos, actualSl, actualTp, ProtectionType.Absolute);
            if (!modResult.IsSuccessful && !pos.StopLoss.HasValue)
            {
                var closeRes = _robot.ClosePosition(pos);
                _logger.LogPositionClosed(pos.Id, "缺失保护止损强制平仓", closeRes.IsSuccessful, closeRes.Error);
                return;
            }

            _logger.LogOrderSucceeded(pos, digits, decision);
        }

        /// <summary>
        /// 处理平台返回的交易错误，在致命异常下激活执行锁定。
        /// </summary>
        /// <param name="error">cTrader 错误对象。</param>
        public void HandleTradingError(Error error)
        {
            _logger.LogTradingError(error.Code);
            if (error.Code == ErrorCode.NoMoney ||
                error.Code == ErrorCode.MarketClosed ||
                error.Code == ErrorCode.TechnicalError ||
                error.Code == ErrorCode.Disconnected)
            {
                _executionLocked = true;
                _logger.LogCircuitBreakerTriggered("严重交易错误码触发锁定: " + error.Code);
            }
        }

        /// <summary>
        /// 平掉本策略在当前品种上的全部持仓并检验平仓返回值。
        /// </summary>
        /// <param name="reason">平仓原因。</param>
        private void CloseAllStrategyPositions(string reason)
        {
            var ownPositions = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName);
            for (var i = 0; i < ownPositions.Length; i++)
            {
                var pos = ownPositions[i];
                var res = _robot.ClosePosition(pos);
                _logger.LogPositionClosed(pos.Id, reason, res.IsSuccessful, res.Error);
                if (!res.IsSuccessful)
                {
                    _consecutiveErrors++;
                    if (_consecutiveErrors >= _settings.MaxConsecutiveTradeErrors)
                    {
                        _executionLocked = true;
                        _logger.LogCircuitBreakerTriggered("平仓连续失败达到上限，已激活保护锁。");
                    }
                }
            }
        }
    }
}
