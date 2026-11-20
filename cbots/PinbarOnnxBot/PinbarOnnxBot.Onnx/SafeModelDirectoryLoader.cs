using System;
using System.Collections.Generic;
using System.IO;

namespace PinbarOnnxBot.Onnx
{
    /// <summary>从显式模型根目录按允许清单只读加载文件，并拒绝路径与重解析点越界。</summary>
    public sealed class SafeModelDirectoryLoader
    {
        private readonly string _rootDirectory;
        private readonly string _rootPrefix;
        private readonly IReadOnlyDictionary<string, string> _allowedHashes;

        /// <summary>初始化受控模型目录加载器。</summary>
        /// <param name="rootDirectory">唯一允许读取的模型根目录。</param>
        /// <param name="allowedHashes">文件名到小写 SHA-256 的明确允许清单。</param>
        public SafeModelDirectoryLoader(string rootDirectory, IReadOnlyDictionary<string, string> allowedHashes)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
                throw new ArgumentException("Model root directory is required.", nameof(rootDirectory));

            _rootDirectory = Path.GetFullPath(rootDirectory);
            _rootPrefix = _rootDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            _allowedHashes = allowedHashes ?? throw new ArgumentNullException(nameof(allowedHashes));

            if (!Directory.Exists(_rootDirectory))
                throw new DirectoryNotFoundException("Model root directory does not exist.");

            RejectReparsePoint(_rootDirectory);
        }

        /// <summary>读取允许清单文件并验证其 SHA-256。</summary>
        /// <param name="fileName">不包含目录片段的模型文件名。</param>
        /// <returns>哈希与允许清单一致的文件字节。</returns>
        public byte[] Load(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName)
                throw new UnauthorizedAccessException("Model file name must not contain a path.");

            if (!_allowedHashes.TryGetValue(fileName, out var expectedHash))
                throw new UnauthorizedAccessException("Model file is not in the allowlist.");

            var fullPath = Path.GetFullPath(Path.Combine(_rootDirectory, fileName));
            if (!fullPath.StartsWith(_rootPrefix, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Model path escapes the configured root directory.");

            RejectReparsePoint(fullPath);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("Allowed model file is missing.", fileName);

            var bytes = File.ReadAllBytes(fullPath);
            var contract = new ModelResourceContract { Sha256 = expectedHash };
            contract.VerifyHash(bytes);
            return bytes;
        }

        /// <summary>拒绝文件或目录自身为符号链接、连接点或其他重解析点。</summary>
        /// <param name="path">待检查的规范化路径。</param>
        private static void RejectReparsePoint(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path))
                return;

            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException("Model path must not use a reparse point.");
        }
    }
}
