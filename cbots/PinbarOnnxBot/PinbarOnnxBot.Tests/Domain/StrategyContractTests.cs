using PinbarOnnxBot.Core.Domain;
using Xunit;

namespace PinbarOnnxBot.Tests.Domain
{
    /// <summary>验证 T0.3 冻结范围在解决方案骨架中没有漂移。</summary>
    public sealed class StrategyContractTests
    {
        /// <summary>确认冻结品种和 H1 周期能够通过范围检查。</summary>
        [Fact]
        public void IsSupportedRuntime_AcceptsFrozenScope()
        {
            Assert.True(StrategyContract.IsSupportedRuntime("XAUUSD", "Hour"));
            Assert.True(StrategyContract.IsSupportedRuntime("GOLD", "Hour"));
        }

        /// <summary>确认其他品种或周期不能通过首版运行范围。</summary>
        /// <param name="symbolName">测试用图表品种。</param>
        /// <param name="timeFrameName">测试用图表周期。</param>
        [Theory]
        [InlineData("EURUSD", "Hour")]
        [InlineData("XAUUSD", "Minute30")]
        public void IsSupportedRuntime_RejectsOutOfScopeCharts(string symbolName, string timeFrameName)
        {
            Assert.False(StrategyContract.IsSupportedRuntime(symbolName, timeFrameName));
        }

        /// <summary>确认唯一标签和硬风险默认值与冻结文档一致。</summary>
        [Fact]
        public void FrozenConstants_MatchRiskContract()
        {
            Assert.Equal("EAHubs.PinbarOnnx.XAUUSD.H1.v1", StrategyContract.Label);
            Assert.Equal("GOLD", StrategyContract.BrokerSymbolName);
            Assert.Equal(0.25, StrategyContract.RiskPerTradePercent);
            Assert.Equal(35.0, StrategyContract.MaxSpreadPips);
            Assert.Equal(1, StrategyContract.MaxStrategyPositions);
        }
    }
}
