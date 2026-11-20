using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CsvHelper;
using InsideBarMachineLearning.Core.Features;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers.FastTree;

namespace InsideBarMachineLearning.QualityRegression
{
    /// <summary>分别训练 Up/Down 的净 R、MFE R 和 MAE R 回归模型。</summary>
    internal static class Program
    {
        private const int RandomSeed = 1729;
        private const int TreeCount = 100;
        private const int TreeLeaves = 8;
        private const int MinimumLeafSamples = 30;
        private const double TreeLearningRate = 0.05;

        /// <summary>读取 label-v2 数据、训练六个回归器并输出验证候选预测。</summary>
        /// <param name="args">依次为数据集 CSV 和输出目录。</param>
        /// <returns>成功返回 0，失败返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.QualityRegression <dataset.csv> <output-directory>");
                return 2;
            }

            try
            {
                var datasetPath = Path.GetFullPath(args[0]);
                var outputDirectory = Path.GetFullPath(args[1]);
                Directory.CreateDirectory(outputDirectory);
                var rows = ReadRows(datasetPath);
                var validationCandidates = rows.Where(row => row.Split == "validation").ToArray();
                if (validationCandidates.Length == 0)
                    throw new InvalidDataException("Validation candidates are empty.");

                var ml = new MLContext(RandomSeed);
                var results = new Dictionary<string, TargetResult>(StringComparer.Ordinal);
                foreach (var direction in new[] { "Up", "Down" })
                foreach (var target in new[] { "net_r", "mfe_r", "mae_r" })
                {
                    var key = direction.ToLowerInvariant() + "_" + target;
                    results.Add(key, TrainTarget(ml, rows, validationCandidates, direction, target, outputDirectory));
                }

                WritePredictions(
                    Path.Combine(outputDirectory, "quality-regression-validation-predictions-v1.csv"),
                    validationCandidates,
                    results);
                WriteReport(outputDirectory, datasetPath, results);
                Console.WriteLine(
                    "quality-regression-v1 completed. UpNetR R2={0:F4}, DownNetR R2={1:F4}",
                    results["up_net_r"].Metrics.RSquared,
                    results["down_net_r"].Metrics.RSquared);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }

