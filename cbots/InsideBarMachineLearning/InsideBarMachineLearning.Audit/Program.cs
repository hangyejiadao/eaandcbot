using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using CsvHelper;
using InsideBarMachineLearning.Core.Dataset;
using InsideBarMachineLearning.Core.Features;

namespace InsideBarMachineLearning.Audit
{
    /// <summary>审计 H1 市场数据和当前 FeatureSchema/LabelVersion 数据集质量。</summary>
    internal static class Program
    {
        /// <summary>运行结构、重复、缺失、边界和时间切分审计并生成报告。</summary>
        /// <param name="args">依次为 H1 CSV、样本 CSV、JSON 报告和 Markdown 报告。</param>
        /// <returns>无高严重度错误时返回 0，否则返回 1。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 4)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.Audit <h1.csv> <dataset.csv> <report.json> <report.md>");
                return 2;
            }

            try
            {
                var h1Path = Path.GetFullPath(args[0]);
                var datasetPath = Path.GetFullPath(args[1]);
                var audit = AuditFiles(h1Path, datasetPath);
                WriteReports(Path.GetFullPath(args[2]), Path.GetFullPath(args[3]), audit);
                Console.WriteLine("Audit completed. Errors={0}, Warnings={1}, Samples={2}", audit.Errors.Count, audit.Warnings.Count, audit.SampleCount);
                return audit.Errors.Count == 0 ? 0 : 1;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        /// <summary>执行 H1 数据和样本数据的完整静态审计。</summary>
        /// <param name="h1Path">处理后 H1 CSV。</param>
        /// <param name="datasetPath">生成的样本 CSV。</param>
        /// <returns>审计统计、错误和警告。</returns>
        private static AuditResult AuditFiles(string h1Path, string datasetPath)
        {
            var result = new AuditResult
            {
                H1Sha256 = ComputeSha256(h1Path),
                DatasetSha256 = ComputeSha256(datasetPath)
            };

            AuditH1(h1Path, result);
            AuditDataset(datasetPath, result);
            return result;
        }

        /// <summary>检查 H1 时间顺序、重复、月份覆盖和异常缺口。</summary>
        /// <param name="path">H1 CSV 路径。</param>
        /// <param name="result">累积审计结果。</param>
        private static void AuditH1(string path, AuditResult result)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();

            DateTime? previous = null;
            var timestamps = new HashSet<DateTime>();
            var months = new HashSet<string>(StringComparer.Ordinal);
            while (csv.Read())
            {
                var time = DateTime.Parse(csv.GetField("TimeUtc")!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                result.H1BarCount++;
                months.Add(time.ToString("yyyy-MM", CultureInfo.InvariantCulture));

                if (!timestamps.Add(time))
                    result.Errors.Add("Duplicate H1 timestamp: " + time.ToString("O"));
                if (previous.HasValue && time <= previous.Value)
                    result.Errors.Add("H1 timestamps are not strictly increasing at " + time.ToString("O"));
                if (previous.HasValue && time - previous.Value > TimeSpan.FromHours(72))
                {
                    result.LongGapCount++;
                    result.MaximumGapHours = Math.Max(result.MaximumGapHours, (time - previous.Value).TotalHours);
                }

                ValidatePositivePrice(csv, "Open", result);
                ValidatePositivePrice(csv, "High", result);
                ValidatePositivePrice(csv, "Low", result);
                ValidatePositivePrice(csv, "Close", result);
                previous = time;
            }

            result.MonthCount = months.Count;
            if (months.Count != 96)
                result.Warnings.Add("Expected 96 calendar months for 2018-2025, found " + months.Count + ".");
            if (result.LongGapCount > 0)
                result.Warnings.Add(result.LongGapCount + " H1 gaps exceed 72 hours; maximum gap is " + result.MaximumGapHours.ToString("F1", CultureInfo.InvariantCulture) + " hours.");
        }

        /// <summary>检查样本字段、特征有限值、标签一致性、重复和切分边界。</summary>
        /// <param name="path">样本 CSV 路径。</param>
        /// <param name="result">累积审计结果。</param>
        private static void AuditDataset(string path, AuditResult result)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var headers = new HashSet<string>(csv.HeaderRecord ?? Array.Empty<string>(), StringComparer.Ordinal);
            foreach (var feature in FeatureSchema.GetNames())
            {
                if (!headers.Contains(feature))
                    result.Errors.Add("Missing feature column: " + feature);
            }
            foreach (var field in new[] { "net_r", "mfe_r", "mae_r", "trade_outcome" })
            {
                if (!headers.Contains(field))
                    result.Errors.Add("Missing label column: " + field);
            }

            var identities = new HashSet<string>(StringComparer.Ordinal);
            while (csv.Read())
            {
                result.SampleCount++;
                var identity = csv.GetField("signal_identity") ?? string.Empty;
                if (!identities.Add(identity))
                    result.Errors.Add("Duplicate signal identity: " + identity);

                var schema = csv.GetField("feature_schema_version");
                var labelVersion = csv.GetField("label_version");
                if (schema != FeatureSchema.Version)
                    result.Errors.Add("Unexpected feature schema: " + schema);
                if (labelVersion != InsideBarSample.LabelVersion)
                    result.Errors.Add("Unexpected label version: " + labelVersion);

                var insideTime = DateTime.Parse(csv.GetField("inside_time_utc")!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                var split = csv.GetField("dataset_split") ?? string.Empty;
                var expectedSplit = insideTime.Year <= 2022 ? "train" : (insideTime.Year == 2023 ? "validation" : "final_test");
                if (split != expectedSplit)
                    result.Errors.Add("Incorrect dataset split for " + identity);
                Increment(result.SplitCounts, split);

                if (IsWithinPurgeWindow(insideTime))
                    result.PurgeBoundarySampleCount++;

                foreach (var feature in FeatureSchema.GetNames())
                {
                    var value = csv.GetField<double>(feature);
                    if (double.IsNaN(value) || double.IsInfinity(value))
                        result.Errors.Add("Non-finite feature " + feature + " for " + identity);
                    else
                        result.GetFeatureStatistic(feature).Add(value);
                }

                var compression = csv.GetField<double>("compression_ratio");
                if (compression <= 0 || compression >= 1)
                    result.Errors.Add("Compression ratio outside (0,1) for " + identity);
                ValidateZeroToOne(csv, "prior_inside_frequency_20", identity, result);
                ValidateZeroToOne(csv, "inside_close_in_mother", identity, result);
                ValidateZeroToOne(csv, "mother_close_location", identity, result);

                var quality = csv.GetField("label_quality") ?? string.Empty;
                var direction = csv.GetField("direction_label") ?? string.Empty;
                Increment(result.LabelQualityCounts, quality);
                if (quality == "Valid" && string.IsNullOrEmpty(direction))
                    result.Errors.Add("Valid sample has no direction label: " + identity);
                if (quality != "Valid" && !string.IsNullOrEmpty(direction))
                    result.Errors.Add("Invalid-quality sample has a direction label: " + identity);
                if (!string.IsNullOrEmpty(direction))
                    Increment(result.DirectionCounts, direction);

                var tradeOutcome = csv.GetField("trade_outcome") ?? string.Empty;
                var netRText = csv.GetField("net_r");
                var mfeText = csv.GetField("mfe_r");
                var maeText = csv.GetField("mae_r");
                var hasTrade = tradeOutcome == "Win" || tradeOutcome == "Loss" || tradeOutcome == "TimeExit";
                if (hasTrade)
                {
                    ValidateFiniteLabel(netRText, "net_r", identity, result, allowNegative: true);
                    ValidateFiniteLabel(mfeText, "mfe_r", identity, result, allowNegative: false);
                    ValidateFiniteLabel(maeText, "mae_r", identity, result, allowNegative: false);
                }
                else if (!string.IsNullOrWhiteSpace(mfeText) || !string.IsNullOrWhiteSpace(maeText))
                {
                    result.Errors.Add("Non-trade sample has excursion labels: " + identity);
                }

                var eligible = csv.GetField<bool>("is_baseline_eligible");
                if (eligible)
                    result.EligibleCount++;
            }

            if (result.PurgeBoundarySampleCount > 0)
                result.Warnings.Add(result.PurgeBoundarySampleCount + " samples fall within 15 hours before a split boundary and must be purged before modeling.");

            foreach (var statistic in result.FeatureStatistics)
            {
                if (statistic.Value.Count != result.SampleCount)
                    result.Errors.Add("Feature count mismatch for " + statistic.Key);
                if (statistic.Value.Maximum - statistic.Value.Minimum <= 1e-12)
                    result.Errors.Add("Feature has zero variance: " + statistic.Key);
            }
        }

        /// <summary>验证回归标签存在、有限并符合符号边界。</summary>
        /// <param name="text">标签文本。</param>
        /// <param name="field">标签字段名。</param>
        /// <param name="identity">样本事件标识。</param>
        /// <param name="result">累积审计结果。</param>
        /// <param name="allowNegative">是否允许负值。</param>
        private static void ValidateFiniteLabel(
            string? text,
            string field,
            string identity,
            AuditResult result,
            bool allowNegative)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                double.IsNaN(value) ||
                double.IsInfinity(value) ||
                (!allowNegative && value < 0))
            {
                result.Errors.Add("Invalid " + field + " for " + identity);
            }
        }

        /// <summary>验证指定价格字段为有限正数。</summary>
        /// <param name="csv">当前 CSV 读取器。</param>
        /// <param name="field">价格字段名。</param>
        /// <param name="result">累积审计结果。</param>
        private static void ValidatePositivePrice(CsvReader csv, string field, AuditResult result)
        {
            var value = csv.GetField<double>(field);
            if (value <= 0 || double.IsNaN(value) || double.IsInfinity(value))
                result.Errors.Add("Invalid H1 price in field " + field + ".");
        }

        /// <summary>验证样本比例字段位于 0 到 1。</summary>
        /// <param name="csv">当前 CSV 读取器。</param>
        /// <param name="field">比例字段名。</param>
        /// <param name="identity">事件标识。</param>
        /// <param name="result">累积审计结果。</param>
        private static void ValidateZeroToOne(CsvReader csv, string field, string identity, AuditResult result)
        {
            var value = csv.GetField<double>(field);
            if (value < -1e-10 || value > 1 + 1e-10)
                result.Errors.Add(field + " outside [0,1] for " + identity);
        }

        /// <summary>判断样本是否位于训练/验证或验证/测试边界前 15 小时。</summary>
        /// <param name="timeUtc">样本 UTC 时间。</param>
        /// <returns>需要 purge 时返回 true。</returns>
        private static bool IsWithinPurgeWindow(DateTime timeUtc)
        {
            var boundaries = new[]
            {
                new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            };

            return boundaries.Any(boundary => timeUtc < boundary && timeUtc >= boundary.AddHours(-15));
        }

        /// <summary>计算文件 SHA-256。</summary>
        /// <param name="path">文件路径。</param>
        /// <returns>大写十六进制哈希。</returns>
        private static string ComputeSha256(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }

        /// <summary>增加字典中的分类计数。</summary>
        /// <param name="counts">分类计数字典。</param>
        /// <param name="key">分类名称。</param>
        private static void Increment(IDictionary<string, int> counts, string key)
        {
            counts[key] = counts.TryGetValue(key, out var value) ? value + 1 : 1;
        }

        /// <summary>写出 JSON 和 Markdown 审计报告。</summary>
        /// <param name="jsonPath">JSON 路径。</param>
        /// <param name="markdownPath">Markdown 路径。</param>
        /// <param name="audit">审计结果。</param>
        private static void WriteReports(string jsonPath, string markdownPath, AuditResult audit)
        {
            EnsureParentDirectory(jsonPath);
            EnsureParentDirectory(markdownPath);
            File.WriteAllText(jsonPath, JsonSerializer.Serialize(audit, new JsonSerializerOptions { WriteIndented = true }));

            var lines = new List<string>
            {
                "# Inside Bar ML 数据质量审计",
                string.Empty,
                "- H1 Bars：" + audit.H1BarCount,
                "- 月份覆盖：" + audit.MonthCount,
                "- 超过72小时缺口：" + audit.LongGapCount,
                "- 最大缺口小时：" + audit.MaximumGapHours.ToString("F1", CultureInfo.InvariantCulture),
                "- 样本：" + audit.SampleCount,
                "- 基线可用样本：" + audit.EligibleCount,
                "- 边界 purge 样本：" + audit.PurgeBoundarySampleCount,
                "- 高严重度错误：" + audit.Errors.Count,
                "- 警告：" + audit.Warnings.Count,
                "- H1 SHA-256：`" + audit.H1Sha256 + "`",
                "- Dataset SHA-256：`" + audit.DatasetSha256 + "`",
                string.Empty,
                "## 方向分布",
                string.Empty
            };
            lines.AddRange(audit.DirectionCounts.OrderBy(item => item.Key).Select(item => "- " + item.Key + "：" + item.Value));
            lines.Add(string.Empty);
            lines.Add("## 标签质量");
            lines.Add(string.Empty);
            lines.AddRange(audit.LabelQualityCounts.OrderBy(item => item.Key).Select(item => "- " + item.Key + "：" + item.Value));
            lines.Add(string.Empty);
            lines.Add("## 特征范围");
            lines.Add(string.Empty);
            lines.AddRange(audit.FeatureStatistics.OrderBy(item => item.Key).Select(item =>
                "- " + item.Key + "：min=" + item.Value.Minimum.ToString("G6", CultureInfo.InvariantCulture) +
                "，max=" + item.Value.Maximum.ToString("G6", CultureInfo.InvariantCulture) +
                "，mean=" + item.Value.Mean.ToString("G6", CultureInfo.InvariantCulture)));
            lines.Add(string.Empty);
            lines.Add("## 警告");
            lines.Add(string.Empty);
            lines.AddRange(audit.Warnings.Count == 0 ? new[] { "- 无" } : audit.Warnings.Select(item => "- " + item));
            lines.Add(string.Empty);
            lines.Add("## 错误");
            lines.Add(string.Empty);
            lines.AddRange(audit.Errors.Count == 0 ? new[] { "- 无" } : audit.Errors.Select(item => "- " + item));
            File.WriteAllLines(markdownPath, lines);
        }

        /// <summary>确保报告父目录存在。</summary>
        /// <param name="path">报告路径。</param>
        private static void EnsureParentDirectory(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
        }

        /// <summary>保存自动数据审计结果。</summary>
        private sealed class AuditResult
        {
            /// <summary>H1 文件哈希。</summary>
            public string H1Sha256 { get; set; } = string.Empty;

            /// <summary>数据集文件哈希。</summary>
            public string DatasetSha256 { get; set; } = string.Empty;

            /// <summary>H1 Bar 数量。</summary>
            public int H1BarCount { get; set; }

            /// <summary>覆盖月份数量。</summary>
            public int MonthCount { get; set; }

            /// <summary>超过 72 小时的时间缺口数量。</summary>
            public int LongGapCount { get; set; }

            /// <summary>最长 H1 数据缺口小时数。</summary>
            public double MaximumGapHours { get; set; }

            /// <summary>样本数量。</summary>
            public int SampleCount { get; set; }

            /// <summary>基线可建立样本数量。</summary>
            public int EligibleCount { get; set; }

            /// <summary>需要在切分边界 purge 的样本数量。</summary>
            public int PurgeBoundarySampleCount { get; set; }

            /// <summary>数据集分组计数。</summary>
            public Dictionary<string, int> SplitCounts { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

            /// <summary>方向标签计数。</summary>
            public Dictionary<string, int> DirectionCounts { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

            /// <summary>标签质量计数。</summary>
            public Dictionary<string, int> LabelQualityCounts { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

            /// <summary>每个特征的范围和均值统计。</summary>
            public Dictionary<string, FeatureStatistic> FeatureStatistics { get; } = new Dictionary<string, FeatureStatistic>(StringComparer.Ordinal);

            /// <summary>高严重度错误。</summary>
            public List<string> Errors { get; } = new List<string>();

            /// <summary>非阻塞警告。</summary>
            public List<string> Warnings { get; } = new List<string>();

            /// <summary>取得或创建指定特征的统计器。</summary>
            /// <param name="featureName">特征名称。</param>
            /// <returns>特征统计器。</returns>
            public FeatureStatistic GetFeatureStatistic(string featureName)
            {
                if (!FeatureStatistics.TryGetValue(featureName, out var statistic))
                {
                    statistic = new FeatureStatistic();
                    FeatureStatistics.Add(featureName, statistic);
                }

                return statistic;
            }
        }

        /// <summary>在线累计一个特征的数量、最小值、最大值和均值。</summary>
        private sealed class FeatureStatistic
        {
            private double _sum;

            /// <summary>有效特征值数量。</summary>
            public int Count { get; private set; }

            /// <summary>最小特征值。</summary>
            public double Minimum { get; private set; } = double.PositiveInfinity;

            /// <summary>最大特征值。</summary>
            public double Maximum { get; private set; } = double.NegativeInfinity;

            /// <summary>特征算术平均。</summary>
            public double Mean
            {
                get { return Count == 0 ? double.NaN : _sum / Count; }
            }

            /// <summary>加入一个有限特征值。</summary>
            /// <param name="value">特征值。</param>
            public void Add(double value)
            {
                Count++;
                _sum += value;
                Minimum = Math.Min(Minimum, value);
                Maximum = Math.Max(Maximum, value);
            }
        }
    }
}
