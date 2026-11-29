# VsCodePythonDebugBot

用于演示在 **Visual Studio Code** 中通过 **`debugpy`** 给本地 cTrader **Python cBot** 打断点、启动阻塞等待附加、以及查看实时行情与指标变量的最小工程模板。

## 目标

- 在 cTrader 5.4+（Windows 本地桌面端）运行 Python cBot 时，能够像 C# `VsCodeDebugBot` 一样：**cTrader 点启动 → 自动等待 → VS Code 按 `F5` → 立即断在 `on_start`**。
- 解决 Spotware 默认 Python 模板在 `debugpy` 下常见的 4 个坑：
  1. `Engine.cs` 默认 `scope.Exec(code)` 导致 `co_filename` 为 `<string>`、断点无法绑定本地 `.py` 文件，且 `OnStart` 结束时即释放 `scope` → 已在 `#if DEBUG` 下用 `builtins.compile(code, real_path, 'exec')` 绑定真实本地路径，并将 `_scope` 生命周期延长到 `OnStop()`。
  2. `EngineHelper.cs` 默认用简化 `DummyTraceback` 覆盖标准库 `traceback`、且 `py_print(*args)` 不接受 `**kwargs` 并在所有线程调用 `Robot.Print` → 已保留标准 `traceback`，并限制仅 cTrader 主线程才转发给 `Robot.Print`，避免 `debugpy` 后台线程跨线程死锁。
  3. 嵌入式 `pythonnet` 下 `sys.executable` 指向 `algohost.exe`，若回退到系统其他主版本 Python（如 3.15）会与 cTrader 内置 Python 3.13.2 冲突导致适配器超时 → 优先选用当前虚拟环境 `env\Scripts\python.exe` 与 Spotware 内置 `python.exe`，并复用本机 VS Code `ms-python.debugpy` 扩展内置库。
  4. Python 3.13 下必须保持原生 `sys.monitoring`（不要设 `PYDEVD_USE_SYS_MONITORING=0`），因为 `pythonnet` 每次退出 `using (Py.GIL())` 会重建线程状态，只有代码对象级的 `sys.monitoring` 才能在 `on_start` 退出后继续稳定命中 `on_tick` / `on_bar_closed` 断点。

## 适用范围

- Windows 上的 cTrader 桌面版（5.4 及以上，支持原生 Python 算法），仅限**本地实例**。
- VS Code，安装官方 Python 调试扩展 `ms-python.debugpy`（通常随 `ms-python.python` 一并安装）。
- 本机安装有可用的 `python.exe`（用于 `debugpy` 启动本地调试适配器子进程）以及 `.NET SDK`。

## 边界

- **本示例只做调试演示，不包含任何下单、平仓或改单逻辑**，不会对账户产生持仓变动。
- **`AccessRights.FullAccess` 提权说明**：
  - **原因**：`debugpy.listen(("127.0.0.1", 5678))` 需要监听本地回环 TCP 端口、拉起调试适配器子进程，且 Debug 模式下需要读取本地源码路径。
  - **风险**：`FullAccess` 允许脚本访问本地文件与网络，不得直接照搬到未受控的实盘策略中。
  - **替代方案**：仅在本地开发调试期开启 `FullAccess`；策略定型后应删除调试逻辑并改回 `AccessRights.None`。

## 参数与配置说明

| 显示名 | 字段名 | 分组 | 默认值 | 说明 |
| --- | --- | --- | --- | --- |
| 价格源 | `Source` | RSI 指标 | 默认收盘价 | 计算 RSI 所用的价格序列 |
| RSI 周期(根) | `RsiPeriods` | RSI 指标 | `14` | RSI 周期，单位为 K 线根数（2–200） |
| 日志打印间隔(秒) | `TickLogIntervalSeconds` | 调试 | `5` | Tick 调试日志最小打印间隔（秒） |
| 调试端口(TCP) | `DebugPort` | 调试 | `5678` | `debugpy` 本地监听端口；多实例需使用不同端口 |
| 等待调试器附加 | `WaitForDebugger` | 调试 | `true` | 开启后在 `on_start` 一直阻塞等待 VS Code 附加 |
| 附加后立即中断 | `BreakOnAttach` | 调试 | `true` | VS Code 附加后立刻触发 `debugpy.breakpoint()` |
| Python路径(可选) | `PythonExecutablePath` | 调试 | `""` | 留空自动探测；若自动探测失败可手动填本机 `python.exe` 绝对路径 |

## 调试步骤

1. 编译并发布 Debug 包：
   ```powershell
   dotnet build cbots/VsCodePythonDebugBot/VsCodePythonDebugBot/VsCodePythonDebugBot.csproj -c Debug
   ```
   成功后产物会自动复制到 `文档\cAlgo\Sources\Robots\VsCodePythonDebugBot.algo`。
2. 在 VS Code 打开 `VsCodePythonDebugBot_main.py`，可在 `on_start`、`_build_debug_snapshot` 或 `on_bar_closed` 任意位置下断点。
3. 在 **cTrader** 中添加并启动 `VsCodePythonDebugBot` 本地实例。日志会输出：
   - `__file__`、`sys.executable` 与选中的 `python.exe`
   - `debugpy 已开始监听 127.0.0.1:5678`
   - `正在持续等待附加`
4. 切回 **VS Code**，在「运行和调试」中选择 **`cTrader Python: 附加到 VsCodePythonDebugBot (5678)`** 并按 **`F5`**。
5. 附加成功后会立即停在 `on_start`（`debugpy.breakpoint()`）及你设置的红点断点处，可单步执行并查看 `bid`、`ask`、`spread_pips`、`rsi_last` 等变量。

## 测试与验收门禁

- `dotnet build -c Release -p:AlgoPublish=false`：`0 errors, 0 warnings`，通过 `Validate-CBotStandards.ps1`。
- `dotnet build -c Debug -p:AlgoPublish=true`：`0 errors, 0 warnings`，通过 `Validate-CBotStandards.ps1`，生成并发布 `VsCodePythonDebugBot.algo`。
- 人工验收：
  1. 在 cTrader 启动后日志输出 `127.0.0.1:5678` 监听与等待提示。
  2. VS Code 按 `F5` 成功附加并在 `VsCodePythonDebugBot_main.py` 命中红点断点。
  3. 关闭 `等待调试器附加` 后，cBot 可不阻塞正常运行并按间隔打印 RSI 快照。

## 已知限制

- **为什么 `requirements.txt` 默认留空**：cTrader 在安装 `.algo` 时，如果检测到 `PythonData.Requirements` 非空，会尝试现场联网 `pip install` 依赖包，容易在无代理或网络受限环境下卡在「安装中」。本示例将 `requirements.txt` 保持为空，运行时直接由 `_import_debugpy()` 复用本机 VS Code 扩展 `ms-python.debugpy` 内置的 `debugpy`，实现秒装。
- 同时运行多个 `VsCodePythonDebugBot` 实例时，必须给每个实例设置不同的 `调试端口(TCP)`，并相应调整 `launch.json` 中的 `port`。
- 在 cTrader 首次运行 Python cBot 时，cTrader 可能会自动准备内置 Python 运行环境，首次启动耗时会略长。

## 风险声明

本工程仅用于学习与验证 VS Code 调试 cTrader Python cBot 的技术链路，不构成任何交易策略或投资建议。开启 `AccessRights.FullAccess` 仅限本地受控环境调试使用。
