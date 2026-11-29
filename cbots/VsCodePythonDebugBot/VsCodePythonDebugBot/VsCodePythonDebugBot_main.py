"""cTrader Python cBot 的 VS Code debugpy 断点调试最小示例。

职责与位置：
- 作为 cTrader 嵌入式 Python（pythonnet）的主入口脚本，由 Engine.cs 载入并绑定真实源码路径。
- 启动时自动定位 debugpy 与可用的 python.exe，在本地回环端口监听并等待 VS Code 附加。
- 默认仅计算 RSI 与报价快照用于断点观察，不发送任何真实交易请求。
"""

import glob
import math
import os
import shutil
import sys
import clr

clr.AddReference("cAlgo.API")

# 本地调试监听回环地址，仅允许本机 VS Code 连接，不对外网暴露端口。
DEBUG_BIND_HOST = "127.0.0.1"
# RSI 超卖阈值（仅用于生成调试信号标签，不直接下单）。
RSI_OVERSOLD_THRESHOLD = 30.0
# RSI 超买阈值（仅用于生成调试信号标签，不直接下单）。
RSI_OVERBOUGHT_THRESHOLD = 70.0


def _import_debugpy():
    """导入 debugpy 调试模块；若运行环境尚未安装，则回退复用本机 VS Code 扩展自带版本。

    参数：
        无。

    返回：
        module | None: 成功导入时返回 debugpy 模块对象；未找到时返回 None。

    注意：
        仅在本地调试场景下回退扫描 ~/.vscode/extensions/ms-python.debugpy-*/bundled/libs，
        不影响已通过 requirements.txt 正常安装 debugpy 的环境。
    """
    os.environ.setdefault("PYDEVD_DISABLE_FILE_VALIDATION", "1")
    try:
        import debugpy  # type: ignore
        return debugpy
    except ImportError:
        pass

    user_profile = os.environ.get("USERPROFILE") or os.path.expanduser("~")
    pattern = os.path.join(
        user_profile,
        ".vscode",
        "extensions",
        "ms-python.debugpy-*",
        "bundled",
        "libs",
    )
    # 倒序排序以优先选用版本号最新的 VS Code debugpy 扩展内置库。
    candidates = sorted(glob.glob(pattern), reverse=True)
    for libs_dir in candidates:
        if os.path.isdir(os.path.join(libs_dir, "debugpy")):
            if libs_dir not in sys.path:
                sys.path.append(libs_dir)
            try:
                import debugpy  # type: ignore
                api.Print(f"已从 VS Code 扩展目录加载 debugpy：{libs_dir}")
                return debugpy
            except Exception as ex:
                api.Print(f"尝试加载 {libs_dir} 中的 debugpy 失败：{ex}")

    return None


def _is_valid_python_binary(path):
    """判断给定路径是否为可执行且非 Windows Store 空壳占位符的真实 python.exe。

    参数：
        path (str): 待校验的可执行文件路径。

    返回：
        bool: 路径存在、文件名以 python 开头且非 WindowsApps 占位符时返回 True。
    """
    if not path or not os.path.isfile(path):
        return False

    normalized = os.path.normcase(os.path.abspath(path))
    # 排除 Windows Store 的 0 字节应用执行别名，避免拉起 adapter 时报错或弹商店窗口。
    if "windowsapps" in normalized:
        return False

    base_name = os.path.basename(normalized)
    return base_name.startswith("python") and base_name.endswith(".exe")


