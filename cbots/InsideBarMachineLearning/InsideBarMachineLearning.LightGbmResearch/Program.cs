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
using Microsoft.ML.Trainers.LightGbm;

namespace InsideBarMachineLearning.LightGbmResearch
{
    /// <summary>训练受控 LightGBM 方向模型和方向条件净 R 回归模型。</summary>
    internal static class Program
    {
        private const int RandomSeed = 1729;
        private const int Iterations = 200;
        private const int Leaves = 15;
        private const int MinimumLeafSamples = 30;
        private const double LearningRate = 0.03;

        /// <summary>训练三个受控模型并输出验证候选预测。</summary>
        /// <param name="args">依次为 label-v2 数据集 CSV 和输出目录。</param>
        /// <returns>成功返回 0，失败返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.LightGbmResearch <dataset.csv> <output-directory>");
                return 2;
            }

            try
            {
                var datasetPath = Path.GetFullPath(args[0]);
                var outputDirectory = Path.GetFullPath(args[1]);
                Directory.CreateDirectory(outputDirectory);
                var rows = ReadRows(datasetPath);
                var validationCandidates = rows.Where(row => row.Split == "validation").ToArray();
                var ml = new MLContext(RandomSeed);
                var direction = TrainDirection(ml, rows, validationCandidates, outputDirectory);
                var upNetR = TrainNetR(ml, rows, validationCandidates, "Up", outputDirectory);
                var downNetR = TrainNetR(ml, rows, validationCandidates, "Down", outputDirectory);
                WritePredictions(outputDirectory, validationCandidates, direction, upNetR, downNetR);
                WriteReport(outputDirectory, datasetPath, direction.Metrics, upNetR.Metrics, downNetR.Metrics);
                Console.WriteLine(
                    "lightgbm-research-v1 completed. DirectionAUC={0:F4}, UpNetR R2={1:F4}, DownNetR R2={2:F4}",
                    direction.Metrics.AreaUnderRocCurve,
                    upNetR.Metrics.RSquared,
                    downNetR.Metrics.RSquared);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }

        /// <summary>读取开发期基线候选、方向和净 R 标签。</summary>
        /// <param name="path">label-v2 数据集路径。</param>
        /// <returns>训练与验证候选。</returns>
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
                rows.Add(new DatasetRow(
                    csv.GetField("signal_identity") ?? string.Empty,
                    split,
                    csv.GetField("direction_label") ?? string.Empty,
                    !string.IsNullOrWhiteSpace(netRText),
                    string.IsNullOrWhiteSpace(netRText) ? 0f : float.Parse(netRText!, CultureInfo.InvariantCulture),
                    FeatureSchema.GetNames().Select(name => csv.GetField<float>(name)).ToArray()));
            }
            return rows;
        }

        /// <summary>训练 Up 为正类的 LightGBM 二分类方向模型。</summary>
        /// <param name="ml">ML.NET 上下文。</param>
        /// <param name="rows">全部开发候选。</param>
        /// <param name="validationCandidates">全部验证候选。</param>
        /// <param name="outputDirectory">模型输出目录。</param>
        /// <returns>验证指标和全部候选 Up 概率。</returns>
        private static DirectionResult TrainDirection(
            MLContext ml,
            IReadOnlyList<DatasetRow> rows,
            IReadOnlyList<DatasetRow> validationCandidates,
            string outputDirectory)
        {
            var trainingRows = rows.Where(row => row.Split == "train" && row.DirectionLabel != "None").ToArray();
            var validationRows = rows.Where(row => row.Split == "validation" && row.DirectionLabel != "None").ToArray();
            var trainingData = ml.Data.LoadFromEnumerable(trainingRows.Select(ToDirectionInput));
            var validationData = ml.Data.LoadFromEnumerable(validationRows.Select(ToDirectionInput));
            var allValidationData = ml.Data.LoadFromEnumerable(validationCandidates.Select(ToDirectionInput));
            var options = new LightGbmBinaryTrainer.Options
            {
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
                NumberOfIterations = Iterations,
                NumberOfLeaves = Leaves,
                MinimumExampleCountPerLeaf = MinimumLeafSamples,
                LearningRate = LearningRate,
                NumberOfThreads = 1,
                Seed = RandomSeed
            };
            var model = ml.BinaryClassification.Trainers.LightGbm(options).Fit(trainingData);
            var metrics = ml.BinaryClassification.Evaluate(
                model.Transform(validationData),
                "Label",
                "Score",
                "Probability",
                "PredictedLabel");
            var probabilities = ml.Data.CreateEnumerable<BinaryPrediction>(
                model.Transform(allValidationData),
                reuseRowObject: false).Select(item => item.Probability).ToArray();
            ml.Model.Save(model, trainingData.Schema, Path.Combine(outputDirectory, "lightgbm-direction-v1.zip"));
            return new DirectionResult(
                new DirectionMetrics(trainingRows.Length, validationRows.Length, metrics.AreaUnderRocCurve, metrics.LogLoss, metrics.Accuracy),
                probabilities);
        }

        /// <summary>训练单一真实方向的 LightGBM 净 R 回归模型。</summary>
        /// <param name="ml">ML.NET 上下文。</param>
        /// <param name="rows">全部开发候选。</param>
        /// <param name="validationCandidates">全部验证候选。</param>
        /// <param name="direction">Up 或 Down。</param>
        /// <param name="outputDirectory">模型输出目录。</param>
        /// <returns>验证指标和全部候选净 R 预测。</returns>
        private static RegressionResult TrainNetR(
            MLContext ml,
            IReadOnlyList<DatasetRow> rows,
            IReadOnlyList<DatasetRow> validationCandidates,
            string direction,
            string outputDirectory)
        {
            var trainingRows = rows.Where(row => row.Split == "train" && row.HasTrade && row.DirectionLabel == direction).ToArray();
            var validationRows = rows.Where(row => row.Split == "validation" && row.HasTrade && row.DirectionLabel == direction).ToArray();
            var trainingData = ml.Data.LoadFromEnumerable(trainingRows.Select(ToRegressionInput));
            var validationData = ml.Data.LoadFromEnumerable(validationRows.Select(ToRegressionInput));
            var allValidationData = ml.Data.LoadFromEnumerable(validationCandidates.Select(ToRegressionInput));
            var options = new LightGbmRegressionTrainer.Options
            {
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
                NumberOfIterations = Iterations,
                NumberOfLeaves = Leaves,
                MinimumExampleCountPerLeaf = MinimumLeafSamples,
                LearningRate = LearningRate,
                NumberOfThreads = 1,
                Seed = RandomSeed
            };
            var model = ml.Regression.Trainers.LightGbm(options).Fit(trainingData);
            var metrics = ml.Regression.Evaluate(model.Transform(validationData), "Label", "Score");
            var predictions = ml.Data.CreateEnumerable<RegressionPrediction>(
                model.Transform(allValidationData),
                reuseRowObject: false).Select(item => item.Score).ToArray();
            ml.Model.Save(model, trainingData.Schema, Path.Combine(outputDirectory, "lightgbm-" + direction.ToLowerInvariant() + "-net-r-v1.zip"));
            return new RegressionResult(
                new RegressionMetricsRecord(trainingRows.Length, validationRows.Length, metrics.RSquared, metrics.RootMeanSquaredError, metrics.MeanAbsoluteError),
                predictions);
        }

        /// <summary>转换为方向二分类输入。</summary>
        /// <param name="row">数据集行。</param>
        /// <returns>Up 为正类的输入。</returns>
        private static BinaryInput ToDirectionInput(DatasetRow row)
        {
            return new BinaryInput { Label = row.DirectionLabel == "Up", Features = row.Features };
        }

        /// <summary>转换为净 R 回归输入。</summary>
        /// <param name="row">数据集行。</param>
        /// <returns>净 R 标签输入。</returns>
        private static RegressionInput ToRegressionInput(DatasetRow row)
        {
            return new RegressionInput { Label = row.NetR, Features = row.Features };
        }

        /// <summary>写出方向概率和方向条件净 R 预测。</summary>
        /// <param name="outputDirectory">输出目录。</param>
        /// <param name="rows">全部验证候选。</param>
        /// <param name="direction">方向模型结果。</param>
        /// <param name="upNetR">Up 净 R 结果。</param>
        /// <param name="downNetR">Down 净 R 结果。</param>
        private static void WritePredictions(
            string outputDirectory,
            IReadOnlyList<DatasetRow> rows,
            DirectionResult direction,
            RegressionResult upNetR,
            RegressionResult downNetR)
        {
            using var writer = new StreamWriter(Path.Combine(outputDirectory, "lightgbm-validation-predictions-v1.csv"), false);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
            csv.WriteField("signal_identity");
            csv.WriteField("score_Up");
            csv.WriteField("score_Down");
            csv.WriteField("predicted_up_net_r");
            csv.WriteField("predicted_down_net_r");
            csv.NextRecord();
            for (var index = 0; index < rows.Count; index++)
            {
                csv.WriteField(rows[index].SignalIdentity);
                csv.WriteField(direction.UpProbabilities[index]);
                csv.WriteField(1.0f - direction.UpProbabilities[index]);
                csv.WriteField(upNetR.Predictions[index]);
                csv.WriteField(downNetR.Predictions[index]);
                csv.NextRecord();
            }
        }

        /// <summary>写出 LightGBM 配置和验证指标。</summary>
        /// <param name="outputDirectory">输出目录。</param>
        /// <param name="datasetPath">label-v2 数据集路径。</param>
        /// <param name="direction">方向指标。</param>
        /// <param name="upNetR">Up 净 R 指标。</param>
        /// <param name="downNetR">Down 净 R 指标。</param>
        private static void WriteReport(
            string outputDirectory,
            string datasetPath,
            DirectionMetrics direction,
            RegressionMetricsRecord upNetR,
            RegressionMetricsRecord downNetR)
        {
            var payload = new
            {
                ModelVersion = "lightgbm-research-v1",
                FeatureSchemaVersion = FeatureSchema.Version,
                LabelVersion = "label-v2",
                DatasetPath = datasetPath,
                Configuration = new { Iterations, Leaves, MinimumLeafSamples, LearningRate, NumberOfThreads = 1, RandomSeed },
                Direction = direction,
                UpNetR = upNetR,
                DownNetR = downNetR,
                FinalTestAccessed = false
            };
            File.WriteAllText(
                Path.Combine(outputDirectory, "lightgbm-research-v1.json"),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>保存候选数据。</summary>
        private sealed record DatasetRow(string SignalIdentity, string Split, string DirectionLabel, bool HasTrade, float NetR, float[] Features);

        /// <summary>保存二分类输入。</summary>
        private sealed class BinaryInput
        {
            /// <summary>Up 为 true。</summary>
            public bool Label { get; set; }

            /// <summary>固定特征。</summary>
            [VectorType(FeatureSchema.Count)]
            public float[] Features { get; set; } = new float[FeatureSchema.Count];
        }

        /// <summary>保存净 R 回归输入。</summary>
        private sealed class RegressionInput
        {
            /// <summary>净 R 标签。</summary>
            public float Label { get; set; }

            /// <summary>固定特征。</summary>
            [VectorType(FeatureSchema.Count)]
            public float[] Features { get; set; } = new float[FeatureSchema.Count];
        }

        /// <summary>保存二分类概率。</summary>
        private sealed class BinaryPrediction
        {
            /// <summary>Up 概率。</summary>
            [ColumnName("Probability")]
            public float Probability { get; set; }
        }

        /// <summary>保存回归预测。</summary>
        private sealed class RegressionPrediction
        {
            /// <summary>净 R 预测。</summary>
            [ColumnName("Score")]
            public float Score { get; set; }
        }

        /// <summary>保存方向验证指标。</summary>
        private sealed record DirectionMetrics(int TrainCount, int ValidationCount, double AreaUnderRocCurve, double LogLoss, double Accuracy);

        /// <summary>保存回归验证指标。</summary>
        private sealed record RegressionMetricsRecord(int TrainCount, int ValidationCount, double RSquared, double RootMeanSquaredError, double MeanAbsoluteError);

        /// <summary>保存方向指标和全部候选概率。</summary>
        private sealed record DirectionResult(DirectionMetrics Metrics, IReadOnlyList<float> UpProbabilities);

        /// <summary>保存回归指标和全部候选预测。</summary>
        private sealed record RegressionResult(RegressionMetricsRecord Metrics, IReadOnlyList<float> Predictions);
    }
}
