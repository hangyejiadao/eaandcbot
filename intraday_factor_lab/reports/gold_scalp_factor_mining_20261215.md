# 黄金（XAUUSD）短线/剥头皮因子挖掘与 cBot 落地报告（2026-12-15）

本报告记录 `intraday_factor_lab` 第 1–10 轮黄金短线/剥头皮因子扫描的完整实验过程、被证伪方向以及最终通过全部稳健性门槛的因子工程落地路径。

- 研究脚本：`src/mine_scalp_round1.py` ~ `src/mine_scalp_round10.py`
- 数据目录：`data/xauusd_mt5_2026/`（UTC+0 严格对齐 MT5 M1/M5/M15/H1 与 DecodeGlobal 4 年 M15、cTrader M15）
- 最终落地 cBot：[GoldAsianBreakoutBot](../../cbots/GoldAsianBreakoutBot/README.md)（默认周期 `Minute15 (M15)`）
- 详细统计表格与 C# 1:1 复核数据见：[factor-mining-and-backtest-report.md](../../cbots/GoldAsianBreakoutBot/backtests/factor-mining-and-backtest-report.md)
