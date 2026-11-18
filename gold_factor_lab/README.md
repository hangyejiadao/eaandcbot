# gold_factor_lab — 黄金中长线多因子研究与实证实验室

## 1. 概述与定位

`gold_factor_lab` 是针对黄金（XAUUSD）中长线量化交易的因子挖掘与实证分析模块。本模块通过系统化计算技术指标、动量因子、路径效率、量价结构及跨资产关联（如美元指数 DXY），利用 Spearman 秩相关（IC）、十分位数收益分层（Decile Analysis）及历史回测，寻找具有真实预测力的稳健因子组合。

本实验室的研究结论为后续 `factor-mining` 第二轮研究与落地 EA `GoldTrendVF`（v2.00 分层架构）提供了关键的策略理论与参数支撑。

---

## 2. 目录结构

```text
gold_factor_lab/
├── README.md                      # 本文档
├── data/                          # 行情数据缓存（CSV）
│   ├── DXYm_D1.csv               # 美元指数日线
│   ├── DXYm_H4.csv               # 美元指数 4 小时线
│   ├── XAUUSDm_D1.csv            # 黄金日线
│   ├── XAUUSDm_H1.csv            # 黄金 1 小时线
│   └── XAUUSDm_H4.csv            # 黄金 4 小时线
├── reports/                       # 研究报告与因子指标输出
│   ├── composite.csv             # 复合因子时间序列 Panel
│   ├── decile.csv                # 因子十分位分层收益
│   ├── factor_ic.csv             # 各周期因子前向 IC 统计
│   ├── factor_panel.csv          # 全因子矩阵
│   ├── factor_report.md          # 因子 IC 与分层总报告
│   ├── final_scan.csv            # 最终候选策略扫描结果
│   ├── final_scan.md             # 最终策略表现扫描报告
│   ├── refine_scan.csv           # 细化参数扫描结果
│   ├── refine_scan.md            # 细化参数扫描报告
│   ├── research2_report.md       # 复合因子及多空拆腿归因报告
│   ├── trend_scan.csv            # 趋势因子粗筛结果
│   ├── trend_scan.md             # 趋势因子粗筛报告
│   └── yearly_ic.csv             # 分年度 IC 稳定性统计
├── factors.py                     # 因子计算库（纯 Python/Pandas）
├── fetch_data.py                  # MT5 Python 行情数据抓取主调度（子进程防卡死）
├── fetch_one.py                   # 单个品种周期数据抓取工作进程
├── research.py                    # 因子 IC、ICIR、分年度稳定性与分层分析
├── research2.py                   # 复合因子构建与多空拆腿回测
├── trend_scan.py                  # 趋势因子宽幅扫描
├── refine_scan.py                 # 趋势参数网格精细化扫描
└── final_scan.py                  # 结合 ATR% 波动率门控与止损的最终扫描
```

---

## 3. 核心研究结论

1. **单因子 IC 表现**：
   - 长期通道与动量（如 `donchian55`、`pct_from_high60`、`roc120`）具有正向长周期 IC（IC20 ~ IC60 在 0.05~0.09 之间）。
   - 美元指数相关因子（`dxy_roc20`、`dxy_dist_ma50`）呈现显著的负相关（IC20 约 -0.08 到 -0.09），验证了强美元对黄金中长线压制的宏观逻辑。
2. **多空拆腿与空头陷阱**：
   - 强制对称多空（Long & Short）策略年化仅 1.9%（Sharpe 0.18），回撤高达 -29.3%。
   - 仅做多（Long-Only）策略大幅优于多空对称，年化 6.1%（Sharpe 0.49），验证黄金具有单边长期上行偏误，做空阻力大。
3. **波动率门控（Volatility Gate）效果**：
   - 引入 `ATR(14) / Close < 2.0%`（或 1.8%~2.2%）过滤后，成功规避了黄金大顶崩盘与极端波动杀跌行情。
   - 策略年化收益提升至 **9.5%~10.3%**，夏普比率跃升至 **0.81~0.87**，最大回撤显著收窄至 **-15.4%~-16.7%**。

---

## 4. 落地与工程化关系

- 本实验室探索得到的 **“趋势动量跟踪 + ATR% 波动率门控 + 仅做多”** 范式，直接转化为 EA `GoldTrendVF` 的核心交易逻辑（`InpSignalMode`、`InpIRPeriod`、`InpVolFilterMax`）。
- 进一步配合 `factor-mining/src/evaluate_round2.py` 中的风险调整动量（$\text{IR\_Mom}$），在 MT5 策略测试器 2018–2026 实盘回测中取得了年化夏普 1.60、最大回撤仅 6.35% 的实盘级优异表现。
