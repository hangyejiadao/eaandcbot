using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Python.Runtime;

namespace cAlgo.Robots;

/// <summary>
/// 负责初始化嵌入式 Python 环境、注册内存模块导入器、注入 cTrader api 全局对象与打印委托。
/// </summary>
internal static class EngineHelper
{
    private static Dictionary<string, string> _moduleCodeMap = new();
    private static Dictionary<string, string> _moduleFileMap = new();

    /// <summary>
    /// 初始化 Python 运行环境，包括 print 重定向、内存模块加载器与全局 api 注入。
    /// </summary>
    /// <param name="apiObject">当前 cTrader Robot 实例，将作为 Python 内建全局对象 api 暴露。</param>
    /// <param name="printer">用于把 Python 输出写入 cTrader 日志面板的打印委托。</param>
    /// <param name="localSourceDir">本地源码目录路径，供 Debug 模式为内嵌模块绑定真实文件路径。</param>
    public static void Initialize(object apiObject, Action<object[]> printer, string localSourceDir)
    {
        InjectPrintDelegate(printer);
        InitializePythonCodeModuleMap(localSourceDir);
        SetApiGlobal(apiObject);
    }

    /// <summary>
    /// 扫描内嵌的 Python 模块并安装内存导入器；保留标准库 traceback 以便 debugpy 正常运行。
    /// </summary>
    /// <param name="localSourceDir">本地源码目录路径，用于在 Debug 模式下解析模块真实磁盘路径。</param>
    private static void InitializePythonCodeModuleMap(string localSourceDir)
    {
        _moduleCodeMap = new Dictionary<string, string>();
        _moduleFileMap = new Dictionary<string, string>();

        foreach (var entry in GetPythonResourceMap())
        {
            var relativePath = entry.Key;
            var resourceName = entry.Value;
            var moduleName = Path.GetFileNameWithoutExtension(relativePath);
            var resolvedPath = relativePath;
            string pyCode = null;

#if DEBUG
            if (!string.IsNullOrWhiteSpace(localSourceDir))
            {
                var candidatePath = Path.Combine(localSourceDir, relativePath);
                if (System.IO.File.Exists(candidatePath))
                {
                    resolvedPath = candidatePath;
                    pyCode = System.IO.File.ReadAllText(candidatePath, Encoding.UTF8);
                }
            }
#endif
            if (pyCode == null)
            {
                using var stream = EmbeddedResourceProvider.ReadStream(resourceName);
                using var reader = new StreamReader(stream);
                pyCode = reader.ReadToEnd();
            }

            _moduleCodeMap[moduleName] = pyCode;
            _moduleFileMap[moduleName] = resolvedPath;
        }

        SetupPythonSourceCodeModulesInMemory();
    }

    /// <summary>
    /// 将内嵌模块源码表和真实文件路径表注册到 Python 的 sys.meta_path 导入钩子中。
    /// </summary>
    private static void SetupPythonSourceCodeModulesInMemory()
    {
        using (Py.GIL())
        {
            dynamic main = Py.Import("__main__");
            PyObject mainDict = main.GetAttr("__dict__");
            PythonEngine.Exec(PythonHooks.InMemoryModuleLoaderPythonCode, mainDict.As<PyDict>());

            using var pyCodeDict = new PyDict();
            using var pyFileDict = new PyDict();
            foreach (var kv in _moduleCodeMap)
            {
                pyCodeDict[new PyString(kv.Key)] = new PyString(kv.Value);
                pyFileDict[new PyString(kv.Key)] = new PyString(_moduleFileMap.TryGetValue(kv.Key, out var path) ? path : kv.Key + ".py");
            }

            main.install_inmemory_importer(pyCodeDict, pyFileDict, false);
        }
    }

