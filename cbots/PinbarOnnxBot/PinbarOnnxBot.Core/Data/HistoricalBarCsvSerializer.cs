using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PinbarOnnxBot.Core.Data
{
    /// <summary>以确定性的 UTF-8 CSV 契约序列化规范化历史行情。</summary>
    public static class HistoricalBarCsvSerializer
    {
        private const string Header = "open_time_utc,open,high,low,close,tick_volume,canonical_symbol,broker_symbol,timeframe,source";

        /// <summary>生成按 UTC 时间去重升序的 CSV 文本，并固定使用 LF 换行。</summary>
        /// <param name="bars">一个或多个分段产生的历史行情。</param>
        /// <param name="canonicalSymbol">研究契约使用的规范品种名。</param>
        /// <param name="brokerSymbol">cTrader 经纪商实际品种名。</param>
        /// <param name="timeFrame">规范周期名。</param>
        /// <param name="source">行情来源说明。</param>
        /// <returns>包含表头且输出顺序确定的 CSV 文本。</returns>
        public static string Serialize(
            IEnumerable<HistoricalBar> bars,
            string canonicalSymbol,
            string brokerSymbol,
            string timeFrame,
            string source)
        {
            ValidateMetadata(canonicalSymbol, nameof(canonicalSymbol));
            ValidateMetadata(brokerSymbol, nameof(brokerSymbol));
            ValidateMetadata(timeFrame, nameof(timeFrame));
            ValidateMetadata(source, nameof(source));

            var normalized = HistoricalBarNormalizer.Normalize(bars);
            var builder = new StringBuilder();
            builder.Append(Header).Append('\n');

            foreach (var bar in normalized)
            {
                builder.Append(bar.OpenTimeUtc.ToString("O", CultureInfo.InvariantCulture)).Append(',')
                    .Append(bar.Open.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(bar.High.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(bar.Low.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(bar.Close.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(bar.TickVolume.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(Escape(canonicalSymbol)).Append(',')
                    .Append(Escape(brokerSymbol)).Append(',')
                    .Append(Escape(timeFrame)).Append(',')
                    .Append(Escape(source)).Append('\n');
            }

            return builder.ToString();
        }

        /// <summary>建立不含路径字符的确定性历史行情文件名。</summary>
        /// <param name="canonicalSymbol">研究契约使用的规范品种名。</param>
        /// <param name="timeFrame">规范周期名。</param>
        /// <param name="firstOpenTimeUtc">分段首根 K 线 UTC 开盘时间。</param>
        /// <param name="lastOpenTimeUtc">分段末根 K 线 UTC 开盘时间。</param>
        /// <param name="segmentName">用户提供的安全分段名。</param>
        /// <returns>包含品种、周期、范围和分段名的 CSV 文件名。</returns>
        public static string BuildFileName(
            string canonicalSymbol,
            string timeFrame,
            DateTime firstOpenTimeUtc,
            DateTime lastOpenTimeUtc,
            string segmentName)
        {
            if (!IsValidSegmentName(segmentName))
                throw new ArgumentException("Segment name contains unsupported characters.", nameof(segmentName));

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}_{1}_{2}_{3}_{4}.csv",
                canonicalSymbol,
                timeFrame,
                firstOpenTimeUtc.ToUniversalTime().ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture),
                lastOpenTimeUtc.ToUniversalTime().ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture),
                segmentName);
        }

        /// <summary>验证分段名不会形成路径或文件名注入。</summary>
        /// <param name="segmentName">用户提供的分段标识。</param>
        /// <returns>名称非空且只包含 ASCII 字母、数字、短横线和下划线时返回 true。</returns>
        public static bool IsValidSegmentName(string segmentName)
        {
            return !string.IsNullOrWhiteSpace(segmentName)
                && segmentName.Length <= 64
                && segmentName.All(character =>
                    character >= 'a' && character <= 'z'
                    || character >= 'A' && character <= 'Z'
                    || character >= '0' && character <= '9'
                    || character == '-'
                    || character == '_');
        }

        /// <summary>拒绝缺失的来源元数据。</summary>
        /// <param name="value">待验证字段值。</param>
        /// <param name="parameterName">异常使用的参数名。</param>
        private static void ValidateMetadata(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Export metadata cannot be empty.", parameterName);
        }

        /// <summary>按 RFC 4180 规则转义可能包含逗号、引号或换行的文本字段。</summary>
        /// <param name="value">待写入 CSV 的文本。</param>
        /// <returns>无需转义时返回原文，否则返回双引号包裹的转义文本。</returns>
        private static string Escape(string value)
        {
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
                return value;

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
