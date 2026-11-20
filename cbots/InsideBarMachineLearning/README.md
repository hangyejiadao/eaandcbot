# Inside Bar Machine Learning

## 当前阶段

- 当前任务：`T3.3 黄金模型验证门禁改进`
- 当前范围：cTrader MCP GOLD H1 数据、规则基线、特征标签和离线模型
- 交易执行：未实现
- 机器学习：逻辑回归与受限树训练已实现，验证收益门禁未通过
- 实盘部署：禁止

## 项目结构

```text
InsideBarMachineLearning/
  InsideBarMachineLearning.slnx
  InsideBarMachineLearning.Core/
    Domain/
    Patterns/
  InsideBarMachineLearning.Tests/
```

## 构建与测试

```powershell
dotnet build .\InsideBarMachineLearning.slnx -c Release
dotnet test .\InsideBarMachineLearning.slnx -c Release
```

## 历史数据与规则基线

从 cTrader Desktop MCP 下载 GOLD H1：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\Download-CTraderMcpHistory.ps1 -SymbolName GOLD -Timeframe h1 -FromUtc '2018-01-01T00:00:00Z' -ToUtc '2026-01-01T00:00:00Z' -SpreadPips 90
```

运行规则基线：

```powershell
dotnet run --project .\InsideBarMachineLearning.Backtest -- .\Data\processed\GOLD_H1_2018_2025.csv .\Data\reports\gold_baseline_v1.json .\Data\reports\gold_baseline_v1.md
```

生成 feature-schema-v1 / label-v1 数据集：

```powershell
dotnet run --project .\InsideBarMachineLearning.Dataset -- .\Data\processed\GOLD_H1_2018_2025.csv .\Data\processed\gold_inside_bar_dataset_v1.csv .\Data\reports\gold_dataset_summary_v1.json
```

运行数据质量与泄漏审计：

```powershell
dotnet run --project .\InsideBarMachineLearning.Audit -- .\Data\processed\GOLD_H1_2018_2025.csv .\Data\processed\gold_inside_bar_dataset_v1.csv .\Data\reports\gold_audit_v1.json .\Data\reports\gold_audit_v1.md
```

训练逻辑回归基线模型（仅训练集和 2023 验证集）：

```powershell
dotnet run --project .\InsideBarMachineLearning.Training -- .\Data\processed\gold_inside_bar_dataset_v1.csv .\Data\models\gold-logistic-v1 logistic
dotnet run --project .\InsideBarMachineLearning.Training -- .\Data\processed\gold_inside_bar_dataset_v1.csv .\Data\models\gold-tree-v1 tree
```

历史数据和模型位于 Git 忽略的 `Data/` 目录。下载器通过本机 cTrader Desktop MCP 获取 UTC H1 OHLC，并保存品种元数据和 SHA256。

## 当前规则版本

- 研究范围：`scope-gold-v1`
- 孕线规则：`pattern-v1`
- 风控假设：`risk-gold-v1`

规则来源位于 `DevelopmentTasks/InsideBarML/`。
