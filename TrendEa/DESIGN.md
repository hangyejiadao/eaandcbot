# 趋势 EA 设计稿 v2（Exness 实盘 / XAUUSDm）

日期：2026-12-27（v1 初稿：2026-12-26）
状态：v2 已按规范完成 [TrendEa.mq5](TrendEa.mq5) 编码与编译（0 errors / 0 warnings），并完成 Exness `XAUUSDm` 2018–2026 MT5 Strategy Tester 复测（详见 [BACKTEST.md](BACKTEST.md)），待模拟/小资金前向验证。

## 1. 定位与账户适配

- **目标账户**：Exness Standard 实盘（`Exness-MT5Real5`，USD，Hedge 模式，零佣金，当前 `XAUUSDm` 隔夜免息 Swap-Free，Margin Call 60% / Stop Out 0%），**不考虑考试盘规则**，面向自有资金长期趋势复利。
- **交易品种**：`XAUUSDm`（默认严格校验当前图表品种为 `XAUUSDm`，禁止误挂 `XAUUSD247m` 24/7 黄金或其他品种）。
- **交易结构**：单品种、单方向持仓（同一时间最多 1 单），不网格、不对冲、不马丁。
- **周期**：H4 判定方向与入场/出场，D1 做大级别方向过滤（代码显式读取 `PERIOD_H4` / `PERIOD_D1`，与图表周期解耦，推荐挂载在 `XAUUSDm H4`）。
- **合约实测基准（2026-12-27 核查）**：
  - 报价精度：`digits = 3`（`point = 0.001`），1 手 = 100 盎司，最小 `0.01` 手，步长 `0.01` 手，`stops_level = 0`，同时支持 FOK / IOC。
  - 交易成本：佣金 `0`，当前 `swap_long = 0 / swap_short = 0`，近 1000 根 H4 点差中位 `$0.24`（max `$0.28`）。
  - 波动率与资金门槛：现价约 `$3,637`，近 1 年 H4 ATR(14) 中位 `$37.8`（p90 `$62.3`，极值 `$243.2`），`2×ATR` 常态 `$53–$125`。在 `minLot = 0.01` 且单笔风险 `1.0%` 下，建议本金 **≥ $8,000** 以便手数随波动率平滑缩放；若小资金（如 `$1,000–$3,000`）试水，建议改用 Exness 美分户（`XAUUSDc`），或在 Standard 户接受 §3 的最小手数实际风险上限保护。
- **设计依据**：因子挖掘第一轮候选 H4 ROC168（动量）+ 经典趋势跟随结构（D1 均线方向 + Donchian55 突破入场 + 动态 ATR Chandelier 跟踪止损 + H4 MA50 趋势失效）。不承诺收益，实盘前必须过 Exness 历史复测与对账。

## 2. 信号逻辑（精确 K 线索引口径）

### 2.1 方向过滤（多空双向，仅用已收盘 K 线）
- **D1 数据口径（处理 Exness UTC+0 周日短 K 线）**：
  - Exness 服务器为 UTC+0，每周日 `23:00–23:59` 会生成一根仅 1 小时的周日 D1 K 线（一周 6 根 D1，成交量仅正常交易日的 ~2%）。
  - 默认开启 `InpSkipSundayD1 = true`：从 `PERIOD_D1`（`shift >= 1`）中跳过 `day_of_week == 0` 的周日短 K 线，取最近 1 根完整交易日收盘价作为 `D1_Close`，取最近 `200` 根完整交易日收盘价的 **SMA(200)** 作为 `D1_MA200`。
- **H4 动量**：`ROC168 = Close_H4[1] / Close_H4[1 + 168] - 1.0`。
- **过滤判定**：
  - `D1_Close > D1_MA200` 且 `ROC168 > 0` → 只允许多头；
  - `D1_Close < D1_MA200` 且 `ROC168 < 0` → 只允许空头；
  - 两者不一致或相等 → 空仓等待（震荡/转折期不开新仓）。

