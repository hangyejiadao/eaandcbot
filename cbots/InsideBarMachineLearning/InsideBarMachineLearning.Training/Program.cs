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

namespace InsideBarMachineLearning.Training
{
    /// <summary>训练 feature-schema-v1/label-v1 三分类最大熵逻辑回归并评估 2023 验证集。</summary>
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

        /// <summary>读取冻结数据集、训练模型并输出模型、指标、系数和验证预测。</summary>
        /// <param name="args">依次为数据集 CSV、输出目录。</param>
        /// <returns>成功时返回 0，失败时返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length is < 2 or > 3)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.Training <dataset.csv> <output-directory> [logistic|tree]");
                return 2;
            }

            try
            {
                var datasetPath = Path.GetFullPath(args[0]);
                var outputDirectory = Path.GetFullPath(args[1]);
                var modelKind = args.Length == 3 ? args[2].ToLowerInvariant() : "logistic";
                Directory.CreateDirectory(outputDirectory);
                var rows = ReadRows(datasetPath);
                var trainingRows = rows.Where(row => row.Split == "train" && row.IsEligible && row.LabelQuality == "Valid").ToArray();
                var validationRows = rows.Where(row => row.Split == "validation" && row.IsEligible && row.LabelQuality == "Valid").ToArray();
                if (trainingRows.Length == 0 || validationRows.Length == 0)
                    throw new InvalidDataException("Training or validation rows are empty.");

                var ml = new MLContext(RandomSeed);
                var trainData = ml.Data.LoadFromEnumerable(trainingRows.Select(ToModelInput));
                var validationData = ml.Data.LoadFromEnumerable(validationRows.Select(ToModelInput));
                var pipeline = BuildPipeline(ml, modelKind, out var modelVersion, out var trainingConfiguration);

                var model = pipeline.Fit(trainData);
                var scoredValidation = model.Transform(validationData);
                var metrics = ml.MulticlassClassification.Evaluate(scoredValidation, "Label", "Score", "PredictedLabel");
                ml.Model.Save(model, trainData.Schema, Path.Combine(outputDirectory, modelVersion + ".zip"));

                var slotNames = GetScoreSlotNames(scoredValidation.Schema);
                var predictions = ml.Data.CreateEnumerable<ModelPrediction>(scoredValidation, reuseRowObject: false).ToArray();
                WritePredictions(Path.Combine(outputDirectory, "validation-predictions-v1.csv"), validationRows, predictions, slotNames);
                var coefficientReport = modelKind == "logistic" ? ExtractCoefficients(model, slotNames) : null;
                var calibrationReport = BuildCalibrationReport(validationRows, predictions, slotNames);
                WriteReports(
                    outputDirectory,
                    datasetPath,
                    modelVersion,
                    trainingConfiguration,
                    trainingRows,
                    validationRows,
                    metrics,
                    slotNames,
                    coefficientReport,
                    calibrationReport);

                Console.WriteLine("{0} completed. Train={1}, Validation={2}, MacroAccuracy={3:F4}, LogLoss={4:F4}",
                    modelVersion,
                    trainingRows.Length,
                    validationRows.Length,
                    metrics.MacroAccuracy,
                    metrics.LogLoss);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }

        /// <summary>按显式模型模式创建冻结配置的训练流水线。</summary>
        /// <param name="ml">ML.NET 上下文。</param>
        /// <param name="modelKind">模型模式，只允许 logistic 或 tree。</param>
        /// <param name="modelVersion">返回固定模型版本。</param>
        /// <param name="trainingConfiguration">返回可序列化训练配置。</param>
        /// <returns>从字符串标签到字符串预测标签的完整流水线。</returns>
        private static IEstimator<ITransformer> BuildPipeline(
            MLContext ml,
            string modelKind,
            out string modelVersion,
            out object trainingConfiguration)
        {
            var labelMapping = ml.Transforms.Conversion.MapValueToKey("Label");
            if (modelKind == "logistic")
            {
                modelVersion = "logistic-regression-v1";
                trainingConfiguration = new
                {
                    MaximumIterations,
                    L1Regularization,
                    L2Regularization,
                    NumberOfThreads = 1,
                    Shuffle = false,
                    Normalization = "NormalizeMeanVariance"
                };
                var options = new SdcaMaximumEntropyMulticlassTrainer.Options
                {
                    LabelColumnName = "Label",
                    FeatureColumnName = "Features",
                    MaximumNumberOfIterations = MaximumIterations,
                    L1Regularization = L1Regularization,
                    L2Regularization = L2Regularization,
                    NumberOfThreads = 1,
                    Shuffle = false
                };

                return labelMapping
                    .Append(ml.Transforms.NormalizeMeanVariance("Features"))
                    .Append(ml.MulticlassClassification.Trainers.SdcaMaximumEntropy(options))
                    .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));
            }

            if (modelKind == "tree")
            {
                modelVersion = "fast-tree-ova-v1";
                trainingConfiguration = new
                {
                    TreeCount,
                    TreeLeaves,
                    MinimumLeafSamples,
                    TreeLearningRate,
                    NumberOfThreads = 1,
                    Seed = RandomSeed,
                    Normalization = "None",
                    MulticlassStrategy = "OneVersusAll"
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
                var binaryTrainer = ml.BinaryClassification.Trainers.FastTree(options);

                return labelMapping
                    .Append(ml.MulticlassClassification.Trainers.OneVersusAll(
                        binaryTrainer,
                        labelColumnName: "Label",
                        useProbabilities: true))
                    .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));
            }

            throw new ArgumentException("Model mode must be logistic or tree.", nameof(modelKind));
        }

        /// <summary>读取样本 CSV，但只保留模型输入和固定切分元数据。</summary>
        /// <param name="path">样本 CSV 路径。</param>
        /// <returns>训练、验证和封存测试元数据行。</returns>
        private static IReadOnlyList<DatasetRow> ReadRows(string path)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var rows = new List<DatasetRow>();

            while (csv.Read())
            {
                var features = FeatureSchema.GetNames().Select(name => csv.GetField<float>(name)).ToArray();
                rows.Add(new DatasetRow(
                    csv.GetField("signal_identity") ?? string.Empty,
                    csv.GetField("direction_label") ?? string.Empty,
                    csv.GetField("label_quality") ?? string.Empty,
                    csv.GetField<bool>("is_baseline_eligible"),
                    csv.GetField("dataset_split") ?? string.Empty,
                    features));
            }

            return rows;
        }

        /// <summary>把数据集行转换为 ML.NET 输入。</summary>
        /// <param name="row">冻结数据集行。</param>
        /// <returns>ML.NET 输入。</returns>
        private static ModelInput ToModelInput(DatasetRow row)
        {
            return new ModelInput { Label = row.DirectionLabel, Features = row.Features };
        }

        /// <summary>读取 Score 列的类别槽位名称。</summary>
        /// <param name="schema">模型输出模式。</param>
        /// <returns>与 Score 数组一致的类别名称。</returns>
        private static string[] GetScoreSlotNames(DataViewSchema schema)
        {
            var column = schema["Score"];
            VBuffer<ReadOnlyMemory<char>> slots = default;
            column.GetSlotNames(ref slots);
            return slots.DenseValues().Select(value => value.ToString()).ToArray();
        }

        /// <summary>从最大熵分类器提取各类别偏置和 feature-schema-v1 系数。</summary>
        /// <param name="model">训练完成的转换器链。</param>
        /// <param name="slotNames">Score 类别名称。</param>
        /// <returns>可序列化系数报告。</returns>
        private static object ExtractCoefficients(ITransformer model, IReadOnlyList<string> slotNames)
        {
            var prediction = ((IEnumerable<ITransformer>)model)
                .OfType<MulticlassPredictionTransformer<MaximumEntropyModelParameters>>()
                .Single();
            var weights = default(VBuffer<float>[]);
            prediction.Model.GetWeights(ref weights, out var classCount);
            var biases = prediction.Model.GetBiases().ToArray();

            if (classCount != slotNames.Count || biases.Length != slotNames.Count)
                throw new InvalidDataException("Model class count does not match Score slot names.");

            return slotNames.Select((label, classIndex) => new
            {
                Label = label,
                Bias = biases[classIndex],
                WeightSpace = "normalized-feature-space",
                Coefficients = FeatureSchema.GetNames().Select((feature, featureIndex) => new
                {
                    Feature = feature,
                    Weight = weights[classIndex].GetItemOrDefault(featureIndex)
                }).ToArray()
            }).ToArray();
        }

        /// <summary>按类别计算验证集 Brier Score、ECE 和十等宽概率分箱。</summary>
        /// <param name="rows">验证集元数据和真实标签。</param>
        /// <param name="predictions">与验证集逐行对齐的预测概率。</param>
        /// <param name="slotNames">预测分数对应的类别名称。</param>
        /// <returns>逐类别概率校准统计。</returns>
        private static IReadOnlyList<CalibrationClassReport> BuildCalibrationReport(
            IReadOnlyList<DatasetRow> rows,
            IReadOnlyList<ModelPrediction> predictions,
            IReadOnlyList<string> slotNames)
        {
            if (rows.Count != predictions.Count)
                throw new InvalidDataException("Validation rows and predictions are not aligned.");

            return slotNames.Select((label, classIndex) =>
            {
                var bins = Enumerable.Range(0, 10).Select(index => new CalibrationBin(index)).ToArray();
                var squaredError = 0.0;

                for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
                {
                    var probability = predictions[rowIndex].Score[classIndex];
                    var outcome = rows[rowIndex].DirectionLabel == label ? 1.0 : 0.0;
                    squaredError += Math.Pow(probability - outcome, 2);
                    var binIndex = Math.Min((int)(probability * bins.Length), bins.Length - 1);
                    bins[binIndex].Add(probability, outcome);
                }

                var populatedBins = bins.Where(bin => bin.Count > 0).ToArray();
                var expectedCalibrationError = populatedBins.Sum(bin =>
                    (double)bin.Count / rows.Count * Math.Abs(bin.AverageProbability - bin.ActualRate));

                return new CalibrationClassReport(
                    label,
                    squaredError / rows.Count,
                    expectedCalibrationError,
                    populatedBins);
            }).ToArray();
        }

        /// <summary>写出逐样本验证预测和类别分数。</summary>
        /// <param name="path">输出 CSV 路径。</param>
        /// <param name="rows">验证集元数据。</param>
        /// <param name="predictions">模型预测。</param>
        /// <param name="slotNames">分数槽位名称。</param>
        private static void WritePredictions(
            string path,
            IReadOnlyList<DatasetRow> rows,
            IReadOnlyList<ModelPrediction> predictions,
            IReadOnlyList<string> slotNames)
        {
            using var writer = new StreamWriter(path, false);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
            csv.WriteField("signal_identity");
            csv.WriteField("true_label");
            csv.WriteField("predicted_label");
            foreach (var slot in slotNames)
                csv.WriteField("score_" + slot);
            csv.NextRecord();

            for (var index = 0; index < rows.Count; index++)
            {
                csv.WriteField(rows[index].SignalIdentity);
                csv.WriteField(rows[index].DirectionLabel);
                csv.WriteField(predictions[index].PredictedLabel);
                foreach (var score in predictions[index].Score)
                    csv.WriteField(score);
                csv.NextRecord();
            }
        }

        /// <summary>写出结构化指标、系数和人工可读验证报告。</summary>
        /// <param name="outputDirectory">输出目录。</param>
        /// <param name="datasetPath">输入数据集路径。</param>
        /// <param name="modelVersion">固定模型版本。</param>
        /// <param name="trainingConfiguration">可序列化训练配置。</param>
        /// <param name="trainingRows">训练行。</param>
        /// <param name="validationRows">验证行。</param>
        /// <param name="metrics">ML.NET 多分类指标。</param>
        /// <param name="slotNames">类别名称。</param>
        /// <param name="coefficientReport">逻辑回归系数。</param>
        /// <param name="calibrationReport">逐类别概率校准统计。</param>
        private static void WriteReports(
            string outputDirectory,
            string datasetPath,
            string modelVersion,
            object trainingConfiguration,
            IReadOnlyList<DatasetRow> trainingRows,
            IReadOnlyList<DatasetRow> validationRows,
            MulticlassClassificationMetrics metrics,
            IReadOnlyList<string> slotNames,
            object? coefficientReport,
            IReadOnlyList<CalibrationClassReport> calibrationReport)
        {
            var payload = new
            {
                ModelVersion = modelVersion,
                FeatureSchemaVersion = FeatureSchema.Version,
                LabelVersion = "label-v1",
                RandomSeed,
                TrainingConfiguration = trainingConfiguration,
                DatasetPath = datasetPath,
                TrainCount = trainingRows.Count,
                ValidationCount = validationRows.Count,
                TrainDistribution = trainingRows.GroupBy(row => row.DirectionLabel).ToDictionary(group => group.Key, group => group.Count()),
                ValidationDistribution = validationRows.GroupBy(row => row.DirectionLabel).ToDictionary(group => group.Key, group => group.Count()),
                ScoreSlots = slotNames,
                metrics.MacroAccuracy,
                metrics.MicroAccuracy,
                metrics.LogLoss,
                metrics.LogLossReduction,
                PerClassLogLoss = metrics.PerClassLogLoss,
                ConfusionMatrix = metrics.ConfusionMatrix.Counts,
                Coefficients = coefficientReport,
                Calibration = calibrationReport
            };
            File.WriteAllText(
                Path.Combine(outputDirectory, modelVersion + ".json"),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));

            var lines = new[]
            {
                "# 三分类模型验证报告",
                string.Empty,
                "- 模型：" + modelVersion,
                "- 特征：feature-schema-v1",
                "- 标签：label-v1",
                "- 随机种子：" + RandomSeed,
                "- 训练配置：见同目录 JSON 的 TrainingConfiguration",
                "- 训练样本：" + trainingRows.Count,
                "- 验证样本：" + validationRows.Count,
                "- Macro Accuracy：" + metrics.MacroAccuracy.ToString("F4", CultureInfo.InvariantCulture),
                "- Micro Accuracy：" + metrics.MicroAccuracy.ToString("F4", CultureInfo.InvariantCulture),
                "- Log Loss：" + metrics.LogLoss.ToString("F4", CultureInfo.InvariantCulture),
                "- Log Loss Reduction：" + metrics.LogLossReduction.ToString("F4", CultureInfo.InvariantCulture),
                "- Score 槽位：" + string.Join(", ", slotNames),
                "- 校准：" + string.Join("；", calibrationReport.Select(report => string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} Brier={1:F4}, ECE={2:F4}",
                    report.Label,
                    report.BrierScore,
                    report.ExpectedCalibrationError))),
                string.Empty,
                "2024-2025 最终测试区未参与训练、标准化、阈值或本报告指标。"
            };
            File.WriteAllLines(Path.Combine(outputDirectory, modelVersion + ".md"), lines);
        }

        /// <summary>保存单一类别的概率校准统计。</summary>
        private sealed class CalibrationClassReport
        {
            /// <summary>创建单一类别的概率校准统计。</summary>
            /// <param name="label">类别名称。</param>
            /// <param name="brierScore">该类别的一对其余 Brier Score。</param>
            /// <param name="expectedCalibrationError">十等宽分箱的期望校准误差。</param>
            /// <param name="bins">非空概率分箱。</param>
            public CalibrationClassReport(string label, double brierScore, double expectedCalibrationError, IReadOnlyList<CalibrationBin> bins)
            {
                Label = label;
                BrierScore = brierScore;
                ExpectedCalibrationError = expectedCalibrationError;
                Bins = bins;
            }

            /// <summary>类别名称。</summary>
            public string Label { get; }

            /// <summary>该类别的一对其余 Brier Score。</summary>
            public double BrierScore { get; }

            /// <summary>十等宽分箱的期望校准误差。</summary>
            public double ExpectedCalibrationError { get; }

            /// <summary>非空概率分箱。</summary>
            public IReadOnlyList<CalibrationBin> Bins { get; }
        }

        /// <summary>累积一个等宽概率分箱的预测与实际频率。</summary>
        private sealed class CalibrationBin
        {
            private double _probabilitySum;
            private double _outcomeSum;

            /// <summary>创建概率分箱。</summary>
            /// <param name="index">从零开始的分箱编号。</param>
            public CalibrationBin(int index)
            {
                LowerBound = index / 10.0;
                UpperBound = (index + 1) / 10.0;
            }

            /// <summary>分箱下界，包含该值。</summary>
            public double LowerBound { get; }

            /// <summary>分箱上界；最后一档包含 1.0。</summary>
            public double UpperBound { get; }

            /// <summary>样本数量。</summary>
            public int Count { get; private set; }

            /// <summary>分箱平均预测概率。</summary>
            public double AverageProbability => Count == 0 ? 0.0 : _probabilitySum / Count;

            /// <summary>分箱实际发生率。</summary>
            public double ActualRate => Count == 0 ? 0.0 : _outcomeSum / Count;

            /// <summary>把一个预测概率和二元结果加入分箱。</summary>
            /// <param name="probability">模型预测概率。</param>
            /// <param name="outcome">类别命中为 1，否则为 0。</param>
            public void Add(double probability, double outcome)
            {
                Count++;
                _probabilitySum += probability;
                _outcomeSum += outcome;
            }
        }

        /// <summary>保存从数据集读取的模型输入和切分元数据。</summary>
        private sealed class DatasetRow
        {
            /// <summary>创建数据集行。</summary>
            /// <param name="signalIdentity">事件标识。</param>
            /// <param name="directionLabel">方向标签。</param>
            /// <param name="labelQuality">标签质量。</param>
            /// <param name="isEligible">基线资格。</param>
            /// <param name="split">数据集分组。</param>
            /// <param name="features">20 个特征。</param>
            public DatasetRow(string signalIdentity, string directionLabel, string labelQuality, bool isEligible, string split, float[] features)
            {
                SignalIdentity = signalIdentity;
                DirectionLabel = directionLabel;
                LabelQuality = labelQuality;
                IsEligible = isEligible;
                Split = split;
                Features = features;
            }

            /// <summary>事件标识。</summary>
            public string SignalIdentity { get; }

            /// <summary>方向标签。</summary>
            public string DirectionLabel { get; }

            /// <summary>标签质量。</summary>
            public string LabelQuality { get; }

            /// <summary>基线资格。</summary>
            public bool IsEligible { get; }

            /// <summary>数据集分组。</summary>
            public string Split { get; }

            /// <summary>固定特征。</summary>
            public float[] Features { get; }
        }
    }
}
