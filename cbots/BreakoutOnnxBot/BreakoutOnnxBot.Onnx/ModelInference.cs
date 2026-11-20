using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace BreakoutOnnxBot.Onnx
{
    /// <summary>
    /// ONNX 本地推理封装：单例会话加载、float32 张量输入、概率输出读取。
    /// 输入/输出节点名与训练端冻结契约一致（设计文档 §9）：input / probabilities。
    /// </summary>
    public sealed class ModelInference : IDisposable
    {
        /// <summary>契约要求的输入节点名（训练端导出时冻结）。</summary>
        private const string InputName = "input";

        /// <summary>契约要求的概率输出节点名（float32 [1, 2]，第 2 列为有效突破概率）。</summary>
        private const string OutputName = "probabilities";

        /// <summary>ONNX Runtime 推理会话；单例持有，进程内只创建一次。</summary>
        private InferenceSession _session;

        /// <summary>模型是否已成功加载（加载失败时调用方应禁用交易）。</summary>
        public bool IsLoaded
        {
            get { return _session != null; }
        }

        /// <summary>
        /// 加载 ONNX 模型文件并创建推理会话。
        /// </summary>
        /// <param name="modelPath">模型文件路径（cBot Files 相对路径或绝对路径）。</param>
        /// <param name="featureCount">冻结的特征数（校验契约，当前为 22）。</param>
        /// <exception cref="ArgumentException">模型输入形状与契约特征数不一致时抛出。</exception>
        public void Load(string modelPath, int featureCount)
        {
            if (string.IsNullOrWhiteSpace(modelPath))
            {
                throw new ArgumentException("模型路径不能为空。", nameof(modelPath));
            }

            _session = new InferenceSession(modelPath);
            var input = _session.InputMetadata.FirstOrDefault().Value;
            if (input != null && input.Dimensions.Length == 2 && input.Dimensions[1] > 0
                && input.Dimensions[1] != featureCount)
            {
                throw new ArgumentException(
                    "模型输入特征数（" + input.Dimensions[1] + "）与冻结契约（" + featureCount + "）不一致。");
            }
        }

        /// <summary>
        /// 对单行 float32 特征执行推理，返回有效突破概率。
        /// </summary>
        /// <param name="features">已标准化的特征向量，长度必须等于契约特征数。</param>
        /// <returns>有效突破概率（输出张量第 2 列，范围 0~1）。</returns>
        /// <exception cref="InvalidOperationException">会话未加载或特征长度不符时抛出。</exception>
        public double Predict(double[] features)
        {
            if (!IsLoaded)
            {
                throw new InvalidOperationException("模型尚未加载，禁止推理。");
            }

            int expected = features.Length;
            var tensor = new DenseTensor<float>(new[] { 1, expected });
            for (int i = 0; i < expected; i++)
            {
                tensor[0, i] = (float)features[i];
            }

            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(InputName, tensor),
            };

            using (var results = _session.Run(inputs))
            {
                var prob = results.First(r => r.Name == OutputName).AsTensor<float>();
                return prob[0, 1];
            }
        }

        /// <summary>
        /// 释放推理会话；cBot OnStop 时调用，防止重复加载或退出时泄漏。
        /// </summary>
        public void Dispose()
        {
            if (_session != null)
            {
                _session.Dispose();
                _session = null;
            }
        }
    }
}