### 2.2 入场（新 H4 K 线开盘判定，不用盘中价）
- **多头**：`AllowLong = true`，满足多头方向过滤，且 `Close_H4[1] > max(High_H4[2 .. 1 + DonchianPeriod])` → 新 H4 K 线开盘市价做多。
- **空头**：`AllowShort = true`，满足空头方向过滤，且 `Close_H4[1] < min(Low_H4[2 .. 1 + DonchianPeriod])` → 新 H4 K 线开盘市价做空。
- **单仓与防反手**：
  - 每根 H4 K 线最多判定一次；持仓期间不加仓、不反手。
  - **同根 K 线平仓后禁止立刻开仓**：若当前新 H4 K 线触发了趋势失效平仓，本根 K 线直接结束判定，等后续新的 H4 突破信号再入场。

### 2.3 出场（多空完全对称）
- **初始止损（服务端硬 SL）**：
  - 下单时按预估价先带 `2.0 × ATR_H4[1]` 初始止损，成交后立即以**实际成交价 `POSITION_PRICE_OPEN`** 校准：
    - 多头：`OpenPrice - 2.0 × ATR_H4[1]`
    - 空头：`OpenPrice + 2.0 × ATR_H4[1]`
  - `ATR` 统一采用 MT5 内置 `iATR(_Symbol, PERIOD_H4, 14)` 已收盘值（`shift = 1`）。
- **跟踪止损（每根 H4 动态 ATR / Chandelier Exit）**：
  - 持仓极值 `peak` 以实际成交价初始化；每根新 H4 K 线收盘后更新极值：
    - 多头：`peak = max(peak, High_H4[1])`（盘中模式可选同时跟踪实时 `Bid`）
    - 空头：`peak = min(peak, Low_H4[1])`（盘中模式可选同时跟踪实时 `Ask`）
  - 使用**最新已收盘 H4 的动态 `ATR_H4[1]`** 计算理论跟踪止损：
    - 多头：`newSL = peak - 3.0 × ATR_H4[1]`
    - 空头：`newSL = peak + 3.0 × ATR_H4[1]`
  - **单向只进不退**：多头仅当 `newSL > curSL` 时上移，空头仅当 `curSL == 0 || newSL < curSL` 时下移（即使动态 ATR 突然扩大，已锁定的止损绝不后退）。
  - **改单节流（适配 3 位小数防改单风暴）**：
    - 默认 `InpTrailOnBarClose = true`：仅在每根新 H4 K 线收盘时更新一次服务端 SL（与动态 H4 ATR 节奏一致，零高频改单风险，且与回测 100% 对齐），且新旧 SL 差值需 ≥ `InpTrailMinStepUsd`（默认 `$0.50`）。
    - 若切换 `InpTrailOnBarClose = false`（盘中跟踪）：除差值 ≥ `max(InpTrailMinStepUsd, 0.1 × ATR)` 外，增加最小改单冷却间隔 `InpTrailCooldownSec = 60` 秒。
- **趋势失效离场（新 H4 K 线判定）**：
  - 多头：`Close_H4[1] < SMA(H4, 50)[1]` → 市价平多，不等跟踪止损。
  - 空头：`Close_H4[1] > SMA(H4, 50)[1]` → 市价平空，不等跟踪止损。
- **无固定止盈**：让利润奔跑，靠动态 3×ATR 跟踪止损与趋势失效收割。

## 3. 仓位、风控与执行保护

