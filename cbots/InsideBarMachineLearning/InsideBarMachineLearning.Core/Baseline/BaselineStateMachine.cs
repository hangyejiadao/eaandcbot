using System;
using System.Collections.Generic;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Patterns;

namespace InsideBarMachineLearning.Core.Baseline
{
    /// <summary>管理孕线事件等待、突破、持仓和冷却过程，不包含模型和订单 API。</summary>
    public sealed class BaselineStateMachine
    {
        private readonly InsideBarDetector _detector;
        private readonly HashSet<string> _consumedSignalIdentities = new HashSet<string>(StringComparer.Ordinal);
        private BreakoutOutcome _readyDirection = BreakoutOutcome.None;
        private int _cooldownReleaseAfterBarIndex = -1;

        /// <summary>创建规则基线状态机。</summary>
        /// <param name="detector">用于验证 K 线输入的孕线识别器。</param>
        public BaselineStateMachine(InsideBarDetector detector)
        {
            _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        }

        /// <summary>当前状态机状态。</summary>
        public BaselineState State { get; private set; } = BaselineState.Idle;

        /// <summary>当前等待突破或等待执行的活动事件。</summary>
        public ArmedInsideBarEvent? ActiveEvent { get; private set; }

        /// <summary>尝试建立一个新的孕线等待突破事件。</summary>
        /// <param name="pattern">已经通过 pattern-v1 识别的孕线结构。</param>
        /// <param name="atrSnapshot">第一根孕线收盘时冻结的 ATR 值。</param>
        /// <param name="breakoutBufferAtr">突破缓冲 ATR 倍数。</param>
        /// <param name="armedBarIndex">第一根孕线索引。</param>
        /// <param name="validBars">允许等待突破的后续 K 线数量。</param>
        /// <returns>成功建立新事件时返回 true。</returns>
        public bool TryArm(
            InsideBarPattern pattern,
            double atrSnapshot,
            double breakoutBufferAtr,
            int armedBarIndex,
            int validBars)
        {
            if (State != BaselineState.Idle || pattern == null)
                return false;

            if (!IsFinite(atrSnapshot) || atrSnapshot <= 0 ||
                !IsFinite(breakoutBufferAtr) || breakoutBufferAtr < 0 ||
                armedBarIndex < 0 || validBars < 1)
                return false;

            if (_consumedSignalIdentities.Contains(pattern.Identity))
                return false;

            var buffer = atrSnapshot * breakoutBufferAtr;
            var upperTrigger = pattern.MotherBar.High + buffer;
            var lowerTrigger = pattern.MotherBar.Low - buffer;
            if (!IsFinite(upperTrigger) || !IsFinite(lowerTrigger) || upperTrigger <= lowerTrigger)
                return false;

            ActiveEvent = new ArmedInsideBarEvent(
                pattern,
                upperTrigger,
                lowerTrigger,
                armedBarIndex,
                armedBarIndex + validBars);
            _readyDirection = BreakoutOutcome.None;
            State = BaselineState.WaitingForBreakout;
            return true;
        }

        /// <summary>使用一根后续已收盘 K 线评估活动事件的突破或失效结果。</summary>
        /// <param name="closedBar">待评估的已收盘 K 线。</param>
        /// <param name="barIndex">待评估 K 线索引。</param>
        /// <returns>方向突破、双触发、过期或无结果的确定性评估。</returns>
        public BreakoutDecision EvaluateClosedBar(CandleSnapshot closedBar, int barIndex)
        {
            if (State != BaselineState.WaitingForBreakout || ActiveEvent == null)
                return new BreakoutDecision(BreakoutOutcome.Invalid, null, "No active event is waiting for breakout.");

            var identity = ActiveEvent.Pattern.Identity;
            if (!_detector.IsValidClosedCandle(closedBar) || barIndex <= ActiveEvent.ArmedBarIndex)
            {
                ConsumeAndEnterCooldown(barIndex);
                return new BreakoutDecision(BreakoutOutcome.Invalid, identity, "Closed bar data or index is invalid.");
            }

            if (barIndex > ActiveEvent.ExpiresAfterBarIndex)
            {
                ConsumeAndEnterCooldown(barIndex);
                return new BreakoutDecision(BreakoutOutcome.Expired, identity, "Breakout waiting window expired.");
            }

            var breaksUp = closedBar.High >= ActiveEvent.UpperTriggerPrice;
            var breaksDown = closedBar.Low <= ActiveEvent.LowerTriggerPrice;

            if (breaksUp && breaksDown)
            {
                ConsumeAndEnterCooldown(barIndex);
                return new BreakoutDecision(BreakoutOutcome.Ambiguous, identity, "OHLC bar covers both breakout boundaries.");
            }

            if (!breaksUp && !breaksDown)
                return new BreakoutDecision(BreakoutOutcome.None, identity, "No breakout boundary was reached.");

            _readyDirection = breaksUp ? BreakoutOutcome.Up : BreakoutOutcome.Down;
            _consumedSignalIdentities.Add(identity);
            State = BaselineState.BreakoutReady;
            return new BreakoutDecision(_readyDirection, identity, "A single breakout direction is ready for execution.");
        }

