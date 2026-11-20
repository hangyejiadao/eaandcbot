using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CsvHelper;
using PinbarOnnxBot.Core.Features;
using PinbarOnnxBot.Core.Patterns;

namespace PinbarModelResearch
{
    /// <summary>训练 Pinbar R2 常数与逻辑回归简单基线。</summary>
    internal static class Program
    {
        private const int RandomSeed = 1729;
        private const int Iterations = 8000;
        private const double LearningRate = 0.03;
        private const double L2 = 0.01;
        private const int StumpCount = 80;
        private const double StumpLearningRate = 0.05;
        private const double StumpL2 = 1.0;
        private const int MinimumLeafSamples = 40;
        private static readonly string[] FeatureNames =
        {
            "body_atr", "lower_shadow_ratio", "upper_shadow_ratio", "is_bull_pin", "is_bear_pin", "atr14",
            "adx14", "rsi14", "plus_di_14", "minus_di_14", "ma20_slope_atr", "close_ma20_distance_atr"
        };

        /// <summary>读取 R2 数据集并输出冻结模型与指标。</summary>
        private static int Main(string[] args)
        {
            if (args.Length is < 2 or > 5)
            {
                Console.Error.WriteLine("Usage: PinbarModelResearch <dataset.csv> <output.json> [baseline|stumps|threshold|directional-r3] | PinbarModelResearch <confirmation.csv> <output.json> confirmation-r3 <frozen-model.json> <development.csv> | PinbarModelResearch <development.csv> <output.json> directional-r4|net-r-stumps-r5 <development-2024.csv>");
                return 2;
            }

            try
            {
                var mode = args.Length >= 3 ? args[2].ToLowerInvariant() : "baseline";
                if (mode == "confirmation-r3")
                {
                    if (args.Length != 5)
                        throw new ArgumentException("confirmation-r3 requires frozen model and development dataset paths.");
                    WriteDirectionalR3Confirmation(ReadRows(args[0]), args[1], args[3], ReadRows(args[4]));
                    return 0;
                }

                if (mode == "directional-r4")
                {
                    if (args.Length != 4)
                        throw new ArgumentException("directional-r4 requires the frozen 2024 development dataset path.");
                    WriteDirectionalR4(ReadRows(args[0]).Concat(ReadRows(args[3])).ToArray(), args[1]);
                    return 0;
                }

                if (mode == "net-r-stumps-r5")
                {
                    if (args.Length != 4)
                        throw new ArgumentException("net-r-stumps-r5 requires the frozen 2024 development dataset path.");
                    WriteNetRStumpsR5(ReadRows(args[0]).Concat(ReadRows(args[3])).ToArray(), args[1]);
                    return 0;
                }

                if (args.Length > 3)
                    throw new ArgumentException("Only confirmation-r3, directional-r4, and net-r-stumps-r5 accept more than three arguments.");
                var rows = ReadRows(args[0]);
                var train = rows.Where(row => row.Split == "Train").ToArray();
                var validation = rows.Where(row => row.Split == "Validation").ToArray();
                if (train.Length == 0 || validation.Length == 0)
                    throw new InvalidDataException("Training and validation rows are required.");

                if (mode == "stumps")
                {
                    WriteStumpCandidate(train, validation, args[1]);
                    return 0;
                }
                if (mode == "threshold")
                {
                    WriteCalibrationAndThreshold(train, validation, args[1]);
                    return 0;
                }
                if (mode == "directional-r3")
                {
                    WriteDirectionalR3(rows, args[1]);
                    return 0;
                }
                if (mode != "baseline")
                    throw new ArgumentException("Mode must be baseline, stumps, threshold, directional-r3, confirmation-r3, directional-r4, or net-r-stumps-r5.");

                var mean = new double[FeatureNames.Length];
                var scale = new double[FeatureNames.Length];
                FitStandardization(train, mean, scale);
                var weights = new double[FeatureNames.Length];
                var bias = TrainLogistic(train, mean, scale, weights);
                var baseRate = train.Average(row => row.Label ? 1.0 : 0.0);
                var constantProbabilities = validation.Select(_ => baseRate).ToArray();
                var logisticProbabilities = validation.Select(row => Predict(row.Features, mean, scale, weights, bias)).ToArray();
                var labels = validation.Select(row => row.Label).ToArray();

                var payload = new
                {
                    model_version = "pinbar-logistic-r2-v1",
                    feature_version = "pinbar-features-v1",
                    label_version = "pinbar-labels-v1",
                    dataset_version = "pinbar-dataset-r2-v1",
                    random_seed = RandomSeed,
                    dependencies = new { dotnet = Environment.Version.ToString(), csv_helper = "33.1.0" },
                    training = new { samples = train.Length, iterations = Iterations, learning_rate = LearningRate, l2 = L2, shuffle = false },
                    validation = new { samples = validation.Length, positive = labels.Count(value => value), negative = labels.Count(value => !value) },
                    constant = new { probability = baseRate, metrics = Evaluate(validation, constantProbabilities) },
                    logistic = new
                    {
                        bias,
                        features = FeatureNames.Select((name, index) => new { name, mean = mean[index], scale = scale[index], coefficient = weights[index] }).ToArray(),
                        metrics = Evaluate(validation, logisticProbabilities),
                        by_direction = validation.GroupBy(row => row.Direction).ToDictionary(
                            group => group.Key,
                            group => Evaluate(group.ToArray(), group.Select(row => Predict(row.Features, mean, scale, weights, bias)).ToArray()))
                    },
                    final_test_included = false
                };

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
                File.WriteAllText(args[1], JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
                Console.WriteLine("Pinbar T4.1 completed. Train={0}, Validation={1}, ROC-AUC={2:F4}, PR-AUC={3:F4}", train.Length, validation.Length, Evaluate(validation, logisticProbabilities).RocAuc, Evaluate(validation, logisticProbabilities).PrAuc);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static IReadOnlyList<Row> ReadRows(string path)
        {
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            csv.Read();
            csv.ReadHeader();
            var rows = new List<Row>();
            while (csv.Read())
            {
                rows.Add(new Row(
                    csv.GetField("signal_id") ?? string.Empty,
                    csv.GetField("split") ?? string.Empty,
                    csv.GetField("direction") ?? string.Empty,
                    csv.GetField<int>("is_profitable") == 1,
                    csv.GetField<double>("net_r"),
                    DateTime.Parse(csv.GetField("signal_time_utc") ?? string.Empty, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                    DateTime.Parse(csv.GetField("event_end_time_utc") ?? string.Empty, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                    FeatureNames.Select(name => csv.GetField<double>(name)).ToArray()));
            }

            return rows;
        }

        private static void FitStandardization(IReadOnlyList<Row> rows, double[] mean, double[] scale)
        {
            for (var feature = 0; feature < mean.Length; feature++)
            {
                mean[feature] = rows.Average(row => row.Features[feature]);
                var variance = rows.Average(row => Math.Pow(row.Features[feature] - mean[feature], 2));
                scale[feature] = Math.Sqrt(variance);
                if (!double.IsFinite(scale[feature]) || scale[feature] <= 0.0)
                    throw new InvalidDataException("Training feature is non-finite or has zero variance: " + FeatureNames[feature]);
            }
        }

        private static double TrainLogistic(IReadOnlyList<Row> rows, double[] mean, double[] scale, double[] weights)
        {
            var bias = 0.0;
            var gradient = new double[weights.Length];
            for (var iteration = 0; iteration < Iterations; iteration++)
            {
                Array.Clear(gradient, 0, gradient.Length);
                var biasGradient = 0.0;
                foreach (var row in rows)
                {
                    var probability = Predict(row.Features, mean, scale, weights, bias);
                    var error = probability - (row.Label ? 1.0 : 0.0);
                    biasGradient += error;
                    for (var feature = 0; feature < weights.Length; feature++)
                        gradient[feature] += error * ((row.Features[feature] - mean[feature]) / scale[feature]);
                }

                bias -= LearningRate * biasGradient / rows.Count;
                for (var feature = 0; feature < weights.Length; feature++)
                    weights[feature] -= LearningRate * (gradient[feature] / rows.Count + L2 * weights[feature]);
            }

            return bias;
        }

        private static double Predict(IReadOnlyList<double> features, IReadOnlyList<double> mean, IReadOnlyList<double> scale, IReadOnlyList<double> weights, double bias)
        {
            var score = bias;
            for (var feature = 0; feature < weights.Count; feature++)
                score += weights[feature] * ((features[feature] - mean[feature]) / scale[feature]);
            if (score >= 0)
                return 1.0 / (1.0 + Math.Exp(-score));
            var exponential = Math.Exp(score);
            return exponential / (1.0 + exponential);
        }

        private static MetricReport Evaluate(IReadOnlyList<Row> rows, IReadOnlyList<double> probabilities)
        {
            if (rows.Count != probabilities.Count || rows.Count == 0)
                throw new ArgumentException("Rows and probabilities must align.");
            var labels = rows.Select(row => row.Label).ToArray();
            var positives = labels.Count(value => value);
            var negatives = labels.Length - positives;
            var truePositive = 0;
            var falsePositive = 0;
            var falseNegative = 0;
            var logLoss = 0.0;
            var brier = 0.0;
            for (var index = 0; index < labels.Length; index++)
            {
                var probability = Math.Clamp(probabilities[index], 1e-15, 1.0 - 1e-15);
                var actual = labels[index] ? 1.0 : 0.0;
                logLoss -= actual * Math.Log(probability) + (1.0 - actual) * Math.Log(1.0 - probability);
                brier += Math.Pow(probability - actual, 2);
                var predicted = probability >= 0.5;
                if (predicted && labels[index]) truePositive++;
                else if (predicted) falsePositive++;
                else if (labels[index]) falseNegative++;
            }

            var precision = truePositive + falsePositive == 0 ? 0.0 : (double)truePositive / (truePositive + falsePositive);
            var recall = positives == 0 ? 0.0 : (double)truePositive / positives;
            return new MetricReport(
                positives,
                negatives,
                precision,
                recall,
                precision + recall == 0 ? 0.0 : 2.0 * precision * recall / (precision + recall),
                RocAuc(labels, probabilities),
                PrAuc(labels, probabilities),
                logLoss / labels.Length,
                brier / labels.Length,
                EqualFrequencyEce(labels, probabilities, 10));
        }

        private static double RocAuc(IReadOnlyList<bool> labels, IReadOnlyList<double> probabilities)
        {
            var ordered = probabilities.Select((value, index) => new { value, label = labels[index] }).OrderBy(item => item.value).ToArray();
            var positive = labels.Count(value => value);
            var negative = labels.Count - positive;
            var rankSum = 0.0;
            var index = 0;
            while (index < ordered.Length)
            {
                var end = index + 1;
                while (end < ordered.Length && ordered[end].value == ordered[index].value) end++;
                var averageRank = ((index + 1) + end) / 2.0;
                rankSum += averageRank * ordered.Skip(index).Take(end - index).Count(item => item.label);
                index = end;
            }

            return (rankSum - positive * (positive + 1) / 2.0) / (positive * negative);
        }

        private static double PrAuc(IReadOnlyList<bool> labels, IReadOnlyList<double> probabilities)
        {
            var ordered = probabilities.Select((value, index) => new { value, label = labels[index] }).OrderByDescending(item => item.value).ToArray();
            var positive = labels.Count(value => value);
            var tp = 0;
            var fp = 0;
            var previousRecall = 0.0;
            var area = 0.0;
            var index = 0;
            while (index < ordered.Length)
            {
                var end = index + 1;
                while (end < ordered.Length && ordered[end].value == ordered[index].value) end++;
                for (var itemIndex = index; itemIndex < end; itemIndex++)
                {
                    if (ordered[itemIndex].label) tp++; else fp++;
                }
                var recall = (double)tp / positive;
                var precision = (double)tp / (tp + fp);
                area += (recall - previousRecall) * precision;
                previousRecall = recall;
                index = end;
            }

            return area;
        }

        private static double EqualFrequencyEce(IReadOnlyList<bool> labels, IReadOnlyList<double> probabilities, int binCount)
        {
            var ordered = probabilities.Select((value, index) => new { value, outcome = labels[index] ? 1.0 : 0.0 }).OrderBy(item => item.value).ToArray();
            var ece = 0.0;
            for (var bin = 0; bin < binCount; bin++)
            {
                var start = bin * ordered.Length / binCount;
                var end = (bin + 1) * ordered.Length / binCount;
                if (end <= start) continue;
                var slice = ordered.Skip(start).Take(end - start).ToArray();
                ece += (double)slice.Length / ordered.Length * Math.Abs(slice.Average(item => item.value) - slice.Average(item => item.outcome));
            }

            return ece;
        }

        private static void WriteStumpCandidate(IReadOnlyList<Row> train, IReadOnlyList<Row> validation, string outputPath)
        {
            var folds = new List<object>();
            foreach (var validationYear in new[] { 2018, 2019, 2020, 2021 })
            {
                var foldStart = new DateTime(validationYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var foldEnd = foldStart.AddYears(1);
                var foldTrain = train.Where(row => row.SignalTimeUtc < foldStart && row.EventEndTimeUtc < foldStart.AddHours(-12)).ToArray();
                var foldValidation = train.Where(row => row.SignalTimeUtc >= foldStart && row.SignalTimeUtc < foldEnd).ToArray();
                var foldModel = TrainStumps(foldTrain);
                var foldMetrics = Evaluate(foldValidation, foldValidation.Select(row => PredictStumps(row.Features, foldModel)).ToArray());
                folds.Add(new { validation_year = validationYear, train = foldTrain.Length, validation = foldValidation.Length, metrics = foldMetrics });
            }

            var model = TrainStumps(train);
            var probabilities = validation.Select(row => PredictStumps(row.Features, model)).ToArray();
            var metrics = Evaluate(validation, probabilities);
            var payload = new
            {
                model_version = "pinbar-boosted-stumps-r2-v1",
                candidate_contract = "fixed-gradient-boosted-logistic-stumps-v1",
                feature_version = "pinbar-features-v1",
                label_version = "pinbar-labels-v1",
                dataset_version = "pinbar-dataset-r2-v1",
                random_seed = RandomSeed,
                training = new { samples = train.Count, stump_count = StumpCount, learning_rate = StumpLearningRate, l2 = StumpL2, minimum_leaf_samples = MinimumLeafSamples, threshold_quantiles = "0.1..0.9", shuffle = false },
                temporal_cross_validation = new { purge = "event_end before fold start", embargo_hours = 12, folds },
                validation = new { samples = validation.Count, metrics, by_direction = validation.GroupBy(row => row.Direction).ToDictionary(group => group.Key, group => Evaluate(group.ToArray(), group.Select(row => PredictStumps(row.Features, model)).ToArray())) },
                model = new { bias = model.Bias, stumps = model.Stumps.Select(stump => new { feature = FeatureNames[stump.Feature], stump.Threshold, stump.LeftValue, stump.RightValue }).ToArray() },
                onnx_export_contract = "Each stump is Greater(feature, threshold) + Where(left/right), summed before Sigmoid; standard ONNX primitive operators only.",
                final_test_included = false
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Console.WriteLine("Pinbar T4.2 stumps completed. Train={0}, Validation={1}, ROC-AUC={2:F4}, PR-AUC={3:F4}", train.Count, validation.Count, metrics.RocAuc, metrics.PrAuc);
        }

        private static StumpModel TrainStumps(IReadOnlyList<Row> rows)
        {
            if (rows.Count < MinimumLeafSamples * 2)
                throw new InvalidDataException("Insufficient rows for boosted stumps.");
            var positiveRate = Math.Clamp(rows.Average(row => row.Label ? 1.0 : 0.0), 1e-9, 1.0 - 1e-9);
            var bias = Math.Log(positiveRate / (1.0 - positiveRate));
            var scores = Enumerable.Repeat(bias, rows.Count).ToArray();
            var stumps = new List<Stump>();
            for (var tree = 0; tree < StumpCount; tree++)
            {
                var gradient = new double[rows.Count];
                var hessian = new double[rows.Count];
                for (var index = 0; index < rows.Count; index++)
                {
                    var probability = Sigmoid(scores[index]);
                    gradient[index] = probability - (rows[index].Label ? 1.0 : 0.0);
                    hessian[index] = probability * (1.0 - probability);
                }

                Stump? best = null;
                var bestGain = double.NegativeInfinity;
                for (var feature = 0; feature < FeatureNames.Length; feature++)
                {
                    var sorted = rows.Select(row => row.Features[feature]).OrderBy(value => value).ToArray();
                    for (var quantile = 1; quantile <= 9; quantile++)
                    {
                        var threshold = sorted[quantile * (sorted.Length - 1) / 10];
                        var leftCount = 0;
                        var rightCount = 0;
                        var leftGradient = 0.0;
                        var rightGradient = 0.0;
                        var leftHessian = 0.0;
                        var rightHessian = 0.0;
                        for (var index = 0; index < rows.Count; index++)
                        {
                            if (rows[index].Features[feature] <= threshold)
                            {
                                leftCount++;
                                leftGradient += gradient[index];
                                leftHessian += hessian[index];
                            }
                            else
                            {
                                rightCount++;
                                rightGradient += gradient[index];
                                rightHessian += hessian[index];
                            }
                        }
                        if (leftCount < MinimumLeafSamples || rightCount < MinimumLeafSamples) continue;
                        var totalGradient = leftGradient + rightGradient;
                        var totalHessian = leftHessian + rightHessian;
                        var gain = 0.5 * (leftGradient * leftGradient / (leftHessian + StumpL2) + rightGradient * rightGradient / (rightHessian + StumpL2) - totalGradient * totalGradient / (totalHessian + StumpL2));
                        if (gain > bestGain)
                        {
                            bestGain = gain;
                            best = new Stump(feature, threshold, -leftGradient / (leftHessian + StumpL2), -rightGradient / (rightHessian + StumpL2));
                        }
                    }
                }
                if (best is null) break;
                stumps.Add(best);
                for (var index = 0; index < rows.Count; index++)
                    scores[index] += StumpLearningRate * (rows[index].Features[best.Feature] <= best.Threshold ? best.LeftValue : best.RightValue);
            }
            return new StumpModel(bias, stumps);
        }

        private static double PredictStumps(IReadOnlyList<double> features, StumpModel model)
        {
            var score = model.Bias;
            foreach (var stump in model.Stumps)
                score += StumpLearningRate * (features[stump.Feature] <= stump.Threshold ? stump.LeftValue : stump.RightValue);
            return Sigmoid(score);
        }

        private static double Sigmoid(double score)
        {
            if (score >= 0) return 1.0 / (1.0 + Math.Exp(-score));
            var exponential = Math.Exp(score);
            return exponential / (1.0 + exponential);
        }

        private static void WriteCalibrationAndThreshold(IReadOnlyList<Row> train, IReadOnlyList<Row> validation, string outputPath)
        {
            var outOfFold = new List<(double Logit, bool Label)>();
            foreach (var validationYear in new[] { 2018, 2019, 2020, 2021 })
            {
                var foldStart = new DateTime(validationYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var foldEnd = foldStart.AddYears(1);
                var foldTrain = train.Where(row => row.SignalTimeUtc < foldStart && row.EventEndTimeUtc < foldStart.AddHours(-12)).ToArray();
                var foldValidation = train.Where(row => row.SignalTimeUtc >= foldStart && row.SignalTimeUtc < foldEnd).ToArray();
                var mean = new double[FeatureNames.Length];
                var scale = new double[FeatureNames.Length];
                var weights = new double[FeatureNames.Length];
                FitStandardization(foldTrain, mean, scale);
                var bias = TrainLogistic(foldTrain, mean, scale, weights);
                outOfFold.AddRange(foldValidation.Select(row => (Logit(Predict(row.Features, mean, scale, weights, bias)), row.Label)));
            }

            var platt = FitPlatt(outOfFold);
            var fullMean = new double[FeatureNames.Length];
            var fullScale = new double[FeatureNames.Length];
            var fullWeights = new double[FeatureNames.Length];
            FitStandardization(train, fullMean, fullScale);
            var fullBias = TrainLogistic(train, fullMean, fullScale, fullWeights);
            var scored = validation.Select(row => new ScoredRow(row, Sigmoid(platt.A * Logit(Predict(row.Features, fullMean, fullScale, fullWeights, fullBias)) + platt.B))).ToArray();
            var selectionRows = scored.Where(item => item.Row.SignalTimeUtc.Year == 2022).ToArray();
            var candidates = Enumerable.Range(20, 26).Select(value => value / 100.0).Select(threshold => new { threshold, stats = TradeStats(selectionRows.Where(item => item.Probability >= threshold).ToArray()) }).ToArray();
            var eligible = candidates.Where(item => item.stats.Trades >= 60 && item.stats.Bullish >= 20 && item.stats.Bearish >= 20).ToArray();
            if (eligible.Length == 0) throw new InvalidDataException("No threshold satisfies 2022 selection coverage.");
            var selected = eligible.OrderByDescending(item => item.stats.Expectancy).ThenByDescending(item => item.threshold).First();
            var fullSelected = scored.Where(item => item.Probability >= selected.threshold).ToArray();
            var holdout2023 = fullSelected.Where(item => item.Row.SignalTimeUtc.Year == 2023).ToArray();
            var rawProbabilities = validation.Select(row => Predict(row.Features, fullMean, fullScale, fullWeights, fullBias)).ToArray();
            var calibratedProbabilities = scored.Select(item => item.Probability).ToArray();
            var payload = new
            {
                calibration_version = "pinbar-platt-oof-r2-v1",
                threshold_version = "pinbar-threshold-r2-v1",
                model_version = "pinbar-logistic-r2-v1",
                oof = new { samples = outOfFold.Count, years = "2018-2021", purge = "event_end before fold start", embargo_hours = 12 },
                platt = new { platt.A, platt.B, iterations = 4000, learning_rate = 0.01, l2 = 0.001 },
                probability_metrics = new { raw = Evaluate(validation, rawProbabilities), calibrated = Evaluate(validation, calibratedProbabilities) },
                threshold_selection = new { period = "2022", grid = "0.20..0.45 step 0.01", minimum_trades = 60, minimum_each_direction = 20, objective = "maximum net expectancy R", selected_threshold = selected.threshold, selected.stats },
                full_validation = new { period = "2022-2023", stats = TradeStats(fullSelected), rule_baseline = TradeStats(scored) },
                holdout_2023 = new { stats = TradeStats(holdout2023) },
                frozen_gate = EvaluateTradingGate(TradeStats(fullSelected), TradeStats(scored)),
                ranking_gate = new { required_roc_auc = 0.58, actual_roc_auc = Evaluate(validation, rawProbabilities).RocAuc, passed = Evaluate(validation, rawProbabilities).RocAuc >= 0.58 },
                final_test_included = false
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Console.WriteLine("Pinbar T4.3 completed. Threshold={0:F2}, Trades={1}, Expectancy={2:F4}, ROC gate={3}", selected.threshold, fullSelected.Length, TradeStats(fullSelected).Expectancy, Evaluate(validation, rawProbabilities).RocAuc >= 0.58);
        }

        private static PlattModel FitPlatt(IReadOnlyList<(double Logit, bool Label)> samples)
        {
            var a = 1.0;
            var b = 0.0;
            for (var iteration = 0; iteration < 4000; iteration++)
            {
                var gradientA = 0.0;
                var gradientB = 0.0;
                foreach (var sample in samples)
                {
                    var error = Sigmoid(a * sample.Logit + b) - (sample.Label ? 1.0 : 0.0);
                    gradientA += error * sample.Logit;
                    gradientB += error;
                }
                a -= 0.01 * (gradientA / samples.Count + 0.001 * a);
                b -= 0.01 * gradientB / samples.Count;
            }
            return new PlattModel(a, b);
        }

        private static double Logit(double probability)
        {
            var bounded = Math.Clamp(probability, 1e-12, 1.0 - 1e-12);
            return Math.Log(bounded / (1.0 - bounded));
        }

        private static TradingStats TradeStats(IReadOnlyList<ScoredRow> rows)
        {
            var ordered = rows.OrderBy(item => item.Row.SignalTimeUtc).ToArray();
            var net = ordered.Sum(item => item.Row.NetR);
            var grossProfit = ordered.Where(item => item.Row.NetR > 0).Sum(item => item.Row.NetR);
            var grossLoss = -ordered.Where(item => item.Row.NetR < 0).Sum(item => item.Row.NetR);
            var equity = 0.0;
            var peak = 0.0;
            var maxDrawdown = 0.0;
            var longestLosses = 0;
            var currentLosses = 0;
            foreach (var item in ordered)
            {
                equity += item.Row.NetR;
                peak = Math.Max(peak, equity);
                maxDrawdown = Math.Max(maxDrawdown, peak - equity);
                if (item.Row.NetR < 0) { currentLosses++; longestLosses = Math.Max(longestLosses, currentLosses); } else currentLosses = 0;
            }
            var withoutTopFive = ordered.OrderByDescending(item => item.Row.NetR).Skip(Math.Min(5, ordered.Length)).Sum(item => item.Row.NetR);
            return new TradingStats(ordered.Length, ordered.Count(item => item.Row.Direction == "Bullish"), ordered.Count(item => item.Row.Direction == "Bearish"), net, ordered.Length == 0 ? 0 : net / ordered.Length, grossLoss == 0 ? double.PositiveInfinity : grossProfit / grossLoss, maxDrawdown, longestLosses, withoutTopFive);
        }

        private static object EvaluateTradingGate(TradingStats model, TradingStats baseline)
        {
            return new
            {
                trades = new { required = 120, actual = model.Trades, passed = model.Trades >= 120 },
                directions = new { required_each = 40, bullish = model.Bullish, bearish = model.Bearish, passed = model.Bullish >= 40 && model.Bearish >= 40 },
                expectancy = new { required = 0.05, actual = model.Expectancy, passed = model.Expectancy > 0.05 },
                profit_factor = new { required = 1.20, actual = model.ProfitFactor, passed = model.ProfitFactor >= 1.20 },
                max_drawdown = new { maximum = 12.0, actual = model.MaxDrawdown, passed = model.MaxDrawdown <= 12.0 },
                longest_losing_streak = new { maximum = 10, actual = model.LongestLosingStreak, passed = model.LongestLosingStreak <= 10 },
                concentration = new { required_without_top_five = 0.0, actual = model.NetRWithoutTopFive, passed = model.NetRWithoutTopFive > 0.0 },
                baseline_increment = new { baseline_expectancy = baseline.Expectancy, model_expectancy = model.Expectancy, passed = model.Expectancy > baseline.Expectancy }
            };
        }

        private static void WriteDirectionalR3(IReadOnlyList<Row> rows, string outputPath)
        {
            var development = rows.Where(row => row.SignalTimeUtc.Year <= 2022).Select(ToR3Row).ToArray();
            var design2023 = rows.Where(row => row.SignalTimeUtc.Year == 2023).Select(ToR3Row).ToArray();
            var models = new Dictionary<string, DirectionalModel>(StringComparer.Ordinal);
            var oofReports = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var direction in new[] { "Bullish", "Bearish" })
            {
                var directionRows = development.Where(row => row.Source.Direction == direction).ToArray();
                var oof = new List<(double Logit, bool Label)>();
                var folds = new List<object>();
                foreach (var year in new[] { 2019, 2020, 2021, 2022 })
                {
                    var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                    var end = start.AddYears(1);
                    var foldTrain = directionRows.Where(row => row.Source.SignalTimeUtc < start && row.Source.EventEndTimeUtc < start.AddHours(-12)).ToArray();
                    var foldValidation = directionRows.Where(row => row.Source.SignalTimeUtc >= start && row.Source.SignalTimeUtc < end).ToArray();
                    var foldModel = TrainDirectionalModel(foldTrain);
                    var probabilities = foldValidation.Select(row => PredictDirectional(row.Features, foldModel)).ToArray();
                    oof.AddRange(probabilities.Select((probability, index) => (Logit(probability), foldValidation[index].Source.Label)));
                    folds.Add(new { validation_year = year, train = foldTrain.Length, validation = foldValidation.Length, metrics = Evaluate(foldValidation.Select(row => row.Source).ToArray(), probabilities) });
                }
                var model = TrainDirectionalModel(directionRows);
                var platt = FitPlatt(oof);
                models[direction] = model with { PlattA = platt.A, PlattB = platt.B };
                oofReports[direction] = new { samples = oof.Count, folds, platt = new { platt.A, platt.B } };
            }

            var scored2023 = design2023.Select(row =>
            {
                var model = models[row.Source.Direction];
                var raw = PredictDirectional(row.Features, model);
                return new ScoredRow(row.Source, Sigmoid(model.PlattA * Logit(raw) + model.PlattB));
            }).ToArray();
            var thresholds = new Dictionary<string, double>(StringComparer.Ordinal);
            var selection = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var direction in new[] { "Bullish", "Bearish" })
            {
                var directionRows = scored2023.Where(item => item.Row.Direction == direction).ToArray();
                var candidates = Enumerable.Range(20, 26).Select(value => value / 100.0)
                    .Select(threshold => new { threshold, stats = TradeStats(directionRows.Where(item => item.Probability >= threshold).ToArray()) })
                    .Where(item => item.stats.Trades >= 20)
                    .ToArray();
                var selected = candidates.OrderByDescending(item => item.stats.Expectancy).ThenByDescending(item => item.threshold).First();
                thresholds[direction] = selected.threshold;
                selection[direction] = new { selected.threshold, selected.stats };
            }
            var selected2023 = scored2023.Where(item => item.Probability >= thresholds[item.Row.Direction]).ToArray();
            var combinedProbabilities = design2023.Select(row =>
            {
                var model = models[row.Source.Direction];
                return Sigmoid(model.PlattA * Logit(PredictDirectional(row.Features, model)) + model.PlattB);
            }).ToArray();
            var payload = new
            {
                research_version = "pinbar-research-r3",
                model_version = "pinbar-directional-logistic-r3-v1",
                feature_version = DirectionalPinbarFeatureSchema.Version,
                label_version = "pinbar-labels-v1",
                development = new { period = "2016-2022", samples = development.Length },
                design = new { period = "2023", samples = design2023.Length },
                configuration = new { iterations = Iterations, learning_rate = LearningRate, l2 = L2, shuffle = false, random_seed = RandomSeed },
                oof = oofReports,
                models = models.ToDictionary(
                    item => item.Key,
                    item => new
                    {
                        item.Value.Bias,
                        platt_a = item.Value.PlattA,
                        platt_b = item.Value.PlattB,
                        features = DirectionalPinbarFeatureSchema.OrderedNames.Select((name, index) => new { name, mean = item.Value.Mean[index], scale = item.Value.Scale[index], coefficient = item.Value.Weights[index] }).ToArray()
                    }),
                design_probability_metrics = new { combined = Evaluate(design2023.Select(row => row.Source).ToArray(), combinedProbabilities), by_direction = design2023.GroupBy(row => row.Source.Direction).ToDictionary(group => group.Key, group => Evaluate(group.Select(row => row.Source).ToArray(), group.Select(row => { var model = models[row.Source.Direction]; return Sigmoid(model.PlattA * Logit(PredictDirectional(row.Features, model)) + model.PlattB); }).ToArray())) },
                threshold_selection = new { period = "2023", grid = "0.20..0.45 step 0.01", minimum_each_direction = 20, objective = "maximum net expectancy R per direction", selection },
                selected_design_stats = TradeStats(selected2023),
                confirmation_2024_accessed = false,
                final_2025_accessed = false
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Console.WriteLine("Pinbar R3 frozen. Development={0}, Design2023={1}, BullThreshold={2:F2}, BearThreshold={3:F2}", development.Length, design2023.Length, thresholds["Bullish"], thresholds["Bearish"]);
        }

        private static void WriteDirectionalR3Confirmation(
            IReadOnlyList<Row> confirmationRows,
            string outputPath,
            string modelPath,
            IReadOnlyList<Row> developmentRows)
        {
            if (confirmationRows.Count == 0 || confirmationRows.Any(row => row.Split != "Confirmation" || row.SignalTimeUtc.Year != 2024 || row.EventEndTimeUtc.Year > 2024))
                throw new InvalidDataException("R3 confirmation input must contain only completed 2024 Confirmation rows.");
            var development = developmentRows.Where(row => row.SignalTimeUtc.Year <= 2022).ToArray();
            if (development.Length == 0)
                throw new InvalidDataException("2016-2022 development rows are required for the frozen constant baseline.");

            var artifact = JsonSerializer.Deserialize<FrozenR3Artifact>(
                File.ReadAllText(modelPath),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("Frozen R3 model is empty.");
            if (artifact.ModelVersion != "pinbar-directional-logistic-r3-v1"
                || artifact.FeatureVersion != DirectionalPinbarFeatureSchema.Version
                || artifact.Models.Count != 2)
                throw new InvalidDataException("Frozen R3 model contract does not match confirmation mode.");

            var models = new Dictionary<string, DirectionalModel>(StringComparer.Ordinal);
            var thresholds = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var direction in new[] { "Bullish", "Bearish" })
            {
                if (!artifact.Models.TryGetValue(direction, out var frozen)
                    || !artifact.ThresholdSelection.Selection.TryGetValue(direction, out var selection))
                    throw new InvalidDataException("Frozen R3 direction is missing: " + direction);
                var expectedNames = DirectionalPinbarFeatureSchema.OrderedNames;
                if (frozen.Features.Count != expectedNames.Count
                    || frozen.Features.Where((feature, index) => feature.Name != expectedNames[index]).Any())
                    throw new InvalidDataException("Frozen R3 feature order mismatch: " + direction);
                if (frozen.Features.Any(feature => !double.IsFinite(feature.Mean)
                    || !double.IsFinite(feature.Scale)
                    || feature.Scale <= 0
                    || !double.IsFinite(feature.Coefficient)))
                    throw new InvalidDataException("Frozen R3 model contains invalid feature parameters.");
                models[direction] = new DirectionalModel(
                    frozen.Bias,
                    frozen.Features.Select(feature => feature.Mean).ToArray(),
                    frozen.Features.Select(feature => feature.Scale).ToArray(),
                    frozen.Features.Select(feature => feature.Coefficient).ToArray(),
                    frozen.PlattA,
                    frozen.PlattB);
                thresholds[direction] = selection.Threshold;
            }

            var r3Rows = confirmationRows.Select(ToR3Row).ToArray();
            var scored = r3Rows.Select(row =>
            {
                var model = models[row.Source.Direction];
                var raw = PredictDirectional(row.Features, model);
                return new ScoredRow(row.Source, Sigmoid(model.PlattA * Logit(raw) + model.PlattB));
            }).ToArray();
            var probabilities = scored.Select(item => item.Probability).ToArray();
            var combinedMetrics = Evaluate(confirmationRows, probabilities);
            var directionMetrics = scored.GroupBy(item => item.Row.Direction).ToDictionary(
                group => group.Key,
                group => Evaluate(group.Select(item => item.Row).ToArray(), group.Select(item => item.Probability).ToArray()));
            var selected = scored.Where(item => item.Probability >= thresholds[item.Row.Direction]).ToArray();
            var selectedStats = TradeStats(selected);
            var ruleStats = TradeStats(scored);
            var developmentBaseRate = development.Average(row => row.Label ? 1.0 : 0.0);
            var constantBrier = confirmationRows.Average(row => Math.Pow(developmentBaseRate - (row.Label ? 1.0 : 0.0), 2));
            var confirmationBaseRate = confirmationRows.Average(row => row.Label ? 1.0 : 0.0);
            var prRelativeLift = combinedMetrics.PrAuc / confirmationBaseRate - 1.0;

            var gates = new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                ["combined_roc_auc"] = combinedMetrics.RocAuc >= 0.58,
                ["bullish_roc_auc"] = directionMetrics["Bullish"].RocAuc > 0.50,
                ["bearish_roc_auc"] = directionMetrics["Bearish"].RocAuc > 0.50,
                ["pr_auc_relative_lift"] = prRelativeLift >= 0.10,
                ["brier_vs_training_constant"] = combinedMetrics.Brier < constantBrier,
                ["ece"] = combinedMetrics.Ece <= 0.08,
                ["expectancy"] = selectedStats.Expectancy > 0.05,
                ["profit_factor"] = selectedStats.ProfitFactor >= 1.20,
                ["max_drawdown"] = selectedStats.MaxDrawdown <= 12.0,
                ["longest_losing_streak"] = selectedStats.LongestLosingStreak <= 10,
                ["concentration"] = selectedStats.NetRWithoutTopFive > 0.0,
                ["direction_coverage"] = selectedStats.Bullish >= 40 && selectedStats.Bearish >= 40,
                ["rule_baseline"] = selectedStats.Expectancy > ruleStats.Expectancy
            };
            var payload = new
            {
                evaluation_version = "pinbar-r3-confirmation-2024-v1",
                model_version = artifact.ModelVersion,
                feature_version = artifact.FeatureVersion,
                label_version = "pinbar-labels-v1",
                period = "2024",
                samples = confirmationRows.Count,
                probability_metrics = new { combined = combinedMetrics, by_direction = directionMetrics },
                baselines = new
                {
                    confirmation_positive_rate = confirmationBaseRate,
                    pr_auc_relative_lift = prRelativeLift,
                    development_positive_rate = developmentBaseRate,
                    constant_brier = constantBrier,
                    rule = ruleStats
                },
                thresholds,
                selected_stats = selectedStats,
                gates,
                passed = gates.Values.All(value => value),
                confirmation_2024_accessed = true,
                final_2025_accessed = false
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Console.WriteLine("Pinbar R3 confirmation completed. Samples={0}, Trades={1}, ROC-AUC={2:F4}, Passed={3}", confirmationRows.Count, selectedStats.Trades, combinedMetrics.RocAuc, gates.Values.All(value => value));
        }

        /// <summary>使用 2016-2024 开发数据冻结 R4 方向模型、OOF 校准、阈值和黄金样本。</summary>
        /// <param name="rows">只包含 2016-2024 的开发样本。</param>
        /// <param name="outputPath">冻结 R4 模型 JSON 输出路径。</param>
        private static void WriteDirectionalR4(IReadOnlyList<Row> rows, string outputPath)
        {
            if (rows.Count == 0
                || rows.Any(row => row.SignalTimeUtc.Year < 2016 || row.SignalTimeUtc.Year > 2024 || row.EventEndTimeUtc.Year > 2024))
                throw new InvalidDataException("R4 development input must contain only completed 2016-2024 rows.");
            if (rows.GroupBy(row => row.SignalId, StringComparer.Ordinal).Any(group => group.Count() != 1))
                throw new InvalidDataException("R4 development input contains duplicate signal ids.");
            if (!Enumerable.Range(2016, 9).All(year => rows.Any(row => row.SignalTimeUtc.Year == year)))
                throw new InvalidDataException("R4 development input must cover every year from 2016 through 2024.");

            var directionalRows = rows.OrderBy(row => row.SignalTimeUtc).Select(ToR3Row).ToArray();
            var models = new Dictionary<string, DirectionalModel>(StringComparer.Ordinal);
            var thresholds = new Dictionary<string, double>(StringComparer.Ordinal);
            var directionReports = new Dictionary<string, object>(StringComparer.Ordinal);
            var allOof = new List<ScoredRow>();

            foreach (var direction in new[] { "Bullish", "Bearish" })
            {
                var directionRows = directionalRows.Where(row => row.Source.Direction == direction).ToArray();
                var rawOof = new List<R4RawOofRow>();
                var folds = new List<object>();
                foreach (var year in Enumerable.Range(2019, 6))
                {
                    var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                    var end = start.AddYears(1);
                    var foldTrain = directionRows
                        .Where(row => row.Source.SignalTimeUtc < start && row.Source.EventEndTimeUtc < start.AddHours(-12))
                        .ToArray();
                    var foldValidation = directionRows
                        .Where(row => row.Source.SignalTimeUtc >= start && row.Source.SignalTimeUtc < end)
                        .ToArray();
                    if (foldTrain.Length == 0 || foldValidation.Length == 0)
                        throw new InvalidDataException("R4 OOF fold has no training or validation rows: " + direction + " " + year);

                    var foldModel = TrainDirectionalModel(foldTrain);
                    var rawProbabilities = foldValidation.Select(row => PredictDirectional(row.Features, foldModel)).ToArray();
                    rawOof.AddRange(foldValidation.Select((row, index) => new R4RawOofRow(row.Source, Logit(rawProbabilities[index]))));
                    folds.Add(new
                    {
                        validation_year = year,
                        train = foldTrain.Length,
                        validation = foldValidation.Length,
                        metrics = Evaluate(foldValidation.Select(row => row.Source).ToArray(), rawProbabilities)
                    });
                }

                var platt = FitPlatt(rawOof.Select(row => (row.Logit, row.Source.Label)).ToArray());
                var scoredOof = rawOof
                    .Select(row => new ScoredRow(row.Source, Sigmoid(platt.A * row.Logit + platt.B)))
                    .ToArray();
                allOof.AddRange(scoredOof);

                var selectionRows = scoredOof
                    .Where(row => row.Row.SignalTimeUtc.Year >= 2022 && row.Row.SignalTimeUtc.Year <= 2024)
                    .ToArray();
                var candidates = Enumerable.Range(20, 41)
                    .Select(value => value / 100.0)
                    .Select(threshold =>
                    {
                        var selected = selectionRows.Where(row => row.Probability >= threshold).ToArray();
                        return new
                        {
                            threshold,
                            stats = TradeStats(selected),
                            stats_2023 = TradeStats(selected.Where(row => row.Row.SignalTimeUtc.Year == 2023).ToArray()),
                            stats_2024 = TradeStats(selected.Where(row => row.Row.SignalTimeUtc.Year == 2024).ToArray())
                        };
                    })
                    .ToArray();
                var eligible = candidates
                    .Where(candidate => candidate.stats.Trades >= 60
                        && candidate.stats_2023.Trades >= 15
                        && candidate.stats_2024.Trades >= 15
                        && candidate.stats.NetRWithoutTopFive > 0)
                    .ToArray();
                if (eligible.Length == 0)
                {
                    var coverageDiagnostics = candidates
                        .Where(candidate => candidate.stats.Trades >= 60
                            && candidate.stats_2023.Trades >= 15
                            && candidate.stats_2024.Trades >= 15)
                        .OrderByDescending(candidate => candidate.stats.Expectancy)
                        .ThenByDescending(candidate => candidate.threshold)
                        .Take(5)
                        .ToArray();
                    foreach (var diagnostic in coverageDiagnostics.Length > 0
                        ? coverageDiagnostics
                        : candidates.OrderByDescending(candidate => candidate.stats.Trades).ThenBy(candidate => candidate.threshold).Take(5))
                    {
                        Console.Error.WriteLine(
                            "R4_THRESHOLD_DIAGNOSTIC direction={0} threshold={1:F2} trades={2} trades2023={3} trades2024={4} expectancy={5:F6} netWithoutTopFive={6:F6}",
                            direction,
                            diagnostic.threshold,
                            diagnostic.stats.Trades,
                            diagnostic.stats_2023.Trades,
                            diagnostic.stats_2024.Trades,
                            diagnostic.stats.Expectancy,
                            diagnostic.stats.NetRWithoutTopFive);
                    }
                    throw new InvalidDataException("R4 has no eligible frozen threshold for " + direction + ".");
                }

                var selectedThreshold = eligible
                    .OrderByDescending(candidate => candidate.stats.Expectancy)
                    .ThenByDescending(candidate => candidate.threshold)
                    .First();
                thresholds[direction] = selectedThreshold.threshold;

                var finalModel = TrainDirectionalModel(directionRows) with { PlattA = platt.A, PlattB = platt.B };
                models[direction] = finalModel;
                directionReports[direction] = new
                {
                    samples = directionRows.Length,
                    folds,
                    oof_samples = rawOof.Count,
                    platt = new { a = platt.A, b = platt.B },
                    threshold_selection = new
                    {
                        period = "2022-2024 OOF",
                        grid = "0.20..0.60 step 0.01",
                        minimum_total_trades = 60,
                        minimum_2023_trades = 15,
                        minimum_2024_trades = 15,
                        concentration = "net R without top five > 0",
                        objective = "maximum aggregate expectancy R",
                        selected_threshold = selectedThreshold.threshold,
                        selected_stats = selectedThreshold.stats,
                        selected_2023_stats = selectedThreshold.stats_2023,
                        selected_2024_stats = selectedThreshold.stats_2024
                    }
                };
            }

            var orderedOof = allOof.OrderBy(row => row.Row.SignalTimeUtc).ToArray();
            var selectedOof = orderedOof.Where(row => row.Row.SignalTimeUtc.Year >= 2022
                && row.Probability >= thresholds[row.Row.Direction]).ToArray();
            var finalScored = directionalRows.Select(row =>
            {
                var model = models[row.Source.Direction];
                var probability = Sigmoid(model.PlattA * Logit(PredictDirectional(row.Features, model)) + model.PlattB);
                return new ScoredRow(row.Source, probability);
            }).ToArray();
            var goldenRows = directionalRows
                .Where(row => row.Source.SignalTimeUtc.Year == 2024)
                .GroupBy(row => row.Source.Direction, StringComparer.Ordinal)
                .SelectMany(group => group.OrderBy(row => row.Source.SignalTimeUtc).Take(2))
                .ToArray();

            var payload = new
            {
                research_version = "pinbar-research-r4",
                model_version = "pinbar-directional-logistic-r4-v1",
                feature_version = DirectionalPinbarFeatureSchema.Version,
                label_version = "pinbar-labels-v1",
                development = new
                {
                    period = "2016-2024",
                    samples = directionalRows.Length,
                    by_year = directionalRows.GroupBy(row => row.Source.SignalTimeUtc.Year).ToDictionary(group => group.Key, group => group.Count()),
                    by_direction = directionalRows.GroupBy(row => row.Source.Direction).ToDictionary(group => group.Key, group => group.Count())
                },
                configuration = new { iterations = Iterations, learning_rate = LearningRate, l2 = L2, shuffle = false, random_seed = RandomSeed },
                oof = new
                {
                    period = "2019-2024 expanding window",
                    purge = "event_end before fold start",
                    embargo_hours = 12,
                    by_direction = directionReports,
                    probability_metrics = Evaluate(orderedOof.Select(row => row.Row).ToArray(), orderedOof.Select(row => row.Probability).ToArray())
                },
                threshold_selection = new
                {
                    selection = thresholds.ToDictionary(item => item.Key, item => new { threshold = item.Value }),
                    combined_selected_oof_stats = TradeStats(selectedOof),
                    annual_selected_oof_stats = selectedOof.GroupBy(row => row.Row.SignalTimeUtc.Year).ToDictionary(group => group.Key, group => TradeStats(group.ToArray()))
                },
                models = models.ToDictionary(
                    item => item.Key,
                    item => new
                    {
                        bias = item.Value.Bias,
                        platt_a = item.Value.PlattA,
                        platt_b = item.Value.PlattB,
                        features = DirectionalPinbarFeatureSchema.OrderedNames.Select((name, index) => new
                        {
                            name,
                            mean = item.Value.Mean[index],
                            scale = item.Value.Scale[index],
                            coefficient = item.Value.Weights[index]
                        }).ToArray()
                    }),
                fitted_development_metrics = Evaluate(finalScored.Select(row => row.Row).ToArray(), finalScored.Select(row => row.Probability).ToArray()),
                golden_samples = goldenRows.Select(row =>
                {
                    var model = models[row.Source.Direction];
                    return new
                    {
                        direction = row.Source.Direction,
                        signal_id = row.Source.SignalId,
                        features = row.Features,
                        expected_probability = Sigmoid(model.PlattA * Logit(PredictDirectional(row.Features, model)) + model.PlattB)
                    };
                }).ToArray(),
                onnx = new { opset = 13, input_name = "features", input_shape = new[] { 1, DirectionalPinbarFeatureSchema.OrderedNames.Count }, output_name = "probability", output_shape = new[] { 1, 1 }, data_type = "float32" },
                final_2025_accessed = false
            };

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Console.WriteLine(
                "Pinbar R4 frozen. Samples={0}, OOF={1}, BullThreshold={2:F2}, BearThreshold={3:F2}, SelectedTrades={4}",
                directionalRows.Length,
                orderedOof.Length,
                thresholds["Bullish"],
                thresholds["Bearish"],
                selectedOof.Length);
        }

        /// <summary>训练 R5 方向 Net-R 树桩回归、生成 OOF score 并冻结阈值与最终模型。</summary>
        /// <param name="rows">只包含 2016-2024 的开发样本。</param>
        /// <param name="outputPath">冻结 R5 模型 JSON 输出路径。</param>
        private static void WriteNetRStumpsR5(IReadOnlyList<Row> rows, string outputPath)
        {
            if (rows.Count == 0
                || rows.Any(row => row.SignalTimeUtc.Year < 2016 || row.SignalTimeUtc.Year > 2024 || row.EventEndTimeUtc.Year > 2024))
                throw new InvalidDataException("R5 development input must contain only completed 2016-2024 rows.");
            if (rows.GroupBy(row => row.SignalId, StringComparer.Ordinal).Any(group => group.Count() != 1))
                throw new InvalidDataException("R5 development input contains duplicate signal ids.");
            if (!Enumerable.Range(2016, 9).All(year => rows.Any(row => row.SignalTimeUtc.Year == year)))
                throw new InvalidDataException("R5 development input must cover every year from 2016 through 2024.");

            var featureRows = rows.OrderBy(row => row.SignalTimeUtc).Select(ToR5Row).ToArray();
            var models = new Dictionary<string, RegressionStumpModel>(StringComparer.Ordinal);
            var thresholds = new Dictionary<string, double>(StringComparer.Ordinal);
            var directionReports = new Dictionary<string, object>(StringComparer.Ordinal);
            var allOof = new List<R5ScoredRow>();

            foreach (var direction in new[] { "Bullish", "Bearish" })
            {
                var directionRows = featureRows.Where(row => row.Source.Direction == direction).ToArray();
                var directionOof = new List<R5ScoredRow>();
                var folds = new List<object>();
                foreach (var year in Enumerable.Range(2019, 6))
                {
                    var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                    var end = start.AddYears(1);
                    var foldTrain = directionRows
                        .Where(row => row.Source.SignalTimeUtc < start && row.Source.EventEndTimeUtc < start.AddHours(-12))
                        .ToArray();
                    var foldValidation = directionRows
                        .Where(row => row.Source.SignalTimeUtc >= start && row.Source.SignalTimeUtc < end)
                        .ToArray();
                    if (foldTrain.Length < MinimumLeafSamples * 2 || foldValidation.Length == 0)
                        throw new InvalidDataException("R5 OOF fold has insufficient rows: " + direction + " " + year);

                    var foldModel = TrainRegressionStumps(foldTrain);
                    var scored = foldValidation
                        .Select(row => new R5ScoredRow(row.Source, PredictRegressionStumps(row.Features, foldModel)))
                        .ToArray();
                    directionOof.AddRange(scored);
                    folds.Add(new
                    {
                        validation_year = year,
                        train = foldTrain.Length,
                        validation = foldValidation.Length,
                        metrics = EvaluateRegression(scored)
                    });
                }
                allOof.AddRange(directionOof);

                var selectionRows = directionOof
                    .Where(row => row.Source.SignalTimeUtc.Year >= 2022 && row.Source.SignalTimeUtc.Year <= 2024)
                    .ToArray();
                var candidates = Enumerable.Range(-20, 61)
                    .Select(value => value / 100.0)
                    .Select(threshold =>
                    {
                        var selected = selectionRows.Where(row => row.Score >= threshold).Select(ToScoredRow).ToArray();
                        return new
                        {
                            threshold,
                            stats = TradeStats(selected),
                            stats_2023 = TradeStats(selected.Where(row => row.Row.SignalTimeUtc.Year == 2023).ToArray()),
                            stats_2024 = TradeStats(selected.Where(row => row.Row.SignalTimeUtc.Year == 2024).ToArray())
                        };
                    })
                    .ToArray();
                var eligible = candidates
                    .Where(candidate => candidate.stats.Trades >= 60
                        && candidate.stats_2023.Trades >= 15
                        && candidate.stats_2024.Trades >= 15
                        && candidate.stats.NetRWithoutTopFive > 0)
                    .ToArray();
                if (eligible.Length == 0)
                {
                    var diagnostics = candidates
                        .Where(candidate => candidate.stats.Trades >= 60
                            && candidate.stats_2023.Trades >= 15
                            && candidate.stats_2024.Trades >= 15)
                        .OrderByDescending(candidate => candidate.stats.Expectancy)
                        .ThenByDescending(candidate => candidate.threshold)
                        .Take(5)
                        .ToArray();
                    foreach (var diagnostic in diagnostics)
                    {
                        Console.Error.WriteLine(
                            "R5_THRESHOLD_DIAGNOSTIC direction={0} threshold={1:F2} trades={2} trades2023={3} trades2024={4} expectancy={5:F6} netWithoutTopFive={6:F6}",
                            direction,
                            diagnostic.threshold,
                            diagnostic.stats.Trades,
                            diagnostic.stats_2023.Trades,
                            diagnostic.stats_2024.Trades,
                            diagnostic.stats.Expectancy,
                            diagnostic.stats.NetRWithoutTopFive);
                    }
                    throw new InvalidDataException("R5 has no eligible frozen threshold for " + direction + ".");
                }

                var selectedThreshold = eligible
                    .OrderByDescending(candidate => candidate.stats.Expectancy)
                    .ThenByDescending(candidate => candidate.threshold)
                    .First();
                thresholds[direction] = selectedThreshold.threshold;
                models[direction] = TrainRegressionStumps(directionRows);
                directionReports[direction] = new
                {
                    samples = directionRows.Length,
                    folds,
                    oof_metrics = EvaluateRegression(directionOof),
                    threshold_selection = new
                    {
                        period = "2022-2024 OOF",
                        grid = "-0.20..0.40 step 0.01",
                        selected_threshold = selectedThreshold.threshold,
                        selected_stats = selectedThreshold.stats,
                        selected_2023_stats = selectedThreshold.stats_2023,
                        selected_2024_stats = selectedThreshold.stats_2024
                    }
                };
            }

            var orderedOof = allOof.OrderBy(row => row.Source.SignalTimeUtc).ToArray();
            var selectedOof = orderedOof
                .Where(row => row.Source.SignalTimeUtc.Year >= 2022 && row.Score >= thresholds[row.Source.Direction])
                .Select(ToScoredRow)
                .ToArray();
            var goldenRows = featureRows
                .Where(row => row.Source.SignalTimeUtc.Year == 2024)
                .GroupBy(row => row.Source.Direction, StringComparer.Ordinal)
                .SelectMany(group => group.OrderBy(row => row.Source.SignalTimeUtc).Take(2))
                .ToArray();

            var payload = new
            {
                research_version = "pinbar-research-r5",
                model_version = "pinbar-directional-net-r-stumps-r5-v1",
                feature_version = R5PinbarFeatureSchema.Version,
                label_version = "pinbar-labels-v1-net-r",
                development = new
                {
                    period = "2016-2024",
                    samples = featureRows.Length,
                    by_year = featureRows.GroupBy(row => row.Source.SignalTimeUtc.Year).ToDictionary(group => group.Key, group => group.Count()),
                    by_direction = featureRows.GroupBy(row => row.Source.Direction).ToDictionary(group => group.Key, group => group.Count())
                },
                configuration = new
                {
                    trees = StumpCount,
                    depth = 1,
                    learning_rate = StumpLearningRate,
                    l2 = StumpL2,
                    minimum_leaf_samples = MinimumLeafSamples,
                    quantiles = "0.10..0.90 step 0.10",
                    target = "net_r",
                    random = false
                },
                oof = new
                {
                    period = "2019-2024 expanding window",
                    purge = "event_end before fold start",
                    embargo_hours = 12,
                    combined_metrics = EvaluateRegression(orderedOof),
                    by_direction = directionReports
                },
                threshold_selection = new
                {
                    selection = thresholds.ToDictionary(item => item.Key, item => new { threshold = item.Value }),
                    combined_selected_oof_stats = TradeStats(selectedOof),
                    annual_selected_oof_stats = selectedOof.GroupBy(row => row.Row.SignalTimeUtc.Year).ToDictionary(group => group.Key, group => TradeStats(group.ToArray()))
                },
                models = models.ToDictionary(
                    item => item.Key,
                    item => new
                    {
                        bias = item.Value.Bias,
                        stumps = item.Value.Stumps.Select(stump => new
                        {
                            feature_index = stump.Feature,
                            feature_name = R5PinbarFeatureSchema.OrderedNames[stump.Feature],
                            threshold = stump.Threshold,
                            left_value = StumpLearningRate * stump.LeftValue,
                            right_value = StumpLearningRate * stump.RightValue
                        }).ToArray()
                    }),
                golden_samples = goldenRows.Select(row => new
                {
                    direction = row.Source.Direction,
                    signal_id = row.Source.SignalId,
                    features = row.Features,
                    expected_score = PredictRegressionStumps(row.Features, models[row.Source.Direction])
                }).ToArray(),
                onnx = new { opset = 13, input_name = "features", input_shape = new[] { 1, R5PinbarFeatureSchema.OrderedNames.Count }, output_name = "score", output_shape = new[] { 1, 1 }, data_type = "float32" },
                final_2025_accessed = false
            };

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Console.WriteLine(
                "Pinbar R5 frozen. Samples={0}, OOF={1}, BullThreshold={2:F2}, BearThreshold={3:F2}, SelectedTrades={4}",
                featureRows.Length,
                orderedOof.Length,
                thresholds["Bullish"],
                thresholds["Bearish"],
                selectedOof.Length);
        }

        /// <summary>将基础样本转换为 R5 固定 26 项特征。</summary>
        /// <param name="row">包含信号时间、方向和 v1 特征的样本。</param>
        /// <returns>保留源样本与 R5 特征的新记录。</returns>
        private static R5Row ToR5Row(Row row)
        {
            var direction = row.Direction == "Bullish" ? PinbarClassification.Bullish : PinbarClassification.Bearish;
            var source = new PinbarFeatureVector(row.Features);
            return new R5Row(row, R5PinbarFeatureCalculator.Calculate(source, direction, row.SignalTimeUtc).Values.ToArray());
        }

        /// <summary>训练固定 80 个深度 1 树桩的平方误差 Net-R 回归模型。</summary>
        /// <param name="rows">同一方向的 R5 训练样本。</param>
        /// <returns>包含初始均值与全部树桩的模型。</returns>
        private static RegressionStumpModel TrainRegressionStumps(IReadOnlyList<R5Row> rows)
        {
            if (rows.Count < MinimumLeafSamples * 2)
                throw new InvalidDataException("Insufficient rows for R5 regression stumps.");

            var bias = rows.Average(row => row.Source.NetR);
            var scores = Enumerable.Repeat(bias, rows.Count).ToArray();
            var stumps = new List<RegressionStump>();
            for (var tree = 0; tree < StumpCount; tree++)
            {
                RegressionStump? best = null;
                var bestGain = double.NegativeInfinity;
                for (var feature = 0; feature < R5PinbarFeatureSchema.OrderedNames.Count; feature++)
                {
                    var sorted = rows.Select(row => row.Features[feature]).OrderBy(value => value).ToArray();
                    for (var quantile = 1; quantile <= 9; quantile++)
                    {
                        var threshold = sorted[quantile * (sorted.Length - 1) / 10];
                        var leftCount = 0;
                        var rightCount = 0;
                        var leftGradient = 0.0;
                        var rightGradient = 0.0;
                        for (var index = 0; index < rows.Count; index++)
                        {
                            var gradient = scores[index] - rows[index].Source.NetR;
                            if (rows[index].Features[feature] <= threshold)
                            {
                                leftCount++;
                                leftGradient += gradient;
                            }
                            else
                            {
                                rightCount++;
                                rightGradient += gradient;
                            }
                        }
                        if (leftCount < MinimumLeafSamples || rightCount < MinimumLeafSamples)
                            continue;
                        var totalGradient = leftGradient + rightGradient;
                        var gain = 0.5 * (leftGradient * leftGradient / (leftCount + StumpL2)
                            + rightGradient * rightGradient / (rightCount + StumpL2)
                            - totalGradient * totalGradient / (rows.Count + StumpL2));
                        if (gain > bestGain)
                        {
                            bestGain = gain;
                            best = new RegressionStump(
                                feature,
                                threshold,
                                -leftGradient / (leftCount + StumpL2),
                                -rightGradient / (rightCount + StumpL2));
                        }
                    }
                }

                if (best == null)
                    break;
                stumps.Add(best);
                for (var index = 0; index < rows.Count; index++)
                    scores[index] += StumpLearningRate * (rows[index].Features[best.Feature] <= best.Threshold ? best.LeftValue : best.RightValue);
            }

            return new RegressionStumpModel(bias, stumps);
        }

        /// <summary>对固定 R5 特征执行树桩回归评分。</summary>
        /// <param name="features">按 R5 Schema 排列的特征。</param>
        /// <param name="model">已训练回归树桩模型。</param>
        /// <returns>预测的成本后净 R。</returns>
        private static double PredictRegressionStumps(IReadOnlyList<double> features, RegressionStumpModel model)
        {
            var score = model.Bias;
            foreach (var stump in model.Stumps)
                score += StumpLearningRate * (features[stump.Feature] <= stump.Threshold ? stump.LeftValue : stump.RightValue);
            return score;
        }

        /// <summary>汇总回归 score 对真实 net R 的误差与线性相关性。</summary>
        /// <param name="rows">带真实收益与 OOF score 的样本。</param>
        /// <returns>固定回归诊断指标。</returns>
        private static RegressionMetricReport EvaluateRegression(IReadOnlyList<R5ScoredRow> rows)
        {
            if (rows.Count == 0)
                return new RegressionMetricReport(0, 0, 0, 0, 0);
            var meanTarget = rows.Average(row => row.Source.NetR);
            var meanScore = rows.Average(row => row.Score);
            var mae = rows.Average(row => Math.Abs(row.Score - row.Source.NetR));
            var rmse = Math.Sqrt(rows.Average(row => Math.Pow(row.Score - row.Source.NetR, 2)));
            var covariance = rows.Sum(row => (row.Score - meanScore) * (row.Source.NetR - meanTarget));
            var scoreVariance = rows.Sum(row => Math.Pow(row.Score - meanScore, 2));
            var targetVariance = rows.Sum(row => Math.Pow(row.Source.NetR - meanTarget, 2));
            var correlation = scoreVariance <= 0 || targetVariance <= 0
                ? 0
                : covariance / Math.Sqrt(scoreVariance * targetVariance);
            return new RegressionMetricReport(rows.Count, meanTarget, mae, rmse, correlation);
        }

        /// <summary>适配现有交易统计计算器，概率字段仅作为未使用占位值。</summary>
        /// <param name="row">R5 score 样本。</param>
        /// <returns>保留源交易结果的通用评分记录。</returns>
        private static ScoredRow ToScoredRow(R5ScoredRow row)
        {
            return new ScoredRow(row.Source, row.Score);
        }

        private static R3Row ToR3Row(Row row)
        {
            var direction = row.Direction == "Bullish" ? PinbarClassification.Bullish : PinbarClassification.Bearish;
            var source = new PinbarFeatureVector(row.Features);
            return new R3Row(row, DirectionalPinbarFeatureCalculator.Calculate(source, direction).Values.ToArray());
        }

        private static DirectionalModel TrainDirectionalModel(IReadOnlyList<R3Row> rows)
        {
            var featureCount = DirectionalPinbarFeatureSchema.OrderedNames.Count;
            var mean = new double[featureCount];
            var scale = new double[featureCount];
            var weights = new double[featureCount];
            for (var feature = 0; feature < featureCount; feature++)
            {
                mean[feature] = rows.Average(row => row.Features[feature]);
                scale[feature] = Math.Sqrt(rows.Average(row => Math.Pow(row.Features[feature] - mean[feature], 2)));
                if (!double.IsFinite(scale[feature])) throw new InvalidDataException("R3 direction feature is non-finite.");
                if (scale[feature] <= 0)
                {
                    if (feature is 3 or 4) scale[feature] = 1.0;
                    else throw new InvalidDataException("R3 direction feature has unexpected zero variance.");
                }
            }
            var bias = 0.0;
            var gradient = new double[featureCount];
            for (var iteration = 0; iteration < Iterations; iteration++)
            {
                Array.Clear(gradient, 0, gradient.Length);
                var biasGradient = 0.0;
                foreach (var row in rows)
                {
                    var probability = PredictDirectional(row.Features, new DirectionalModel(bias, mean, scale, weights, 1, 0));
                    var error = probability - (row.Source.Label ? 1.0 : 0.0);
                    biasGradient += error;
                    for (var feature = 0; feature < featureCount; feature++) gradient[feature] += error * ((row.Features[feature] - mean[feature]) / scale[feature]);
                }
                bias -= LearningRate * biasGradient / rows.Count;
                for (var feature = 0; feature < featureCount; feature++) weights[feature] -= LearningRate * (gradient[feature] / rows.Count + L2 * weights[feature]);
            }
            return new DirectionalModel(bias, mean, scale, weights, 1, 0);
        }

        private static double PredictDirectional(IReadOnlyList<double> features, DirectionalModel model)
        {
            var score = model.Bias;
            for (var feature = 0; feature < model.Weights.Length; feature++) score += model.Weights[feature] * ((features[feature] - model.Mean[feature]) / model.Scale[feature]);
            return Sigmoid(score);
        }

        private sealed record Row(string SignalId, string Split, string Direction, bool Label, double NetR, DateTime SignalTimeUtc, DateTime EventEndTimeUtc, double[] Features);
        private sealed record MetricReport(int Positive, int Negative, double Precision, double Recall, double F1, double RocAuc, double PrAuc, double LogLoss, double Brier, double Ece);
        private sealed record Stump(int Feature, double Threshold, double LeftValue, double RightValue);
        private sealed record StumpModel(double Bias, IReadOnlyList<Stump> Stumps);
        private sealed record PlattModel(double A, double B);
        private sealed record ScoredRow(Row Row, double Probability);
        private sealed record TradingStats(int Trades, int Bullish, int Bearish, double NetR, double Expectancy, double ProfitFactor, double MaxDrawdown, int LongestLosingStreak, double NetRWithoutTopFive);
        private sealed record R3Row(Row Source, double[] Features);
        private sealed record DirectionalModel(double Bias, double[] Mean, double[] Scale, double[] Weights, double PlattA, double PlattB);
        private sealed record R4RawOofRow(Row Source, double Logit);
        private sealed record R5Row(Row Source, double[] Features);
        private sealed record R5ScoredRow(Row Source, double Score);
        private sealed record RegressionStump(int Feature, double Threshold, double LeftValue, double RightValue);
        private sealed record RegressionStumpModel(double Bias, IReadOnlyList<RegressionStump> Stumps);
        private sealed record RegressionMetricReport(int Samples, double MeanTarget, double MeanAbsoluteError, double RootMeanSquaredError, double PearsonCorrelation);

        private sealed class FrozenR3Artifact
        {
            [JsonPropertyName("model_version")]
            public string ModelVersion { get; set; } = string.Empty;

            [JsonPropertyName("feature_version")]
            public string FeatureVersion { get; set; } = string.Empty;

            [JsonPropertyName("models")]
            public Dictionary<string, FrozenDirectionModel> Models { get; set; } = new(StringComparer.Ordinal);

            [JsonPropertyName("threshold_selection")]
            public FrozenThresholdSelection ThresholdSelection { get; set; } = new();
        }

        private sealed class FrozenDirectionModel
        {
            public double Bias { get; set; }

            [JsonPropertyName("platt_a")]
            public double PlattA { get; set; }

            [JsonPropertyName("platt_b")]
            public double PlattB { get; set; }

            public List<FrozenFeature> Features { get; set; } = new();
        }

        private sealed class FrozenFeature
        {
            public string Name { get; set; } = string.Empty;

            public double Mean { get; set; }

            public double Scale { get; set; }

            public double Coefficient { get; set; }
        }

        private sealed class FrozenThresholdSelection
        {
            public Dictionary<string, FrozenThreshold> Selection { get; set; } = new(StringComparer.Ordinal);
        }

        private sealed class FrozenThreshold
        {
            public double Threshold { get; set; }
        }
    }
}
