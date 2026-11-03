---
name: mql
description: Work on MetaTrader MQL4/MQL5 expert advisors, indicators, scripts, .mq5/.mqh files, and this MT5 workspace. Use when editing MQL code, adding methods/types/fields, modifying trading helpers, preserving encodings, documenting declarations, avoiding MQL5 official API name collisions, or compiling/verifying with MetaEditor.
---

# MQL

Use this skill when working in this MetaTrader/MQL workspace.

The repository-root `AGENTS.md` is the authoritative MQL development standard and applies to every MQL task. Read it before editing; if this skill and `AGENTS.md` differ, follow `AGENTS.md`.

## Workflow

1. Read the repository-root `AGENTS.md`, then inspect nearby MQL code before editing and follow the existing class, method, naming, and trading-helper patterns.
2. Preserve file encoding. Many `.mqh` files in this workspace are UTF-16LE; check the BOM before editing and write back with the same encoding.
3. Keep edits scoped. Do not wire new methods into API dispatch, event queues, buttons, or UI unless the user explicitly asks.
4. Compile the relevant `.mq5` with `D:\mt5\MetaEditor64.exe` when possible, write logs to a temporary file, report `Result: ...`, then remove the temporary log.

## Method Comments

Every method in repository-owned MQL code must have a Chinese Doxygen documentation comment. When editing an existing file, add missing documentation to every method that is added, changed, or directly involved in the change.

- Write all newly added or modified MQL comments in Chinese, including documentation, inline comments, section comments, `TODO`, and `FIXME` text.
- Add `/// @brief` immediately above each declaration or inline definition. Document every parameter with `/// @param` and every non-void return value with `/// @return`.
- When declaration and implementation are separate, fully document the declaration and add at least a Chinese purpose/constraint comment above the implementation.
- Include constructors, destructors, operators, callbacks, and MQL event handlers such as `OnInit`, `OnTick`, `OnTimer`, and `OnDeinit`.
- Explain the real purpose, units, side effects, failure conditions, symbol, timeframe, and closed/current-bar semantics where applicable.
- Use this format:

```cpp
/// @brief 使用指定手数按市价开多仓，并设置止损价格。
/// @param symbol 交易品种；空字符串表示当前图表品种。
/// @param volume 下单手数，单位为手。
/// @param stopLoss 止损价格，单位为报价货币。
/// @return 交易请求成功提交且服务器返回成功代码时返回 true。
bool OpenBuy(const string symbol, const double volume, const double stopLoss);
```

- Do not place the method signature on the same line as a `//` comment. After editing, read back the surrounding lines and verify no signature was commented out.
## MQL5 官方 API 命名冲突（硬性要求）

- 仓库自有 MQL 代码中新增或修改的方法、函数、类、结构体、枚举、输入参数、全局变量和类字段，不得与 MQL5 官方 API、标准库、指标名或平台常量重名。
- 官方 API 包括但不限于 MQL5 内置函数、平台事件处理器、标准类型/类（如 `MqlRates`、`MqlTradeRequest`、`CTrade`）、枚举/常量（如 `SYMBOL_*`、`POSITION_*`、`ORDER_*`、`ACCOUNT_*`）以及常用内置名称。
- 禁止自定义 `CTrade`、`MqlRates`、`MqlTradeRequest`、`ENUM_TIMEFRAMES` 等与标准库同名类型/类，禁止自定义 `OrderSend`、`CopyBuffer`、`iCustom`、`PositionSelect` 等与官方函数同名的函数。
- 字段/全局变量不得使用 MQL5 预定义变量或属性名（如 `_Ask`、`_Bid`、`_Point`、`_Digits`、`_Symbol`、`_Period`、`_LastError`、`_UninitReason`），也不要使用 `Ask`、`Bid`、`Point`、`Digits` 等直接复刻平台语义的通用名称；应使用 `m_`、`g_` 或策略前缀。
- 平台强制要求的事件回调（`OnInit`、`OnDeinit`、`OnTick`、`OnTimer`、`OnTradeTransaction`、`OnChartEvent` 等）必须保留官方签名，不得自行重载或伪装成普通方法；除此之外，自有标识符一律不得与官方 API 重名。
- 命名优先使用明确前缀：项目/策略类 `Strategy_`、状态类 `State_`、指标类 `Indicator_`、类字段 `m_`、全局变量 `g_`；已有仓库规范优先于本建议前缀。
- 新增任何标识符前，必须先确认不冲突：检查官方 MQL5 文档/自动补全、`D:\mt5\MQL5\Include`、终端 data 下的 `MQL5\Include`，以及本仓库已包含的 `.mqh` 文件。
- 检查时搜索精确标识符，不能只看函数体；例如：
  `rg -n "\b(CTrade|MqlRates|OrderSend|CopyBuffer|SymbolInfoDouble|_Ask|_Bid)\b" D:\mt5\MQL5\Include`
- 命名冲突检查必须覆盖新增或修改的 `class`、`struct`、`enum`、函数、方法、`input`/`sinput`、全局变量、类字段和局部变量。

## Trading Helper Notes

- Use existing `jiaoyi` methods such as `buyWithPrice`, `sellWithPrice`, `buyguaWithSlPriceAndTpPrice`, and `sellguaWithSlPriceAndTpPrice` when they match the requested behavior.
- Normalize prices with `SYMBOL_DIGITS` before sending orders.
- Convert point distances with `SymbolInfoDouble(symbol, SYMBOL_POINT) * mInputModel.Rate` when matching this EA's existing point logic.
- For buy logic, stop loss should be below ask; for sell logic, stop loss should be above bid.
## 代码分层

- EA 按职责拆分：顶层 `.mq5` 保留属性、模块入口和事件转发；应用层负责生命周期与调用顺序；参数层保存输入；状态层集中声明运行状态；行情层读取 K 线与指标；信号层计算策略条件；执行层负责持仓查询、价格/手数规范化及交易请求。
- 使用职责明确的 `.mqh` 模块和 include guard；依赖从入口、应用层流向能力模块，能力模块仅依赖必要的参数、状态或公共类型，禁止循环包含和反向调用应用层。小型功能可合并同类职责，不为凑层数创建空模块。
- 每个状态说明用途、单位和写入责任；保留兼容的集中状态时必须集中声明，禁止在多个模块重复定义。复杂或复用场景优先用配置、状态对象和明确参数传递依赖。
- 信号层不得直接发送交易请求，行情层不得夹带交易决策；应用层负责新柱、冷却、重复入场控制及成交后的状态更新；资源的创建和释放由同一生命周期所有者负责。
- 结构重构保持输入名称、默认值、K 线索引、比较边界、调用顺序、失败路径和交易结果判定语义。行为修复应单独说明并验证，禁止借分层隐式调整策略。
- 分层后编译所有受影响顶层 EA，并检查与重构前的行为等价性；保留中文 Doxygen 注释和原文件编码。可参考 `PivotVolumeBreakout` 的模块组织，但不复制其策略阈值或交易限制到其他 EA。
