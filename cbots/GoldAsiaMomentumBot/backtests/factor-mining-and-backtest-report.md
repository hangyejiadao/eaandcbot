# GoldAsiaMomentumBot 历史回测与实证审计报告

> 完整因子挖掘历程与多因子淘汰记录见 [gold_scalp_cycle3_20261215.md](../../../intraday_factor_lab/reports/gold_scalp_cycle3_20261215.md) 与 [cycle3_m30_asiamom_audit.json](../../../intraday_factor_lab/output/scalp_mining/cycle3_m30_asiamom_audit.json)。

## 1. Python 研究引擎 vs C# Core xUnit 1:1 跨语言一致性

使用默认参数（`AsiaStart=0, AsiaEnd=6, EntryHour=7, MinAsiaRet=25bps, MinH1Atr=28bps, SL=2.0*ATR, TP=2.5*ATR, EOD=16, MaxHold=24`）对真实点差 + 双边 `0.70bps` 佣金 + `0.25bps` 滑点进行复核：

| 数据集 (M30 由 M15 整点严格重采样) | Python Round 18 全样本 | C# `AsiaMomHistoricalBacktestRunner` xUnit 实测 | 一致性校验 |
| :--- | :--- | :--- | :--- |
| **MT5 2026 (2026-01 ~ 2026-12)** | `N=185, PF=1.430, Total=+33.00R, MaxDD=5.26R` | `N=185, WR=55.7%, PF=1.430, ExpR=+0.1784, TotalR=+33.00, MaxDD=5.26R, L=+0.055/S=+0.303` | **`0.00R` 误差** |
| **DecodeGlobal 4 年 (2022-09 ~ 2026-11)** | `N=338, PF=1.497, Total=+67.92R, MaxDD=5.49R` | `N=338, WR=56.2%, PF=1.497, ExpR=+0.2009, TotalR=+67.92, MaxDD=5.49R, L=+0.156/S=+0.246` | **`0.00R` 误差** |

## 2. 样本外（OOS）、成本压力、M1 逐分钟与跨经纪商审查
- **MT5 2026 IS (< 2026-08-01) / OOS (>= 2026-08-01)**:
  - `1.0x` 基准: `IS(N=112, PF=1.278, E=+0.1223R, Sh=+1.68)` | `OOS(N=73, PF=1.701, E=+0.2644R, WR=60.3%, Sh=+3.60)`
  - `2.0x` 极端成本: `IS(PF=1.220, E=+0.0993R)` | `OOS(PF=1.592, E=+0.2311R, Sh=+3.14)`，全样本 `+27.99R`
  - Top-5 大单剔除后: `IS=+0.0702R` | `OOS=+0.1935R`
  - 6/6 双月 Walk-Forward 全部为正（`+1.7R`, `+1.8R`, `+9.4R`, `+8.4R`, `+7.9R`, `+3.9R`）
  - 2026-09~12 M1 逐分钟路径重演 (`N=50`): M30 `+0.2075R` vs M1 精确 `+0.2070R`，平仓原因同意率 `50/50 (100%)`
- **DecodeGlobal 4 年 IS (< 2025-07-01) / OOS (>= 2025-07-01)**:
  - `1.0x` 基准: `IS(N=109, PF=1.575, E=+0.2291R)` | `OOS(N=229, PF=1.461, E=+0.1876R, Sh=+2.44)`
  - `2.0x` 极端成本: 全样本 `Total=+59.71R, PF=1.426, MaxDD=5.74R`
- **cTrader M30 同片段对齐对比**: `cTrader M30 (N=24, PF=1.719, E=+0.2451R, Total=+5.88R, L=+0.3614/S=+0.1467)` vs `MT5 M30 (N=24, PF=1.383, E=+0.1582R, Total=+3.80R)`。

## 3. 多引擎正交性
- 相对 Cycle 2 (`GoldTrendRsiScalperBot`, M5): 日收益相关性 `+0.0698`。
- 相对 Cycle 1 (`GoldAsianBreakoutBot`, M15): 日收益相关性 `+0.2689`（4 年 DG）~ `+0.3803`（2026 MT5）；组合入 `C1+C2+C3` 后，2026 OOS 日频 Sharpe 由 `+3.20` 跃升至 **`+4.24`**。

## 4. cTrader 原生回测说明
- 当前 `.algo` 已通过 `dotnet build -c Release` 生成且 `GoldAsiaMomentumBot.Tests` `11/11` 全部通过；若需在本地或券商服务器历史 tick 上执行官方 CLI 引擎回测，请在终端携带有效 cTID 凭据调用 `ctrader-cli backtest` 并加载 [GoldAsiaMomentumBot-XAUUSD-M30.cbotset](../presets/GoldAsiaMomentumBot-XAUUSD-M30.cbotset)。
