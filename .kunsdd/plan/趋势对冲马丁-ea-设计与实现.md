# 趋势对冲马丁 EA — 设计与实施计划

## 目标

在仓库 `D:\mt5\MQL5\Experts\eaandcbot` 下新建 `TrendHedgeMartin/` 项目，按根目录 AGENTS.md 规范设计并实现「趋势过滤 + 马丁加仓 + 对冲保护」的 MT5 EA（默认 XAUUSD，H1 定趋势 + M15 进场，均可参数化）。

## 策略设计（详见 TrendHedgeMartin/设计说明.md）

- 趋势过滤：EMA 50/200（H1）+ 可选 MACD(12,26,9) 共振；信号基于已收盘 K 线（shift=1），数据缺失返回中性。
- 进场：顺势突破（20 根窗口）/可选回踩，新 bar 防重复开仓。
- 马丁：间距/倍数可配列表 `"300 450 600 800"`，手数 ×1.5 递增，单笔 0.50/总量 2.00 上限截断，同向最多 6 单，按 min/max/step 归一化。
- 对冲（三个独立开关，默认关闭）：① 同向首尾配对平仓（≥8 单触发）② 趋势反转锁仓+分批解锁 ③ 权益回撤锁仓（10%）。
- 止盈：按单数分档均价止盈 `"300 200 120"`（点）。
- 风控：净值回撤 15% 熔断全平、当日亏损 500 熔断、每日开仓上限、点差/滑点/STOPS\_LEVEL 校验、magic 分号（主组 / 对冲组 +1）。

## 实施步骤

1. 新建 `TrendHedgeMartin/` 目录与 `设计说明.md` ——（本次已完成）
2. 编写 Include 模块（顺序：PositionHelper → RiskManager → TrendSignal → MartingaleManager → HedgeManager），全部中文 Doxygen 注释、UTF-8(BOM)
3. 编写 `TrendHedgeMartin.mq5` 主 EA：sinput group 参数、OnInit/OnDeinit 句柄生命周期、OnTick 主流程
4. MetaEditor 编译：0 errors、0 新增 warnings
5. Strategy Tester 烟测（历史不足/无报价/无效句柄/相等边界/金叉死叉/新 bar/部分成交/断线/资源释放）+ XAUUSD H1/M15 近 1 年回测
6. 交付核对（AGENTS.md 清单：注释、数量校验、K 线索引、句柄成对释放、不提交 ex4/ex5）

## 风险与决策

- 马丁类策略高回撤风险：默认参数保守（0.01 首单、6 单上限、15% 熔断），实盘前必须回测+模拟盘验证；提高风险参数的修改需单独说明并加测试。
- 三种对冲模式默认关闭，先验证纯趋势马丁基线，再逐个开启对比。
- v1 不含 webhook 通知（仓库 WebHelper 依赖缺失，避免编译断路）；不硬编码任何凭证。

