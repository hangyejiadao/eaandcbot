using System;
using System.Collections.Generic;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Labels;
using PinbarOnnxBot.Core.Patterns;
using Xunit;

namespace PinbarOnnxBot.Tests.Labels
{
    /// <summary>验证冻结入场、退出、冲突和未入场标签。</summary>
    public sealed class TradeLabelGeneratorTests
    {
        /// <summary>确认目标单独触发时产生 TP 且基础成本降低净 R。</summary>
        [Fact]
        public void Generate_LabelsTakeProfitWithAdverseCosts()
        {
            var bars = CreateBullishScenario();
            bars.Add(Bar(1, 100, 110, 99, 105));

            var result = TradeLabelGenerator.Generate(bars, 0, 10, PinbarClassification.Bullish, 0.01);

            Assert.Equal(TradeLabelOutcome.TakeProfit, result.Outcome);
            Assert.False(result.SameBarConflict);
            Assert.True(result.NetR < result.GrossR);
            Assert.Equal(1, result.HoldingBars);
        }

        /// <summary>确认同根同时覆盖止损目标时保守标记止损。</summary>
        [Fact]
        public void Generate_UsesStopLossForSameBarConflict()
        {
            var bars = CreateBullishScenario();
            bars.Add(Bar(1, 100, 130, 80, 105));

            var result = TradeLabelGenerator.Generate(bars, 0, 10, PinbarClassification.Bullish, 0.01);

            Assert.Equal(TradeLabelOutcome.StopLoss, result.Outcome);
            Assert.True(result.SameBarConflict);
        }

        /// <summary>确认开盘跳过止损优先于目标和盘中范围。</summary>
        [Fact]
        public void Generate_UsesAdverseOpenGapFirst()
        {
            var bars = CreateBullishScenario();
            bars.Add(Bar(1, 96, 140, 90, 120));

            var result = TradeLabelGenerator.Generate(bars, 0, 10, PinbarClassification.Bullish, 0.01);

            Assert.Equal(TradeLabelOutcome.NoEntryRiskGap, result.Outcome);
        }

        /// <summary>确认 12 根均未触发时按第 12 根收盘超时退出。</summary>
        [Fact]
        public void Generate_TimesOutAfterTwelveBars()
        {
            var bars = CreateBullishScenario();
            for (var offset = 1; offset <= 12; offset++)
                bars.Add(Bar(offset, 100, 103, 99, 101));

            var result = TradeLabelGenerator.Generate(bars, 0, 10, PinbarClassification.Bullish, 0.01);

            Assert.Equal(TradeLabelOutcome.Timeout, result.Outcome);
            Assert.Equal(12, result.HoldingBars);
            Assert.Equal(101, result.ExitReferencePrice);
        }

        /// <summary>确认观察窗口不足和仓位冲突不会被压成止损。</summary>
        [Fact]
        public void Generate_PreservesNonEntryOutcomes()
        {
            var bars = CreateBullishScenario();
            bars.Add(Bar(1, 100, 103, 99, 101));

            var insufficient = TradeLabelGenerator.Generate(bars, 0, 10, PinbarClassification.Bullish, 0.01);
            var conflict = TradeLabelGenerator.Generate(bars, 0, 10, PinbarClassification.Bullish, 0.01, true);

            Assert.Equal(TradeLabelOutcome.DataInsufficient, insufficient.Outcome);
            Assert.Equal(TradeLabelOutcome.PositionConflict, conflict.Outcome);
        }

        /// <summary>确认看跌方向使用相反的止损与目标触发。</summary>
        [Fact]
        public void Generate_LabelsBearishTakeProfit()
        {
            var bars = new List<HistoricalBar>
            {
                Bar(0, 101, 104, 99.7, 100)
            };
            bars.Add(Bar(1, 100, 101, 80, 90));

            var result = TradeLabelGenerator.Generate(bars, 0, 10, PinbarClassification.Bearish, 0.01);

            Assert.Equal(TradeLabelOutcome.TakeProfit, result.Outcome);
            Assert.True(result.TargetPrice < result.EntryPrice);
            Assert.True(result.StopPrice > result.EntryPrice);
        }

        /// <summary>建立冻结几何的看涨信号起始序列。</summary>
        /// <returns>只包含索引 0 看涨 Pinbar 的列表。</returns>
        private static List<HistoricalBar> CreateBullishScenario()
        {
            return new List<HistoricalBar>
            {
                Bar(0, 100, 101.3, 98, 101)
            };
        }

        /// <summary>建立指定小时的 UTC OHLC。</summary>
        /// <param name="hour">相对起点小时。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <returns>测试 K 线。</returns>
        private static HistoricalBar Bar(int hour, double open, double high, double low, double close)
        {
            return new HistoricalBar(
                new DateTime(2023, 1, 2, 0, 0, 0, DateTimeKind.Utc).AddHours(hour),
                open,
                high,
                low,
                close,
                100);
        }
    }
}
