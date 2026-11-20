using System;
using System.Linq;
using PinbarOnnxBot.Core.Data;
using Xunit;

namespace PinbarOnnxBot.Tests.Data
{
    /// <summary>验证分段行情的 UTC 去重与升序规范化。</summary>
    public sealed class HistoricalBarNormalizerTests
    {
        /// <summary>确认乱序分段被排序，重复时间保留最后记录。</summary>
        [Fact]
        public void Normalize_SortsAndKeepsLastDuplicate()
        {
            var firstTime = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var secondTime = firstTime.AddHours(1);
            var result = HistoricalBarNormalizer.Normalize(new[]
            {
                new HistoricalBar(secondTime, 2, 3, 1, 2.5, 20),
                new HistoricalBar(firstTime, 1, 2, 0.5, 1.5, 10),
                new HistoricalBar(secondTime, 4, 5, 3, 4.5, 40)
            });

            Assert.Equal(2, result.Count);
            Assert.Equal(firstTime, result[0].OpenTimeUtc);
            Assert.Equal(secondTime, result[1].OpenTimeUtc);
            Assert.Equal(4, result[1].Open);
            Assert.Equal(40, result[1].TickVolume);
        }

        /// <summary>确认非 UTC 时间会被明确标记为 UTC 而不改变墙上时间。</summary>
        [Fact]
        public void HistoricalBar_MarksUnspecifiedTimeAsUtc()
        {
            var time = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Unspecified);

            var bar = new HistoricalBar(time, 1, 2, 0.5, 1.5, 10);

            Assert.Equal(DateTimeKind.Utc, bar.OpenTimeUtc.Kind);
            Assert.Equal(12, bar.OpenTimeUtc.Hour);
        }

        /// <summary>确认相同分段输入始终产生相同的 UTC、升序和转义 CSV。</summary>
        [Fact]
        public void CsvSerializer_IsDeterministicAndEscapesMetadata()
        {
            var firstTime = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var bars = new[]
            {
                new HistoricalBar(firstTime.AddHours(1), 2, 3, 1, 2.5, 20),
                new HistoricalBar(firstTime, 1, 2, 0.5, 1.5, 10)
            };

            var first = HistoricalBarCsvSerializer.Serialize(bars, "XAUUSD", "GOLD,spot", "Hour", "cTrader \"MCP\"");
            var second = HistoricalBarCsvSerializer.Serialize(bars.Reverse(), "XAUUSD", "GOLD,spot", "Hour", "cTrader \"MCP\"");

            Assert.Equal(first, second);
            Assert.Contains("2024-01-01T00:00:00.0000000Z", first);
            Assert.Contains("\"GOLD,spot\"", first);
            Assert.Contains("\"cTrader \"\"MCP\"\"\"", first);
            Assert.DoesNotContain("\r", first);
        }

        /// <summary>确认文件名包含固定范围并拒绝路径穿越和非 ASCII 分段名。</summary>
        [Fact]
        public void FileNameContract_RejectsUnsafeSegmentNames()
        {
            var firstTime = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var lastTime = firstTime.AddHours(1);

            var fileName = HistoricalBarCsvSerializer.BuildFileName("XAUUSD", "Hour", firstTime, lastTime, "train_01");

            Assert.Equal("XAUUSD_Hour_202401010000_202401010100_train_01.csv", fileName);
            Assert.False(HistoricalBarCsvSerializer.IsValidSegmentName("../train"));
            Assert.False(HistoricalBarCsvSerializer.IsValidSegmentName("训练"));
            Assert.Throws<ArgumentException>(() => HistoricalBarCsvSerializer.BuildFileName("XAUUSD", "Hour", firstTime, lastTime, "../train"));
        }
    }
}
