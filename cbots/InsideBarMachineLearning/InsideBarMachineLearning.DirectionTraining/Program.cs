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
using Microsoft.ML.Trainers;
using Microsoft.ML.Trainers.FastTree;

namespace InsideBarMachineLearning.DirectionTraining
{
    /// <summary>训练只区分 Up 和 Down 的二分类方向模型。</summary>
    internal static class Program
    {
        private const int RandomSeed = 1729;
        private const int TreeCount = 100;
        private const int TreeLeaves = 8;
        private const int MinimumLeafSamples = 30;
        private const double TreeLearningRate = 0.05;

        /// <summary>读取冻结数据集、训练二分类方向树并输出验证候选概率。</summary>
        /// <param name="args">依次为数据集 CSV 和输出目录。</param>
        /// <returns>成功返回 0，失败返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.DirectionTraining <dataset.csv> <output-directory>");
                return 2;
            }

            try
            {
                var datasetPath = Path.GetFullPath(args[0]);
                var outputDirectory = Path.GetFullPath(args[1]);
                Directory.CreateDirectory(outputDirectory);
                var rows = ReadRows(datasetPath);
                var trainingRows = rows.Where(row => row.Split == "train" && row.DirectionLabel != "None").ToArray();
                var validationRows = rows.Where(row => row.Split == "validation").ToArray();
                var directionalValidationRows = validationRows.Where(row => row.DirectionLabel != "None").ToArray();
                if (trainingRows.Length == 0 || validationRows.Length == 0 || directionalValidationRows.Length == 0)
                    throw new InvalidDataException("Binary direction rows are empty.");

                var ml = new MLContext(RandomSeed);
                var trainingData = ml.Data.LoadFromEnumerable(trainingRows.Select(ToInput));
                var directionalValidationData = ml.Data.LoadFromEnumerable(directionalValidationRows.Select(ToInput));
                var allValidationData = ml.Data.LoadFromEnumerable(validationRows.Select(ToInput));
                var options = new FastTreeBinaryTrainer.Options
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
                var model = ml.BinaryClassification.Trainers.FastTree(options).Fit(trainingData);
                var metrics = ml.BinaryClassification.Evaluate(
                    model.Transform(directionalValidationData),
                    labelColumnName: "Label",
                    scoreColumnName: "Score",
                    probabilityColumnName: "Probability",
                    predictedLabelColumnName: "PredictedLabel");
                var predictions = ml.Data.CreateEnumerable<DirectionPrediction>(
                    model.Transform(allValidationData),
                    reuseRowObject: false).ToArray();

                ml.Model.Save(model, trainingData.Schema, Path.Combine(outputDirectory, "binary-direction-tree-v1.zip"));
                WritePredictions(Path.Combine(outputDirectory, "validation-predictions-v1.csv"), validationRows, predictions);
                WriteReport(outputDirectory, datasetPath, trainingRows, directionalValidationRows, metrics);
                Console.WriteLine(
                    "binary-direction-tree-v1 completed. Train={0}, Validation={1}, AUC={2:F4}, LogLoss={3:F4}",
                    trainingRows.Length,
                    directionalValidationRows.Length,
                    metrics.AreaUnderRocCurve,
                    metrics.LogLoss);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }

        /// <summary>读取基线可用且标签有效的训练和验证候选。</summary>
        /// <param name="path">冻结数据集路径。</param>
        /// <returns>候选元数据和 20 个固定特征。</returns>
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
                rows.Add(new DatasetRow(
                    csv.GetField("signal_identity") ?? string.Empty,
                    split,
                    csv.GetField("direction_label") ?? string.Empty,
                    FeatureSchema.GetNames().Select(name => csv.GetField<float>(name)).ToArray()));
            }
            return rows;
        }

        /// <summary>把数据集行转换为二分类输入，Up 为正类。</summary>
        /// <param name="row">方向数据集行。</param>
        /// <returns>ML.NET 二分类输入。</returns>
        private static DirectionInput ToInput(DatasetRow row)
        {
            return new DirectionInput { Label = row.DirectionLabel == "Up", Features = row.Features };
        }

        /// <summary>写出全部验证候选的 Up/Down 概率。</summary>
        /// <param name="path">预测 CSV 输出路径。</param>
        /// <param name="rows">验证候选。</param>
        /// <param name="predictions">逐行对齐的方向预测。</param>
        private static void WritePredictions(
            string path,
            IReadOnlyList<DatasetRow> rows,
            IReadOnlyList<DirectionPrediction> predictions)
        {
            using var writer = new StreamWriter(path, false);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
            csv.WriteField("signal_identity");
            csv.WriteField("true_label");
            csv.WriteField("predicted_label");
            csv.WriteField("score_Up");
            csv.WriteField("score_None");
            csv.WriteField("score_Down");
            csv.NextRecord();
            for (var index = 0; index < rows.Count; index++)
            {
                var up = predictions[index].Probability;
                csv.WriteField(rows[index].SignalIdentity);
                csv.WriteField(rows[index].DirectionLabel);
                csv.WriteField(up >= 0.5f ? "Up" : "Down");
                csv.WriteField(up);
                csv.WriteField(0.0);
                csv.WriteField(1.0f - up);
                csv.NextRecord();
            }
        }

        /// <summary>写出二分类方向树的配置和验证指标。</summary>
        /// <param name="outputDirectory">输出目录。</param>
        /// <param name="datasetPath">冻结数据集路径。</param>
        /// <param name="trainingRows">训练方向样本。</param>
        /// <param name="validationRows">验证方向样本。</param>
        /// <param name="metrics">二分类验证指标。</param>
        private static void WriteReport(
            string outputDirectory,
            string datasetPath,
            IReadOnlyList<DatasetRow> trainingRows,
            IReadOnlyList<DatasetRow> validationRows,
            CalibratedBinaryClassificationMetrics metrics)
        {
            var payload = new
            {
                ModelVersion = "binary-direction-tree-v1",
                FeatureSchemaVersion = FeatureSchema.Version,
                DatasetPath = datasetPath,
                PositiveLabel = "Up",
                NegativeLabel = "Down",
                RandomSeed,
                TrainCount = trainingRows.Count,
                ValidationCount = validationRows.Count,
                TrainingConfiguration = new
                {
                    TreeCount,
                    TreeLeaves,
                    MinimumLeafSamples,
                    TreeLearningRate,
                    NumberOfThreads = 1
                },
                metrics.AreaUnderRocCurve,
                metrics.AreaUnderPrecisionRecallCurve,
                metrics.Accuracy,
                metrics.F1Score,
                metrics.LogLoss,
                FinalTestAccessed = false
            };
            File.WriteAllText(
                Path.Combine(outputDirectory, "binary-direction-tree-v1.json"),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>保存方向模型的固定输入。</summary>
        private sealed class DirectionInput
        {
            /// <summary>Up 为 true，Down 为 false。</summary>
            public bool Label { get; set; }

            /// <summary>按当前 FeatureSchema 固定顺序排列的特征。</summary>
            [VectorType(FeatureSchema.Count)]
            public float[] Features { get; set; } = new float[FeatureSchema.Count];
        }

        /// <summary>保存方向模型概率输出。</summary>
        private sealed class DirectionPrediction
        {
            /// <summary>Up 类概率。</summary>
            [ColumnName("Probability")]
            public float Probability { get; set; }
        }

        /// <summary>保存方向候选元数据和固定特征。</summary>
        private sealed record DatasetRow(string SignalIdentity, string Split, string DirectionLabel, float[] Features);
    }
}