| 项目 | 默认值 | 说明 |
|---|---|---|
| 单笔风险 | 净值 **1.0%** | 用 `OrderCalcProfit`（或 `SYMBOL_TRADE_TICK_VALUE_LOSS`）按初始 `2×ATR` 止损距离精确反推手数，向下按 `volume_step` 取整 |
| 最小手数防反噬 | 实际风险上限 **2.0%** | 反推手数 `< 0.01` 时，按 `0.01` 手核算实际风险占比：≤ `2.0%` 则以 `0.01` 手开仓并记日志；> `2.0%`（如极端高 ATR 或过小本金）则跳过不开仓并告警 |
| 手数上限 | `0.01 – 5.00` 手 | 受 `min(InpMaxLots, SYMBOL_VOLUME_MAX)` 钳制，给账户复利留空间 |
| 保证金与 HMR 检查 | 开仓前校验 | 用 `OrderCalcMargin` 检查可用保证金（预留至少 200% 保证金水平），适配 Exness 动态杠杆降档及新闻/周末前 `1:200` HMR 高保证金时段 |
| 日亏损熔断 | 当日净值回撤 **4.0%** | **每 tick 实时检查**；日初基准取服务器（UTC+0）切日时的 `max(Balance, Equity)`；触发后当日停开新仓（可选 `InpDailyHardClosePct` 硬线强平，默认 `0` 关闭） |
| 总回撤熔断 | 自**已实现余额峰值**回撤 **15.0%** | 用 `Balance HWM`（非 Equity 峰值），避免趋势单浮盈正常回吐 3×ATR 误触发永久锁停；触及后停开新仓并远程告警（`InpCloseOnMaxDD` 默认 `false`，可按需改为 `true` 同步强平），人工核查后通过 `InpResetHalt = true` 恢复 |
| 最大持仓 | 1 单 | 仅统计本 `Magic` + 本品种持仓，不干扰账户内其他手动/策略单 |
| 点差过滤 | **无** | 沿用用户明令，不加 |
| 最大滑点（Deviation） | **`$0.50`**（自动换算 points） | 按美元价格配置，在 Exness 3 位小数 `XAUUSDm` 自动换算为 `500 points`，杜绝原代码 `30 points = $0.03` 频繁拒单 |
| 填充模式 | 自动适配 | 按 `SYMBOL_FILLING_MODE` 自动选择 `IOC / FOK / RETURN` |
| 交易时段守卫 | `SymbolInfoSessionTrade` | 自动检测品种交易时段，跳过 Exness 周日盘前 `22:05–23:00 UTC` 等仅报价不可交易窗口，待可交易时段首 tick 再执行新 H4 判定与重试，消除 `10018 (market closed)` 报错与丢单 |
| 平仓失败重试 | 必须重试 | 趋势失效/熔断平仓遇 `MARKET_CLOSED`（每日 UTC `22:00–23:00` 休市切点）或拒单时，置 `pendingClose` 标志，进入可交易时段后每 `5` 秒自动重试直到平掉；连续失败 ≥ `10` 次发紧急告警 |
| 入场失败保护 | 窗口内有限重试 | 开仓拒单时在 `5` 分钟有效窗口内最多重试 `3` 次；若现价偏离信号收盘价超过 `0.5 × ATR` 则放弃追单 |
| 新闻过滤 / 假期 | 默认关 / 手动 | 可选新闻窗口停开新仓；跨年/提前休市前由人工决定是否留仓，EA 不自动强平 |

## 4. 参数表（全部可配，与代码 1:1 对齐）

| 参数名 | 默认值 | 说明 |
|---|---|---|
| `InpMagic` | `20261227` | 魔术码 |
| `InpAllowedSymbol` | `"XAUUSDm"` | 允许运行品种（空串则不限制；默认严防误挂 `XAUUSD247m`） |
| `InpSkipSundayD1` | `true` | 跳过 Exness UTC+0 周日 1 小时短 D1 K 线 |
| `InpDonchianPeriod` | `55` | Donchian 突破周期（H4） |
| `InpRocPeriod` | `168` | ROC 动量周期（H4） |
| `InpMaDailyPeriod` | `200` | 日线方向均线周期（D1 SMA） |
| `InpMaExitPeriod` | `50` | 趋势失效均线周期（H4 SMA） |
| `InpAtrPeriod` | `14` | ATR 周期（H4） |
| `InpAtrStopMult` | `2.0` | 初始止损 ATR 倍数 |
| `InpAtrTrailMult` | `3.0` | 动态跟踪止损 ATR 倍数 |
| `InpDynamicTrailAtr` | `true` | `true`=每根 H4 动态 ATR（v2 默认）；`false`=开仓固定 ATR（便于 A/B 切换） |
| `InpTrailOnBarClose` | `true` | `true`=仅每根 H4 收盘更新跟踪 SL；`false`=盘中节流更新 |
| `InpTrailMinStepUsd` | `0.50` | 跟踪止损最小移动幅度（美元） |
| `InpTrailCooldownSec` | `60` | 盘中模式两次改单最小间隔（秒） |
| `InpRiskPercent` | `1.0` | 单笔风险（净值 %） |
| `InpMaxActualRiskPct` | `2.0` | `0.01` 最小手数兜底时的最大容忍实际风险（%），超限则跳过 |
| `InpMaxLots` | `5.00` | 单笔最大手数上限 |
| `InpSlippageUsd` | `0.50` | 最大允许滑点（美元，内部自动除以 `_Point`） |
| `InpDailyLossPct` | `4.0` | 日亏损熔断停开新仓（%） |
| `InpDailyHardClosePct` | `0.0` | 日亏损强平线（%，`0`=不强平） |
| `InpMaxDrawdownPct` | `15.0` | 相对 `Balance HWM` 总回撤全停线（%） |
| `InpCloseOnMaxDD` | `false` | 触发总回撤全停时是否同步强平现有持仓 |
| `InpAllowLong` | `true` | 允许多头 |
| `InpAllowShort` | `true` | 允许空头 |
| `InpResetHalt` | `false` | 手动解除全停并可选重置 HWM（改 `true` 挂载一次后恢复 `false`） |
| `InpNotifyPush` | `true` | 启用 MT5 手机推送告警（`SendNotification`） |
| `InpWebhookUrl` | `""` | 可选企微/自定义 Webhook 告警地址（留空不发） |

