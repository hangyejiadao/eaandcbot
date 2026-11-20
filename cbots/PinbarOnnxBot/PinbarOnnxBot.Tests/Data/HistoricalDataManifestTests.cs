using System;
using PinbarOnnxBot.Core.Data;
using Xunit;

namespace PinbarOnnxBot.Tests.Data
{
    /// <summary>验证行情清单的 SHA-256 可重复性和变更敏感性。</summary>
    public sealed class HistoricalDataManifestTests
    {
        /// <summary>确认相同规范化内容不受分段顺序和重复边界影响。</summary>
        [Fact]
        public void Build_IsStableAcrossOrderAndDuplicateBoundaries()
        {
            var firstTime = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var firstBar = new HistoricalBar(firstTime, 1, 2, 0.5, 1.5, 10);
            var secondBar = new HistoricalBar(firstTime.AddHours(1), 2, 3, 1, 2.5, 20);

            var first = HistoricalDataManifestBuilder.Build(
                new[] { firstBar, secondBar }, "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP");
            var second = HistoricalDataManifestBuilder.Build(
                new[] { secondBar, firstBar, secondBar }, "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP");

            Assert.Equal(first.Sha256, second.Sha256);
            Assert.Equal(first.Utf8ByteCount, second.Utf8ByteCount);
            Assert.Equal(2, first.RowCount);
            Assert.Equal(firstTime, first.FirstOpenTimeUtc);
            Assert.Equal(firstTime.AddHours(1), first.LastOpenTimeUtc);
        }

        /// <summary>确认价格或来源元数据变化会改变规范 CSV 哈希。</summary>
        [Fact]
        public void Build_ChangesHashWhenContentOrMetadataChanges()
        {
            var time = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var original = HistoricalDataManifestBuilder.Build(
                new[] { new HistoricalBar(time, 1, 2, 0.5, 1.5, 10) },
                "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP");
            var changedPrice = HistoricalDataManifestBuilder.Build(
                new[] { new HistoricalBar(time, 1, 2, 0.5, 1.6, 10) },
                "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP");
            var changedSource = HistoricalDataManifestBuilder.Build(
                new[] { new HistoricalBar(time, 1, 2, 0.5, 1.5, 10) },
                "XAUUSD", "GOLD", "Hour", "other source");

            Assert.NotEqual(original.Sha256, changedPrice.Sha256);
            Assert.NotEqual(original.Sha256, changedSource.Sha256);
            Assert.Equal(64, original.Sha256.Length);
        }
    }
}
