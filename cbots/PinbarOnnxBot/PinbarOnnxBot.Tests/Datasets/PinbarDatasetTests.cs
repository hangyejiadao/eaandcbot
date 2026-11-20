using System;
using System.Collections.Generic;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Datasets;
using Xunit;

namespace PinbarOnnxBot.Tests.Datasets
{
    /// <summary>验证数据集只使用信号时点特征并执行切分边界。</summary>
    public sealed class PinbarDatasetTests
    {
        /// <summary>确认看涨候选生成有确定退出和盈利目标的训练样本。</summary>
        [Fact]
        public void Generate_CreatesCompletedTrainingSample()
        {
            var bars = CreateHistory(new DateTime(2022, 12, 1, 0, 0, 0, DateTimeKind.Utc), 45);
            bars[27] = new HistoricalBar(bars[27].OpenTimeUtc, 127, 128.25, 125, 128, 100);
            bars[28] = new HistoricalBar(bars[28].OpenTimeUtc, 128, 140, 127, 135, 100);

            var result = PinbarDatasetGenerator.Generate(bars, 0.01);

            Assert.Contains(result.Samples, sample => sample.SignalTimeUtc == bars[27].OpenTimeUtc);
            Assert.All(result.Samples, sample => Assert.Equal(DatasetSplit.Train, sample.Split));
        }

        /// <summary>确认追加最终测试数据不会进入生成结果。</summary>
        [Fact]
        public void Generate_DoesNotCreateFinalTestSamples()
        {
            var bars = CreateHistory(new DateTime(2023, 12, 30, 0, 0, 0, DateTimeKind.Utc), 80);

            var result = PinbarDatasetGenerator.Generate(bars, 0.01);

            Assert.All(result.Samples, sample => Assert.True(sample.SignalTimeUtc.Year < 2024));
        }

        /// <summary>确认 R2 显式边界把 2022 数据划入验证且仍封存 2024。</summary>
        [Fact]
        public void Generate_UsesExplicitR2SplitBoundaries()
        {
            var bars = CreateHistory(new DateTime(2021, 12, 30, 0, 0, 0, DateTimeKind.Utc), 100);
            bars[60] = new HistoricalBar(bars[60].OpenTimeUtc, 160, 161.25, 158, 161, 100);
            bars[61] = new HistoricalBar(bars[61].OpenTimeUtc, 161, 175, 160, 170, 100);

            var result = PinbarDatasetGenerator.Generate(
                bars,
                0.01,
                new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            Assert.Contains(result.Samples, sample => sample.Split == DatasetSplit.Validation && sample.SignalTimeUtc.Year == 2022);
        }

        /// <summary>确认 R3 排除窗口内的 Pinbar 信号不会进入确认样本。</summary>
        [Fact]
        public void GenerateConfirmation_ExcludesSignalInsideContaminationWindow()
        {
            var bars = CreateHistory(new DateTime(2023, 12, 31, 0, 0, 0, DateTimeKind.Utc), 180);
            bars[60] = new HistoricalBar(bars[60].OpenTimeUtc, 160, 161.25, 158, 161, 100);

            var result = GenerateConfirmation(bars);

            Assert.Equal(1, result.ExcludedContaminationCount);
            Assert.DoesNotContain(result.Samples, sample => sample.SignalTimeUtc == bars[60].OpenTimeUtc);
        }

        /// <summary>确认信号早于窗口但标签事件跨入窗口时仍被永久排除。</summary>
        [Fact]
        public void GenerateConfirmation_ExcludesEventCrossingContaminationWindow()
        {
            var bars = CreateHistory(new DateTime(2023, 12, 31, 0, 0, 0, DateTimeKind.Utc), 180);
            bars[47] = new HistoricalBar(bars[47].OpenTimeUtc, 147, 148.25, 145, 148, 100);

            var result = GenerateConfirmation(bars);

            Assert.Equal(1, result.ExcludedContaminationCount);
            Assert.DoesNotContain(result.Samples, sample => sample.SignalTimeUtc == bars[47].OpenTimeUtc);
        }

        /// <summary>确认审计识别重复、重叠和零方差。</summary>
        [Fact]
        public void Audit_ReportsStructuralLeakageRisks()
        {
            var bars = CreateHistory(new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc), 45);
            bars[27] = new HistoricalBar(bars[27].OpenTimeUtc, 127, 128.25, 125, 128, 100);
            bars[28] = new HistoricalBar(bars[28].OpenTimeUtc, 128, 140, 127, 135, 100);
            var generated = PinbarDatasetGenerator.Generate(bars, 0.01);
            var sample = Assert.Single(generated.Samples);
            var samples = new[] { sample, sample };

            var audit = PinbarDatasetAuditor.Audit(samples);

            Assert.Equal(1, audit.DuplicateSignalCount);
            Assert.Equal(1, audit.OverlappingEventCount);
            Assert.Equal(12, audit.ZeroVarianceFeatureIndexes.Count);
        }

        /// <summary>建立普通上涨 K 线历史，默认不产生 Pinbar。</summary>
        /// <param name="start">首根 UTC 时间。</param>
        /// <param name="count">K 线数量。</param>
        /// <returns>严格升序的测试历史。</returns>
        private static List<HistoricalBar> CreateHistory(DateTime start, int count)
        {
            var bars = new List<HistoricalBar>();
            for (var index = 0; index < count; index++)
            {
                bars.Add(new HistoricalBar(
                    start.AddHours(index),
                    100 + index,
                    102 + index,
                    100 + index,
                    101 + index,
                    100));
            }

            return bars;
        }

        /// <summary>使用冻结的 2024 确认和污染窗口生成测试结果。</summary>
        /// <param name="bars">含预热与确认区的测试行情。</param>
        /// <returns>确认数据集生成结果。</returns>
        private static PinbarDatasetGenerationResult GenerateConfirmation(IReadOnlyList<HistoricalBar> bars)
        {
            return PinbarDatasetGenerator.GenerateConfirmation(
                bars,
                0.01,
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2024, 1, 6, 0, 0, 0, DateTimeKind.Utc));
        }
    }
}
