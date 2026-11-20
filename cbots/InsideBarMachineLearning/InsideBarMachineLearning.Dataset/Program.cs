using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CsvHelper;
using CsvHelper.Configuration;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Dataset;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Features;
using InsideBarMachineLearning.Core.Patterns;

namespace InsideBarMachineLearning.Dataset
{
    /// <summary>从 cTrader MCP GOLD H1 CSV 生成 feature-schema-v1/label-v1 数据集。</summary>
    internal static class Program
    {
        /// <summary>读取历史、生成样本并写出 CSV 和 JSON 摘要。</summary>
        /// <param name="args">依次为输入 H1 CSV、输出样本 CSV 和摘要 JSON。</param>
        /// <returns>成功时返回 0，失败时返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 3)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.Dataset <input-h1.csv> <dataset.csv> <summary.json>");
                return 2;
            }

            try
            {
                var inputPath = Path.GetFullPath(args[0]);
                var datasetPath = Path.GetFullPath(args[1]);
                var summaryPath = Path.GetFullPath(args[2]);
                var bars = ReadBars(inputPath);
                var detector = new InsideBarDetector();
                var generator = new InsideBarDatasetGenerator(detector, new FeatureCalculator(detector));
                var result = generator.Generate("GOLD", "H1", bars, BaselineBacktestSettings.CreateGoldH1RiskV1());

                WriteDataset(datasetPath, result.Samples);
                WriteSummary(summaryPath, inputPath, bars, result);
                Console.WriteLine("Dataset completed. RawEvents={0}, Samples={1}, InvalidFeatures={2}",
                    result.RawEventCount,
                    result.Samples.Count,
                    result.InvalidFeatureCount);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        /// <summary>使用 CsvHelper 读取处理后的标准 H1 CSV。</summary>
        /// <param name="path">输入 H1 CSV 路径。</param>
        /// <returns>按 UTC 时间升序排列的 Bars。</returns>
        private static IReadOnlyList<BaselineBar> ReadBars(string path)
        {
            var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                PrepareHeaderForMatch = arguments => arguments.Header.Replace("_", string.Empty),
                MissingFieldFound = null
            };

            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, configuration);
            return csv.GetRecords<CsvBarRecord>()
                .Select(record => new BaselineBar(
                    new CandleSnapshot(
                        DateTime.Parse(record.TimeUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                        record.Open,
                        record.High,
                        record.Low,
                        record.Close),
                    record.SpreadPips))
                .ToArray();
        }

        /// <summary>按固定字段顺序写出模型数据集 CSV。</summary>
        /// <param name="path">输出数据集路径。</param>
        /// <param name="samples">完整孕线样本。</param>
        private static void WriteDataset(string path, IReadOnlyList<InsideBarSample> samples)
        {
            EnsureParentDirectory(path);
            using var writer = new StreamWriter(path, false);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);

            var metadataHeaders = new[]
            {
                "signal_identity", "mother_time_utc", "inside_time_utc", "feature_schema_version", "label_version", "is_baseline_eligible"
            };
            foreach (var header in metadataHeaders)
                csv.WriteField(header);
            foreach (var featureName in FeatureSchema.GetNames())
                csv.WriteField(featureName);
            var labelHeaders = new[]
            {
                "direction_label", "direction_code", "label_quality", "trade_outcome", "net_r", "net_pips", "is_profitable_after_cost", "mfe_r", "mae_r", "bars_to_breakout", "holding_bars", "dataset_split"
            };
            foreach (var header in labelHeaders)
                csv.WriteField(header);
            csv.NextRecord();

            foreach (var sample in samples)
            {
                csv.WriteField(sample.SignalIdentity);
                csv.WriteField(sample.MotherTimeUtc.ToString("O", CultureInfo.InvariantCulture));
                csv.WriteField(sample.InsideTimeUtc.ToString("O", CultureInfo.InvariantCulture));
                csv.WriteField(sample.Features.SchemaVersion);
                csv.WriteField(InsideBarSample.LabelVersion);
                csv.WriteField(sample.IsBaselineEligible);
                foreach (var value in sample.Features.Values)
                    csv.WriteField(value);
                csv.WriteField(sample.DirectionLabel?.ToString() ?? string.Empty);
                csv.WriteField(sample.DirectionLabel.HasValue ? (int)sample.DirectionLabel.Value : (int?)null);
                csv.WriteField(sample.LabelQuality.ToString());
                csv.WriteField(sample.TradeOutcome.ToString());
                csv.WriteField(sample.NetR);
                csv.WriteField(sample.NetPips);
                csv.WriteField(sample.IsProfitableAfterCost);
                csv.WriteField(sample.MaxFavorableExcursionR);
                csv.WriteField(sample.MaxAdverseExcursionR);
                csv.WriteField(sample.BarsToBreakout);
                csv.WriteField(sample.HoldingBars);
                csv.WriteField(GetDatasetSplit(sample.InsideTimeUtc));
                csv.NextRecord();
            }
        }

        /// <summary>写出数据集分布和版本信息 JSON 摘要。</summary>
        /// <param name="path">摘要 JSON 路径。</param>
        /// <param name="inputPath">输入 H1 数据路径。</param>
        /// <param name="bars">历史 Bars。</param>
        /// <param name="result">样本生成结果。</param>
        private static void WriteSummary(
            string path,
            string inputPath,
            IReadOnlyList<BaselineBar> bars,
            DatasetGenerationResult result)
        {
            EnsureParentDirectory(path);
            var payload = new
            {
                SchemaVersion = "dataset-summary-v1",
                FeatureSchemaVersion = FeatureSchema.Version,
                LabelVersion = InsideBarSample.LabelVersion,
                PatternVersion = "pattern-v1",
                RiskVersion = "risk-v1",
                InputPath = inputPath,
                BarCount = bars.Count,
                result.RawEventCount,
                result.InvalidFeatureCount,
                SampleCount = result.Samples.Count,
                EligibleCount = result.Samples.Count(sample => sample.IsBaselineEligible),
                LabelQuality = result.Samples.GroupBy(sample => sample.LabelQuality.ToString()).ToDictionary(group => group.Key, group => group.Count()),
                DirectionLabels = result.Samples.Where(sample => sample.DirectionLabel.HasValue).GroupBy(sample => sample.DirectionLabel!.Value.ToString()).ToDictionary(group => group.Key, group => group.Count()),
                TradeOutcomes = result.Samples.GroupBy(sample => sample.TradeOutcome.ToString()).ToDictionary(group => group.Key, group => group.Count()),
                Splits = result.Samples.GroupBy(sample => GetDatasetSplit(sample.InsideTimeUtc)).ToDictionary(group => group.Key, group => group.Count())
            };

            File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>根据冻结时间边界返回训练、验证或最终测试集合。</summary>
        /// <param name="insideTimeUtc">样本孕线 UTC 时间。</param>
        /// <returns>数据集分组名称。</returns>
        private static string GetDatasetSplit(DateTime insideTimeUtc)
        {
            if (insideTimeUtc.Year <= 2022)
                return "train";
            if (insideTimeUtc.Year == 2023)
                return "validation";
            return "final_test";
        }

        /// <summary>确保输出文件父目录存在。</summary>
        /// <param name="path">输出文件路径。</param>
        private static void EnsureParentDirectory(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
        }
    }
}
