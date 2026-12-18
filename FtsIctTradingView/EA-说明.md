# FTS ICT TradingView 指标源码与配套 MQL5 EA 说明

本仓库目录 `FtsIctTradingView/` 收录自 <https://github.com/hangyejiadao/fts-ict-tradingview-indicators> 的全部原始 Pine Script v6 指标代码、说明文档与许可协议，并按策略分别构建了三套独立、可直接编译运行于 MT5 的面向对象 MQL5 EA（每套 EA 位于顶层独立目录，共享 `FtsIctTradingView/Common/` 基础模块）。

## 目录结构对应关系

| 原 Pine Script 指标 | 配套 MQL5 EA 文件夹 | 主文件 | 核心功能与策略规则 |
|---|---|---|---|
| [fts-ict-concepts.pine](fts-ict-concepts.pine) | `../FtsIctConceptsEa/` | [FtsIctConceptsEa.mq5](../FtsIctConceptsEa/FtsIctConceptsEa.mq5) | 纽约时区自动夏令时换算、Killzones（亚/欧/美/伦敦收盘/Silver Bullet）、PDH/PDL & PWH/PWL 流动性扫损跟踪、Midnight/08:30/09:30 开盘价、BOS/CHoCH 结构、FVG/IFVG 反转、Premium/Discount 与 Daily Bias 面板；支持 `FVG/IFVG 回踩拒绝`、`BOS/CHoCH 突破`、`IFVG 反转突破` 三种入场模式 |
| [fts-breaker-unicorn.pine](fts-breaker-unicorn.pine) | `../FtsBreakerUnicornEa/` | [FtsBreakerUnicornEa.mq5](../FtsBreakerUnicornEa/FtsBreakerUnicornEa.mq5) | 严格按已收盘 K 线确认对向流动性扫损 + 摆动破位构造 Breaker Block、50% 中线、同推进波未填补 FVG 重叠识别 Unicorn（含延迟 1 根 K 线破位缺口升级）；支持 `回踩拒绝入场` / `收盘确立即突破入场`、仅 Unicorn 过滤及区被实体反破自动平仓 |
| [fts-smt.pine](fts-smt.pine) | `../FtsSmtDivergenceEa/` | [FtsSmtDivergenceEa.mq5](../FtsSmtDivergenceEa/FtsSmtDivergenceEa.mq5) | 自动配对或手动指定关联品种（`NQ↔ES`、`MNQ↔MES`、`NAS100↔US500`、`XAU↔XAG`、`EUR↔GBP` 等），按精确时间戳同步对比结构腿极值与可选全部摆动点，识别主/对比市场单侧扫损背离（k=1 / k=2）与滞后市场追平失效关闭；支持 `即时确认` 与 `等待小级别结构确认(MSS)` |

## 共享基础设施（`FtsIctTradingView/Common/`）

- `FtsNyTime.mqh`：美东冬/夏令时（DST）自动计算与 Killzone 跨午夜会话判断。
- `FtsMarketUtil.mqh`：Wilder RMA ATR 与与 TradingView 对齐的无重绘分形摆动点检测。
- `FtsChartDrawer.mqh`：带前景/背景与唯一前缀隔离的图表对象与信息面板绘制器（优化器下自动关闭绘图）。
- `FtsTradeExecutor.mqh`：实盘交易时段（`SymbolInfoSessionTrade`）校验、点差/滑点/保证金/StopsLevel 合规、风险手数计算及保本/移动止损管理。

## 单元测试

- [FtsIctSmoke.mq5](../Tests/FtsIctSmoke.mq5)：覆盖美东夏令时边界、Killzone 跨午夜窗口、分形平顶唯一确认、Wilder ATR、交易时段开闭市校验及状态机预热初始化测试。
