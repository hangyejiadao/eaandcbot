# CandlestickPatternML

GOLD/XAUUSD H1 吞没形态 Python 机器学习研究项目。

当前已完成规则基线、Logistic、受限 Random Forest、LSTM、校准和阈值研究。G4 结论为 No-Go，最终测试区未访问，项目不包含下单、ONNX/cBot 集成、真实账户部署或运行时在线训练。

## 开发环境

```powershell
uv sync --python 3.12 --extra dev
uv run pytest
```

本机已连接 cTrader MCP 时，可将训练/验证原始行情物化到被 Git 忽略的数据目录：

```powershell
.\tools\Download-CTraderReferenceHistory.ps1
```

运行成本完整规则基线：

```powershell
uv run python tools\run_baseline_backtest.py `
  .research-data\xauusd_hour_2018_2023.csv `
  .research-data\baseline-base-v2.json `
  --scenario base
```

训练 Logistic Regression 基线：

```powershell
uv run python tools\train_logistic.py `
  .research-data\dataset-v1-run1.jsonl `
  .research-data\models\logistic-v1
```

训练固定复杂度的受限 Random Forest 对照：

```powershell
uv run python tools\train_restricted_tree.py `
  .research-data\dataset-v1-run1.jsonl `
  .research-data\models\restricted-tree-v1
```

分析简单模型的温度校准和交易阈值：

```powershell
uv run python tools\analyze_calibration_thresholds.py `
  .research-data\dataset-v1-run1.jsonl `
  .research-data\calibration-threshold-v1.json
```

训练离线 LSTM 研究模型：

```powershell
uv run python tools\train_lstm.py `
  .research-data\dataset-v1-run1.jsonl `
  .research-data\models\lstm-v1
```

规则、数据、模型和验收状态以 `DevelopmentTasks/candlestick-pattern-python-ml-system.md` 及其子任务文档为准。