def _resolve_python_executable(configured_path):
    """解析供 debugpy 启动调试适配器子进程使用的本机 python.exe 路径。

    参数：
        configured_path (str): cTrader 参数面板手动指定的 python.exe 路径，可为空字符串。

    返回：
        str | None: 找到的可用 python.exe 绝对路径；若未找到则返回 None。

    注意：
        cTrader 通过 Python.Runtime.dll 把 Python 嵌入 algohost.exe 中，
        sys.executable 往往指向 algohost.exe，直接传给 debugpy 会导致适配器启动失败。
    """
    candidates = []
    if configured_path:
        candidates.append(configured_path.strip().strip('"'))

    # 优先使用与当前 cTrader 嵌入式 Python 同一虚拟环境 / 同一版本的 python.exe，
    # 避免误用系统 PATH 中其他主版本（如 Python 3.15）导致与 PYTHONHOME 冲突、adapter 连接超时。
    local_app_data = os.environ.get("LOCALAPPDATA") or ""
    spotware_pythons = sorted(
        glob.glob(os.path.join(local_app_data, "Spotware", "python-*", "python.exe")),
        reverse=True,
    )
    candidates.extend([
        sys.executable,
        os.path.join(sys.exec_prefix, "Scripts", "python.exe"),
        os.path.join(sys.exec_prefix, "python.exe"),
        os.path.join(getattr(sys, "base_exec_prefix", sys.exec_prefix), "Scripts", "python.exe"),
        os.path.join(getattr(sys, "base_exec_prefix", sys.exec_prefix), "python.exe"),
        os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(os.__file__)), "..", "python.exe")),
    ])
    candidates.extend(spotware_pythons)

    for cmd in ("python", "python3"):
        which_path = shutil.which(cmd)
        if which_path:
            candidates.append(which_path)

    user_profile = os.environ.get("USERPROFILE") or os.path.expanduser("~")
    app_data = os.environ.get("APPDATA") or ""
    glob_patterns = [
        os.path.join(user_profile, ".local", "bin", "python*.exe"),
        os.path.join(local_app_data, "Programs", "Python", "Python*", "python.exe"),
        os.path.join(app_data, "uv", "python", "*", "python.exe"),
    ]
    for pattern in glob_patterns:
        candidates.extend(sorted(glob.glob(pattern), reverse=True))

    for candidate in candidates:
        if _is_valid_python_binary(candidate):
            return os.path.abspath(candidate)

    return None


