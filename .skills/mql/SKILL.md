---
name: mql
description: Work on MetaTrader MQL4/MQL5 expert advisors, indicators, scripts, .mq5/.mqh files, and this MT5 workspace. Use when editing MQL code, adding methods, modifying trading helpers, preserving MQL file encodings, documenting methods and parameters, or compiling/verifying with MetaEditor.
---

# MQL

Use this skill when working in this MetaTrader/MQL workspace.

## Workflow

1. Inspect nearby MQL code before editing and follow the existing class, method, naming, and trading-helper patterns.
2. Preserve file encoding. Many `.mqh` files in this workspace are UTF-16LE; check the BOM before editing and write back with the same encoding.
3. Keep edits scoped. Do not wire new methods into API dispatch, event queues, buttons, or UI unless the user explicitly asks.
4. Compile the relevant `.mq5` with `D:\mt5\MetaEditor64.exe` when possible, write logs to a temporary file, report `Result: ...`, then remove the temporary log.

## Method Comments

Every new or changed method must have a comment.

- Add a method-level comment immediately above the declaration and above the implementation when both are present.
- Explain the method purpose and every parameter.
- Prefer block comments for multi-line method or parameter comments:

```cpp
/*
 * Method: briefly describe what this method does.
 * mSymbol: trading symbol, empty string means current chart symbol.
 * Lot: order volume.
 * Sl: stop-loss price.
 */
```

- Do not place the method signature on the same line as a `//` comment.
- After adding comments, read back the surrounding lines and verify no function signature was commented out.

## Trading Helper Notes

- Use existing `jiaoyi` methods such as `buyWithPrice`, `sellWithPrice`, `buyguaWithSlPriceAndTpPrice`, and `sellguaWithSlPriceAndTpPrice` when they match the requested behavior.
- Normalize prices with `SYMBOL_DIGITS` before sending orders.
- Convert point distances with `SymbolInfoDouble(symbol, SYMBOL_POINT) * mInputModel.Rate` when matching this EA's existing point logic.
- For buy logic, stop loss should be below ask; for sell logic, stop loss should be above bid.
