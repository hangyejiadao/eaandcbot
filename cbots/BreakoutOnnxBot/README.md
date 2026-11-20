# Breakout Onnx Bot（AI 突破 EA）

## 当前阶段

- 当前状态：策略设计文档 + Python 训练链 + C# cBot 均已完成 v0.1
- 交易执行：cBot 已实现（本地 ONNX 推理 + 硬风控）；**未授权自动实盘部署**
- 机器学习：GOLD H1 真实数据训练完成；模型有效性待迭代（见下方「模型状态」）
- 实盘部署：禁止（全部门禁通过前不授权真实账户）

## 项目定位

通用 **N 周期动态高低点突破 + 机器学习真假突破过滤** 的 cTrader cBot 策略。
不依赖具体 K 线形态，与仓库内其他项目相互独立：

- `InsideBarMachineLearning`：孕线（Inside Bar）
- `PinbarOnnxBot`：Pinbar
- `CandlestickPatternML`：蜡烛形态
- 本项目：N 周期动态高低点突破

## 项目结构

```text
BreakoutOnnxBot/
  BreakoutOnnxBot.slnx               # 解决方案（cBot + Onnx + ParityCheck）
  AI突破EA cBot机器学习策略设计文档.md   # 工程设计文档（v0.1）
  BreakoutOnnxBot/                   # cBot 项目（cAlgo.API + Robot）
    BreakoutOnnxBot.cs               # Robot：参数/生命周期/四层过滤/下单/持仓/漂移监控
    BreakoutEngine.cs                # 突破引擎：Wilder ATR/ADX/EMA + 22 特征 + 事件判定（与训练端逐值一致）
    ScalerContract.cs                # scaler.json 解析与 22 特征冻结顺序
    RiskManager.cs                   # 点差/时段/手数合法化/风险百分比手数
  BreakoutOnnxBot.Onnx/              # OnnxRuntime 封装（单例会话、张量推理）
  ParityCheck/                       # 双端一致性验证（C# 引擎 vs 训练端 dataset.csv）
  Research/                          # Python 离线训练链（详见 Research/README.md）
  runtime/                           # Git 忽略：cBot 部署用模型产物（model.onnx + scaler.json）
```

## 构建

```powershell
dotnet build .\BreakoutOnnxBot.slnx -c Release
```

构建时仓库 `Directory.Build.targets` 自动运行 cBot 标准门禁（参数中文显示名、
中文分组、XML 注释）。本机已验证：**0 错误**（5 个 CS0618 过时警告见下）。

## 部署到 cTrader

1. 把 `runtime/model.onnx` 与 `runtime/scaler.json` 复制到 cBot 实例的
   `Files` 目录（cTrader 中右键 cBot 实例 -> 打开文件目录）。
2. 把 `BreakoutOnnxBot/BreakoutOnnxBot.cs` 等源码导入 cTrader Algo 编译，
   添加到 **H1** 图表（模型契约周期为 H1；其他周期会打印警告）。
3. 参数保持默认即为冻结契约口径（EMA50/ADX14/突破20根/实体模式/概率0.65）。

### AccessRights 提权说明（仓库 AGENTS.md 要求）

- cBot 使用 `AccessRights.FullAccess`：加载 `Microsoft.ML.OnnxRuntime` 原生组件
  与模型/标量文件需要超出 `None` 沙箱的文件访问（与仓库 `PinbarOnnxBot` 先例一致）。
- 允许访问目录边界：仅 cBot 自己的 Files 目录内的 `model.onnx`/`scaler.json`。
- 风险：`FullAccess` 扩大文件访问面；cBot 代码本身不访问网络、不写任意文件。
- 替代方案：如验证 `None` 可满足 OnnxRuntime 加载，可将 `[Robot(...)]` 的
  `AccessRights` 改回 `None`（**待验证**，需在 cTrader 实际环境测试）。

### cTrader.Automate API 版本注意

- 本地 CI 构建解析到 `cTrader.Automate 1.0.19`：该版本编译期 API 中 `Symbol`
  为 internal 类型，代码使用公开类型 `SymbolInfo`（`Symbols.GetSymbolInfo`），
  因此出现 5 个 CS0618「Use 'Symbol' instead」过时警告——属预期，不影响构建。
- 在 cTrader 客户端内编译时若 API 版本不同导致类型报错：`SymbolInfo` 与 `Symbol`
  成员集合相同，替换类型名即可；行为逻辑不受影响。

## 双端一致性验证（设计文档 §9 门禁）

```powershell
dotnet run --project .\ParityCheck -c Release -- `
  .\Research\runs\<run>\ohlc.csv .\Research\runs\<run>\dataset.csv
```

本机验证结果（GOLD H1 50,937 根，2018-01 → 2026-08）：

| 数据集 | 事件数 | 不一致特征数 | 最大误差 |
| --- | --- | --- | --- |
| 全事件（all） | 1,521 | 0 | 1.6e-12 |
| 仅趋势过滤（trend_filtered） | 591 | 0 | 1.6e-12 |

即 C# 引擎与 Python 训练端逐值一致（门禁要求 < 1e-6）。

## 模型状态（如实说明）

- ONNX 一致性门禁通过（ORT vs sklearn 误差 < 1e-8），scaler/特征契约一致。
- **当前模型无可用信号**：测试集 AUC ≈ 0.53（全事件）/ 0.59（趋势过滤），
  概率几乎不达 0.65 开仓阈值——特征区分力不足，属研究迭代问题而非管线缺陷。
- 使用本 cBot 前必须先完成模型迭代与全部门禁（WFA、AI 增量对照、模拟盘 30 天）。

## 硬边界（摘要）

- 单品种、单周期、唯一 `Label`、最多一笔策略仓位、每笔订单必带止损。
- 默认 `TimeZone = TimeZones.UTC`；`AccessRights` 见上文提权说明。
- 禁止马丁、网格、摊平、加仓、无止损；禁止自动实盘部署。
- 原始行情、数据集、模型产物默认 Git 忽略；ONNX 模型通过一致性门禁后才可作为版本化资源提交。
