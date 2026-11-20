using System;
using InsideBarMachineLearning.Core.Baseline;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Patterns;
using Xunit;

namespace InsideBarMachineLearning.Tests.Baseline
{
    /// <summary>验证规则基线状态机的事件、突破、持仓和冷却转换。</summary>
    public sealed class BaselineStateMachineTests
    {
        private readonly InsideBarDetector _detector = new InsideBarDetector();

        /// <summary>验证合法事件能够冻结突破边界并进入等待状态。</summary>
        [Fact]
        public void TryArm_ValidPattern_EntersWaitingState()
        {
            var machine = CreateMachine(out var pattern);

            var armed = machine.TryArm(pattern, 0.0100, 0.05, 10, 5);

            Assert.True(armed);
            Assert.Equal(BaselineState.WaitingForBreakout, machine.State);
            Assert.Equal(1.1005, machine.ActiveEvent!.UpperTriggerPrice, 6);
            Assert.Equal(1.0895, machine.ActiveEvent.LowerTriggerPrice, 6);
            Assert.Equal(15, machine.ActiveEvent.ExpiresAfterBarIndex);
        }

        /// <summary>验证活动事件存在时不能建立第二个事件。</summary>
        [Fact]
        public void TryArm_WhenAlreadyWaiting_ReturnsFalse()
        {
            var machine = CreateMachine(out var pattern);
            Assert.True(machine.TryArm(pattern, 0.0100, 0.05, 10, 5));

            Assert.False(machine.TryArm(pattern, 0.0100, 0.05, 11, 5));
        }

        /// <summary>验证没有触及边界时状态保持等待突破。</summary>
        [Fact]
        public void EvaluateClosedBar_NoBreakout_RemainsWaiting()
        {
            var machine = ArmedMachine(out _);

            var decision = machine.EvaluateClosedBar(Candle(2, 1.0950, 1.0990, 1.0910, 1.0960), 11);

            Assert.Equal(BreakoutOutcome.None, decision.Outcome);
            Assert.Equal(BaselineState.WaitingForBreakout, machine.State);
        }

        /// <summary>验证单独向上突破进入待执行状态。</summary>
        [Fact]
        public void EvaluateClosedBar_UpBreakout_EntersReadyState()
        {
            var machine = ArmedMachine(out var pattern);

            var decision = machine.EvaluateClosedBar(Candle(2, 1.0990, 1.1010, 1.0910, 1.1005), 11);

            Assert.Equal(BreakoutOutcome.Up, decision.Outcome);
            Assert.Equal(BaselineState.BreakoutReady, machine.State);
            Assert.True(machine.IsConsumed(pattern.Identity));
        }

        /// <summary>验证单独向下突破进入待执行状态。</summary>
        [Fact]
        public void EvaluateClosedBar_DownBreakout_EntersReadyState()
        {
            var machine = ArmedMachine(out _);

            var decision = machine.EvaluateClosedBar(Candle(2, 1.0910, 1.0990, 1.0890, 1.0900), 11);

            Assert.Equal(BreakoutOutcome.Down, decision.Outcome);
            Assert.Equal(BaselineState.BreakoutReady, machine.State);
        }

        /// <summary>验证 OHLC 同根双触发被标记为不确定并进入冷却。</summary>
        [Fact]
        public void EvaluateClosedBar_BothBreakouts_IsAmbiguous()
        {
            var machine = ArmedMachine(out _);

            var decision = machine.EvaluateClosedBar(Candle(2, 1.0950, 1.1010, 1.0890, 1.0960), 11);

            Assert.Equal(BreakoutOutcome.Ambiguous, decision.Outcome);
            Assert.Equal(BaselineState.Cooldown, machine.State);
        }

