using System;
using System.Collections.Generic;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Dataset;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Features;
using InsideBarMachineLearning.Core.Patterns;
using Xunit;

namespace InsideBarMachineLearning.Tests.Dataset
{
    /// <summary>验证 feature-schema-v2 和 label-v2 样本生成结果。</summary>
    public sealed class InsideBarDatasetGeneratorTests
    {
        /// <summary>验证单向向上突破生成有效 Up 标签和基线质量。</summary>
        [Fact]
        public void Generate_UpBreakout_CreatesValidSample()
        {
            var bars = CreateHistory(BreakoutOutcome.Up);
            var result = Generator().Generate("EURUSD", "H1", bars, Settings());

            var sample = Assert.Single(result.Samples, item => item.InsideTimeUtc == bars[51].Candle.OpenTimeUtc);
            Assert.Equal(DirectionLabel.Up, sample.DirectionLabel);
            Assert.Equal(LabelQuality.Valid, sample.LabelQuality);
            Assert.True(sample.IsBaselineEligible);
            Assert.Equal(1, sample.BarsToBreakout);
            Assert.Equal(FeatureSchema.Count, sample.Features.Values.Count);
            Assert.Equal("label-v2", InsideBarSample.LabelVersion);
            Assert.NotNull(sample.MaxFavorableExcursionR);
            Assert.NotNull(sample.MaxAdverseExcursionR);
            Assert.True(sample.MaxFavorableExcursionR >= 0);
            Assert.True(sample.MaxAdverseExcursionR >= 0);
        }

        /// <summary>验证同根双向突破生成 Ambiguous 并移除方向编码。</summary>
        [Fact]
        public void Generate_BothBreakouts_CreatesAmbiguousSample()
        {
            var bars = CreateHistory(BreakoutOutcome.Ambiguous);
            var result = Generator().Generate("EURUSD", "H1", bars, Settings());

            var sample = Assert.Single(result.Samples, item => item.InsideTimeUtc == bars[51].Candle.OpenTimeUtc);
            Assert.Null(sample.DirectionLabel);
            Assert.Equal(LabelQuality.Ambiguous, sample.LabelQuality);
            Assert.Equal(TradeOutcomeLabel.NotApplicable, sample.TradeOutcome);
        }

        /// <summary>验证连续孕线相对原始母线只生成一个事件样本。</summary>
        [Fact]
        public void Generate_ConsecutiveInsideBars_GroupsSingleEvent()
        {
            var bars = CreateHistory(BreakoutOutcome.None);
            bars[52] = Bar(52, 1.1024, 1.1038, 1.1002, 1.1027);
            bars[53] = Bar(53, 1.1023, 1.1037, 1.1003, 1.1026);

            var result = Generator().Generate("EURUSD", "H1", bars, Settings());

            Assert.Single(result.Samples, item => item.MotherTimeUtc == bars[50].Candle.OpenTimeUtc);
        }

        /// <summary>创建样本生成器。</summary>
        /// <returns>配置完整的样本生成器。</returns>
        private static InsideBarDatasetGenerator Generator()
        {
            var detector = new InsideBarDetector();
            return new InsideBarDatasetGenerator(detector, new FeatureCalculator(detector));
        }

        /// <summary>创建小范围测试设置。</summary>
        /// <returns>规则基线设置。</returns>
        private static BaselineBacktestSettings Settings()
        {
            return new BaselineBacktestSettings(0.0001, 14, 0.05, 0.05, 5, 1.5, 10, 0.2, 2.0, 20.0, 1.0);
        }

        /// <summary>创建包含指定突破结果的 65 根 H1 历史。</summary>
        /// <param name="outcome">希望在事件后产生的突破结果。</param>
        /// <returns>测试历史 Bars。</returns>
        private static List<BaselineBar> CreateHistory(BreakoutOutcome outcome)
        {
            var bars = new List<BaselineBar>();
            for (var index = 0; index < 65; index++)
            {
                var center = 1.1000 + index * 0.00003;
                bars.Add(Bar(index, center - 0.0001, center + 0.0005, center - 0.0005, center + 0.0001));
            }

            bars[50] = Bar(50, 1.1020, 1.1040, 1.1000, 1.1030);
            bars[51] = Bar(51, 1.1025, 1.1035, 1.1005, 1.1028);

            if (outcome == BreakoutOutcome.Up)
            {
                bars[52] = Bar(52, 1.1030, 1.1050, 1.1010, 1.1045);
                bars[53] = Bar(53, 1.1045, 1.1120, 1.1040, 1.1110);
            }
            else if (outcome == BreakoutOutcome.Ambiguous)
            {
                bars[52] = Bar(52, 1.1020, 1.1050, 1.0990, 1.1025);
            }
            else
            {
                for (var index = 52; index <= 56; index++)
                    bars[index] = Bar(index, 1.1025, 1.1038, 1.1002, 1.1026);
            }

            return bars;
        }

        /// <summary>创建测试 H1 Bar。</summary>
        /// <param name="hour">小时偏移。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <returns>带固定点差的回测 Bar。</returns>
        private static BaselineBar Bar(int hour, double open, double high, double low, double close)
        {
            return new BaselineBar(
                new CandleSnapshot(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(hour), open, high, low, close),
                0.5);
        }
    }
}
