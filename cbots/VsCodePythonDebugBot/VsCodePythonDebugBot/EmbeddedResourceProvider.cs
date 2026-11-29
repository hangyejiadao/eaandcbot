using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace cAlgo.Robots;

/// <summary>
/// 负责从当前程序集中枚举并读取内嵌的 Python 脚本与资源清单。
/// </summary>
internal class EmbeddedResourceProvider
{
    public const string PythonManifestFileName = "EmbeddedResources.manifest.json";

    /// <summary>
    /// 列出当前程序集内全部内嵌资源名称。
    /// </summary>
    /// <returns>内嵌资源名称数组。</returns>
    internal static string[] List()
    {
        var assembly = typeof(EmbeddedResourceProvider).Assembly;
        return assembly.GetManifestResourceNames();
    }

    /// <summary>
    /// 按资源后缀名查找并读取内嵌文本资源内容。
    /// </summary>
    /// <param name="name">资源文件名或后缀名称。</param>
    /// <returns>资源文本内容；未找到时返回 null。</returns>
    internal static string ReadText(string name)
    {
        var assembly = typeof(EmbeddedResourceProvider).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(n => n.EndsWith($".{name}", StringComparison.OrdinalIgnoreCase));

        if (resourceName == null)
            return null;

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
            return null;

        using var stringReader = new StreamReader(stream);
        return stringReader.ReadToEnd();
    }

    /// <summary>
    /// 按完整资源名打开对应的内嵌只读数据流。
    /// </summary>
    /// <param name="name">程序集内嵌资源的完整名称。</param>
    /// <returns>资源数据流；未找到时返回 null。</returns>
    internal static Stream ReadStream(string name)
    {
        var assembly = typeof(EmbeddedResourceProvider).Assembly;
        return assembly.GetManifestResourceStream(name);
    }

    /// <summary>
    /// 读取并反序列化由 cTrader SDK 生成的 Python 内嵌资源清单文件。
    /// </summary>
    /// <param name="pythonManifest">输出解析后的资源清单对象。</param>
    /// <returns>成功读取并反序列化时返回 true，否则返回 false。</returns>
    public static bool TryGetPythonManifest(out PythonManifest pythonManifest)
    {
        pythonManifest = null;
        var pythonManifestJson = ReadText(PythonManifestFileName);

        if (string.IsNullOrEmpty(pythonManifestJson))
            return false;

        pythonManifest = JsonSerializer.Deserialize<PythonManifest>(pythonManifestJson);
        return pythonManifest != null;
    }
}
