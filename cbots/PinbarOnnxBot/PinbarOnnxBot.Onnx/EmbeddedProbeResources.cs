using System;
using System.IO;
using System.Reflection;
using System.Text;

namespace PinbarOnnxBot.Onnx
{
    /// <summary>从程序集允许清单中读取只读探针模型和元数据。</summary>
    public static class EmbeddedProbeResources
    {
        private const string ModelResourceName = "PinbarOnnxBot.Resources.probe-model.onnx.base64";
        private const string MetadataResourceName = "PinbarOnnxBot.Resources.probe-model.metadata.json";

        /// <summary>读取嵌入元数据并验证模型字节哈希。</summary>
        /// <returns>已通过结构和哈希校验的模型资源。</returns>
        public static LoadedModelResource Load()
        {
            var assembly = typeof(EmbeddedProbeResources).Assembly;
            var metadataJson = ReadTextResource(assembly, MetadataResourceName);
            var modelBase64 = ReadTextResource(assembly, ModelResourceName).Trim();
            var contract = ModelResourceContract.Parse(metadataJson);
            var modelBytes = Convert.FromBase64String(modelBase64);
            contract.VerifyHash(modelBytes);
            return new LoadedModelResource(contract, modelBytes);
        }

        /// <summary>读取固定名称的 UTF-8 嵌入资源。</summary>
        /// <param name="assembly">包含资源的 ONNX 适配程序集。</param>
        /// <param name="resourceName">允许清单中的完整资源名。</param>
        /// <returns>资源的 UTF-8 文本。</returns>
        private static string ReadTextResource(Assembly assembly, string resourceName)
        {
            using (var stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new FileNotFoundException("Required embedded model resource is missing.", resourceName);

                using (var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, false))
                    return reader.ReadToEnd();
            }
        }
    }

    /// <summary>组合已校验的模型元数据与原始 ONNX 字节。</summary>
    public sealed class LoadedModelResource
    {
        /// <summary>初始化不可变的已校验模型资源。</summary>
        /// <param name="contract">已验证的模型元数据。</param>
        /// <param name="modelBytes">哈希与元数据一致的 ONNX 字节。</param>
        public LoadedModelResource(ModelResourceContract contract, byte[] modelBytes)
        {
            Contract = contract ?? throw new ArgumentNullException(nameof(contract));
            ModelBytes = modelBytes ?? throw new ArgumentNullException(nameof(modelBytes));
        }

        /// <summary>已验证的模型元数据。</summary>
        public ModelResourceContract Contract { get; }

        /// <summary>哈希与元数据一致的 ONNX 字节。</summary>
        public byte[] ModelBytes { get; }
    }
}
