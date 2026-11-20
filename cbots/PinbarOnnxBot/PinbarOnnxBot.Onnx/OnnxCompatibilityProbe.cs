using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace PinbarOnnxBot.Onnx
{
    /// <summary>运行不访问文件或网络的最小 ONNX Runtime CPU 兼容性探针。</summary>
    public static class OnnxCompatibilityProbe
    {
        /// <summary>加载内嵌 float32 模型，创建 CPU 会话并返回固定输入的单个输出。</summary>
        /// <returns>输入 `[2, 4]` 经冻结 Gemm 模型计算得到的分数，期望值为 3.6。</returns>
        public static float Run()
        {
            var resource = EmbeddedProbeResources.Load();
            var inputTensor = new DenseTensor<float>(new[] { 2.0f, 4.0f }, new[] { 1, 2 });
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("features", inputTensor)
            };

            using (var sessionOptions = new SessionOptions())
            using (var session = new InferenceSession(resource.ModelBytes, sessionOptions))
            using (var outputs = session.Run(inputs))
            {
                return outputs.Single(output => output.Name == "score").AsEnumerable<float>().Single();
            }
        }
    }
}