class VsCodePythonDebugBot:
    """演示在 VS Code 中通过 debugpy 断点调试 cTrader Python cBot 的策略类。"""

    def on_start(self):
        """初始化调试会话与 RSI 指标；若开启等待参数，则持续阻塞直到 VS Code 附加成功。

        参数：
            无（通过 cTrader 全局 api 对象读取参数、品种与指标服务）。

        返回：
            无。
        """
        self.last_log_time = None
        self.tick_count = 0
        self.rsi = None
        self._debugpy = None

        self._setup_vscode_debugger()

        # 在调试器附加并中断后再初始化指标，方便在 on_start 内单步跟踪。
        self.rsi = api.Indicators.RelativeStrengthIndex(api.Source, api.RsiPeriods)
        api.Print(
            f"VsCodePythonDebugBot 已就绪。Symbol={api.SymbolName}, "
            f"TimeFrame={api.TimeFrame}, RsiPeriods={api.RsiPeriods}"
        )

    def on_tick(self):
        """在每个报价 tick 构建调试快照并按设定间隔打印日志，供 VS Code 断点查看实时变量。

        参数：
            无。

        返回：
            无。
        """
        self._setup_vscode_debugger()

        if self.rsi is None:
            return

        self.tick_count += 1
        if self.tick_count == 1:
            monitoring_active = (
                hasattr(sys, "monitoring")
                and sys.monitoring.get_tool(sys.monitoring.DEBUGGER_ID) is not None
            )
            api.Print(f"首次进入 on_tick，MonitoringActive={monitoring_active}")

        snapshot = self._build_debug_snapshot()

        if self._should_print_tick_log():
            api.Print(
                f"Tick#{self.tick_count} | Bid={snapshot['bid']:.5f}, "
                f"Ask={snapshot['ask']:.5f}, Spread={snapshot['spread_pips']:.2f} pips, "
                f"RSI={snapshot['rsi_last']:.2f}, Signal={snapshot['signal']}"
            )

    def on_bar_closed(self):
        """在 K 线收盘时读取最近已收盘 K 线的 RSI 数值并输出调试信号（不下单）。

        参数：
            无。

        返回：
            无。

        注意：
            使用 Last(1) 表示最近一根已收盘 K 线，避免使用仍在跳动的 Last(0)。
        """
        if self.rsi is None:
            return

        closed_rsi = float(self.rsi.Result.Last(1))
        signal = self._evaluate_rsi_signal(closed_rsi)
        # 断点建议：在此行打断点，可在每根 K 线收盘时检查 closed_rsi 与 signal。
        api.Print(
            f"已收盘 K 线快照 | Time={api.Bars.OpenTimes.Last(1)}, "
            f"ClosedRSI={closed_rsi:.2f}, Signal={signal}"
        )

    def on_stop(self):
        """机器人停止时打印结束摘要。

        参数：
            无。

        返回：
            无。
        """
        api.Print(f"VsCodePythonDebugBot 已停止。累计处理 Tick={self.tick_count}")

    def _setup_vscode_debugger(self):
        """启动 debugpy 本地监听端口；若开启等待参数，则一直等待 VS Code 附加并按需触发断点。

        参数：
            无。

        返回：
            无。

        注意：
            监听端口异常时只记录日志而不中断策略初始化，便于排查端口占用或解释器路径问题。
        """
        api.Print(
            f"Python 调试环境：__file__={__file__}, "
            f"sys.executable={sys.executable}, sys.exec_prefix={sys.exec_prefix}"
        )

        debugpy = _import_debugpy()
        if debugpy is None:
            api.Print("未找到 debugpy，跳过调试附加。请检查 requirements.txt 或 VS Code Python 扩展。")
            return

        self._debugpy = debugpy
        python_exe = _resolve_python_executable(api.PythonExecutablePath)
        if python_exe:
            # 关闭 subProcess 跟踪，避免嵌入式 algohost 环境中挂钩子进程引发调试卡死。
            debugpy.configure(python=python_exe, subProcess=False)
            api.Print(f"debugpy 已配置适配器解释器：{python_exe}")
        else:
            debugpy.configure(subProcess=False)
            api.Print("警告：未自动找到 python.exe，可在参数 'Python路径(可选)' 中手动填写。")

        port = int(api.DebugPort)
        if not debugpy.is_client_connected():
            listen_ready = False
            try:
                debugpy.listen((DEBUG_BIND_HOST, port))
                api.Print(f"debugpy 已开始监听 {DEBUG_BIND_HOST}:{port}。")
                listen_ready = True
            except RuntimeError as ex:
                message = str(ex)
                # 仅当 debugpy 报告已在监听时才继续等待；超时等异常不能进入 wait_for_client，否则会二次抛出异常。
                if "already" in message.lower():
                    api.Print(f"debugpy 监听提示：{message}")
                    listen_ready = True
                else:
                    api.Print(f"debugpy 启动监听失败：{message}")
                    return
            except Exception as ex:
                api.Print(f"debugpy 启动监听失败：{ex}")
                return

            if listen_ready and api.WaitForDebugger:
                api.Print(
                    f"未检测到 VS Code 调试器，正在持续等待附加（{DEBUG_BIND_HOST}:{port}）："
                    "请切到 VS Code 选择 'cTrader Python: 附加到 VsCodePythonDebugBot (5678)' 后按 F5。"
                )
                debugpy.wait_for_client()

        if debugpy.is_client_connected():
            api.Print(f"VS Code Python 调试器已附加到 {DEBUG_BIND_HOST}:{port}。")
            if api.BreakOnAttach:
                debugpy.breakpoint()

    def _build_debug_snapshot(self):
        """采集当前品种的买卖价、点差与 RSI 状态，便于在断点悬停查看。

        参数：
            无。

        返回：
            dict: 包含 bid、ask、spread_pips、rsi_last 和 signal 字段的调试字典。
        """
        bid = float(api.Symbol.Bid)
        ask = float(api.Symbol.Ask)
        pip_size = float(api.Symbol.PipSize)
        spread_pips = (ask - bid) / pip_size if pip_size > 0 else float("nan")
        rsi_last = float(self.rsi.Result.LastValue)
        signal = self._evaluate_rsi_signal(rsi_last)

        # 断点建议：在此行打断点，可直接检查 bid、ask、spread_pips、rsi_last 与 signal。
        return {
            "bid": bid,
            "ask": ask,
            "spread_pips": spread_pips,
            "rsi_last": rsi_last,
            "signal": signal,
        }

    def _evaluate_rsi_signal(self, rsi_value):
        """根据 RSI 数值返回只读方向标签，仅用于调试观察，不触发交易。

        参数：
            rsi_value (float): 当前或已收盘 K 线的 RSI 指标值（0-100）。

        返回：
            str: 'BUY_ZONE'（低于 30）、'SELL_ZONE'（高于 70）、'NEUTRAL' 或 'UNAVAILABLE'。
        """
        if not math.isfinite(rsi_value):
            return "UNAVAILABLE"
        if rsi_value < RSI_OVERSOLD_THRESHOLD:
            return "BUY_ZONE"
        if rsi_value > RSI_OVERBOUGHT_THRESHOLD:
            return "SELL_ZONE"
        return "NEUTRAL"

    def _should_print_tick_log(self):
        """按配置的最小秒数对 Tick 日志限流，避免高频报价把 cTrader 日志面板刷满。

        参数：
            无。

        返回：
            bool: 首次打印或距离上次打印已满 TickLogIntervalSeconds 秒时返回 True。
        """
        now = api.Server.Time
        if self.last_log_time is None:
            self.last_log_time = now
            return True

        elapsed_seconds = (now - self.last_log_time).TotalSeconds
        if elapsed_seconds >= float(api.TickLogIntervalSeconds):
            self.last_log_time = now
            return True

        return False
