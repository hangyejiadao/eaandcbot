using System;
using cAlgo.API;
using cAlgo.Robots.MacdRsiCross.Logging;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots.MacdRsiCross.Execution
{
    /// <summary>
    /// 持仓管理层，负责按本策略标签与品种隔离扫描持仓，并执行三档每手金额单向移动止损。
    /// </summary>
    internal sealed class TrailingStopService
    {
        private readonly Robot _robot;
        private readonly MacdRsiCrossSettings _settings;
        private readonly StrategyLogger _logger;

        /// <summary>
        /// 初始化分档移动止损管理服务。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">当前生效的策略配置。</param>
        /// <param name="logger">策略日志输出器。</param>
        public TrailingStopService(
            Robot robot,
            MacdRsiCrossSettings settings,
            StrategyLogger logger)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 遍历本策略在当前品种上的全部持仓，按三档每手账户货币毛利单向推进止损。
        /// </summary>
        public void ManageTrailingStops()
        {
            var bid = _robot.Symbol.Bid;
            var ask = _robot.Symbol.Ask;
            var tickSize = _robot.Symbol.TickSize;
            // cTrader 中 Symbol.TickValue 为 1 Unit 对应的 tick 价值，乘以 Symbol.LotSize 换算为 1 手价值以对齐 MQL5 口径
            var tickValuePerOneLot = _robot.Symbol.TickValue * _robot.Symbol.LotSize;
            if (bid <= 0.0 || ask <= 0.0 || tickSize <= 0.0 || tickValuePerOneLot <= 0.0)
                return;

            var ownPositions = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName);
            for (var i = 0; i < ownPositions.Length; i++)
            {
                var position = ownPositions[i];
                var decision = ProtectionAndTrailingCalculator.EvaluateTieredTrailingStop(
                    position.TradeType == TradeType.Buy,
                    position.EntryPrice,
                    position.StopLoss,
                    bid,
                    ask,
                    tickSize,
                    tickValuePerOneLot,
                    _robot.Symbol.Digits,
                    _settings.TrailTrigger1,
                    _settings.TrailLock1,
                    _settings.TrailTrigger2,
                    _settings.TrailLock2,
                    _settings.TrailTrigger3,
                    _settings.TrailLock3);

                if (!decision.ShouldModify)
                    continue;

                var modifyResult = _robot.ModifyPosition(
                    position,
                    decision.TargetStopLossPrice,
                    position.TakeProfit,
                    ProtectionType.Absolute);

                if (modifyResult.IsSuccessful)
                {
                    _logger.LogTrailingStopSucceeded(
                        position.Id,
                        decision.ReachedTier,
                        decision.ProfitPerLot,
                        decision.TargetLockPerLot,
                        decision.TargetStopLossPrice,
                        _robot.Symbol.Digits);
                }
                else
                {
                    _logger.LogTrailingStopFailed(
                        position.Id,
                        decision.ReachedTier,
                        modifyResult.Error,
                        decision.TargetStopLossPrice,
                        _robot.Symbol.Digits);
                }
            }
        }
    }
}
