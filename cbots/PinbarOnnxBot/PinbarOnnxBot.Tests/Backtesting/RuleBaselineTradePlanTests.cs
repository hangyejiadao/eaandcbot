using PinbarOnnxBot.Core.Backtesting;
using PinbarOnnxBot.Core.Patterns;
using Xunit;

namespace PinbarOnnxBot.Tests.Backtesting
{
    /// <summary>验证规则基线止损、2R 目标和 12 根超时合同。</summary>
    public sealed class RuleBaselineTradePlanTests
    {
        /// <summary>确认看涨计划使用影线外缓冲并保持 2R。</summary>
        [Fact]
        public void Calculate_BullishPlanUsesBufferedLowAndTwoRTarget()
        {
            var plan = RuleBaselineTradePlanCalculator.Calculate(PinbarClassification.Bullish, 100, 99, 98, 4, 0.01);

            Assert.Equal(97.6, plan.StopLossPrice, 10);
            Assert.Equal(104.8, plan.TakeProfitPrice, 10);
            Assert.Equal(240, plan.StopLossPips, 10);
            Assert.Equal(480, plan.TakeProfitPips, 10);
        }

        /// <summary>确认看跌计划在影线缓冲较近时执行 ATR 最小风险距离。</summary>
        [Fact]
        public void Calculate_BearishPlanEnforcesMinimumAtrRisk()
        {
            var plan = RuleBaselineTradePlanCalculator.Calculate(PinbarClassification.Bearish, 100, 100.1, 99, 4, 0.01);

            Assert.Equal(101, plan.StopLossPrice, 10);
            Assert.Equal(98, plan.TakeProfitPrice, 10);
            Assert.Equal(100, plan.StopLossPips, 10);
            Assert.Equal(200, plan.TakeProfitPips, 10);
        }

        /// <summary>确认持仓只在达到第 12 根完整 K 线时超时。</summary>
        [Theory]
        [InlineData(100, 111, false)]
        [InlineData(100, 112, true)]
        [InlineData(100, 113, true)]
        public void HasTimedOut_UsesFrozenTwelveBarBoundary(int entryIndex, int currentIndex, bool expected)
        {
            Assert.Equal(expected, RuleBaselineTradePlanCalculator.HasTimedOut(entryIndex, currentIndex, 12));
        }

        /// <summary>确认 5 pip 等号通过，超过或非有限点差被拒绝。</summary>
        [Theory]
        [InlineData(5.0, true)]
        [InlineData(5.0000000001, true)]
        [InlineData(5.000001, false)]
        [InlineData(5.01, false)]
        [InlineData(-0.01, false)]
        public void IsSpreadAccepted_UsesFrozenFivePipBoundary(double spread, bool expected)
        {
            Assert.Equal(expected, RuleBaselineRiskGate.IsSpreadAccepted(spread, 5.0));
        }

        /// <summary>确认只有精确 1:1000 杠杆能够通过 BT1 启动门禁。</summary>
        [Theory]
        [InlineData(1000, true)]
        [InlineData(500, false)]
        [InlineData(1001, false)]
        public void IsLeverageAccepted_RequiresFrozenOneToOneThousand(double leverage, bool expected)
        {
            Assert.Equal(expected, RuleBaselineRiskGate.IsLeverageAccepted(leverage, 1000));
        }

        /// <summary>确认单仓上限只允许当前无策略仓位时开仓。</summary>
        [Theory]
        [InlineData(0, true)]
        [InlineData(1, false)]
        [InlineData(2, false)]
        public void HasPositionCapacity_EnforcesSinglePositionLimit(int positions, bool expected)
        {
            Assert.Equal(expected, RuleBaselineRiskGate.HasPositionCapacity(positions, 1));
        }

        /// <summary>确认交易量必须同时满足品种、风险和保证金边界。</summary>
        [Theory]
        [InlineData(1000, 50, 100, true)]
        [InlineData(500, 50, 100, false)]
        [InlineData(1000, 50.02, 100, false)]
        [InlineData(1000, 50, 1200, false)]
        public void IsVolumeAccepted_RequiresAllRiskBoundaries(double volume, double risk, double margin, bool expected)
        {
            Assert.Equal(expected, RuleBaselineRiskGate.IsVolumeAccepted(volume, 1000, 100000, risk, 50, margin, 1000));
        }
    }
}
