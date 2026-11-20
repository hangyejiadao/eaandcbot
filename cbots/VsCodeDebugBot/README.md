# VsCodeDebugBot

用 Visual Studio Code 调试 cTrader cBot 的最小演示。它不是盈利策略，默认只打印信号，不会下单。

## 目标

在 VS Code 里给一个正在 cTrader 本地运行的 cBot 打断点，查看报价、已收盘均线和交易门禁变量。

## 适用范围

- Windows 上的 cTrader 桌面版，本地实例。
- VS Code，并安装 C# 扩展 `ms-dotnettools.csharp` 或 C# Dev Kit。
- .NET SDK，能编译 `net6.0`。
- 调试时打开本目录，或打开仓库根目录后使用根目录 `.vscode/launch.json`。

## 边界

- 默认 `AccessRights.None`。推荐的 VS Code 路径是附加到 `algohost.exe`，不需要提权。
- 默认运行模式是 `Simulation`。只有把参数改成 `Live` 才会发市价单。
- 不实现马丁、网格、加仓或无止损单。
- 只管理标签 `EAHubs.VsCodeDebugBot.v0.1` 且品种与当前图表相同的仓位。
- 信号只用已收盘 K 线。`OnTick` 只生成调试快照，不下单。

## 调试步骤

1. 安装 VS Code 的 C# 扩展。
2. 用 VS Code 打开本目录，执行构建任务 **构建 VsCodeDebugBot Debug**，或按 `Ctrl+Shift+B`。
3. 构建成功后，cTrader.Automate 会把带符号的 `.algo` 复制到：
   `文档\cAlgo\Sources\Robots\VsCodeDebugBot.algo`
   同时保留在 `VsCodeDebugBot\bin\Debug\net6.0\`。
4. 打开或重启 cTrader。在 Algo 列表找到 `VsCodeDebugBot`，添加**本地**实例。参数保持默认 `Simulation`。
5. 启动该实例。日志应出现 `DebuggerAttached=False`。
6. 回到 VS Code，运行 **附加到 cTrader AlgoHost**。
7. 若有多个 `algohost.exe`，悬停查看命令行，选择包含 `VsCodeDebugBot` 的那个。也可以改用 **手动选择进程并附加**。
8. 在 `InspectTickSnapshot` 内的注释行下断点。下一个报价到来时应停下，可查看 `bid`、`ask`、`spreadPips`。
9. 在 `OnBarClosed` 下断点，等待当前图表周期收盘。查看 `previousFast`、`currentFast` 和 `signal`。
10. 改代码后必须重新 Debug 构建，并在 cTrader 中停止再启动实例。正在运行的进程不会自动加载新程序集。

不要用 cTrader 界面上的 Build。那个按钮默认生成 Release，断点不会绑定。

## 官方 Launch 路径

cTrader 官方文档还提供 `Debugger.Launch()`。那条路径通常要临时把特性改成：

```csharp
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
```

然后打开参数 **启动时请求调试器**。它会弹出系统调试器选择窗，常见目标是 Visual Studio，不一定是 VS Code。

本演示默认不走这条路径，原因是：

- VS Code 的可靠方式是附加进程，不需要 `FullAccess`。
- `FullAccess` 允许文件和网络访问。本 cBot 不使用这些能力。
- 调试结束后应改回 `AccessRights.None`。

替代方案就是上面的附加 `algohost.exe`。

## 参数

| 显示名 | 字段 | 默认值 | 单位 / 说明 |
| --- | --- | --- | --- |
| 运行模式 | `ExecutionMode` | `Simulation` | `Live` 才下单 |
| 快均线周期 | `FastPeriod` | 10 | 当前图表 K 线根数 |
| 慢均线周期 | `SlowPeriod` | 30 | 必须大于快周期 |
| 最大点差(pip) | `MaximumSpreadPips` | 3.0 | pip |
| 最大持仓数 | `MaximumPositions` | 1 | 固定为 1 |
| 每单风险百分比 | `RiskPercent` | 0.25 | 占账户权益的百分比 |
| 止损距离(pip) | `StopLossPips` | 20 | pip，必须大于 0 |
| 止盈距离(pip) | `TakeProfitPips` | 40 | pip |
| 每日亏损上限百分比 | `DailyLossLimitPercent` | 1.0 | 占日初权益的百分比 |
| 最低保证金水平百分比 | `MinimumMarginLevelPercent` | 200 | 开仓后预计保证金水平 |
| 允许开仓起始小时(UTC) | `SessionStartHourUtc` | 0 | 含该小时 |
| 允许开仓结束小时(UTC) | `SessionEndHourUtc` | 24 | 不含该小时；0 到 24 为全天 |
| 打印调试日志 | `PrintDebugLog` | 开 | Tick 日志最多每 5 秒一条 |
| 启动时请求调试器 | `RequestDebuggerOnStart` | 关 | 仅 Debug 构建调用 `Debugger.Launch` |

## 信号

当前图表周期的简单均线交叉：

- 金叉：前一根已收盘快线 `<=` 慢线，且最近已收盘快线 `>` 慢线。
- 死叉：前一根已收盘快线 `>=` 慢线，且最近已收盘快线 `<` 慢线。
- 相等、持续同向、数据不足或数值无效：中性，不下单。

索引按 cTrader `OnBarClosed` 当前示例使用 `Last(1)` 为刚收盘 K 线，`Last(2)` 为前一根。日志同时打印 `Last(0)` 的开盘时间，方便在断点核对。

## 验证

本地已验证的部分：

```powershell
dotnet test .\VsCodeDebugBot.slnx -c Debug
```

该测试只覆盖交叉边界，不连接 cTrader。cBot 目标框架是 net6.0；测试项目使用 net11.0，因为当前机器没有 .NET 6 运行时。

尚未在本环境验证的部分：

- 未能把调试器附加到真实的 `algohost.exe`。
- 未能在 cTrader 中启动实例或跑 Strategy Tester。

人工验收：

1. Debug 构建 0 error。
2. cTrader 日志出现启动行，且 `Mode=Simulation`。
3. VS Code 能在 `InspectTickSnapshot` 停下。
4. 默认参数下没有新订单。
5. 若要验证 `Live`，只能使用可承受损失的模拟账户，并确认每笔订单都有止损。

## 已知限制

- 云实例不能按本说明附加本地 VS Code。
- 多个 cBot 同时运行时会有多个 `algohost.exe`，必须选对进程。
- 均线交叉演示没有样本外验证，不能当作可上线策略。
- 回测调试同样依赖 Debug 构建和本地测试进程；cTrader 界面的 Release 构建不能断点。

## 风险声明

自动交易不能保证盈利。默认模拟模式只用于学习调试。`Live` 会发送真实交易请求，杠杆、滑点和点差都可能造成亏损。不要在未完成模拟观察前使用真实资金。
