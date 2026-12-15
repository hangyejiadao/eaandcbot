using System;
using cAlgo.API;
using cAlgo.Robots.GoldAsiaMomentum.Logging;
using cAlgo.Robots.GoldAsiaMomentum.Risk;
using GoldAsiaMomentumBot.Core;

namespace cAlgo.Robots.GoldAsiaMomentum.Execution
{
    /// <summary>
    /// 亚盘动量订单执行层：负责市价开仓、绝对止损止盈修正、尾盘或时间止损平仓与故障断路保护。
    /// 全部持仓严格按 Label 与 SymbolName 隔离筛选。
    /// </summary>
    internal sealed class OrderExecutionService
    {
        private readonly Robot _robot;
        private readonly GoldAsiaMomentumSettings _settings;
        private readonly GoldAsiaMomentumEngine _engine;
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
            GoldAsiaMomentumSettings settings,
            GoldAsiaMomentumEngine engine,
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
        /// 判断当前是否存在本策略标签与品种的未平仓持仓。
        /// </summary>
        /// <returns>存在持仓返回 true。</returns>
        public bool HasOpenStrategyPosition()
        {
            return _robot.Positions.FindAll(_settings.Label, _robot.SymbolName).Length > 0;
        }

        /// <summary>
        /// 在启动或重启时检测今日是否已有未平仓持仓或今日历史成交（防止同日重复入场）。
        /// </summary>
        /// <param name="todayUtcDate">当前 UTC 日期。</param>
        /// <param name="hasOpenPosition">是否存在未平仓持仓。</param>
        /// <param name="openEntryTimeUtc">若存在未平仓持仓，输出其开仓 UTC 时间。</param>
        /// <returns>今日已有持仓或已成交记录时返回 true。</returns>
        public bool TryGetOpenOrTodayTradedState(DateTime todayUtcDate, out bool hasOpenPosition, out DateTime openEntryTimeUtc)
        {
            var ownPositions = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName);
            if (ownPositions.Length > 0)
            {
                var dt = ownPositions[0].EntryTime;
                openEntryTimeUtc = dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
                hasOpenPosition = true;
                return true;
            }

            hasOpenPosition = false;
            openEntryTimeUtc = DateTime.MinValue;

            foreach (var hist in _robot.History)
            {
                if (!string.Equals(hist.Label, _settings.Label, StringComparison.Ordinal) ||
                    !string.Equals(hist.SymbolName, _robot.SymbolName, StringComparison.Ordinal))
                {
                    continue;
                }

                var entryUtc = hist.EntryTime.Kind == DateTimeKind.Utc
                    ? hist.EntryTime
                    : DateTime.SpecifyKind(hist.EntryTime, DateTimeKind.Utc);
                if (entryUtc.Date == todayUtcDate)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 执行状态机决策：市价单顺势开仓或尾盘/时间止损平仓。
        /// </summary>
        /// <param name="decision">核心状态机生成的决策结果。</param>
        public void ExecuteDecision(MomentumDecision decision)
        {
            if (decision.Action == MomentumActionType.None)
                return;

            if (decision.Action == MomentumActionType.CloseSessionOrTimeExit)
            {
                CloseAllStrategyPositions(decision.Reason);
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
                    _logger.LogCircuitBreakerTriggered("连续下单失败达到上限，已激活执行安全锁。");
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
        /// 处理 cTrader 平台异步交易错误，并在严重错误码下触发执行保护锁。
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
                _logger.LogCircuitBreakerTriggered("严重交易错误码触发保护锁定: " + error.Code);
            }
        }

        /// <summary>
        /// 平掉全部属于本策略且匹配当前品种的持仓，并对平仓失败次数进行断路保护。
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
                        _logger.LogCircuitBreakerTriggered("平仓连续失败达到上限，已激活执行安全锁。");
                    }
                }
            }
        }
    }
}
