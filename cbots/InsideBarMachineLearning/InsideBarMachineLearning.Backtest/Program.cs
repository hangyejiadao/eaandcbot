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

namespace InsideBarMachineLearning.Backtest
{
    /// <summary>从 cTrader MCP GOLD H1 CSV 运行规则基线并生成 JSON 和 Markdown 报告。</summary>
    internal static class Program
    {
        /// <summary>验证命令行参数、读取数据、运行回测并写出报告。</summary>
        /// <param name="args">依次为输入 CSV、输出 JSON 和输出 Markdown 路径。</param>
        /// <returns>成功时返回 0，输入或执行失败时返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 3)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.Backtest <input.csv> <report.json> <report.md>");
                return 2;
            }

            try
            {
                var inputPath = Path.GetFullPath(args[0]);
                var jsonPath = Path.GetFullPath(args[1]);
                var markdownPath = Path.GetFullPath(args[2]);
                var bars = ReadBars(inputPath);
                var settings = BaselineBacktestSettings.CreateGoldH1RiskV1();
                var engine = new BaselineBacktestEngine(new InsideBarDetector());
                var result = engine.Run("GOLD", "H1", bars, settings);
                var metrics = BaselinePerformanceMetrics.Calculate(result.Trades);

                WriteJsonReport(jsonPath, inputPath, bars, result, metrics);
                WriteMarkdownReport(markdownPath, inputPath, bars, result, metrics);
                Console.WriteLine("Backtest completed. Trades={0}, NetPips={1:F2}, ProfitFactor={2}",
                    metrics.TradeCount,
                    metrics.TotalNetPips,
                    FormatNumber(metrics.ProfitFactor));
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        /// <summary>使用 CsvHelper 读取并验证固定结构的历史 K 线文件。</summary>
        /// <param name="path">输入 CSV 绝对路径。</param>
        /// <returns>按 UTC 时间升序排列的回测 K 线。</returns>
        private static IReadOnlyList<BaselineBar> ReadBars(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("Input CSV was not found.", path);

            var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                PrepareHeaderForMatch = arguments => arguments.Header.Replace("_", string.Empty),
                MissingFieldFound = null
            };

            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, configuration);
            var records = csv.GetRecords<CsvBarRecord>().ToArray();
            var bars = new List<BaselineBar>(records.Length);

            foreach (var record in records)
            {
                if (!DateTime.TryParse(
                        record.TimeUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var openTimeUtc))
                    throw new InvalidDataException("Invalid TimeUtc value: " + record.TimeUtc);

                bars.Add(new BaselineBar(
                    new CandleSnapshot(openTimeUtc, record.Open, record.High, record.Low, record.Close),
                    record.SpreadPips));
            }

            return bars;
        }

        /// <summary>写出可供后续程序读取的结构化 JSON 报告。</summary>
        /// <param name="path">输出 JSON 路径。</param>
        /// <param name="inputPath">输入数据路径。</param>
        /// <param name="bars">回测 K 线。</param>
        /// <param name="result">规则基线结果。</param>
        /// <param name="metrics">交易表现指标。</param>
        private static void WriteJsonReport(
            string path,
            string inputPath,
            IReadOnlyList<BaselineBar> bars,
            BaselineBacktestResult result,
            BaselinePerformanceMetrics metrics)
        {
            EnsureParentDirectory(path);
            var payload = new
            {
                SchemaVersion = "baseline-report-v1",
                ScopeVersion = "scope-v1",
                PatternVersion = "pattern-v1",
                RiskVersion = "risk-gold-v1",
                Symbol = "GOLD",
                TimeFrame = "H1",
                InputPath = inputPath,
                BarCount = bars.Count,
                StartUtc = bars.Count == 0 ? (DateTime?)null : bars[0].Candle.OpenTimeUtc,
                EndUtc = bars.Count == 0 ? (DateTime?)null : bars[bars.Count - 1].Candle.OpenTimeUtc,
                result.RawPatternCount,
                result.PatternCount,
                result.DirectionalBreakoutCount,
                result.AmbiguousBreakoutCount,
                result.ExpiredEventCount,
                result.RejectedTradeCount,
                Metrics = metrics,
                Trades = result.Trades
            };

            File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>写出供人工验收的 Markdown 基线报告。</summary>
        /// <param name="path">输出 Markdown 路径。</param>
        /// <param name="inputPath">输入数据路径。</param>
        /// <param name="bars">回测 K 线。</param>
        /// <param name="result">规则基线结果。</param>
        /// <param name="metrics">交易表现指标。</param>
        private static void WriteMarkdownReport(
            string path,
            string inputPath,
            IReadOnlyList<BaselineBar> bars,
            BaselineBacktestResult result,
            BaselinePerformanceMetrics metrics)
        {
            EnsureParentDirectory(path);
            var start = bars.Count == 0 ? "n/a" : bars[0].Candle.OpenTimeUtc.ToString("O", CultureInfo.InvariantCulture);
            var end = bars.Count == 0 ? "n/a" : bars[bars.Count - 1].Candle.OpenTimeUtc.ToString("O", CultureInfo.InvariantCulture);
            var lines = new[]
            {
                "# GOLD H1 孕线规则基线回测",
                string.Empty,
                "- 报告模式：baseline-report-v1",
                "- 输入文件：`" + inputPath + "`",
                "- 数据范围：" + start + " 至 " + end,
                "- K 线数量：" + bars.Count,
                "- 原始严格孕线：" + result.RawPatternCount,
                "- 可建立孕线事件：" + result.PatternCount,
                "- 单向突破：" + result.DirectionalBreakoutCount,
                "- 双向不确定突破：" + result.AmbiguousBreakoutCount,
                "- 过期事件：" + result.ExpiredEventCount,
                "- 风控拒绝：" + result.RejectedTradeCount,
                "- 完成交易：" + metrics.TradeCount,
                "- 胜率：" + metrics.WinRatePercent.ToString("F2", CultureInfo.InvariantCulture) + "%",
                "- 总净 pip：" + metrics.TotalNetPips.ToString("F2", CultureInfo.InvariantCulture),
                "- 平均净 pip：" + metrics.AverageNetPips.ToString("F4", CultureInfo.InvariantCulture),
                "- 平均净 R：" + metrics.AverageNetR.ToString("F4", CultureInfo.InvariantCulture),
                "- Profit Factor：" + FormatNumber(metrics.ProfitFactor),
                "- 最大回撤 pip：" + metrics.MaximumDrawdownPips.ToString("F2", CultureInfo.InvariantCulture),
                string.Empty,
                "本报告为规则基线，不包含机器学习过滤器，不构成收益承诺。"
            };

            File.WriteAllLines(path, lines);
        }

        /// <summary>确保输出文件的父目录存在。</summary>
        /// <param name="path">输出文件绝对路径。</param>
        private static void EnsureParentDirectory(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
        }

        /// <summary>以不依赖本地文化设置的格式输出普通值或正无穷。</summary>
        /// <param name="value">待格式化数值。</param>
        /// <returns>报告使用的字符串。</returns>
        private static string FormatNumber(double value)
        {
            return double.IsPositiveInfinity(value)
                ? "Infinity"
                : value.ToString("F4", CultureInfo.InvariantCulture);
        }
    }
}
