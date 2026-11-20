# BreakoutOnnxBot Research（Python 离线训练链）

依据 `BreakoutOnnxBot/AI突破EA cBot机器学习策略设计文档.md` §6–§9 实现 v1 冻结契约：

- 22 特征（顺序冻结于 `breakout_ml/config.py` 的 `FEATURE_ORDER`）
- N 周期动态高低点突破事件（实体模式）+ 真假突破标注（前视 20 根，±ATR 阈值）
- 严格时序切分 70/15/15，禁止打乱
- LightGBM 训练（时间序验证集早停）→ `scaler.json` + `model.onnx`
- ONNX 契约：输入 `input` float32 `[1, 22]`，输出 `probabilities` float32 `[1, 2]`，第 2 列为有效突破概率
- 黄金样本一致性验证（sklearn 与 ONNX Runtime 输出差 < 1e-6）

## 安装

```powershell
python -m pip install -r .\Research\requirements.txt
```

## 数据源：本机 cTrader Desktop MCP（默认）

前置条件：本机运行 cTrader Desktop 并开启 MCP 服务
（HTTP，`http://127.0.0.1:9876/mcp/`，协议与仓库 PowerShell 下载器一致）。

MCP 冒烟测试（初始化会话 -> 查询品种 -> 拉一小段 K 线）：

```powershell
python .\Research\scripts\smoke_mcp.py
```

拉取黄金 H1 历史（默认 2018-01-01 至今的已收盘整点K线）并完成训练与 ONNX 导出：

```powershell
python .\Research\scripts\run_pipeline.py --symbol GOLD --timeframe h1 --from 2018-01-01
```

常用参数：

| 参数 | 默认 | 说明 |
| --- | --- | --- |
| `--source` | `ctrader` | `ctrader`=真实数据；`synthetic`=合成数据回退 |
| `--symbol` | `GOLD` | cTrader 平台品种名（如 GOLD / EURUSD） |
| `--timeframe` | `h1` | K 线周期 |
| `--from` / `--to` | 2018-01-01 / 当前整点 | 下载区间（UTC，终点不含） |
| `--spread-pips` | 90 | 点差假设列（cTrader 历史接口不返回点差） |
| `--population` | `all` | `all`=全部突破事件；`trend_filtered`=仅过 EMA50+ADX 规则的事件 |
| `--audit-samples` | 50 | 泄漏审计抽样事件数 |
| `--seed` | 42 | 随机种子 |

合成数据回退（仅用于验证管线本身，不能作为生产模型）：

```powershell
python .\Research\scripts\run_pipeline.py --source synthetic --bars 15000 --seed 42
```

产物写入 `Research/runs/<run_id>/`：`ohlc.csv`、`dataset.csv`、`model.txt`、
`metrics.json`、`scaler.json`、`model.onnx`、`report.md`（cTrader 模式另有
`mcp_metadata.json`）。原始下载文件在 `Research/datasets/`。

数据文件、模型产物位于 Git 忽略目录，不提交仓库。

## 目录结构

```text
Research/
  requirements.txt
  breakout_ml/
    config.py        # 冻结契约：特征顺序/阈值/标签规则/切分比例/ONNX 节点名
    ctrader_mcp.py   # cTrader Desktop MCP 下载器（HTTP JSON-RPC，分页拉取）
    data.py          # OHLC 加载与质量审计 + 合成行情生成器
    features.py      # 滚动特征计算（ADX/ATR/EMA/Donchian 等）
    labels.py        # 突破事件识别 + 真假突破标注
    dataset.py       # 数据集构建 + 时序切分 + 泄漏审计
    train.py         # LightGBM 训练/评估 + scaler.json
    export_onnx.py   # ONNX 导出 + ORT 一致性验证
    report.py        # Markdown 报告
  scripts/
    run_pipeline.py  # 端到端入口（cTrader 真实数据 / 合成数据回退）
    smoke_mcp.py     # MCP 连通性冒烟测试
  datasets/          # Git 忽略：原始下载 CSV
  runs/              # Git 忽略：运行产物
```

## 已知约定（与设计文档一致的细化）

- 标签判定「同根 K 线既达到盈利又达到回落」按保守处理：先判反向回落（label=0）。
- `consolidation_len` 的极值刷新时间在同值并列时取最早一次（确定性的近似）。
- 常量特征（如 `entity_break` 在模式冻结后恒为常数）在 scaler 中按 mean=0/std=1
  中性化，保留在 22 维契约内以保持输入张量形状稳定。
- 模型重训周期 1~2 个月属运营约定，本包不内置定时器。
