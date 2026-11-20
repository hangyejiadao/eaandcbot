# 数据源与品种变更：cTrader MCP 黄金数据

## 状态

- 变更日期：2026-07-18
- 新研究品种：黄金，当前经纪商实际符号 `GOLD`
- 新数据源：cTrader MCP
- 周期：H1
- 当前状态：已完成数据获取、审计和训练

## 决定

孕线机器学习系统后续只使用 cTrader MCP 获取的黄金历史数据进行规则基线、样本生成、训练、验证和最终测试。原 EURUSD HistData 数据及其派生结果全部停止作为门禁证据。

如果经纪商实际符号不是 `XAUUSD`，必须先通过 MCP 的品种列表定位对应黄金兑美元符号，并在报告中保存实际符号、经纪商数据源、digits 和 pip size。

## MCP 数据契约

cTrader MCP 至少需要返回：

- 黄金兑美元实际符号名称。
- 2018-01-01 至 2025-12-31 的 H1 历史数据，时间统一为 UTC。
- 每根 K 线的 Open、High、Low、Close 和 Tick Volume 或 Volume。
- 品种 digits、pip size、最小交易量及交易量步长。
- 可用时返回历史 Bid/Ask 或点差；否则必须从 cTrader 回测环境补充成本验证。
- 稳定的分页、升序排序和去重规则。

获取完成后必须保存 MCP 工具名称、请求参数、分页次数、实际时间范围、K 线数量和标准化数据 SHA256。

## 门禁回退

以下原 EURUSD/HistData 结果失效并必须在 cTrader MCP 黄金数据上重跑：

- T0.1 研究市场范围与 T0.3 成本假设。
- T1.3 规则基线回测与 G1。
- T2.3 数据集、T2.4 审计与 G2。
- T3.1、T3.2 以及全部后续任务。

孕线识别器、状态机结构、特征和标签代码可保留，但价格精度、pip 换算、点差边界和参数默认值不得沿用 EURUSD 假设。

## 接入结果

- cTrader Desktop 已内置并启用 MCP，地址为 `http://127.0.0.1:9876/mcp/`。
- Codex 配置已注册 `[mcp_servers.ctrader]`。
- MCP 服务端标识为 `ctrader-desktop 2.0.0`。
- 当前经纪商使用 `GOLD` 表示 Gold vs US Dollar。
- 已获取 47,269 根有效 H1 Bars，并剔除 5 根零波幅假日占位 Bar。
- 数据和训练结果见 `DevelopmentTasks/InsideBarML/GOLD-mcp-training-report.md`。

## 风险声明

黄金的波动、点差、交易时段、报价精度和跳空特征与 EURUSD 明显不同。必须重新冻结成本、风控和特征边界，不能只替换 CSV 文件名后沿用原模型。
