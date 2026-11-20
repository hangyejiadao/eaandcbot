# intraday_factor_lab — 日内短线因子挖掘实验室

## 1. 概述与定位

`intraday_factor_lab` 是针对黄金（XAUUSD）**日内短线**量化交易的因子挖掘与实证分析模块。

与 `gold_factor_lab`（中长线 D1/H4）和 `factor-mining`（中长线因子评估管线）互补，
本模块专注于 **M1/M5/M15/M30/H1** 周期的短线因子发现与验证。

### 因子族（8 大族，共 60+ 因子）

| 族 | 类别 | 代表因子 | 适用周期 |
|---|---|---|---|
| 1 | 短周期动量 | `roc5`, `roc10`, `accel_3`, `macd_fast`, `path_eff_10` | 全部 |
| 2 | 均值回归 | `bb_pos10`, `rsi5`, `z_ma10`, `dist_vwap`, `keltner_pos10` | 全部 |
| 3 | 波动率微观 | `atr_pct`, `bar_range_z`, `vol_cluster`, `atr_ratio_z` | 全部 |
| 4 | 量能/订单流 | `vol_ratio5`, `vp_score_5`, `vol_z`, `vol_climax` | M5+ |
| 5 | K 线形态 | `body_dir`, `shadow_ratio`, `is_doji`, `engulfing` | M5+ |
| 6 | 时段效应 | `is_london`, `is_overlap`, `is_monday`, `session_minute` | 全部 |
| 7 | 支撑阻力 | `range_pos20`, `round_50`, `dist_pd_high` | M15+ |
| 8 | 微观结构 | `spread_z`, `tick_imbalance`, `cvd_slope` | M1/M5 |

---

## 2. 目录结构

```text
intraday_factor_lab/
├── README.md                          # 本文档
├── data/                              # 行情数据缓存（CSV）
│   ├── XAUUSD_M1.csv                 # 黄金 1 分钟线
│   ├── XAUUSD_M5.csv                 # 黄金 5 分钟线
│   ├── XAUUSD_M15.csv                # 黄金 15 分钟线
│   ├── XAUUSD_M30.csv                # 黄金 30 分钟线
│   └── XAUUSD_H1.csv                 # 黄金 1 小时线
├── src/
│   ├── pull_intraday.py              # 日内数据拉取
│   ├── factors.py                    # 日内因子计算库
│   └── evaluate.py                   # IC/回测/分层/报告评估
├── output/                            # 评估结果 JSON
│   └── M5_results.json
└── reports/                           # 评估报告 Markdown
    └── M5_report.md
```

---

## 3. 使用方法

### 3.1 拉取数据

```powershell
# 设置 MCP 令牌
$env:MT5_MCP_TOKEN = "your-token-here"

# 拉取所有日内周期
cd D:\mt5\MQL5\Experts\eaandcbot\intraday_factor_lab
python src/pull_intraday.py
```

### 3.2 运行评估

```powershell
# 评估 M5 周期（推荐入门）
python src/evaluate.py --period M5

# 评估其他周期
python src/evaluate.py --period M15
python src/evaluate.py --period H1
python src/evaluate.py --period M1  # 数据量大，需要较多内存
```

### 3.3 使用因子库

```python
import pandas as pd
from src.factors import build_intraday_factors, add_forward_returns

# 加载数据
df = pd.read_csv("data/XAUUSD_M5.csv", parse_dates=["time"])

# 构建因子面板
factors = build_intraday_factors(df, period="M5")

# 添加前向收益
fwd = add_forward_returns(df, horizons=(3, 6, 12, 24, 48))

# 合并分析
panel = factors.merge(fwd, on="time")
```

---

## 4. 评估标准

与中长线因子一致，日内因子也要过同样的四道门槛：

1. **样本内外 IC 同向**：OOS IC 符号与 IS 一致，不能翻转。
2. **扣成本后为正**：扣除点差 + 滑点（M5 约 $0.23/笔）后仍有正收益。
3. **不输基准**：至少不低于买入持有。
4. **交易次数足够**：OOS 至少 50+ 笔交易，避免小样本过拟合。

### 日内特殊考量

- **IC 阈值更低**：日内 IC > 0.01 即有信息（日线 IC 通常 > 0.03）。
- **成本更关键**：M1/M5 交易频繁，必须严格控制交易频率。
- **时段很重要**：亚盘/欧盘/美盘需分组验证。
- **滑点不能忽略**：实际滑点通常 ≥ 3 个点（$0.03）。

---

## 5. 与现有框架的关系

```
                    ┌──────────────────────┐
                    │   factor-mining       │  ← 中长线评估管线（最严格）
                    │   (H4/D1, round2)     │
                    └──────────┬───────────┘
                               │ 方法论复用
                    ┌──────────▼───────────┐
                    │  gold_factor_lab      │  ← 中长线因子库（已落地 EA）
                    │  (D1/H4, factors.py)  │
                    └──────────────────────┘

                    ┌──────────────────────┐
                    │ intraday_factor_lab   │  ← 日内短线因子（本模块）
                    │  (M1/M5/M15/M30/H1)   │
                    └──────────────────────┘
```

---

## 6. 最终落地路径

日内因子挖掘通过验证后，有两个落地路径：

1. **纯日内 EA**：基于 M5/M15 信号的独立短线 EA。
2. **多周期叠加**：在 `GoldTrendVF` 中增加日内信号层——
   - 中长线底仓：`IR_Mom + VolGate`（D1 方向 + ATR% 门控）
   - 日内增强：M5 突破/动量信号做加减仓
   - 过滤共振：中长线方向与日内信号同向时加仓，反向时忽略
