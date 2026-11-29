using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using cAlgo.API;
using Python.Runtime;

namespace cAlgo.Robots;

/// <summary>
/// 负责在 cTrader .NET 宿主中初始化 Python 引擎并转发机器人生命周期事件。
/// </summary>
public partial class VsCodePythonDebugBot
{
    private const string MainPythonFile = "VsCodePythonDebugBot_main.py";

    private PyModule _scope;
    private RobotBridge _robot;
    private bool? _pythonIsSupported;

    /// <summary>
    /// 启动机器人时初始化嵌入式 Python 运行环境，以真实源码路径编译主脚本并调用 Python 侧 on_start。
    /// </summary>
    protected override void OnStart()
    {
        if (!CanExecutePythonAlgorithm())
        {
            Stop();
            return;
        }

#if DEBUG
        // 保持 Python 3.13 原生 sys.monitoring（代码对象级断点钩子），避免 pythonnet 退出 Py.GIL() 后丢失线程级 tracefunc；
        // 仅关闭冻结模块校验告警。
        Environment.SetEnvironmentVariable("PYDEVD_DISABLE_FILE_VALIDATION", "1");
#endif

        var localSourceDir = GetLocalSourceDirectory();
        EngineHelper.Initialize(this, Print, localSourceDir);

        using (Py.GIL())
        {
            var mainSourcePath = ResolveMainPythonPath(localSourceDir);
            var code = LoadMainPythonCode(mainSourcePath);
            var className = EngineHelper.GetClassName(code);

            if (string.IsNullOrWhiteSpace(className))
            {
                Print("错误：未能从 {0} 中解析出 Python 策略类名。", MainPythonFile);
                throw new InvalidOperationException("未能在 Python 主模块中找到类定义。");
            }

            _scope = Py.CreateScope();
            _scope.Set("currentAssembly", System.Reflection.Assembly.GetExecutingAssembly());
            _scope.Set("__file__", mainSourcePath);

            try
            {
                // 使用 builtins.compile 显式绑定真实文件路径作为 co_filename，确保 VS Code debugpy 断点可直接命中本地 .py 文件。
                dynamic builtins = Py.Import("builtins");
                var scopeDict = _scope.GetAttr("__dict__");
                dynamic compiledCode = builtins.compile(code, mainSourcePath, "exec");
                builtins.exec(compiledCode, scopeDict, scopeDict);

                if (!_scope.Contains(className))
                {
                    Print("错误：Python 模块中不存在类 '{0}'。", className);
                    throw new InvalidOperationException($"Python class '{className}' not found in the module");
                }

                dynamic pythonClass = _scope.Get(className);
                _robot = new RobotBridge(pythonClass());
                _robot.OnStart();
            }
            catch (Exception ex)
            {
                Print("初始化 Python 策略失败：{0}\n堆栈：{1}", ex.Message, ex.StackTrace);
                _scope.Dispose();
                _scope = null;
                throw;
            }
        }
    }

    /// <summary>
    /// 每个新报价到达时获取 Python GIL 并转发到 Python 侧 on_tick 方法。
    /// </summary>
    protected override void OnTick()
    {
        if (!CanExecutePythonAlgorithm() || _robot == null)
            return;

        using (Py.GIL())
            _robot.OnTick();
    }

    /// <summary>
    /// 机器人停止时获取 Python GIL 并转发到 Python 侧 on_stop 方法，随后释放模块作用域。
    /// </summary>
    protected override void OnStop()
    {
        if (!CanExecutePythonAlgorithm())
            return;

        using (Py.GIL())
        {
            if (_robot != null)
            {
                _robot.OnStop();
            }

            if (_scope != null)
            {
                _scope.Dispose();
                _scope = null;
            }
        }
    }

    /// <summary>
    /// 新 K 线开盘时获取 Python GIL 并转发到 Python 侧 on_bar 方法。
    /// </summary>
    protected override void OnBar()
    {
        if (!CanExecutePythonAlgorithm() || _robot == null)
            return;

        using (Py.GIL())
            _robot.OnBar();
    }

    /// <summary>
    /// 最近一根 K 线收盘时获取 Python GIL 并转发到 Python 侧 on_bar_closed 方法。
    /// </summary>
    protected override void OnBarClosed()
    {
        if (!CanExecutePythonAlgorithm() || _robot == null)
            return;

        using (Py.GIL())
            _robot.OnBarClosed();
    }

    /// <summary>
    /// 判断当前 cTrader 运行平台与版本是否支持 Python 算法，并缓存检查结果。
    /// </summary>
    /// <returns>当前环境支持 Python 算法时返回 true，否则返回 false。</returns>
    private bool CanExecutePythonAlgorithm()
    {
        if (_pythonIsSupported == false)
            return false;

        if (_pythonIsSupported == true)
            return true;

        if (!IsPlatformSupported())
        {
            Print("当前 cTrader 版本不支持 Python 算法。");
            _pythonIsSupported = false;
            return false;
        }

        _pythonIsSupported = true;
        return true;
    }

    /// <summary>
    /// 检查操作系统类型与 cTrader 版本号是否达到 Python 引擎最低要求。
    /// </summary>
    /// <returns>满足平台版本要求时返回 true。</returns>
    private bool IsPlatformSupported()
    {
        var version = Application.Version;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) &&
            (version.Major > 5 || version.Major == 5 && version.Minor >= 4))
            return true;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) &&
            (version.Major > 5 || version.Major == 5 && version.Minor >= 7))
            return true;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) || RuntimeInformation.IsOSPlatform(OSPlatform.FreeBSD))
            return true;

        return false;
    }

    /// <summary>
    /// 解析主 Python 脚本的文件路径；在 Debug 构建下优先绑定工作区本地真实路径，便于断点映射。
    /// </summary>
    /// <param name="localSourceDir">编译期记录的本地项目源码目录。</param>
    /// <returns>供 Python compile 绑定到 co_filename 的脚本路径。</returns>
    private static string ResolveMainPythonPath(string localSourceDir)
    {
#if DEBUG
        if (!string.IsNullOrWhiteSpace(localSourceDir))
        {
            var localMainPath = Path.Combine(localSourceDir, MainPythonFile);
            if (System.IO.File.Exists(localMainPath))
            {
                return localMainPath;
            }
        }
#endif
        return MainPythonFile;
    }

    /// <summary>
    /// 读取主 Python 脚本源码；在 Debug 构建下若本地磁盘文件存在则优先读取本地最新内容，否则回退读取内嵌资源。
    /// </summary>
    /// <param name="mainSourcePath">已解析的主脚本路径。</param>
    /// <returns>Python 主脚本源码文本。</returns>
    private static string LoadMainPythonCode(string mainSourcePath)
    {
#if DEBUG
        if (Path.IsPathRooted(mainSourcePath) && System.IO.File.Exists(mainSourcePath))
        {
            return System.IO.File.ReadAllText(mainSourcePath);
        }
#endif
        return EmbeddedResourceProvider.ReadText(MainPythonFile);
    }

    /// <summary>
    /// 利用编译器 CallerFilePath 特性获取当前项目源码目录，避免在代码中硬编码磁盘路径。
    /// </summary>
    /// <param name="sourceFilePath">由编译器自动填入的当前 C# 源码绝对路径。</param>
    /// <returns>当前项目源码所在目录路径。</returns>
    private static string GetLocalSourceDirectory([CallerFilePath] string sourceFilePath = "")
    {
        return Path.GetDirectoryName(sourceFilePath) ?? string.Empty;
    }
}
