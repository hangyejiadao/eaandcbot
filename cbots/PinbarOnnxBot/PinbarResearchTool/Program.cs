using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Datasets;
using PinbarOnnxBot.Core.Features;

namespace PinbarResearchTool
{
    /// <summary>提供 MCP 分段落盘和 Pinbar 数据集生成命令。</summary>
    internal static class Program
    {
        /// <summary>执行 append-segment 或 generate 命令。</summary>
        /// <param name="args">命令及路径参数。</param>
        /// <returns>成功为 0，参数或运行失败为非零。</returns>
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 3 && args[0] == "append-segment")
                {
                    AppendSegment(args[1], args[2]);
                    return 0;
                }

                if (args.Length == 5 && args[0] == "generate")
                {
                    Generate(args[1], args[2], args[3], double.Parse(args[4], CultureInfo.InvariantCulture));
                    return 0;
                }

                if (args.Length == 5 && args[0] == "generate-segment-dir")
                {
                    GenerateFromSegmentDirectory(args[1], args[2], args[3], double.Parse(args[4], CultureInfo.InvariantCulture), new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                    return 0;
                }

                if (args.Length == 5 && args[0] == "generate-segment-dir-r2")
                {
                    GenerateFromSegmentDirectory(args[1], args[2], args[3], double.Parse(args[4], CultureInfo.InvariantCulture), new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                    return 0;
                }

                if (args.Length == 6 && args[0] == "generate-confirmation-r3")
                {
                    GenerateConfirmationFromSegmentDirectories(
                        args[1],
                        args[2],
                        args[3],
                        args[4],
                        double.Parse(args[5], CultureInfo.InvariantCulture));
                    return 0;
                }

                if (args.Length == 4 && args[0] == "manifest-segment-dir")
                {
                    BuildHistoryManifestFromSegmentDirectory(args[1], args[2], args[3]);
                    return 0;
                }

                if (args.Length == 3 && args[0] == "audit-segment-dir")
                {
                    AuditHistorySegmentDirectory(args[1], args[2]);
                    return 0;
                }

                Console.Error.WriteLine("Usage: append-segment <jsonl> <base64-json> | generate <jsonl> <dataset.csv> <audit.json> <pip-size> | generate-segment-dir[-r2] <dir> <dataset.csv> <audit.json> <pip-size> | generate-confirmation-r3 <history-dir> <confirmation-dir> <dataset.csv> <audit.json> <pip-size> | manifest-segment-dir <dir> <history.csv> <manifest.json> | audit-segment-dir <dir> <audit.json>");
                return 2;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        /// <summary>解析一个 cTrader trendbars 响应并追加为规范 JSONL。</summary>
        /// <param name="outputPath">Git 忽略的原始 JSONL 路径。</param>
        /// <param name="base64Json">UTF-8 trendbars JSON 的 Base64。</param>
        private static void AppendSegment(string outputPath, string base64Json)
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(base64Json));
            var response = JsonSerializer.Deserialize<TrendbarResponse>(json, JsonOptions())
                ?? throw new InvalidDataException("Trendbar response is empty.");
            if (response.Truncated)
                throw new InvalidDataException("Trendbar segment was truncated.");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            using var writer = new StreamWriter(outputPath, true, new UTF8Encoding(false));
            foreach (var bar in response.Bars)
                writer.WriteLine(JsonSerializer.Serialize(bar, JsonOptions()));
        }

        /// <summary>规范化 JSONL、生成模型样本 CSV 并输出审计摘要。</summary>
        /// <param name="inputPath">原始 JSONL 路径。</param>
        /// <param name="datasetPath">生成数据集 CSV 路径。</param>
        /// <param name="auditPath">审计 JSON 路径。</param>
        /// <param name="pipSize">GOLD 经纪商 pip 大小。</param>
        private static void Generate(string inputPath, string datasetPath, string auditPath, double pipSize)
        {
            var rawBars = File.ReadLines(inputPath)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => JsonSerializer.Deserialize<Trendbar>(line, JsonOptions())
                    ?? throw new InvalidDataException("JSONL contains an empty bar."))
                .Select(bar => new HistoricalBar(
                    DateTime.Parse(bar.Timestamp, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal),
                    bar.Open,
                    bar.High,
                    bar.Low,
                    bar.Close,
                    bar.Volume))
                .ToArray();
            GenerateFromBars(rawBars, datasetPath, auditPath, pipSize, new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        }

