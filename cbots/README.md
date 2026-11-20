# eahubs

## 开发任务

- [孕线机器学习交易系统](DevelopmentTasks/inside-bar-machine-learning-trading-system.md)
- [Pinbar ONNX cBot 交易系统](DevelopmentTasks/pinbar-onnx-cbot-trading-system.md)
  - G4-R3 已正式判定 No-Go：ECE 与看跌交易覆盖失败；2025、交易 ONNX、cBot 集成和模拟盘链均保持锁定。
  - 用户另行授权 BT1 规则基线历史回测链：GOLD H1、2016-2024、10,000 USD、1:1000、0.5% 风险、5 pip 最大点差，无 ONNX。
  - BT1 独立规则基线 cBot、cTrader 产物和回测入口已完成工程验收。
  - BT1 已强制验证 1:1000 杠杆并完成真实 cTrader 历史回测。
  - Skilling 不提供完整区间 ticks，BT1 已修订为 cTrader M1、固定 5 pip 点差和 35 USD/百万佣金。
  - BT1 真实 cTrader 报告已完成：1,575 笔、净利润 -7,341.68 USD、PF 0.77、最大回撤 75.49%，结论 No-Go。
  - LIVE1 独立实盘工程项目已通过 89/89 测试、Release 构建、元数据和默认禁单零交易烟雾门禁；策略仍为 No-Go，未启动真实账户。
  - R4 独立 ONNX 生产候选研究合同已冻结：2016-2024 仅作开发，2025 在模型、阈值和正式 ONNX 冻结前保持封存。
  - R4 方向逻辑模型在开发区预检 No-Go：看涨覆盖候选仍为负期望，未读取 2025，未生成交易 ONNX。
  - R5 已冻结新的直接净 R 假设：26 项固定特征与方向独立受限树桩回归；2025 继续封存。
  - R5 特征 v3 已实现并通过 93/93 测试，下一步仅使用 2016-2024 冻结树桩模型和正式 ONNX。
  - R5 树桩回归开发预检 No-Go：最佳候选虽为正期望，但去除最高 5 笔后转负；2025 仍未访问。
  - R6 已冻结单线程受限 LightGBM `net_r` 回归及正式 ONNX 契约，2025 继续封存。
  - R6 LightGBM 开发预检 No-Go：看涨侧仍依赖少数头部交易，未生成 ONNX，2025 未访问。
  - R7 冻结为看跌单方向 ONNX 候选；Bullish 信号后续只允许记录，不得下单。
  - R7 看跌开发预检同样因收益集中度 No-Go；当前无可合法导出和接入 cBot 的生产 ONNX 候选，2025 未访问。
- [Sto Victory cTrader cBot](DevelopmentTasks/sto-victory-ctrader-cbot.md)
- [K 线形态 Python 机器学习系统](DevelopmentTasks/candlestick-pattern-python-ml-system.md)

## 研究项目

- [K 线形态 Python 项目](CandlestickPatternML/README.md)
