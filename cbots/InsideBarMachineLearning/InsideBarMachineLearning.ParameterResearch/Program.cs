using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CsvHelper;
using CsvHelper.Configuration;
using InsideBarMachineLearning.Core.Backtesting;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Patterns;

namespace InsideBarMachineLearning.ParameterResearch
{
    /// <summary>只用训练期选择规则参数，并对 2023 验证期执行一次评估。</summary>
    internal static class Program
    {
        private static readonly double[] RewardRisks = { 1.25, 1.50, 1.75, 2.00, 2.50, 3.00 };
        private static readonly int[] ValidBarCounts = { 3, 5, 8 };
        private static readonly int[] HoldingBarCounts = { 5, 10, 20 };
        private static readonly double[] BufferAtrValues = { 0.02, 0.05, 0.10 };

        /// <summary>读取 2018–2023 GOLD H1，训练期选参并写出验证结果。</summary>
        /// <param name="args">依次为 GOLD H1 CSV 和输出 JSON。</param>
        /// <returns>成功返回 0，失败返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.ParameterResearch <gold-h1.csv> <report.json>");
                return 2;
            }

            try
            {
                var inputPath = Path.GetFullPath(args[0]);
                var outputPath = Path.GetFullPath(args[1]);
                var bars = ReadDevelopmentBars(inputPath);
                var trainingBars = bars.Where(bar => bar.Candle.OpenTimeUtc.Year <= 2022).ToArray();
                var validationBars = bars.Where(bar => bar.Candle.OpenTimeUtc.Year == 2023).ToArray();
                var detector = new InsideBarDetector();
                var engine = new BaselineBacktestEngine(detector);
                var candidates = new List<CandidateResult>();

                foreach (var rewardRisk in RewardRisks)
                foreach (var validBars in ValidBarCounts)
                foreach (var holdingBars in HoldingBarCounts)
                foreach (var bufferAtr in BufferAtrValues)
                {
                    var settings = CreateSettings(rewardRisk, validBars, holdingBars, bufferAtr);
                    var result = engine.Run("GOLD", "H1", trainingBars, settings);
                    var metrics = BaselinePerformanceMetrics.Calculate(result.Trades);
                    candidates.Add(new CandidateResult(rewardRisk, validBars, holdingBars, bufferAtr, metrics));
                }

                var selected = candidates
                    .Where(candidate => candidate.TrainingMetrics.TradeCount >= 500)
                    .OrderByDescending(candidate => candidate.TrainingMetrics.AverageNetR)
                    .ThenByDescending(candidate => candidate.TrainingMetrics.ProfitFactor)
                    .ThenBy(candidate => candidate.RewardRisk)
                    .FirstOrDefault();
                if (selected == null)
                    throw new InvalidDataException("No rule candidate met the minimum training trade count.");

                var validationSettings = CreateSettings(
                    selected.RewardRisk,
                    selected.ValidBars,
                    selected.MaxHoldingBars,
                    selected.BufferAtr);
                var validationResult = engine.Run("GOLD", "H1", validationBars, validationSettings);
                var validationMetrics = BaselinePerformanceMetrics.Calculate(validationResult.Trades);
                var payload = new
                {
                    Version = "gold-rule-parameter-research-v1",
                    SelectionSplit = "2018-2022",
                    ValidationSplit = "2023",
                    FinalTestAccessed = false,
                    CandidateCount = candidates.Count,
                    MinimumTrainingTrades = 500,
                    SelectionObjective = "maximum training average net R, then profit factor",
                    Selected = selected,
                    ValidationMetrics = validationMetrics,
                    TopTrainingCandidates = candidates
                        .OrderByDescending(candidate => candidate.TrainingMetrics.AverageNetR)
                        .Take(20)
                        .ToArray()
                };
                var directory = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                File.WriteAllText(outputPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
                Console.WriteLine(
                    "Rule research completed. RR={0:F2}, ValidBars={1}, Holding={2}, Buffer={3:F2}, TrainAvgR={4:F4}, ValidationAvgR={5:F4}, ValidationPF={6:F4}",
                    selected.RewardRisk,
                    selected.ValidBars,
                    selected.MaxHoldingBars,
                    selected.BufferAtr,
                    selected.TrainingMetrics.AverageNetR,
                    validationMetrics.AverageNetR,
                    validationMetrics.ProfitFactor);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }

        /// <summary>读取到 2024 边界即停止，避免访问最终测试 OHLC。</summary>
        /// <param name="path">GOLD H1 CSV 路径。</param>
        /// <returns>2018–2023 的规则研究 K 线。</returns>
        private static IReadOnlyList<BaselineBar> ReadDevelopmentBars(string path)
        {
            var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                PrepareHeaderForMatch = arguments => arguments.Header.Replace("_", string.Empty),
                MissingFieldFound = null
            };
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, configuration);
            csv.Read();
            csv.ReadHeader();
            var bars = new List<BaselineBar>();
            while (csv.Read())
            {
                var timeText = csv.GetField("TimeUtc") ?? string.Empty;
                var openTimeUtc = DateTime.Parse(
                    timeText,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                if (openTimeUtc >= new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc))
                    break;
                bars.Add(new BaselineBar(
                    new CandleSnapshot(
                        openTimeUtc,
                        csv.GetField<double>("Open"),
                        csv.GetField<double>("High"),
                        csv.GetField<double>("Low"),
                        csv.GetField<double>("Close")),
                    csv.GetField<double>("SpreadPips")));
            }
            return bars;
        }

        /// <summary>创建一个候选 GOLD H1 规则设置。</summary>
        /// <param name="rewardRisk">毛目标盈亏比。</param>
        /// <param name="validBars">突破等待 K 线数。</param>
        /// <param name="holdingBars">最大持仓 K 线数。</param>
        /// <param name="bufferAtr">突破和止损缓冲 ATR 倍数。</param>
        /// <returns>固定成本下的候选设置。</returns>
        private static BaselineBacktestSettings CreateSettings(
            double rewardRisk,
            int validBars,
            int holdingBars,
            double bufferAtr)
        {
            return new BaselineBacktestSettings(
                0.01,
                14,
                bufferAtr,
                bufferAtr,
                validBars,
                rewardRisk,
                holdingBars,
                20.0,
                150.0,
                10.0,
                1.0);
        }

        /// <summary>保存训练期候选参数和表现。</summary>
        private sealed record CandidateResult(
            double RewardRisk,
            int ValidBars,
            int MaxHoldingBars,
            double BufferAtr,
            BaselinePerformanceMetrics TrainingMetrics);
    }
}