        /// <summary>读取按月 trendbars JSON 文件并生成数据集与审计。</summary>
        /// <param name="segmentDirectory">只包含月度 JSON 响应的目录。</param>
        /// <param name="datasetPath">生成数据集 CSV 路径。</param>
        /// <param name="auditPath">审计 JSON 路径。</param>
        /// <param name="pipSize">GOLD 经纪商 pip 大小。</param>
        private static void GenerateFromSegmentDirectory(
            string segmentDirectory,
            string datasetPath,
            string auditPath,
            double pipSize,
            DateTime validationStartUtc)
        {
            var rawBars = ReadSegmentDirectory(segmentDirectory);
            GenerateFromBars(rawBars, datasetPath, auditPath, pipSize, validationStartUtc);
        }

        /// <summary>合并预热历史和 2024 行情，生成永久排除污染窗口的 R3 确认集。</summary>
        /// <param name="historyDirectory">2016-2023 月度分段目录。</param>
        /// <param name="confirmationDirectory">2024 月度分段目录。</param>
        /// <param name="datasetPath">生成确认数据集 CSV 路径。</param>
        /// <param name="auditPath">确认数据集审计 JSON 路径。</param>
        /// <param name="pipSize">GOLD 经纪商 pip 大小。</param>
        private static void GenerateConfirmationFromSegmentDirectories(
            string historyDirectory,
            string confirmationDirectory,
            string datasetPath,
            string auditPath,
            double pipSize)
        {
            var rawBars = ReadSegmentDirectory(historyDirectory)
                .Concat(ReadSegmentDirectory(confirmationDirectory))
                .ToArray();
            var bars = HistoricalBarNormalizer.Normalize(rawBars);
            var confirmationStartUtc = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var confirmationEndUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var excludedStartUtc = new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Utc);
            var excludedEndUtc = new DateTime(2024, 1, 6, 0, 0, 0, DateTimeKind.Utc);
            var generation = PinbarDatasetGenerator.GenerateConfirmation(
                bars,
                pipSize,
                confirmationStartUtc,
                confirmationEndUtc,
                excludedStartUtc,
                excludedEndUtc);
            var audit = PinbarDatasetAuditor.Audit(generation.Samples);