        /// <summary>在外部订单执行成功后确认状态机进入持仓状态。</summary>
        /// <param name="direction">实际建立仓位的突破方向。</param>
        /// <returns>方向与待执行突破一致时返回 true。</returns>
        public bool MarkPositionOpened(BreakoutOutcome direction)
        {
            if (State != BaselineState.BreakoutReady ||
                (direction != BreakoutOutcome.Up && direction != BreakoutOutcome.Down) ||
                direction != _readyDirection)
                return false;

            State = BaselineState.PositionOpen;
            return true;
        }

        /// <summary>在订单执行失败或交易计划被风控拒绝时结束当前事件并进入冷却。</summary>
        /// <param name="barIndex">交易计划结束时的 K 线索引。</param>
        /// <returns>存在可取消的待执行事件时返回 true。</returns>
        public bool RejectReadyTrade(int barIndex)
        {
            if (State != BaselineState.BreakoutReady || ActiveEvent == null)
                return false;

            EnterCooldown(barIndex);
            return true;
        }

        /// <summary>在策略仓位平仓后进入冷却状态。</summary>
        /// <param name="barIndex">仓位结束时的 K 线索引。</param>
        /// <returns>当前确有策略仓位时返回 true。</returns>
        public bool MarkPositionClosed(int barIndex)
        {
            if (State != BaselineState.PositionOpen || barIndex < 0)
                return false;

            EnterCooldown(barIndex);
            return true;
        }

        /// <summary>推进冷却状态，并在经过一根完整 K 线后恢复空闲。</summary>
        /// <param name="barIndex">当前已收盘 K 线索引。</param>
        /// <returns>本次调用使状态恢复空闲时返回 true。</returns>
        public bool AdvanceCooldown(int barIndex)
        {
            if (State != BaselineState.Cooldown || barIndex < _cooldownReleaseAfterBarIndex)
                return false;

            ActiveEvent = null;
            _readyDirection = BreakoutOutcome.None;
            _cooldownReleaseAfterBarIndex = -1;
            State = BaselineState.Idle;
            return true;
        }

        /// <summary>判断指定事件标识是否已经被状态机消费。</summary>
        /// <param name="signalIdentity">待查询事件标识。</param>
        /// <returns>事件已经触发、过期、取消或双触发时返回 true。</returns>
        public bool IsConsumed(string signalIdentity)
        {
            return !string.IsNullOrEmpty(signalIdentity) && _consumedSignalIdentities.Contains(signalIdentity);
        }

        /// <summary>消费当前活动事件并进入冷却状态。</summary>
        /// <param name="barIndex">事件结束时的 K 线索引。</param>
        private void ConsumeAndEnterCooldown(int barIndex)
        {
            if (ActiveEvent != null)
                _consumedSignalIdentities.Add(ActiveEvent.Pattern.Identity);

            EnterCooldown(Math.Max(barIndex, 0));
        }

        /// <summary>设置冷却释放索引并清除待执行方向。</summary>
        /// <param name="barIndex">冷却开始时的 K 线索引。</param>
        private void EnterCooldown(int barIndex)
        {
            _readyDirection = BreakoutOutcome.None;
            _cooldownReleaseAfterBarIndex = Math.Max(barIndex, 0) + 1;
            State = BaselineState.Cooldown;
        }

        /// <summary>判断数值是否为可用于价格计算的有限值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值不是 NaN 或无穷值时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