    /// <summary>
    /// 将当前 cTrader Robot 实例挂载为 Python builtins.api，供脚本直接调用交易与指标接口。
    /// </summary>
    /// <param name="apiObject">当前 Robot 实例。</param>
    private static void SetApiGlobal(object apiObject)
    {
        using (Py.GIL())
        {
            PythonEngine.Exec(@"
import builtins

builtins.api = None
");

            dynamic builtinsModule = Py.Import("builtins");
            builtinsModule.api = apiObject.ToPython();
        }
    }

    /// <summary>
    /// 重定向 Python 内建 print 到 cTrader 日志，同时兼容 sep、end、file、flush 等关键字参数，避免破坏 debugpy 内部输出。
    /// </summary>
    /// <param name="printer">cTrader Robot.Print 委托。</param>
    private static void InjectPrintDelegate(Action<object[]> printer)
    {
        using (Py.GIL())
        {
            dynamic builtins = Py.Import("builtins");
            builtins.__setattr__("cs_print", new Action<PyObject[]>(printer).ToPython());
            PythonEngine.Exec(@"
import builtins
import threading

_orig_print = getattr(builtins, '_ctrader_orig_print', builtins.print)
builtins._ctrader_orig_print = _orig_print
_ctrader_main_tid = threading.get_ident()

def py_print(*args, sep=' ', end='\n', file=None, flush=False):
    # 仅在 cTrader 主线程且未指定输出流时转发给 Robot.Print，避免 debugpy 后台线程跨线程调用 cTrader 造成死锁。
    if file is not None or threading.get_ident() != _ctrader_main_tid:
        return _orig_print(*args, sep=sep, end=end, file=file, flush=flush)
    text = sep.join(str(item) for item in args)
    builtins.cs_print((text,))

builtins.print = py_print
");
        }
    }

    /// <summary>
    /// 读取内嵌资源清单并返回打包进程序集的 Python 文件相对路径与资源名映射表。
    /// </summary>
    /// <returns>键为相对文件路径、值为程序集内嵌资源全名的字典。</returns>
    internal static Dictionary<string, string> GetPythonResourceMap()
    {
        if (!EmbeddedResourceProvider.TryGetPythonManifest(out var pythonManifest))
            throw new Exception("未找到 Python 内嵌资源清单 EmbeddedResources.manifest.json。");

        var resourceNameAndPaths = new Dictionary<string, string>();

        foreach (var pythonFile in pythonManifest.PythonFiles)
        {
            var normalizedRelativePath = pythonFile.Replace('/', Path.DirectorySeparatorChar);
            var resourceName = PathToResourceName(pythonFile);
            resourceNameAndPaths[$"{pythonManifest.RootNamespace}.{resourceName}"] = normalizedRelativePath;
        }

        var pythonResources = EmbeddedResourceProvider.List()
            .Where(res => res.ToLowerInvariant().EndsWith(".py"))
            .ToList();

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pythonResource in pythonResources)
        {
            if (!resourceNameAndPaths.TryGetValue(pythonResource, out var relativePath))
                throw new Exception($"Python 资源 '{pythonResource}' 未登记在资源清单中。");

            result[relativePath] = pythonResource;
        }

        return result;
    }

    /// <summary>
    /// 使用按行匹配的正则表达式从主 Python 脚本源码中提取首个顶层策略类名，避免被注释中的 class 关键字误导。
    /// </summary>
    /// <param name="code">主 Python 脚本源码文本。</param>
    /// <returns>匹配到的类名；未找到时返回 null。</returns>
    internal static string GetClassName(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;

        var match = Regex.Match(code, @"^\s*class\s+([A-Za-z_][A-Za-z0-9_]*)\b", RegexOptions.Multiline);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>
    /// 将相对文件路径转换为 MSBuild 嵌入资源命名格式。
    /// </summary>
    /// <param name="path">资源清单中的相对文件路径。</param>
    /// <returns>转换后的程序集内嵌资源名片段。</returns>
    private static string PathToResourceName(string path)
    {
        var directoryName = Path.GetDirectoryName(path);
        var fileName = Path.GetFileName(path);

        if (string.IsNullOrEmpty(directoryName))
            return path;

        if (string.IsNullOrEmpty(fileName))
            return path;

        var stringBuilder = new StringBuilder();
        var invalidChars = new[] { ' ', ';', '!', '@', '#', '$', '%', '^', '&', '(', ')', '+', '-', '\'', '=', '`', '~', '[', ']', '{', '}' };

        foreach (var c in directoryName)
        {
            if (invalidChars.Contains(c))
                stringBuilder.Append('_');
            else if (c == '/' || c == '\\')
                stringBuilder.Append('.');
            else
                stringBuilder.Append(c);
        }

        return stringBuilder.Append('.').Append(fileName).ToString();
    }
}
