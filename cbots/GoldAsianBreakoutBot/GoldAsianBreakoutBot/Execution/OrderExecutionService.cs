using System;
using cAlgo.API;
using cAlgo.Robots.GoldAsianBreakout.Logging;
using cAlgo.Robots.GoldAsianBreakout.Risk;
using GoldAsianBreakoutBot.Core;

namespace cAlgo.Robots.GoldAsianBreakout.Execution
{
    /// <summary>
    /// 订单执行层，负责市价单提交、成交结果校验、保护价格修正、日内强平及连续错误保护锁定。
    /// 只操作 Label 与 SymbolName 同时匹配的本策略仓位。
    /// </summary>
    internal sealed class OrderExecutionService
    {
        private readonly Robot _robot;
        private readonly GoldAsianBreakoutSettings _settings;
        private readonly GoldAsianBreakoutEngine _engine;
        private readonly OrderRiskGate _riskGate;
        private readonly StrategyLogger _logger;

        private int _consecutiveErrors;
        private bool _executionLocked;

        /// <summary>
        /// 初始化订单执行服务。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">策略配置。</param>
        /// <param name="engine">核心状态机实例。</param>
        /// <param name="riskGate">前置风控门禁。</param>
        /// <param name="logger">日志输出器。</param>
        public OrderExecutionService(
            Robot robot,
            GoldAsianBreakoutSettings settings,
            GoldAsianBreakoutEngine engine,
            OrderRiskGate riskGate,
            StrategyLogger logger)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _riskGate = riskGate ?? throw new ArgumentNullException(nameof(riskGate));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>当前是否处于异常保护锁定状态。</summary>
        public bool IsExecutionLocked => _executionLocked;

        /// <summary>
        /// 检查当前账户是否存在属于本策略标签与品种的未平仓持仓。
        /// </summary>
        /// <returns>至少存在 1 笔本策略持仓时返回 true。</returns>
        public bool HasOpenStrategyPosition()
        {
            return _robot.Positions.FindAll(_settings.Label, _robot.SymbolName).Length > 0;
        }

        /// <summary>
        /// 根据状态机决策执行开仓或日内强平，并严格检查每次 TradeResult。
        /// </summary>
        /// <param name="decision">状态机在已收盘 K 线上输出的决策。</param>
        public void ExecuteDecision(EngineDecision decision)
        {
            if (decision.Action == EngineActionType.None)
                return;

            if (decision.Action == EngineActionType.CloseEndOfDay)
            {
                CloseAllStrategyPositions("EOD 16:00 UTC scheduled close");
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
                    _logger.LogCircuitBreakerTriggered("连续下单错误次数达到上限，已锁定新开仓。");
                }
                return;
            }

            _consecutiveErrors = 0;
            _engine.RecordTradeOpened();

            // 按实际成交价重算并验证绝对 SL/TP，确保无滑点导致的缺失保护
            var pos = result.Position;
            var digits = _robot.Symbol.Digits;
            var actualSl = pos.TradeType == TradeType.Buy
                ? Math.Round(pos.EntryPrice - decision.StopLossDistancePrice, digits)
                : Math.Round(pos.EntryPrice + decision.StopLossDistancePrice, digits);
            var actualTp = pos.TradeType == TradeType.Buy
                ? Math.Round(pos.EntryPrice + decision.TakeProfitDistancePrice, digits)
                : Math.Round(pos.EntryPrice - decision.TakeProfitDistancePrice, digits);

            var modResult = _robot.ModifyPosition(pos, actualSl, actualTp, ProtectionType.Absolute);
            if (!modResult.IsSuccessful)
            {
                // 若提交时也未成功附带止损，必须立即保护性平仓
                if (!pos.StopLoss.HasValue)
                {
                    var closeRes = _robot.ClosePosition(pos);
                    _logger.LogPositionClosed(pos.Id, "缺失保护止损强制平仓", closeRes.IsSuccessful, closeRes.Error);
                    return;
                }
            }

            _logger.LogOrderSucceeded(pos, digits, decision);
        }

        /// <summary>
        /// 处理 cTrader 交易回调错误并在致命错误时立即锁定新开仓。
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
                _logger.LogCircuitBreakerTriggered("命中严重交易错误码，已锁定新开仓: " + error.Code);
            }
        }

        /// <summary>
        /// 平掉当前品种上属于本策略标签的全部持仓，并检查平仓返回值。
        /// </summary>
        /// <param name="reason">平仓业务原因。</param>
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