> 注：MT5 修改 input 参数并保存后会触发 `OnDeinit → OnInit` 立即生效，已持久化的持仓 `peak`、`balanceHwm`、`lastBarTime` 不会因改参数而丢失。

## 5. 状态持久化、可观测性与告警（杜绝静默失败）

- **本地文件持久化（主）+ 账号品种隔离**：
  - 状态文件：`MQL5/Files/TrendEa_<AccountLogin>_<Symbol>_<Magic>.ini`（避免 MT5 异常崩溃丢 `GlobalVariables`、避免 30 天未访问被自动清理、避免跨账号串用 HWM）。
  - 持久化字段：`balanceHwm`、`halted`、`dayKey`、`dayBase`、`lastBarTime`（防同一根 H4 K 线止损后重启重复开仓）、`posTicket`、`peak`、`pendingClose`、`pendingReason`。
  - **冷启动重建**：若换机或首次挂载时检测到已有同 `Magic` 持仓但无状态文件，自动按持仓开仓时间回查历史 H4 `High/Low` 重建 `peak` 并接管。
- **启动与运行期自检**：
  - 显式检测：品种是否匹配 `InpAllowedSymbol`、历史 K 线数是否足够、指标句柄与缓冲是否就绪、`TERMINAL_TRADE_ALLOWED` / `MQL_TRADE_ALLOWED` / `ACCOUNT_TRADE_ALLOWED` 自动交易权限。任一不通过，面板红字提示 `NOT_READY / BLOCKED` 并打印具体原因，绝不静默。
- **完整交易日志闭环（`OnTradeTransaction`）**：
  - 开仓日志：方向、手数、实际风险 %、成交价、滑点、初始 SL、当前 H4 ATR、Donchian 边界、D1/ROC 状态。
  - 平仓日志（通过 `OnTradeTransaction` 捕获服务端 SL / 跟踪 SL / 趋势失效 / 熔断 / 手动平仓）：触发原因、平仓价、滑点、持仓时长、盈亏、佣金、**隔夜费（Swap）**；若检测到 `Swap != 0`，自动发告警提示 Exness Swap-Free 状态可能发生变化。
- **图表 HUD 面板**：
  - 展示：品种与权限状态、方向状态（`D1 Close vs MA200`、`ROC168`）、突破边界（`HH55 / LL55`）、出场基准（`H4 MA50`、`ATR14`）、持仓状态（方向、`Peak`、当前 SL / 下次理论 SL）、日亏与总回撤进度、熔断状态、上次判定时间。
- **远程告警**：开平仓、下单/平仓重试失败、Swap 非零、触发日亏/总回撤熔断、自动交易权限被关闭时，触发 `Print` + 可选 MT5 手机推送 / Webhook 通知。

## 6. 验证计划（基于 Exness 本机真实数据）

