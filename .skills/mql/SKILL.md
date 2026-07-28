---
name: mql
description: Work on MetaTrader MQL4/MQL5 expert advisors, indicators, scripts, .mq5/.mqh files, and this MT5 workspace. Use when editing MQL code, adding methods, modifying trading helpers, preserving MQL file encodings, documenting methods and parameters, or compiling/verifying with MetaEditor.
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

## Trading Helper Notes

- Use existing `jiaoyi` methods such as `buyWithPrice`, `sellWithPrice`, `buyguaWithSlPriceAndTpPrice`, and `sellguaWithSlPriceAndTpPrice` when they match the requested behavior.
- Normalize prices with `SYMBOL_DIGITS` before sending orders.
- Convert point distances with `SymbolInfoDouble(symbol, SYMBOL_POINT) * mInputModel.Rate` when matching this EA's existing point logic.
- For buy logic, stop loss should be below ask; for sell logic, stop loss should be above bid.
