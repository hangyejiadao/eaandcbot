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

namespace InsideBarMachineLearning.QualityTraining
{
    /// <summary>训练成本后盈利概率模型并输出全部验证候选的质量概率。</summary>
    internal static class Program
    {
        private const int RandomSeed = 1729;
        private const int MaximumIterations = 100;
        private const float L1Regularization = 0.0f;
        private const float L2Regularization = 0.001f;
        private const int TreeCount = 100;
        private const int TreeLeaves = 8;
        private const int MinimumLeafSamples = 30;
        private const double TreeLearningRate = 0.05;

        /// <summary>读取冻结数据集、训练质量模型并保存模型与验证预测。</summary>
        /// <param name="args">依次为数据集 CSV 和输出目录。</param>
        /// <returns>成功返回 0，失败返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length is < 2 or > 3)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.QualityTraining <dataset.csv> <output-directory> [logistic|tree]");
                return 2;
            }

            try
            {
                var datasetPath = Path.GetFullPath(args[0]);
                var outputDirectory = Path.GetFullPath(args[1]);
                var modelKind = args.Length == 3 ? args[2].ToLowerInvariant() : "logistic";
                Directory.CreateDirectory(outputDirectory);
                var rows = ReadRows(datasetPath);
                var trainingRows = rows.Where(row => row.Split == "train" && row.HasTradeOutcome).ToArray();
                var validationRows = rows.Where(row => row.Split == "validation").ToArray();
                var validationTradeRows = validationRows.Where(row => row.HasTradeOutcome).ToArray();
                if (trainingRows.Length == 0 || validationRows.Length == 0 || validationTradeRows.Length == 0)
                    throw new InvalidDataException("Quality training or validation rows are empty.");

                var ml = new MLContext(RandomSeed);
                if (modelKind == "directional-tree")
                    return RunDirectionalTrees(ml, datasetPath, outputDirectory, trainingRows, validationRows);
                var trainingData = ml.Data.LoadFromEnumerable(trainingRows.Select(ToModelInput));
                var validationTradeData = ml.Data.LoadFromEnumerable(validationTradeRows.Select(ToModelInput));
                var validationAllData = ml.Data.LoadFromEnumerable(validationRows.Select(ToModelInput));
                var pipeline = BuildPipeline(ml, modelKind, out var modelVersion, out var trainingConfiguration);
                var model = pipeline.Fit(trainingData);
                var scoredTradeValidation = model.Transform(validationTradeData);
                var metrics = ml.BinaryClassification.Evaluate(
                    scoredTradeValidation,
                    labelColumnName: "Label",
                    scoreColumnName: "Score",
                    probabilityColumnName: "Probability",
                    predictedLabelColumnName: "PredictedLabel");
                var scoredAllValidation = model.Transform(validationAllData);
                var predictions = ml.Data.CreateEnumerable<QualityPrediction>(scoredAllValidation, reuseRowObject: false).ToArray();

                ml.Model.Save(model, trainingData.Schema, Path.Combine(outputDirectory, modelVersion + ".zip"));
                WritePredictions(Path.Combine(outputDirectory, "quality-validation-predictions-v1.csv"), validationRows, predictions);
                WriteReport(outputDirectory, datasetPath, modelVersion, trainingConfiguration, trainingRows, validationTradeRows, metrics);
                Console.WriteLine(
                    "{0} completed. TrainTrades={1}, ValidationTrades={2}, AUC={3:F4}, LogLoss={4:F4}",
                    modelVersion,
                    trainingRows.Length,
                    validationTradeRows.Length,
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

        /// <summary>分别训练 Up 和 Down 的成本后盈利质量树，并输出双方向概率。</summary>
        /// <param name="ml">ML.NET 上下文。</param>
        /// <param name="datasetPath">冻结数据集路径。</param>
        /// <param name="outputDirectory">模型和报告输出目录。</param>
        /// <param name="trainingRows">训练期实际交易。</param>
        /// <param name="validationRows">全部验证候选。</param>
        /// <returns>成功返回 0。</returns>
        private static int RunDirectionalTrees(
            MLContext ml,
            string datasetPath,
            string outputDirectory,
            IReadOnlyList<QualityDatasetRow> trainingRows,
            IReadOnlyList<QualityDatasetRow> validationRows)
        {
            var upResult = TrainDirectionalTree(ml, "Up", trainingRows, validationRows, outputDirectory);
            var downResult = TrainDirectionalTree(ml, "Down", trainingRows, validationRows, outputDirectory);
            var predictionPath = Path.Combine(outputDirectory, "quality-directional-validation-predictions-v1.csv");
            using (var writer = new StreamWriter(predictionPath, false))
            using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
            {
                csv.WriteField("signal_identity");
                csv.WriteField("quality_probability_up");
                csv.WriteField("quality_probability_down");
                csv.NextRecord();
                for (var index = 0; index < validationRows.Count; index++)
                {
                    csv.WriteField(validationRows[index].SignalIdentity);
                    csv.WriteField(upResult.AllPredictions[index].Probability);
                    csv.WriteField(downResult.AllPredictions[index].Probability);
                    csv.NextRecord();
                }
            }

            var payload = new
            {
                ModelVersion = "quality-directional-tree-v1",
                FeatureSchemaVersion = FeatureSchema.Version,
                Label = "is_profitable_after_cost",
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
                Up = upResult.Metrics,
                Down = downResult.Metrics,
                FinalTestAccessed = false
            };
            File.WriteAllText(
                Path.Combine(outputDirectory, "quality-directional-tree-v1.json"),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine(
                "quality-directional-tree-v1 completed. UpAUC={0:F4}, DownAUC={1:F4}",
                upResult.Metrics.AreaUnderRocCurve,
                downResult.Metrics.AreaUnderRocCurve);
            return 0;
        }

        /// <summary>训练并评估单一真实突破方向的质量树。</summary>
        /// <param name="ml">ML.NET 上下文。</param>
        /// <param name="direction">Up 或 Down 方向标签。</param>
        /// <param name="trainingRows">训练期实际交易。</param>
        /// <param name="validationRows">全部验证候选。</param>
        /// <param name="outputDirectory">模型输出目录。</param>
        /// <returns>验证指标和全部候选预测。</returns>
        private static DirectionalTrainingResult TrainDirectionalTree(
            MLContext ml,
            string direction,
            IReadOnlyList<QualityDatasetRow> trainingRows,
            IReadOnlyList<QualityDatasetRow> validationRows,
            string outputDirectory)
        {
            var directionTraining = trainingRows.Where(row => row.DirectionLabel == direction).ToArray();
            var directionValidation = validationRows.Where(row => row.HasTradeOutcome && row.DirectionLabel == direction).ToArray();
            if (directionTraining.Length == 0 || directionValidation.Length == 0)
                throw new InvalidDataException("Directional quality rows are empty for " + direction);
            var trainingData = ml.Data.LoadFromEnumerable(directionTraining.Select(ToModelInput));
            var validationData = ml.Data.LoadFromEnumerable(directionValidation.Select(ToModelInput));
            var allValidationData = ml.Data.LoadFromEnumerable(validationRows.Select(ToModelInput));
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
            var scoredValidation = model.Transform(validationData);
            var metrics = ml.BinaryClassification.Evaluate(
                scoredValidation,
                labelColumnName: "Label",
                scoreColumnName: "Score",
                probabilityColumnName: "Probability",
                predictedLabelColumnName: "PredictedLabel");
            var predictions = ml.Data.CreateEnumerable<QualityPrediction>(
                model.Transform(allValidationData),
                reuseRowObject: false).ToArray();
            ml.Model.Save(
                model,
                trainingData.Schema,
                Path.Combine(outputDirectory, "quality-" + direction.ToLowerInvariant() + "-tree-v1.zip"));
            return new DirectionalTrainingResult(
                new DirectionalMetrics(
                    directionTraining.Length,
                    directionValidation.Length,
                    directionTraining.Count(row => row.IsProfitable),
                    directionValidation.Count(row => row.IsProfitable),
                    metrics.AreaUnderRocCurve,
                    metrics.AreaUnderPrecisionRecallCurve,
                    metrics.LogLoss,
                    metrics.Accuracy,
                    metrics.F1Score),
                predictions);
        }

        /// <summary>按模型模式创建固定配置的质量训练流水线。</summary>
        /// <param name="ml">ML.NET 上下文。</param>
        /// <param name="modelKind">模型模式，只允许 logistic 或 tree。</param>
        /// <param name="modelVersion">返回模型版本。</param>
        /// <param name="trainingConfiguration">返回可序列化训练配置。</param>
        /// <returns>成本后盈利二分类训练流水线。</returns>
        private static IEstimator<ITransformer> BuildPipeline(
            MLContext ml,
            string modelKind,
            out string modelVersion,
            out object trainingConfiguration)
        {
            if (modelKind == "logistic")
            {
                modelVersion = "quality-logistic-v1";
                trainingConfiguration = new
                {
                    MaximumIterations,
                    L1Regularization,
                    L2Regularization,
                    NumberOfThreads = 1,
                    Shuffle = false,
                    Normalization = "NormalizeMeanVariance"
                };
                var options = new SdcaLogisticRegressionBinaryTrainer.Options
                {
                    LabelColumnName = "Label",
                    FeatureColumnName = "Features",
                    MaximumNumberOfIterations = MaximumIterations,
                    L1Regularization = L1Regularization,
                    L2Regularization = L2Regularization,
                    NumberOfThreads = 1,
                    Shuffle = false
                };
                return ml.Transforms.NormalizeMeanVariance("Features")
                    .Append(ml.BinaryClassification.Trainers.SdcaLogisticRegression(options));
            }

            if (modelKind == "tree")
            {
                modelVersion = "quality-tree-v1";
                trainingConfiguration = new
                {
                    TreeCount,
                    TreeLeaves,
                    MinimumLeafSamples,
                    TreeLearningRate,
                    NumberOfThreads = 1,
                    Seed = RandomSeed,
                    Normalization = "None"
                };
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
                return ml.BinaryClassification.Trainers.FastTree(options);
            }

            throw new ArgumentException("Model mode must be logistic or tree.", nameof(modelKind));
        }

        /// <summary>读取所有基线可用且方向标签有效的训练和验证候选。</summary>
        /// <param name="path">冻结数据集 CSV 路径。</param>
        /// <returns>训练与验证候选。</returns>
        private static IReadOnlyList<QualityDatasetRow> ReadRows(string path)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var rows = new List<QualityDatasetRow>();

            while (csv.Read())
            {
                if (!csv.GetField<bool>("is_baseline_eligible") || csv.GetField("label_quality") != "Valid")
                    continue;
                var split = csv.GetField("dataset_split") ?? string.Empty;
                if (split != "train" && split != "validation")
                    continue;
                var outcomeText = csv.GetField("is_profitable_after_cost");
                var hasTradeOutcome = !string.IsNullOrWhiteSpace(outcomeText);
                var isProfitable = hasTradeOutcome && bool.Parse(outcomeText!);
                var features = FeatureSchema.GetNames().Select(name => csv.GetField<float>(name)).ToArray();
                rows.Add(new QualityDatasetRow(
                    csv.GetField("signal_identity") ?? string.Empty,
                    split,
                    csv.GetField("direction_label") ?? string.Empty,
                    hasTradeOutcome,
                    isProfitable,
                    features));
            }

            return rows;
        }

        /// <summary>把数据集行转换为 ML.NET 输入。</summary>
        /// <param name="row">质量数据集行。</param>
        /// <returns>固定 20 特征的二分类输入。</returns>
        private static QualityModelInput ToModelInput(QualityDatasetRow row)
        {
            return new QualityModelInput { Label = row.IsProfitable, Features = row.Features };
        }

        /// <summary>写出全部验证候选的质量概率。</summary>
        /// <param name="path">预测 CSV 输出路径。</param>
        /// <param name="rows">验证候选元数据。</param>
        /// <param name="predictions">逐行对齐的质量预测。</param>
        private static void WritePredictions(
            string path,
            IReadOnlyList<QualityDatasetRow> rows,
            IReadOnlyList<QualityPrediction> predictions)
        {
            if (rows.Count != predictions.Count)
                throw new InvalidDataException("Quality validation rows and predictions are not aligned.");
            using var writer = new StreamWriter(path, false);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
            csv.WriteField("signal_identity");
            csv.WriteField("quality_probability");
            csv.NextRecord();
            for (var index = 0; index < rows.Count; index++)
            {
                csv.WriteField(rows[index].SignalIdentity);
                csv.WriteField(predictions[index].Probability);
                csv.NextRecord();
            }
        }

        /// <summary>写出结构化质量模型配置和验证指标。</summary>
        /// <param name="outputDirectory">输出目录。</param>
        /// <param name="datasetPath">输入数据集路径。</param>
        /// <param name="modelVersion">固定模型版本。</param>
        /// <param name="trainingConfiguration">可序列化训练配置。</param>
        /// <param name="trainingRows">训练期实际交易。</param>
        /// <param name="validationRows">验证期实际交易。</param>
        /// <param name="metrics">验证二分类指标。</param>
        private static void WriteReport(
            string outputDirectory,
            string datasetPath,
            string modelVersion,
            object trainingConfiguration,
            IReadOnlyList<QualityDatasetRow> trainingRows,
            IReadOnlyList<QualityDatasetRow> validationRows,
            CalibratedBinaryClassificationMetrics metrics)
        {
            var payload = new
            {
                ModelVersion = modelVersion,
                FeatureSchemaVersion = FeatureSchema.Version,
                Label = "is_profitable_after_cost",
                RandomSeed,
                DatasetPath = datasetPath,
                TrainTradeCount = trainingRows.Count,
                ValidationTradeCount = validationRows.Count,
                TrainPositiveCount = trainingRows.Count(row => row.IsProfitable),
                ValidationPositiveCount = validationRows.Count(row => row.IsProfitable),
                TrainingConfiguration = trainingConfiguration,
                metrics.AreaUnderRocCurve,
                metrics.AreaUnderPrecisionRecallCurve,
                metrics.Accuracy,
                metrics.F1Score,
                metrics.LogLoss,
                metrics.PositivePrecision,
                metrics.PositiveRecall,
                metrics.NegativePrecision,
                metrics.NegativeRecall,
                FinalTestAccessed = false
            };
            File.WriteAllText(
                Path.Combine(outputDirectory, modelVersion + ".json"),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>保存质量训练需要的候选元数据和特征。</summary>
        private sealed record QualityDatasetRow(
            string SignalIdentity,
            string Split,
            string DirectionLabel,
            bool HasTradeOutcome,
            bool IsProfitable,
            float[] Features);

        /// <summary>保存单方向质量模型的样本数和验证指标。</summary>
        private sealed record DirectionalMetrics(
            int TrainTradeCount,
            int ValidationTradeCount,
            int TrainPositiveCount,
            int ValidationPositiveCount,
            double AreaUnderRocCurve,
            double AreaUnderPrecisionRecallCurve,
            double LogLoss,
            double Accuracy,
            double F1Score);

        /// <summary>保存单方向指标和全部验证候选预测。</summary>
        private sealed record DirectionalTrainingResult(
            DirectionalMetrics Metrics,
            IReadOnlyList<QualityPrediction> AllPredictions);
    }
}
