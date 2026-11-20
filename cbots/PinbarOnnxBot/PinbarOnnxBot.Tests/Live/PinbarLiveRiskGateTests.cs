using PinbarOnnxBot.Core.Live;
using Xunit;

namespace PinbarOnnxBot.Tests.Live
{
    /// <summary>验证 LIVE1 订单授权、日亏损和保证金硬门禁。</summary>
    public sealed class PinbarLiveRiskGateTests
    {
        /// <summary>确认只有显式开关和精确口令同时满足时授权订单。</summary>
        [Theory]
        [InlineData(false, "PINBAR-LIVE1-NOGO-ACK", false)]
        [InlineData(true, "", false)]
        [InlineData(true, "pinbar-live1-nogo-ack", false)]
        [InlineData(true, "PINBAR-LIVE1-NOGO-ACK", true)]
        public void IsExecutionAuthorized_RequiresSwitchAndExactAcknowledgement(bool enabled, string acknowledgement, bool expected)
        {
            Assert.Equal(expected, PinbarLiveRiskGate.IsExecutionAuthorized(enabled, acknowledgement));
        }

        /// <summary>确认日内已实现、权益和连续亏损任一触发都会阻止开仓。</summary>
        [Theory]
        [InlineData(10000, 10000, 99, 0, false)]
        [InlineData(10000, 10000, 100, 0, true)]
        [InlineData(10000, 9850, 0, 0, true)]
        [InlineData(10000, 10000, 0, 3, true)]
        public void IsDailyRiskBlocked_UsesAllFrozenLossLimits(double startEquity, double currentEquity, double realizedLoss, int losses, bool expected)
        {
            Assert.Equal(expected, PinbarLiveRiskGate.IsDailyRiskBlocked(startEquity, currentEquity, realizedLoss, 1.0, 1.5, losses, 3));
        }

        /// <summary>确认保证金水平和预计可用保证金占用必须同时满足。</summary>
        [Theory]
        [InlineData(null, 500, true)]
        [InlineData(299.0, 500.0, false)]
        [InlineData(300.0, 1001.0, false)]
        [InlineData(300.0, 1000.0, true)]
        public void IsMarginAccepted_RequiresLevelAndUsageLimits(double? marginLevel, double estimatedMargin, bool expected)
        {
            Assert.Equal(expected, PinbarLiveRiskGate.IsMarginAccepted(marginLevel, 300, estimatedMargin, 10000, 10));
        }

        /// <summary>确认风险、点差和熔断参数不能超过 LIVE1 硬上限。</summary>
        [Theory]
        [InlineData(0.10, 5, 1, 1.5, 3, 300, true)]
        [InlineData(0.26, 5, 1, 1.5, 3, 300, false)]
        [InlineData(0.10, 5.1, 1, 1.5, 3, 300, false)]
        [InlineData(0.10, 5, 1, 1.5, 4, 300, false)]
        public void AreParametersValid_EnforcesLiveHardCaps(double risk, double spread, double realized, double equity, int losses, double margin, bool expected)
        {
            Assert.Equal(expected, PinbarLiveRiskGate.AreParametersValid(risk, spread, realized, equity, losses, margin));
        }
    }
}