        /// <summary>读取基线可用且方向标签有效的训练和验证候选。</summary>
        /// <param name="path">label-v2 数据集路径。</param>
        /// <returns>候选特征和回归标签。</returns>
        private static IReadOnlyList<DatasetRow> ReadRows(string path)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var rows = new List<DatasetRow>();
            while (csv.Read())
            {
                if (!csv.GetField<bool>("is_baseline_eligible") || csv.GetField("label_quality") != "Valid")
                    continue;
                var split = csv.GetField("dataset_split") ?? string.Empty;
                if (split != "train" && split != "validation")
                    continue;
                var netRText = csv.GetField("net_r");
                var hasTrade = !string.IsNullOrWhiteSpace(netRText);
                rows.Add(new DatasetRow(
                    csv.GetField("signal_identity") ?? string.Empty,
                    split,
                    csv.GetField("direction_label") ?? string.Empty,
                    hasTrade,
                    hasTrade ? float.Parse(netRText!, CultureInfo.InvariantCulture) : 0f,
                    hasTrade ? csv.GetField<float>("mfe_r") : 0f,
                    hasTrade ? csv.GetField<float>("mae_r") : 0f,
                    FeatureSchema.GetNames().Select(name => csv.GetField<float>(name)).ToArray()));
            }
            return rows;
        }

        /// <summary>训练单一方向和目标的受限 FastTree 回归器。</summary>
        /// <param name="ml">ML.NET 上下文。</param>
        /// <param name="rows">全部开发候选。</param>
        /// <param name="validationCandidates">全部验证候选。</param>
        /// <param name="direction">Up 或 Down。</param>
        /// <param name="target">net_r、mfe_r 或 mae_r。</param>
        /// <param name="outputDirectory">模型输出目录。</param>
        /// <returns>验证指标和全部候选预测。</returns>
        private static TargetResult TrainTarget(
            MLContext ml,
            IReadOnlyList<DatasetRow> rows,
            IReadOnlyList<DatasetRow> validationCandidates,
            string direction,
            string target,
            string outputDirectory)
        {
            var trainingRows = rows.Where(row => row.Split == "train" && row.HasTrade && row.DirectionLabel == direction).ToArray();
            var validationRows = rows.Where(row => row.Split == "validation" && row.HasTrade && row.DirectionLabel == direction).ToArray();
            if (trainingRows.Length == 0 || validationRows.Length == 0)
                throw new InvalidDataException("Regression rows are empty for " + direction + " " + target);
            var trainingData = ml.Data.LoadFromEnumerable(trainingRows.Select(row => ToInput(row, target)));
            var validationData = ml.Data.LoadFromEnumerable(validationRows.Select(row => ToInput(row, target)));
            var allValidationData = ml.Data.LoadFromEnumerable(validationCandidates.Select(row => ToInput(row, target)));
            var options = new FastTreeRegressionTrainer.Options
            {
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
                NumberOfTrees = TreeCount,
                NumberOfLeaves = TreeLeaves,
                MinimumExampleCountPerLeaf = MinimumLeafSamples,
                LearningRate = TreeLearningRate,
                NumberOfThreads = 1,
                Seed = RandomSeed
            };
            var model = ml.Regression.Trainers.FastTree(options).Fit(trainingData);
            var metrics = ml.Regression.Evaluate(model.Transform(validationData), "Label", "Score");
            var predictions = ml.Data.CreateEnumerable<RegressionPrediction>(
                model.Transform(allValidationData),
                reuseRowObject: false).Select(prediction => prediction.Score).ToArray();
            var modelName = "quality-" + direction.ToLowerInvariant() + "-" + target.Replace('_', '-') + "-tree-v1.zip";
            ml.Model.Save(model, trainingData.Schema, Path.Combine(outputDirectory, modelName));
            return new TargetResult(
                new TargetMetrics(
                    trainingRows.Length,
                    validationRows.Length,
                    metrics.RSquared,
                    metrics.RootMeanSquaredError,
                    metrics.MeanAbsoluteError,
                    metrics.MeanSquaredError),
                predictions);
        }

        /// <summary>把数据集行转换为指定回归目标的 ML.NET 输入。</summary>
        /// <param name="row">数据集行。</param>
        /// <param name="target">回归目标名称。</param>
        /// <returns>回归输入。</returns>
        private static RegressionInput ToInput(DatasetRow row, string target)
        {
            var label = target switch
            {
                "net_r" => row.NetR,
                "mfe_r" => row.MfeR,
                "mae_r" => row.MaeR,
                _ => throw new ArgumentOutOfRangeException(nameof(target))
            };
            return new RegressionInput { Label = label, Features = row.Features };
        }

        /// <summary>写出全部验证候选的六个方向条件回归预测。</summary>
        /// <param name="path">预测 CSV 输出路径。</param>
        /// <param name="rows">验证候选。</param>
        /// <param name="results">六个回归目标结果。</param>
        private static void WritePredictions(
            string path,
            IReadOnlyList<DatasetRow> rows,
            IReadOnlyDictionary<string, TargetResult> results)
        {
            using var writer = new StreamWriter(path, false);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
            csv.WriteField("signal_identity");
            foreach (var key in new[] { "up_net_r", "up_mfe_r", "up_mae_r", "down_net_r", "down_mfe_r", "down_mae_r" })
                csv.WriteField("predicted_" + key);
            csv.NextRecord();
            for (var index = 0; index < rows.Count; index++)
            {
                csv.WriteField(rows[index].SignalIdentity);
                foreach (var key in new[] { "up_net_r", "up_mfe_r", "up_mae_r", "down_net_r", "down_mfe_r", "down_mae_r" })
                    csv.WriteField(results[key].Predictions[index]);
                csv.NextRecord();
            }
        }

        /// <summary>写出质量回归配置和逐目标验证指标。</summary>
        /// <param name="outputDirectory">输出目录。</param>
        /// <param name="datasetPath">label-v2 数据集路径。</param>
        /// <param name="results">六个回归目标结果。</param>
        private static void WriteReport(
            string outputDirectory,
            string datasetPath,
            IReadOnlyDictionary<string, TargetResult> results)
        {
            var payload = new
            {
                ModelVersion = "quality-regression-v1",
                FeatureSchemaVersion = FeatureSchema.Version,
                LabelVersion = "label-v2",
                DatasetPath = datasetPath,
                RandomSeed,
                TrainingConfiguration = new
                {
                    TreeCount,
                    TreeLeaves,
                    MinimumLeafSamples,
                    TreeLearningRate,
                    NumberOfThreads = 1
                },
                Metrics = results.ToDictionary(item => item.Key, item => item.Value.Metrics),
                FinalTestAccessed = false
            };
            File.WriteAllText(
                Path.Combine(outputDirectory, "quality-regression-v1.json"),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>保存回归输入。</summary>
        private sealed class RegressionInput
        {
            /// <summary>当前目标标签。</summary>
            public float Label { get; set; }

            /// <summary>固定 FeatureSchema 特征。</summary>
            [VectorType(FeatureSchema.Count)]
            public float[] Features { get; set; } = new float[FeatureSchema.Count];
        }

        /// <summary>保存回归输出分数。</summary>
        private sealed class RegressionPrediction
        {
            /// <summary>回归预测值。</summary>
            [ColumnName("Score")]
            public float Score { get; set; }
        }

        /// <summary>保存开发候选和回归标签。</summary>
        private sealed record DatasetRow(
            string SignalIdentity,
            string Split,
            string DirectionLabel,
            bool HasTrade,
            float NetR,
            float MfeR,
            float MaeR,
            float[] Features);

        /// <summary>保存单一回归目标的验证指标。</summary>
        private sealed record TargetMetrics(
            int TrainCount,
            int ValidationCount,
            double RSquared,
            double RootMeanSquaredError,
            double MeanAbsoluteError,
            double MeanSquaredError);

        /// <summary>保存单一目标的指标和全部验证候选预测。</summary>
        private sealed record TargetResult(TargetMetrics Metrics, IReadOnlyList<float> Predictions);
    }
}
