using System;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Domain;
using Xunit;

namespace InsideBarMachineLearning.Tests.Backtesting
{
    /// <summary>验证规则基线交易统计和最大回撤计算。</summary>
    public sealed class BaselinePerformanceMetricsTests
    {
        /// <summary>验证胜率、Profit Factor、期望和回撤使用净交易结果计算。</summary>
        [Fact]
        public void Calculate_MixedTrades_ReturnsExpectedMetrics()
        {
            var trades = new[]
            {
                Trade(10.0, 1.0, 1),
                Trade(-5.0, -0.5, 2),
                Trade(-3.0, -0.3, 3),
                Trade(8.0, 0.8, 4)
            };

            var metrics = BaselinePerformanceMetrics.Calculate(trades);

            Assert.Equal(4, metrics.TradeCount);
            Assert.Equal(2, metrics.WinningTrades);
            Assert.Equal(50.0, metrics.WinRatePercent, 6);
            Assert.Equal(10.0, metrics.TotalNetPips, 6);
            Assert.Equal(2.5, metrics.AverageNetPips, 6);
            Assert.Equal(0.25, metrics.AverageNetR, 6);
            Assert.Equal(2.25, metrics.ProfitFactor, 6);
            Assert.Equal(8.0, metrics.MaximumDrawdownPips, 6);
        }

        /// <summary>创建表现指标测试使用的完成交易。</summary>
        /// <param name="netPips">净 pip。</param>
        /// <param name="netR">净 R。</param>
        /// <param name="hour">退出小时。</param>
        /// <returns>完成交易。</returns>
        private static BaselineTrade Trade(double netPips, double netR, int hour)
        {
            var start = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return new BaselineTrade(
                "signal-" + hour,
                BreakoutOutcome.Up,
                start.AddHours(hour - 1),
                start.AddHours(hour),
                1.1000,
                1.0990,
                1.1015,
                1.1000 + netPips * 0.0001,
                netPips,
                netR,
                netPips >= 0 ? "TakeProfit" : "StopLoss");
        }
    }
}
