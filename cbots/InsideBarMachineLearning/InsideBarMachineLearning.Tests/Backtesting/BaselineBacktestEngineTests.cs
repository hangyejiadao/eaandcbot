using System;
using System.Collections.Generic;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Patterns;
using Xunit;

namespace InsideBarMachineLearning.Tests.Backtesting
{
    /// <summary>验证规则基线回测的成本、退出优先级和事件统计。</summary>
    public sealed class BaselineBacktestEngineTests
    {
        private readonly BaselineBacktestEngine _engine = new BaselineBacktestEngine(new InsideBarDetector());

        /// <summary>验证向上突破后触及固定目标能够生成扣除成本的盈利交易。</summary>
        [Fact]
        public void Run_UpBreakoutThenTarget_CreatesWinningTrade()
        {
            var bars = BasePatternBars();
            bars.Add(Bar(2, 1.0995, 1.1007, 1.0992, 1.1004, 0.5));
            bars.Add(Bar(3, 1.1004, 1.1025, 1.1000, 1.1020, 0.5));

            var result = _engine.Run("EURUSD", "H1", bars, Settings());

            var trade = Assert.Single(result.Trades);
            Assert.Equal(BreakoutOutcome.Up, trade.Direction);
            Assert.Equal("TakeProfit", trade.ExitReason);
            Assert.True(trade.NetPips > 0);
            Assert.Equal(1, result.RawPatternCount);
            Assert.Equal(1, result.PatternCount);
            Assert.Equal(1, result.DirectionalBreakoutCount);
        }

        /// <summary>验证同一根持仓 K 线同时覆盖止损和目标时按止损优先。</summary>
        [Fact]
        public void Run_StopAndTargetSameBar_UsesStopFirst()
        {
            var bars = BasePatternBars();
            bars.Add(Bar(2, 1.0995, 1.1007, 1.0992, 1.1004, 0.5));
            bars.Add(Bar(3, 1.1000, 1.1030, 1.0980, 1.1010, 0.5));

            var trade = Assert.Single(_engine.Run("EURUSD", "H1", bars, Settings()).Trades);

            Assert.Equal("StopLoss", trade.ExitReason);
            Assert.True(trade.NetPips < 0);
        }

        /// <summary>验证过高点差会拒绝方向交易但仍统计突破事件。</summary>
        [Fact]
        public void Run_SpreadAboveLimit_RejectsTrade()
        {
            var bars = BasePatternBars();
            bars.Add(Bar(2, 1.0995, 1.1007, 1.0992, 1.1004, 3.0));

            var result = _engine.Run("EURUSD", "H1", bars, Settings());

            Assert.Empty(result.Trades);
            Assert.Equal(1, result.DirectionalBreakoutCount);
            Assert.Equal(1, result.RejectedTradeCount);
        }

        /// <summary>验证同根双向覆盖不会生成交易并单独统计不确定事件。</summary>
        [Fact]
        public void Run_AmbiguousBreakout_DoesNotTrade()
        {
            var bars = BasePatternBars();
            bars.Add(Bar(2, 1.0995, 1.1007, 1.0980, 1.0995, 0.5));

            var result = _engine.Run("EURUSD", "H1", bars, Settings());

            Assert.Empty(result.Trades);
            Assert.Equal(1, result.AmbiguousBreakoutCount);
        }

        /// <summary>验证等待窗口内没有突破时事件被统计为过期。</summary>
        [Fact]
        public void Run_NoBreakoutWithinWindow_ExpiresEvent()
        {
            var bars = BasePatternBars();
            for (var hour = 2; hour <= 7; hour++)
                bars.Add(Bar(hour, 1.0995, 1.0998, 1.0991, 1.0995, 0.5));

            var result = _engine.Run("EURUSD", "H1", bars, Settings(validBars: 5));

            Assert.Empty(result.Trades);
            Assert.Equal(1, result.ExpiredEventCount);
        }

        /// <summary>验证无序 K 线输入被拒绝。</summary>
        [Fact]
        public void Run_UnorderedBars_ThrowsArgumentException()
        {
            var bars = BasePatternBars();
            bars.Add(Bar(0, 1.0995, 1.1007, 1.0992, 1.1004, 0.5));

            Assert.Throws<ArgumentException>(() => _engine.Run("EURUSD", "H1", bars, Settings()));
        }

        /// <summary>创建一组母线和严格孕线。</summary>
        /// <returns>包含两根 K 线的可变列表。</returns>
        private static List<BaselineBar> BasePatternBars()
        {
            return new List<BaselineBar>
            {
                Bar(0, 1.0994, 1.1000, 1.0990, 1.0997, 0.5),
                Bar(1, 1.0995, 1.0999, 1.0991, 1.0996, 0.5)
            };
        }

        /// <summary>创建适合小范围合成数据的回测设置。</summary>
        /// <param name="validBars">事件等待窗口。</param>
        /// <returns>测试回测设置。</returns>
        private static BaselineBacktestSettings Settings(int validBars = 5)
        {
            return new BaselineBacktestSettings(
                0.0001,
                2,
                0.05,
                0.05,
                validBars,
                1.5,
                10,
                0.2,
                2.0,
                20.0,
                1.0);
        }

        /// <summary>创建指定小时的回测 K 线。</summary>
        /// <param name="hour">小时偏移。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <param name="spreadPips">历史点差。</param>
        /// <returns>回测 K 线。</returns>
        private static BaselineBar Bar(int hour, double open, double high, double low, double close, double spreadPips)
        {
            return new BaselineBar(
                new CandleSnapshot(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(hour), open, high, low, close),
                spreadPips);
        }
    }
}
