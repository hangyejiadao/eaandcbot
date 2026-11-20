using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using PinbarOnnxBot.Onnx;
using Xunit;

namespace PinbarOnnxBot.Tests.Infrastructure
{
    /// <summary>验证嵌入资源契约和受控目录加载边界。</summary>
    public sealed class ModelResourceLoadingTests
    {
        /// <summary>确认嵌入模型、元数据和 SHA-256 能够共同通过校验。</summary>
        [Fact]
        public void EmbeddedResources_LoadValidatedModel()
        {
            var resource = EmbeddedProbeResources.Load();

            Assert.Equal("1.0", resource.Contract.ContractVersion);
            Assert.Equal("probe-model.onnx", resource.Contract.ModelFileName);
            Assert.NotEmpty(resource.ModelBytes);
        }

        /// <summary>确认不受支持的元数据版本会在创建会话前失败。</summary>
        [Fact]
        public void Contract_RejectsUnsupportedVersion()
        {
            var json = "{\"contractVersion\":\"2.0\",\"modelFileName\":\"probe-model.onnx\",\"sha256\":\"ad5add45bd9bf640bd8ac1e5bb4f66808cb1fb1b170162f68339d38ff83339a2\",\"inputName\":\"features\",\"inputShape\":[1,2],\"inputType\":\"float32\",\"outputName\":\"score\",\"outputShape\":[1,1],\"outputType\":\"float32\"}";

            Assert.Throws<InvalidDataException>(() => ModelResourceContract.Parse(json));
        }

        /// <summary>确认模型字节被修改后不能通过冻结哈希。</summary>
        [Fact]
        public void Contract_RejectsTamperedModelBytes()
        {
            var resource = EmbeddedProbeResources.Load();
            var tampered = (byte[])resource.ModelBytes.Clone();
            tampered[0] ^= 0xff;

            Assert.Throws<InvalidDataException>(() => resource.Contract.VerifyHash(tampered));
        }

        /// <summary>确认受控目录只允许清单中的直接文件名。</summary>
        [Fact]
        public void DirectoryLoader_RejectsTraversalUnknownAndMissingFiles()
        {
            var root = CreateTemporaryDirectory();
            try
            {
                var loader = new SafeModelDirectoryLoader(root, new Dictionary<string, string>
                {
                    ["allowed.onnx"] = new string('0', 64)
                });

                Assert.Throws<UnauthorizedAccessException>(() => loader.Load("..\\outside.onnx"));
                Assert.Throws<UnauthorizedAccessException>(() => loader.Load("unknown.onnx"));
                Assert.Throws<FileNotFoundException>(() => loader.Load("allowed.onnx"));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        /// <summary>确认允许文件只有在 SHA-256 一致时才可读取。</summary>
        [Fact]
        public void DirectoryLoader_LoadsAllowlistedFileWithMatchingHash()
        {
            var root = CreateTemporaryDirectory();
            try
            {
                var bytes = new byte[] { 1, 2, 3, 4 };
                var filePath = Path.Combine(root, "allowed.onnx");
                File.WriteAllBytes(filePath, bytes);
                var hash = ComputeSha256(bytes);
                var loader = new SafeModelDirectoryLoader(root, new Dictionary<string, string>
                {
                    ["allowed.onnx"] = hash
                });

                Assert.Equal(bytes, loader.Load("allowed.onnx"));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        /// <summary>创建不会落入仓库的唯一测试目录。</summary>
        /// <returns>已创建的临时目录完整路径。</returns>
        private static string CreateTemporaryDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "PinbarOnnxBot.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        /// <summary>计算测试字节的小写 SHA-256。</summary>
        /// <param name="bytes">待计算的测试字节。</param>
        /// <returns>小写十六进制 SHA-256。</returns>
        private static string ComputeSha256(byte[] bytes)
        {
            using (var sha256 = SHA256.Create())
                return BitConverter.ToString(sha256.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
