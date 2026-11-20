using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CsvHelper;

namespace InsideBarMachineLearning.Thresholds
{
    /// <summary>只使用验证集预测冻结单方向交易阈值。</summary>
    internal static class Program
    {
        private static readonly double[] DirectionThresholds = { 0.45, 0.50, 0.55, 0.60, 0.65, 0.70 };
        private static readonly double[] AdvantageThresholds = { 0.05, 0.10, 0.15, 0.20 };
        private static readonly double[] QualityThresholds = { 0.00, 0.40, 0.45, 0.50, 0.55, 0.60 };

        /// <summary>读取验证数据和预测，执行固定网格并输出冻结阈值。</summary>
        /// <param name="args">依次为数据集 CSV、验证预测 CSV 和输出目录。</param>
        /// <returns>成功返回 0，失败返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length is < 3 or > 4)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.Thresholds <dataset.csv> <validation-predictions.csv> <output-directory> [directional-quality-predictions.csv]");
                return 2;
            }

            try
            {
                var datasetRows = ReadValidationRows(Path.GetFullPath(args[0]));
                var predictionRows = ReadPredictions(Path.GetFullPath(args[1]));
                var qualityRows = args.Length == 4 ? ReadQualityPredictions(Path.GetFullPath(args[3])) : null;
                var joinedRows = JoinRows(datasetRows, predictionRows, qualityRows);
                var results = EvaluateGrid(joinedRows, qualityRows != null);
                var selected = results
                    .Where(result => result.AcceptedCandidates >= 80 &&
                                     result.ExecutedTrades >= 40 &&
                                     result.LongTrades >= 15 &&
                                     result.ShortTrades >= 15)
                    .OrderByDescending(result => result.AverageNetRPerCandidate)
                    .ThenByDescending(result => result.TotalNetR)
                    .ThenByDescending(result => result.DirectionHitRate)
                    .ThenBy(result => result.LongThreshold + result.ShortThreshold + result.MinimumAdvantage)
                    .FirstOrDefault();

                if (selected == null)
                    throw new InvalidDataException("No threshold combination satisfied the frozen sample constraints.");

                var outputDirectory = Path.GetFullPath(args[2]);
                Directory.CreateDirectory(outputDirectory);
                WriteGrid(Path.Combine(outputDirectory, "threshold-grid-v1.csv"), results);
                WriteSelection(outputDirectory, selected, joinedRows);
                Console.WriteLine(
                    "Thresholds selected. Long={0:F2}, Short={1:F2}, Advantage={2:F2}, Candidates={3}, Trades={4}, TotalR={5:F4}",
                    selected.LongThreshold,
                    selected.ShortThreshold,
                    selected.MinimumAdvantage,
                    selected.AcceptedCandidates,
                    selected.ExecutedTrades,
                    selected.TotalNetR);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }

        /// <summary>读取数据集中符合训练契约的 2023 验证样本。</summary>
        /// <param name="path">冻结数据集路径。</param>
        /// <returns>按事件标识索引的验证样本。</returns>
        private static IReadOnlyDictionary<string, ValidationRow> ReadValidationRows(string path)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var rows = new Dictionary<string, ValidationRow>(StringComparer.Ordinal);

            while (csv.Read())
            {
                if (csv.GetField("dataset_split") != "validation" ||
                    !csv.GetField<bool>("is_baseline_eligible") ||
                    csv.GetField("label_quality") != "Valid")
                {
                    continue;
                }

                var identity = csv.GetField("signal_identity") ?? string.Empty;
                var netRText = csv.GetField("net_r");
                var netR = string.IsNullOrWhiteSpace(netRText)
                    ? (double?)null
                    : double.Parse(netRText, CultureInfo.InvariantCulture);
                rows.Add(identity, new ValidationRow(identity, csv.GetField("direction_label") ?? string.Empty, netR));
            }