        /// <summary>验证超过等待窗口的事件按过期处理。</summary>
        [Fact]
        public void EvaluateClosedBar_AfterExpiry_ExpiresEvent()
        {
            var machine = ArmedMachine(out _);

            var decision = machine.EvaluateClosedBar(Candle(7, 1.0950, 1.0990, 1.0910, 1.0960), 16);

            Assert.Equal(BreakoutOutcome.Expired, decision.Outcome);
            Assert.Equal(BaselineState.Cooldown, machine.State);
        }

        /// <summary>验证方向一致时能够确认仓位建立。</summary>
        [Fact]
        public void MarkPositionOpened_MatchingDirection_EntersOpenState()
        {
            var machine = ArmedMachine(out _);
            machine.EvaluateClosedBar(Candle(2, 1.0990, 1.1010, 1.0910, 1.1005), 11);

            Assert.True(machine.MarkPositionOpened(BreakoutOutcome.Up));
            Assert.Equal(BaselineState.PositionOpen, machine.State);
        }

        /// <summary>验证方向不一致时拒绝确认仓位。</summary>
        [Fact]
        public void MarkPositionOpened_MismatchedDirection_ReturnsFalse()
        {
            var machine = ArmedMachine(out _);
            machine.EvaluateClosedBar(Candle(2, 1.0990, 1.1010, 1.0910, 1.1005), 11);

            Assert.False(machine.MarkPositionOpened(BreakoutOutcome.Down));
            Assert.Equal(BaselineState.BreakoutReady, machine.State);
        }

        /// <summary>验证平仓后必须经过一根完整 K 线才能恢复空闲。</summary>
        [Fact]
        public void MarkPositionClosed_RequiresFullCooldownBar()
        {
            var machine = ArmedMachine(out _);
            machine.EvaluateClosedBar(Candle(2, 1.0990, 1.1010, 1.0910, 1.1005), 11);
            machine.MarkPositionOpened(BreakoutOutcome.Up);

            Assert.True(machine.MarkPositionClosed(12));
            Assert.False(machine.AdvanceCooldown(12));
            Assert.True(machine.AdvanceCooldown(13));
            Assert.Equal(BaselineState.Idle, machine.State);
        }

        /// <summary>验证已消费事件在冷却后不能重新建立。</summary>
        [Fact]
        public void TryArm_ConsumedIdentity_ReturnsFalseAfterCooldown()
        {
            var machine = ArmedMachine(out var pattern);
            machine.EvaluateClosedBar(Candle(2, 1.0950, 1.1010, 1.0890, 1.0960), 11);
            machine.AdvanceCooldown(13);

            Assert.False(machine.TryArm(pattern, 0.0100, 0.05, 14, 5));
        }

        /// <summary>创建状态机和一个有效孕线事件。</summary>
        /// <param name="pattern">返回测试用孕线事件。</param>
        /// <returns>空闲状态机。</returns>
        private BaselineStateMachine CreateMachine(out InsideBarPattern pattern)
        {
            var mother = Candle(0, 1.0950, 1.1000, 1.0900, 1.0980);
            var inside = Candle(1, 1.0940, 1.0990, 1.0910, 1.0970);
            Assert.True(_detector.TryDetect("EURUSD", "H1", mother, inside, out var detected));
            pattern = detected!;
            return new BaselineStateMachine(_detector);
        }

        /// <summary>创建已经进入等待突破状态的状态机。</summary>
        /// <param name="pattern">返回测试用孕线事件。</param>
        /// <returns>等待突破状态机。</returns>
        private BaselineStateMachine ArmedMachine(out InsideBarPattern pattern)
        {
            var machine = CreateMachine(out pattern);
            Assert.True(machine.TryArm(pattern, 0.0100, 0.05, 10, 5));
            return machine;
        }

        /// <summary>创建指定小时偏移的测试 K 线。</summary>
        /// <param name="hourOffset">相对测试起点的小时偏移。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <returns>测试 K 线快照。</returns>
        private static CandleSnapshot Candle(int hourOffset, double open, double high, double low, double close)
        {
            return new CandleSnapshot(
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(hourOffset),
                open,
                high,
                low,
                close);
        }
    }
}