1. **按 v2 规范改写 `TrendEa.mq5` 并编译验证**：确保 3 位小数换算、动态 H4 ATR 跟踪、周日 D1 过滤、文件持久化、重试队列与 `OnTradeTransaction` 闭环全部到位。
2. **本机 Exness MT5 Strategy Tester 复测**（直接使用 `D:\mt5` 已有 `XAUUSDm` 历史：2014–2016 为日频合成 H4，完整实盘级 H4 为 `2018-01 → 2026-12` 共 9 年，由 `2017` 预热指标，含真实浮动点差与 UTC+0 时区）：
   - 样本内 `2018–2019`、样本外 `2020–2026`，以 `RiskPercent = 1.0%`、多空双向为主配置；
   - **对照实验**：
     - 跟踪止损：每根 H4 动态 ATR（v2 默认）vs 开仓固定 ATR（v1）；
     - D1 过滤：跳过周日短 K（`InpSkipSundayD1 = true`）vs 原生 D1（`false`）；
     - 方向对比：多空双向 vs 只做多（作为未来转熊/牛市收益特征参考）。
   - **参数敏感性**：Donchian `40 / 55 / 70` × 跟踪 `2.5 / 3.0 / 3.5 ATR` × 初始止损 `1.5 / 2.0 / 2.5 ATR`，确认收益不依赖单点参数。
3. **通过线（自有资金 1.0% 风险口径，取代 v1 不适用的“买入持有 −5pp”）**：
   - 样本外（2020–2026）：`PF ≥ 1.4`、最大回撤 `≤ 15%`、`Calmar ≥ 0.6`、交易数 `≥ 60` 笔；
   - 样本内（2018–2019）：`PF ≥ 1.2`、净收益为正；
   - 同步输出实盘心理预期指标：**最大连亏笔数、最长水下回撤期（月）、最长无交易空窗期（天）**。
4. **前向验证**：
   - 过关后先在 Exness 模拟盘（或极小资金）前向运行至少 **4 周**，期间所有 H4 判定快照与回测引擎逐笔核对 100% 一致，确认无拒单/改单异常后再投入正式资金。

## 7. 已知风险

- **震荡市连续小亏**：趋势策略在无趋势震荡段会出现连续假突破；在 `1.0%` 单笔风险下，连续 5–8 笔止损对应 5%–10% 回撤属于正常统计方差，需要避免中途情绪化干预。
- **样本外牛市红利与空头拖累**：2020–2026 黄金处于强牛市，多空双向中的空头在牛市段可能拖累收益，但其价值在于未来大级别转熊时的双向保护。
- **跳空越过止损**：周末跳空、突发地缘/宏观数据或每日 UTC `22:00` 休市重开时，价格可能直接跳过服务端 SL，导致单笔实际亏损高于 `1.0%`。
- **Exness 平台特有风险**：
  - 极端高波动（如 H4 ATR 飙升）下 `0.01` 最小手数会放大风险（已由 `InpMaxActualRiskPct = 2.0%` 兜底跳过）；
  - 新闻窗口及周五收盘前 3 小时 / 周日开盘后 1 小时触发 HMR（杠杆降至 `1:200`），小资金或高仓位需关注可用保证金；
  - Exness Extended Swap-Free 属平台动态政策，长期纯隔夜持仓若未来被调整费率，将由平仓日志中的 Swap 非零告警第一时间暴露。

## 决策记录
- **2026-12-26（v1）**：基于 factor-mining 结论选定方案 B（多空双向、单笔风险 0.5%、面向 Upcomers 考试盘），完成 CSV 回测（见 [BACKTEST.md](BACKTEST.md)）及初版 [TrendEa.mq5](TrendEa.mq5)。
- **2026-12-27（v2）**：放弃考试盘，完全面向 **Exness Standard 实盘（`XAUUSDm`）** 重定设计：单笔风险默认上调至 **1.0%**、保持**多空双向**、跟踪止损改为**每根 H4 动态 ATR**，并补齐 3 位小数滑点/改单节流、周日短 D1 过滤、最小手数风险上限、文件持久化、平仓重试队列与 Swap 监控。
