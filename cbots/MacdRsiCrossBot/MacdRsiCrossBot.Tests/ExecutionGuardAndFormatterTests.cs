using System;
using MacdRsiCrossBot.Core;
using Xunit;

namespace MacdRsiCrossBot.Tests
{
    public sealed class ExecutionGuardAndFormatterTests
    {
        [Fact]
        public void ExecutionGuard_LocksAfterConsecutiveFailuresReachThreshold()
        {
            var guard = new ExecutionGuard(3);

            Assert.False(guard.IsLocked);
            Assert.Equal(0, guard.ConsecutiveFailures);

            Assert.False(guard.RecordFailure());
            Assert.Equal(1, guard.ConsecutiveFailures);
            Assert.False(guard.IsLocked);

            Assert.False(guard.RecordFailure());
            Assert.Equal(2, guard.ConsecutiveFailures);
            Assert.False(guard.IsLocked);

            Assert.True(guard.RecordFailure());
            Assert.Equal(3, guard.ConsecutiveFailures);
            Assert.True(guard.IsLocked);
        }

        [Fact]
        public void ExecutionGuard_RecordSuccessResetsFailureCount()
        {
            var guard = new ExecutionGuard(3);

            guard.RecordFailure();
            guard.RecordFailure();
            guard.RecordSuccess();

            Assert.Equal(0, guard.ConsecutiveFailures);
            Assert.False(guard.IsLocked);

            Assert.False(guard.RecordFailure());
            Assert.Equal(1, guard.ConsecutiveFailures);
        }

        [Fact]
        public void ExecutionGuard_LockAndResetControlLockedState()
        {
            var guard = new ExecutionGuard();

            guard.Lock();
            Assert.True(guard.IsLocked);

            guard.Reset();
            Assert.False(guard.IsLocked);
            Assert.Equal(0, guard.ConsecutiveFailures);
        }

        [Fact]
        public void ExecutionGuard_RejectsInvalidThreshold()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutionGuard(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutionGuard(-1));
        }

        [Fact]
        public void StrategyLogFormatter_FormatsZonesTimestampsAndPrices()
        {
            Assert.Equal("超卖", StrategyLogFormatter.FormatZoneName(RsiZone.Oversold));
            Assert.Equal("中性", StrategyLogFormatter.FormatZoneName(RsiZone.Neutral));
            Assert.Equal("超买", StrategyLogFormatter.FormatZoneName(RsiZone.Overbought));
            Assert.Equal("未判断", StrategyLogFormatter.FormatZoneName(RsiZone.Unknown));

            Assert.Equal("无", StrategyLogFormatter.FormatUtcTime(DateTime.MinValue));
            Assert.Equal(
                "2026-04-08 09:30 UTC",
                StrategyLogFormatter.FormatUtcTime(new DateTime(2026, 4, 8, 9, 30, 0, DateTimeKind.Utc)));

            Assert.Equal("2345.67", StrategyLogFormatter.FormatPrice(2345.671, 2));
            Assert.Equal("1.08450", StrategyLogFormatter.FormatOptionalPrice(1.0845, 5));
            Assert.Equal("无", StrategyLogFormatter.FormatOptionalPrice(null, 2));

            Assert.Equal("金叉", StrategyLogFormatter.FormatCrossDirection(MacdCrossDirection.GoldenCross));
            Assert.Equal("死叉", StrategyLogFormatter.FormatCrossDirection(MacdCrossDirection.DeathCross));
            Assert.Equal("无", StrategyLogFormatter.FormatCrossDirection(MacdCrossDirection.None));
            Assert.Equal("金叉(新交叉)", StrategyLogFormatter.FormatMacdState(MacdRelationState.GoldenCross));
            Assert.Equal("死叉(新交叉)", StrategyLogFormatter.FormatMacdState(MacdRelationState.DeathCross));
            Assert.Equal("金叉延续(主线>信号线)", StrategyLogFormatter.FormatMacdState(MacdRelationState.BullishContinuation));
            Assert.Equal("死叉延续(主线<信号线)", StrategyLogFormatter.FormatMacdState(MacdRelationState.BearishContinuation));
            Assert.Equal("粘合(主线=信号线)", StrategyLogFormatter.FormatMacdState(MacdRelationState.Neutral));
            Assert.Contains("无等待", StrategyLogFormatter.FormatCrossSkipReason(MacdCrossSkipReason.NoPendingSignal));
            Assert.Contains("相反", StrategyLogFormatter.FormatCrossSkipReason(MacdCrossSkipReason.PendingDirectionMismatch));
            Assert.Contains("不早于", StrategyLogFormatter.FormatCrossSkipReason(MacdCrossSkipReason.ArmedNotBeforeMacdBar));
            Assert.Contains("对侧", StrategyLogFormatter.FormatCrossSkipReason(MacdCrossSkipReason.OppositeRsiZone));
        }
    }
}