            return rows;
        }

        /// <summary>读取受限树模型的逐样本验证概率。</summary>
        /// <param name="path">验证预测 CSV 路径。</param>
        /// <returns>按事件标识索引的预测概率。</returns>
        private static IReadOnlyDictionary<string, PredictionRow> ReadPredictions(string path)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var rows = new Dictionary<string, PredictionRow>(StringComparer.Ordinal);

            while (csv.Read())
            {
                var identity = csv.GetField("signal_identity") ?? string.Empty;
                rows.Add(identity, new PredictionRow(
                    identity,
                    csv.GetField<double>("score_Up"),
                    csv.GetField<double>("score_None"),
                    csv.GetField<double>("score_Down")));
            }

            return rows;
        }

        /// <summary>读取 Up 和 Down 两个方向的成本后盈利质量概率。</summary>
        /// <param name="path">方向质量预测 CSV 路径。</param>
        /// <returns>按事件标识索引的质量概率。</returns>
        private static IReadOnlyDictionary<string, QualityPredictionRow> ReadQualityPredictions(string path)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var rows = new Dictionary<string, QualityPredictionRow>(StringComparer.Ordinal);
            while (csv.Read())
            {
                var identity = csv.GetField("signal_identity") ?? string.Empty;
                rows.Add(identity, new QualityPredictionRow(
                    csv.GetField<double>("quality_probability_up"),
                    csv.GetField<double>("quality_probability_down")));
            }
            return rows;
        }

        /// <summary>严格按事件标识连接验证标签、净 R 和模型概率。</summary>
        /// <param name="datasetRows">验证数据集行。</param>
        /// <param name="predictionRows">验证预测行。</param>
        /// <param name="qualityRows">可选方向质量预测行。</param>
        /// <returns>逐事件对齐的阈值研究行。</returns>
        private static IReadOnlyList<EvaluationRow> JoinRows(
            IReadOnlyDictionary<string, ValidationRow> datasetRows,
            IReadOnlyDictionary<string, PredictionRow> predictionRows,
            IReadOnlyDictionary<string, QualityPredictionRow>? qualityRows)
        {
            if (datasetRows.Count != predictionRows.Count)
                throw new InvalidDataException("Validation dataset and prediction counts differ.");
            if (qualityRows != null && datasetRows.Count != qualityRows.Count)
                throw new InvalidDataException("Validation dataset and quality prediction counts differ.");

            var rows = new List<EvaluationRow>(datasetRows.Count);
            foreach (var datasetRow in datasetRows.Values)
            {
                if (!predictionRows.TryGetValue(datasetRow.SignalIdentity, out var prediction))
                    throw new InvalidDataException("Missing prediction for " + datasetRow.SignalIdentity);
                var quality = new QualityPredictionRow(1.0, 1.0);
                if (qualityRows != null && !qualityRows.TryGetValue(datasetRow.SignalIdentity, out quality))
                    throw new InvalidDataException("Missing quality prediction for " + datasetRow.SignalIdentity);
                rows.Add(new EvaluationRow(datasetRow, prediction, quality));
            }

            return rows;
        }

        /// <summary>评估预先冻结的小型阈值网格。</summary>
        /// <param name="rows">连接后的验证样本。</param>
        /// <param name="useQualityFilter">是否搜索质量阈值。</param>
        /// <returns>全部阈值组合的执行代理指标。</returns>
        private static IReadOnlyList<ThresholdResult> EvaluateGrid(IReadOnlyList<EvaluationRow> rows, bool useQualityFilter)
        {
            var results = new List<ThresholdResult>();
            var qualityThresholds = useQualityFilter ? QualityThresholds : new[] { 0.0 };
            foreach (var longThreshold in DirectionThresholds)
            foreach (var shortThreshold in DirectionThresholds)
            foreach (var minimumAdvantage in AdvantageThresholds)
            foreach (var longQualityThreshold in qualityThresholds)
            foreach (var shortQualityThreshold in qualityThresholds)
                results.Add(Evaluate(
                    rows,
                    longThreshold,
                    shortThreshold,
                    minimumAdvantage,
                    longQualityThreshold,
                    shortQualityThreshold));
            return results;
        }

        /// <summary>评估单一阈值组合的候选选择、实际触发和成本后净 R。</summary>
        /// <param name="rows">连接后的验证样本。</param>
        /// <param name="longThreshold">最低做多概率。</param>
        /// <param name="shortThreshold">最低做空概率。</param>
        /// <param name="minimumAdvantage">所选方向相对另一方向的最小概率优势。</param>
        /// <param name="longQualityThreshold">最低做多质量概率。</param>
        /// <param name="shortQualityThreshold">最低做空质量概率。</param>
        /// <returns>阈值组合指标。</returns>
        private static ThresholdResult Evaluate(
            IReadOnlyList<EvaluationRow> rows,
            double longThreshold,
            double shortThreshold,
            double minimumAdvantage,
            double longQualityThreshold,
            double shortQualityThreshold)
        {
            var accepted = 0;
            var executed = 0;
            var longTrades = 0;
            var shortTrades = 0;
            var wins = 0;
            var totalNetR = 0.0;

            foreach (var row in rows)
            {
                var direction = SelectDirection(
                    row,
                    longThreshold,
                    shortThreshold,
                    minimumAdvantage,
                    longQualityThreshold,
                    shortQualityThreshold);
                if (direction == null)
                    continue;
                accepted++;

                if (direction != row.Dataset.DirectionLabel || !row.Dataset.NetR.HasValue)
                    continue;

                executed++;
                if (direction == "Up")
                    longTrades++;
                else
                    shortTrades++;
                totalNetR += row.Dataset.NetR.Value;
                if (row.Dataset.NetR.Value > 0)
                    wins++;
            }

            return new ThresholdResult(
                longThreshold,
                shortThreshold,
                minimumAdvantage,
                longQualityThreshold,
                shortQualityThreshold,
                accepted,
                executed,
                longTrades,
                shortTrades,
                wins,
                totalNetR);
        }

        /// <summary>按冻结规则选择唯一待突破方向。</summary>
        /// <param name="row">方向和质量概率。</param>
        /// <param name="longThreshold">最低做多概率。</param>
        /// <param name="shortThreshold">最低做空概率。</param>
        /// <param name="minimumAdvantage">方向间最小概率优势。</param>
        /// <param name="longQualityThreshold">最低做多质量概率。</param>
        /// <param name="shortQualityThreshold">最低做空质量概率。</param>
        /// <returns>Up、Down 或不交易 null。</returns>
        private static string? SelectDirection(
            EvaluationRow row,
            double longThreshold,
            double shortThreshold,
            double minimumAdvantage,
            double longQualityThreshold,
            double shortQualityThreshold)
        {
            var prediction = row.Prediction;
            var allowLong = prediction.Up >= longThreshold &&
                            prediction.Up > prediction.None &&
                            prediction.Up - prediction.Down >= minimumAdvantage &&
                            row.Quality.Up >= longQualityThreshold;
            var allowShort = prediction.Down >= shortThreshold &&
                             prediction.Down > prediction.None &&
                             prediction.Down - prediction.Up >= minimumAdvantage &&
                             row.Quality.Down >= shortQualityThreshold;
            if (allowLong == allowShort)
                return null;
            return allowLong ? "Up" : "Down";
        }

        /// <summary>写出全部阈值组合，保留研究选择轨迹。</summary>
        /// <param name="path">网格 CSV 输出路径。</param>
        /// <param name="results">全部阈值组合指标。</param>
        private static void WriteGrid(string path, IReadOnlyList<ThresholdResult> results)
        {
            using var writer = new StreamWriter(path, false);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
            csv.WriteRecords(results);
        }

        /// <summary>写出冻结阈值、置信度分组和人工可读摘要。</summary>
        /// <param name="outputDirectory">输出目录。</param>
        /// <param name="selected">选中的阈值组合。</param>
        /// <param name="rows">连接后的验证样本。</param>
        private static void WriteSelection(
            string outputDirectory,
            ThresholdResult selected,
            IReadOnlyList<EvaluationRow> rows)
        {
            var confidenceBins = BuildConfidenceBins(rows, selected);
            var payload = new
            {
                Version = "threshold-v1",
                ModelVersion = "fast-tree-ova-v1",
                SelectionSplit = "validation-2023",
                FinalTestAccessed = false,
                SelectionObjective = "maximize average net R per accepted candidate with frozen minimum sample constraints",
                Constraints = new { MinimumCandidates = 80, MinimumTrades = 40, MinimumLongTrades = 15, MinimumShortTrades = 15 },
                Selected = selected,
                ConfidenceBins = confidenceBins
            };
            File.WriteAllText(
                Path.Combine(outputDirectory, "threshold-v1.json"),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));

            var lines = new[]
            {
                "# threshold-v1 验证集选择摘要",
                string.Empty,
                "- 模型：fast-tree-ova-v1",
                "- 做多概率阈值：" + selected.LongThreshold.ToString("F2", CultureInfo.InvariantCulture),
                "- 做空概率阈值：" + selected.ShortThreshold.ToString("F2", CultureInfo.InvariantCulture),
                "- 最小方向概率优势：" + selected.MinimumAdvantage.ToString("F2", CultureInfo.InvariantCulture),
                "- 最低做多质量概率：" + selected.LongQualityThreshold.ToString("F2", CultureInfo.InvariantCulture),
                "- 最低做空质量概率：" + selected.ShortQualityThreshold.ToString("F2", CultureInfo.InvariantCulture),
                "- 接受候选：" + selected.AcceptedCandidates,
                "- 实际触发交易：" + selected.ExecutedTrades,
                "- 方向命中率：" + selected.DirectionHitRate.ToString("F4", CultureInfo.InvariantCulture),
                "- 成本后总净 R：" + selected.TotalNetR.ToString("F4", CultureInfo.InvariantCulture),
                "- 每个候选平均净 R：" + selected.AverageNetRPerCandidate.ToString("F4", CultureInfo.InvariantCulture),
                string.Empty,
                "2024-2025 最终测试区未参与阈值选择。"
            };
            File.WriteAllLines(Path.Combine(outputDirectory, "threshold-v1.md"), lines);
        }

        /// <summary>统计冻结阈值下不同置信度区间的方向命中和成本后收益。</summary>
        /// <param name="rows">连接后的验证样本。</param>
        /// <param name="selected">冻结阈值组合。</param>
        /// <returns>非空置信度分组。</returns>
        private static IReadOnlyList<ConfidenceBin> BuildConfidenceBins(
            IReadOnlyList<EvaluationRow> rows,
            ThresholdResult selected)
        {
            var bins = Enumerable.Range(0, 5).Select(index => new ConfidenceBin(0.50 + index * 0.10, 0.60 + index * 0.10)).ToArray();
            foreach (var row in rows)
            {
                var direction = SelectDirection(
                    row,
                    selected.LongThreshold,
                    selected.ShortThreshold,
                    selected.MinimumAdvantage,
                    selected.LongQualityThreshold,
                    selected.ShortQualityThreshold);
                if (direction == null)
                    continue;
                var probability = direction == "Up" ? row.Prediction.Up : row.Prediction.Down;
                var binIndex = Math.Clamp((int)((probability - 0.50) / 0.10), 0, bins.Length - 1);
                bins[binIndex].Add(direction == row.Dataset.DirectionLabel, direction == row.Dataset.DirectionLabel ? row.Dataset.NetR : null);
            }

            return bins.Where(bin => bin.Candidates > 0).ToArray();
        }

        /// <summary>保存验证标签及其真实可执行净 R。</summary>
        private sealed record ValidationRow(string SignalIdentity, string DirectionLabel, double? NetR);

        /// <summary>保存三分类预测概率。</summary>
        private sealed record PredictionRow(string SignalIdentity, double Up, double None, double Down);

        /// <summary>保存方向相关的成本后盈利质量概率。</summary>
        private sealed record QualityPredictionRow(double Up, double Down);

        /// <summary>保存逐事件连接结果。</summary>
        private sealed record EvaluationRow(ValidationRow Dataset, PredictionRow Prediction, QualityPredictionRow Quality);

        /// <summary>保存一个阈值组合的执行代理指标。</summary>
        private sealed record ThresholdResult(
            double LongThreshold,
            double ShortThreshold,
            double MinimumAdvantage,
            double LongQualityThreshold,
            double ShortQualityThreshold,
            int AcceptedCandidates,
            int ExecutedTrades,
            int LongTrades,
            int ShortTrades,
            int WinningTrades,
            double TotalNetR)
        {
            /// <summary>被接受候选中所选方向最终首先有效突破的比例。</summary>
            public double DirectionHitRate => AcceptedCandidates == 0 ? 0.0 : (double)ExecutedTrades / AcceptedCandidates;

            /// <summary>实际触发交易中扣除成本后的胜率。</summary>
            public double WinRate => ExecutedTrades == 0 ? 0.0 : (double)WinningTrades / ExecutedTrades;

            /// <summary>每笔实际触发交易的平均净 R。</summary>
            public double AverageNetRPerTrade => ExecutedTrades == 0 ? 0.0 : TotalNetR / ExecutedTrades;

            /// <summary>把取消候选按零收益计入后的平均净 R。</summary>
            public double AverageNetRPerCandidate => AcceptedCandidates == 0 ? 0.0 : TotalNetR / AcceptedCandidates;
        }

        /// <summary>累积一个置信度区间的命中和收益。</summary>
        private sealed class ConfidenceBin
        {
            private double _totalNetR;

            /// <summary>创建置信度区间。</summary>
            /// <param name="lowerBound">包含的概率下界。</param>
            /// <param name="upperBound">概率上界；最后一档包含 1.0。</param>
            public ConfidenceBin(double lowerBound, double upperBound)
            {
                LowerBound = lowerBound;
                UpperBound = upperBound;
            }

            /// <summary>概率下界。</summary>
            public double LowerBound { get; }

            /// <summary>概率上界。</summary>
            public double UpperBound { get; }

            /// <summary>接受候选数量。</summary>
            public int Candidates { get; private set; }

            /// <summary>实际触发交易数量。</summary>
            public int ExecutedTrades { get; private set; }

            /// <summary>成本后总净 R。</summary>
            public double TotalNetR => _totalNetR;

            /// <summary>方向命中率。</summary>
            public double DirectionHitRate => Candidates == 0 ? 0.0 : (double)ExecutedTrades / Candidates;

            /// <summary>每个候选平均净 R。</summary>
            public double AverageNetRPerCandidate => Candidates == 0 ? 0.0 : _totalNetR / Candidates;

            /// <summary>加入一个候选的命中状态和可执行净 R。</summary>
            /// <param name="directionMatched">所选方向是否成为真实首先突破方向。</param>
            /// <param name="netR">方向命中时的成本后净 R。</param>
            public void Add(bool directionMatched, double? netR)
            {
                Candidates++;
                if (!directionMatched || !netR.HasValue)
                    return;
                ExecutedTrades++;
                _totalNetR += netR.Value;
            }
        }
    }
}
