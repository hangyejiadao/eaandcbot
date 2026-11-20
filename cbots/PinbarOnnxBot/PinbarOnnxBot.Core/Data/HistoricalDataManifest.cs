using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace PinbarOnnxBot.Core.Data
{
    /// <summary>描述一个规范化历史行情快照的可重复性清单。</summary>
    public sealed class HistoricalDataManifest
    {
        /// <summary>初始化不可变历史数据清单。</summary>
        /// <param name="canonicalSymbol">研究契约使用的规范品种名。</param>
        /// <param name="brokerSymbol">cTrader 经纪商实际品种名。</param>
        /// <param name="timeFrame">规范周期名。</param>
        /// <param name="source">行情来源说明。</param>
        /// <param name="rowCount">规范化唯一行数。</param>
        /// <param name="firstOpenTimeUtc">首根 K 线 UTC 开盘时间。</param>
        /// <param name="lastOpenTimeUtc">末根 K 线 UTC 开盘时间。</param>
        /// <param name="utf8ByteCount">规范 CSV 的 UTF-8 字节数。</param>
        /// <param name="sha256">规范 CSV 的小写十六进制 SHA-256。</param>
        public HistoricalDataManifest(
            string canonicalSymbol,
            string brokerSymbol,
            string timeFrame,
            string source,
            int rowCount,
            DateTime firstOpenTimeUtc,
            DateTime lastOpenTimeUtc,
            int utf8ByteCount,
            string sha256)
        {
            CanonicalSymbol = canonicalSymbol;
            BrokerSymbol = brokerSymbol;
            TimeFrame = timeFrame;
            Source = source;
            RowCount = rowCount;
            FirstOpenTimeUtc = firstOpenTimeUtc;
            LastOpenTimeUtc = lastOpenTimeUtc;
            Utf8ByteCount = utf8ByteCount;
            Sha256 = sha256;
        }

        /// <summary>研究契约使用的规范品种名。</summary>
        public string CanonicalSymbol { get; }

        /// <summary>cTrader 经纪商实际品种名。</summary>
        public string BrokerSymbol { get; }

        /// <summary>规范周期名。</summary>
        public string TimeFrame { get; }

        /// <summary>行情来源说明。</summary>
        public string Source { get; }

        /// <summary>规范化唯一行数。</summary>
        public int RowCount { get; }

        /// <summary>首根 K 线 UTC 开盘时间。</summary>
        public DateTime FirstOpenTimeUtc { get; }

        /// <summary>末根 K 线 UTC 开盘时间。</summary>
        public DateTime LastOpenTimeUtc { get; }

        /// <summary>规范 CSV 的 UTF-8 字节数。</summary>
        public int Utf8ByteCount { get; }

        /// <summary>规范 CSV 的小写十六进制 SHA-256。</summary>
        public string Sha256 { get; }
    }

    /// <summary>从 T2.1 规范 CSV 构建历史数据 SHA-256 清单。</summary>
    public static class HistoricalDataManifestBuilder
    {
        /// <summary>规范化行情、序列化 CSV 并计算稳定清单。</summary>
        /// <param name="bars">一个或多个分段产生的历史行情。</param>
        /// <param name="canonicalSymbol">研究契约使用的规范品种名。</param>
        /// <param name="brokerSymbol">cTrader 经纪商实际品种名。</param>
        /// <param name="timeFrame">规范周期名。</param>
        /// <param name="source">行情来源说明。</param>
        /// <returns>包含范围、行数、字节数和 SHA-256 的清单。</returns>
        public static HistoricalDataManifest Build(
            IEnumerable<HistoricalBar> bars,
            string canonicalSymbol,
            string brokerSymbol,
            string timeFrame,
            string source)
        {
            var normalized = HistoricalBarNormalizer.Normalize(bars);
            if (normalized.Count == 0)
                throw new ArgumentException("Cannot build a manifest for an empty dataset.", nameof(bars));

            var csv = HistoricalBarCsvSerializer.Serialize(normalized, canonicalSymbol, brokerSymbol, timeFrame, source);
            var bytes = Encoding.UTF8.GetBytes(csv);
            string hash;
            using (var sha256 = SHA256.Create())
                hash = ToLowerHex(sha256.ComputeHash(bytes));

            return new HistoricalDataManifest(
                canonicalSymbol,
                brokerSymbol,
                timeFrame,
                source,
                normalized.Count,
                normalized[0].OpenTimeUtc,
                normalized[normalized.Count - 1].OpenTimeUtc,
                bytes.Length,
                hash);
        }

        /// <summary>将哈希字节转换为固定小写十六进制文本。</summary>
        /// <param name="bytes">SHA-256 输出字节。</param>
        /// <returns>不含分隔符的小写十六进制文本。</returns>
        private static string ToLowerHex(IReadOnlyList<byte> bytes)
        {
            var builder = new StringBuilder(bytes.Count * 2);
            for (var index = 0; index < bytes.Count; index++)
                builder.Append(bytes[index].ToString("x2"));

            return builder.ToString();
        }
    }
}