            WriteDataset(datasetPath, generation.Samples);
            var summary = new
            {
                raw_rows = rawBars.Length,
                normalized_rows = bars.Count,
                candidates = generation.CandidateCount,
                bullish_candidates = generation.BullishCandidateCount,
                bearish_candidates = generation.BearishCandidateCount,
                included_samples = generation.Samples.Count,
                excluded_contamination = generation.ExcludedContaminationCount,
                excluded_non_entry = generation.ExcludedNonEntryCount,
                excluded_insufficient = generation.ExcludedInsufficientCount,
                excluded_boundary_crossing = generation.ExcludedBoundaryCrossingCount,
                duplicate_signals = audit.DuplicateSignalCount,
                non_finite_samples = audit.NonFiniteSampleCount,
                overlapping_events = audit.OverlappingEventCount,
                by_direction = generation.Samples.GroupBy(sample => sample.Direction.ToString())
                    .ToDictionary(group => group.Key, group => group.Count()),
                by_outcome = generation.Samples.GroupBy(sample => sample.Outcome.ToString())
                    .ToDictionary(group => group.Key, group => group.Count()),
                profitable = generation.Samples.Count(sample => sample.IsProfitable),
                unprofitable = generation.Samples.Count(sample => !sample.IsProfitable),
                first_signal_utc = generation.Samples.Min(sample => sample.SignalTimeUtc),
                last_signal_utc = generation.Samples.Max(sample => sample.SignalTimeUtc),
                feature_version = PinbarFeatureSchema.Version,
                confirmation_start_utc = confirmationStartUtc,
                confirmation_end_exclusive_utc = confirmationEndUtc,
                excluded_start_utc = excludedStartUtc,
                excluded_end_exclusive_utc = excludedEndUtc,
                target = "net_r > 0",
                final_test_included = false
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(auditPath))!);
            File.WriteAllText(auditPath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }

        /// <summary>规范化月度分段并输出历史 CSV 与 SHA-256 清单。</summary>
        /// <param name="segmentDirectory">月度 MCP JSON 目录。</param>
        /// <param name="csvPath">Git 忽略的规范历史 CSV。</param>
        /// <param name="manifestPath">运行目录内的机器可读清单。</param>
        private static void BuildHistoryManifestFromSegmentDirectory(string segmentDirectory, string csvPath, string manifestPath)
        {
            var rawBars = ReadSegmentDirectory(segmentDirectory);
            var normalized = HistoricalBarNormalizer.Normalize(rawBars);
            var csv = HistoricalBarCsvSerializer.Serialize(normalized, "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP");
            var manifest = HistoricalDataManifestBuilder.Build(normalized, "XAUUSD", "GOLD", "Hour", "cTrader Desktop MCP");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(csvPath))!);
            File.WriteAllText(csvPath, csv, new UTF8Encoding(false));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(manifestPath))!);
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
            {
                manifest_version = "pinbar-history-r2-v1",
                serializer_contract = "HistoricalBarCsvSerializer/v1",
                canonical_symbol = manifest.CanonicalSymbol,
                broker_symbol = manifest.BrokerSymbol,
                timeframe = manifest.TimeFrame,
                source = manifest.Source,
                raw_rows = rawBars.Count,
                normalized_rows = manifest.RowCount,
                first_open_time_utc = manifest.FirstOpenTimeUtc,
                last_open_time_utc = manifest.LastOpenTimeUtc,
                utf8_byte_count = manifest.Utf8ByteCount,
                sha256 = manifest.Sha256,
                segment_count = Directory.GetFiles(segmentDirectory, "*.json", SearchOption.TopDirectoryOnly).Length,
                final_test_included = false
            }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }

        /// <summary>审计月度分段中的结构、重复一致性、零波幅和时间缺口。</summary>
        /// <param name="segmentDirectory">月度 MCP JSON 目录。</param>
        /// <param name="auditPath">机器可读审计 JSON。</param>
        private static void AuditHistorySegmentDirectory(string segmentDirectory, string auditPath)
        {
            var rawBars = ReadSegmentDirectory(segmentDirectory);
            var normalized = HistoricalBarNormalizer.Normalize(rawBars);
            var audit = HistoricalBarAuditor.Audit(rawBars);
            var conflictingDuplicates = rawBars
                .GroupBy(bar => bar.OpenTimeUtc)
                .Count(group => group.Select(BarSignature).Distinct(StringComparer.Ordinal).Count() > 1);
            var zeroRange = normalized
                .Where(bar => bar.High == bar.Low)
                .Select(bar => new { time_utc = bar.OpenTimeUtc, price = bar.High, tick_volume = bar.TickVolume })
                .ToArray();
            var reviewGaps = audit.Gaps
                .Where(gap => gap.Kind == HistoricalBarGapKind.RequiresCalendarReview)
                .Select(gap => new
                {
                    previous_utc = gap.PreviousOpenTimeUtc,
                    next_utc = gap.NextOpenTimeUtc,
                    duration_hours = gap.DurationHours
                })
                .ToArray();

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(auditPath))!);
            File.WriteAllText(auditPath, JsonSerializer.Serialize(new
            {
                raw_rows = audit.RowCount,
                unique_rows = audit.UniqueRowCount,
                duplicate_timestamps = audit.DuplicateCount,
                conflicting_duplicate_timestamps = conflictingDuplicates,
                out_of_order_pairs = audit.OutOfOrderCount,
                non_finite_rows = audit.NonFiniteCount,
                invalid_ohlc_rows = audit.InvalidOhlcCount,
                negative_tick_volume_rows = audit.NegativeTickVolumeCount,
                zero_range_rows = audit.ZeroRangeCount,
                zero_range = zeroRange,
                scheduled_session_breaks = audit.Gaps.Count(gap => gap.Kind == HistoricalBarGapKind.ScheduledSessionBreak),
                weekend_or_extended_closures = audit.Gaps.Count(gap => gap.Kind == HistoricalBarGapKind.WeekendOrExtendedClosure),
                requires_calendar_review = reviewGaps.Length,
                review_gaps = reviewGaps
            }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }

        /// <summary>建立一根行情的逐字段一致性签名。</summary>
        /// <param name="bar">待比较 K 线。</param>
        /// <returns>InvariantCulture 字段签名。</returns>
        private static string BarSignature(HistoricalBar bar)
        {
            return string.Join("|", new[]
            {
                bar.Open.ToString("R", CultureInfo.InvariantCulture),
                bar.High.ToString("R", CultureInfo.InvariantCulture),
                bar.Low.ToString("R", CultureInfo.InvariantCulture),
                bar.Close.ToString("R", CultureInfo.InvariantCulture),
                bar.TickVolume.ToString(CultureInfo.InvariantCulture)
            });
        }

        /// <summary>读取并验证一个目录中的全部月度 MCP trendbars 响应。</summary>
        /// <param name="segmentDirectory">只包含月度 JSON 响应的目录。</param>
        /// <returns>按文件名读取的原始历史 K 线。</returns>
        private static IReadOnlyList<HistoricalBar> ReadSegmentDirectory(string segmentDirectory)
        {
            return Directory.GetFiles(segmentDirectory, "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => JsonSerializer.Deserialize<TrendbarResponse>(File.ReadAllText(path), JsonOptions())
                    ?? throw new InvalidDataException("Trendbar response is empty: " + path))
                .SelectMany(response => response.Truncated
                    ? throw new InvalidDataException("Trendbar segment was truncated.")
                    : response.Bars)
                .Select(bar => new HistoricalBar(
                    DateTime.Parse(bar.Timestamp, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal),
                    bar.Open,
                    bar.High,
                    bar.Low,
                    bar.Close,
                    bar.Volume))
                .ToArray();
        }

        /// <summary>从内存历史行情生成规范数据集与审计摘要。</summary>
        /// <param name="rawBars">可能按分段重叠的原始行情。</param>
        /// <param name="datasetPath">生成数据集 CSV 路径。</param>
        /// <param name="auditPath">审计 JSON 路径。</param>
        /// <param name="pipSize">GOLD 经纪商 pip 大小。</param>
        private static void GenerateFromBars(
            IReadOnlyCollection<HistoricalBar> rawBars,
            string datasetPath,
            string auditPath,
            double pipSize,
            DateTime validationStartUtc)
        {
            var bars = HistoricalBarNormalizer.Normalize(rawBars);
            var finalTestStartUtc = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var generation = PinbarDatasetGenerator.Generate(bars, pipSize, validationStartUtc, finalTestStartUtc);
            var audit = PinbarDatasetAuditor.Audit(generation.Samples);

            WriteDataset(datasetPath, generation.Samples);

            var summary = new
            {
                raw_rows = rawBars.Count,
                normalized_rows = bars.Count,
                candidates = generation.CandidateCount,
                train_candidates = generation.TrainCandidateCount,
                validation_candidates = generation.ValidationCandidateCount,
                included_samples = generation.Samples.Count,
                excluded_non_entry = generation.ExcludedNonEntryCount,
                excluded_insufficient = generation.ExcludedInsufficientCount,
                excluded_boundary_crossing = generation.ExcludedBoundaryCrossingCount,
                duplicate_signals = audit.DuplicateSignalCount,
                non_finite_samples = audit.NonFiniteSampleCount,
                split_boundary_violations = audit.SplitBoundaryViolationCount,
                overlapping_events = audit.OverlappingEventCount,
                zero_variance_feature_indexes = audit.ZeroVarianceFeatureIndexes,
                by_split = generation.Samples.GroupBy(sample => sample.Split.ToString())
                    .ToDictionary(group => group.Key, group => group.Count()),
                by_direction = generation.Samples.GroupBy(sample => sample.Direction.ToString())
                    .ToDictionary(group => group.Key, group => group.Count()),
                by_outcome = generation.Samples.GroupBy(sample => sample.Outcome.ToString())
                    .ToDictionary(group => group.Key, group => group.Count()),
                profitable = generation.Samples.Count(sample => sample.IsProfitable),
                unprofitable = generation.Samples.Count(sample => !sample.IsProfitable),
                first_signal_utc = generation.Samples.Min(sample => sample.SignalTimeUtc),
                last_signal_utc = generation.Samples.Max(sample => sample.SignalTimeUtc),
                feature_version = PinbarFeatureSchema.Version,
                validation_start_utc = validationStartUtc,
                final_test_start_utc = finalTestStartUtc,
                target = "net_r > 0",
                final_test_included = false
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(auditPath))!);
            File.WriteAllText(auditPath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }

        /// <summary>按冻结 v1 特征顺序写入确定性数据集 CSV。</summary>
        /// <param name="datasetPath">输出 CSV 路径。</param>
        /// <param name="samples">按信号时间写出的样本。</param>
        private static void WriteDataset(string datasetPath, IReadOnlyList<PinbarDatasetSample> samples)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(datasetPath))!);
            using var writer = new StreamWriter(datasetPath, false, new UTF8Encoding(false));
            writer.Write("signal_id,signal_time_utc,event_end_time_utc,direction,split,outcome,net_r,is_profitable");
            foreach (var name in PinbarFeatureSchema.OrderedNames)
                writer.Write("," + name);
            writer.WriteLine();

            foreach (var sample in samples.OrderBy(sample => sample.SignalTimeUtc))
            {
                writer.Write(string.Join(",", new[]
                {
                    sample.SignalId,
                    sample.SignalTimeUtc.ToString("O", CultureInfo.InvariantCulture),
                    sample.EventEndTimeUtc.ToString("O", CultureInfo.InvariantCulture),
                    sample.Direction.ToString(),
                    sample.Split.ToString(),
                    sample.Outcome.ToString(),
                    sample.NetR.ToString("R", CultureInfo.InvariantCulture),
                    sample.IsProfitable ? "1" : "0"
                }));
                foreach (var value in sample.Features.Values)
                    writer.Write("," + value.ToString("R", CultureInfo.InvariantCulture));
                writer.WriteLine();
            }
        }

        /// <summary>建立接受 snake_case 与大小写不敏感字段的 JSON 配置。</summary>
        /// <returns>trendbars 响应反序列化配置。</returns>
        private static JsonSerializerOptions JsonOptions()
        {
            return new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        }

        /// <summary>映射 cTrader MCP trendbars 响应。</summary>
        private sealed class TrendbarResponse
        {
            /// <summary>返回的行情列表。</summary>
            public Trendbar[] Bars { get; set; } = Array.Empty<Trendbar>();

            /// <summary>服务端是否因上限截断。</summary>
            public bool Truncated { get; set; }
        }

        /// <summary>映射单根 cTrader MCP trendbar。</summary>
        private sealed class Trendbar
        {
            /// <summary>UTC 时间戳。</summary>
            public string Timestamp { get; set; } = string.Empty;

            /// <summary>开盘价。</summary>
            public double Open { get; set; }

            /// <summary>最高价。</summary>
            public double High { get; set; }

            /// <summary>最低价。</summary>
            public double Low { get; set; }

            /// <summary>收盘价。</summary>
            public double Close { get; set; }

            /// <summary>tick volume。</summary>
            public long Volume { get; set; }
        }
    }
}
