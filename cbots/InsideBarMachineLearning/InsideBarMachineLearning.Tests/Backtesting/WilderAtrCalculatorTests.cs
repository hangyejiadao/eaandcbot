using System;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Domain;
using Xunit;

namespace InsideBarMachineLearning.Tests.Backtesting
{
    /// <summary>验证 Wilder ATR 的预热、种子和递推计算。</summary>
    public sealed class WilderAtrCalculatorTests
    {
        /// <summary>验证 ATR 在周期满足前为空，并使用 Wilder 公式递推。</summary>
        [Fact]
        public void Calculate_OrderedBars_ReturnsWilderValues()
        {
            var bars = new[]
            {
                Bar(0, 10.0, 12.0, 9.0, 11.0),
                Bar(1, 11.0, 13.0, 10.0, 12.0),
                Bar(2, 12.0, 14.0, 11.0, 13.0)
            };

            var values = WilderAtrCalculator.Calculate(bars, 2);

            Assert.Null(values[0]);
            Assert.Equal(3.0, values[1]!.Value, 6);
            Assert.Equal(3.0, values[2]!.Value, 6);
        }

        /// <summary>创建 ATR 测试 K 线。</summary>
        /// <param name="hour">小时偏移。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <returns>回测 K 线。</returns>
        private static BaselineBar Bar(int hour, double open, double high, double low, double close)
        {
            return new BaselineBar(
                new CandleSnapshot(new DateTime(2024, 1, 1, hour, 0, 0, DateTimeKind.Utc), open, high, low, close),
                0.5);
        }
    }
}
