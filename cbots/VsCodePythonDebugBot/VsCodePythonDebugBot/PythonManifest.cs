using System;

namespace cAlgo.Robots;

/// <summary>
/// 映射由 cTrader SDK 在构建阶段自动生成的 EmbeddedResources.manifest.json 结构。
/// </summary>
public class PythonManifest
{
    /// <summary>
    /// 当前 C# 项目的根命名空间，用于拼接内嵌资源完整名称。
    /// </summary>
    public string RootNamespace { get; set; } = string.Empty;

    /// <summary>
    /// 打包进程序集的全部 Python 文件相对路径列表。
    /// </summary>
    public string[] PythonFiles { get; set; } = Array.Empty<string>();
}
