using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace PinbarOnnxBot.Onnx
{
    /// <summary>描述可加载 ONNX 模型的版本、哈希和张量结构契约。</summary>
    public sealed class ModelResourceContract
    {
        /// <summary>当前加载器唯一接受的模型契约版本。</summary>
        public const string SupportedContractVersion = "1.0";

        /// <summary>模型契约版本。</summary>
        public string ContractVersion { get; set; } = string.Empty;

        /// <summary>允许清单中的 ONNX 文件名。</summary>
        public string ModelFileName { get; set; } = string.Empty;

        /// <summary>模型原始字节的小写 SHA-256。</summary>
        public string Sha256 { get; set; } = string.Empty;

        /// <summary>冻结输入节点名。</summary>
        public string InputName { get; set; } = string.Empty;

        /// <summary>冻结输入张量形状。</summary>
        public int[] InputShape { get; set; } = Array.Empty<int>();

        /// <summary>冻结输入数据类型。</summary>
        public string InputType { get; set; } = string.Empty;

        /// <summary>冻结输出节点名。</summary>
        public string OutputName { get; set; } = string.Empty;

        /// <summary>冻结输出张量形状。</summary>
        public int[] OutputShape { get; set; } = Array.Empty<int>();

        /// <summary>冻结输出数据类型。</summary>
        public string OutputType { get; set; } = string.Empty;

        /// <summary>从 UTF-8 JSON 读取并校验模型契约。</summary>
        /// <param name="json">模型元数据 JSON。</param>
        /// <returns>字段完整且版本受支持的模型契约。</returns>
        public static ModelResourceContract Parse(string json)
        {
            var contract = JsonSerializer.Deserialize<ModelResourceContract>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (contract == null)
                throw new InvalidDataException("Model metadata is empty or invalid JSON.");

            contract.Validate();
            return contract;
        }

        /// <summary>验证版本、文件名、哈希和冻结张量字段。</summary>
        public void Validate()
        {
            if (!string.Equals(ContractVersion, SupportedContractVersion, StringComparison.Ordinal))
                throw new InvalidDataException("Unsupported model contract version.");

            if (string.IsNullOrWhiteSpace(ModelFileName) || Path.GetFileName(ModelFileName) != ModelFileName)
                throw new InvalidDataException("Model file name must not contain a path.");

            if (Sha256.Length != 64 || !Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException("Model SHA-256 is invalid.");

            if (InputName != "features" || OutputName != "score")
                throw new InvalidDataException("Model node names do not match the probe contract.");

            if (!InputShape.SequenceEqual(new[] { 1, 2 }) || !OutputShape.SequenceEqual(new[] { 1, 1 }))
                throw new InvalidDataException("Model tensor shapes do not match the probe contract.");

            if (InputType != "float32" || OutputType != "float32")
                throw new InvalidDataException("Model tensor types must be float32.");
        }

        /// <summary>验证模型字节与元数据中的 SHA-256 完全一致。</summary>
        /// <param name="modelBytes">待加载的 ONNX 原始字节。</param>
        public void VerifyHash(byte[] modelBytes)
        {
            using (var sha256 = SHA256.Create())
            {
                var actual = BitConverter.ToString(sha256.ComputeHash(modelBytes)).Replace("-", string.Empty).ToLowerInvariant();
                if (!string.Equals(actual, Sha256, StringComparison.Ordinal))
                    throw new InvalidDataException("Model SHA-256 does not match metadata.");
            }
        }
    }
}
