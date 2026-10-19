---
name: csharp-trading-development
description: C# trading-code development standards. Use when Codex writes, edits, refactors, or reviews C# code, especially trading robots, cTrader/cAlgo integrations, order-management services, strategy configuration classes, or any C# code that must include XML documentation comments on every class, method, and field, and must process all order, position, pending-order, close, place, modify, and cancel operations asynchronously with centralized helpers for multi-order workflows.
---

# C# Trading Development

## Core Rules

Follow these standards whenever working on C# trading code:

- Add XML documentation comments to every class, interface, struct, enum, delegate, method, constructor, property, event, and field introduced or modified.
- Document every class field, including private fields, constants, readonly fields, backing fields, and static fields.
- Keep comments useful and specific. Explain domain meaning, trading intent, units, constraints, side effects, and failure behavior where relevant.
- Prefer concise Chinese comments when the surrounding project or user request is Chinese. Otherwise match the file's existing language.
- Preserve existing public API behavior unless the user explicitly requests a breaking change.
- Treat order execution, position closing, pending-order updates, and account-risk logic as high-risk code. Favor clarity, deterministic control flow, and explicit error handling.

## XML Comment Expectations

Use standard C# XML documentation tags:

```csharp
/// <summary>
/// 表示对冲马丁策略的运行配置。
/// </summary>
public sealed class StrategyConfig
{
    /// <summary>
    /// 初始下单手数。
    /// </summary>
    private decimal _initialVolume;

    /// <summary>
    /// 根据当前配置计算下一次加仓手数。
    /// </summary>
    /// <param name="level">当前马丁层级，从 0 开始。</param>
    /// <returns>下一次加仓使用的手数。</returns>
    public decimal CalculateNextVolume(int level)
    {
        // Implementation.
    }
}
```

When editing existing code:

- Add missing comments for touched declarations even when the original file is inconsistent.
- Do not rewrite unrelated comments only for style.
- For overridden members or interface implementations, use `<inheritdoc />` when it keeps the code clearer.
- For async methods, document when work is awaited, cancelled, retried, or allowed to fail.
- For trading values, document symbol, volume unit, price unit, spread, slippage, stop-loss/take-profit semantics, and time zone when those details are not obvious from the type.

## Async Order Rule

When placing, closing, modifying, or cancelling orders, positions, or pending orders:

- Use asynchronous cBot APIs for all order handling by default, such as `ExecuteMarketOrderAsync(...)`, `ClosePositionAsync(...)`, `PlaceLimitOrderAsync(...)`, `PlaceStopOrderAsync(...)`, `ModifyPositionAsync(...)`, `ModifyPendingOrderAsync(...)`, and `CancelPendingOrderAsync(...)`.
- Do not introduce synchronous order APIs such as `ExecuteMarketOrder(...)`, `ClosePosition(...)`, `PlaceLimitOrder(...)`, `PlaceStopOrder(...)`, `ModifyPosition(...)`, `ModifyPendingOrder(...)`, or `CancelPendingOrder(...)` unless there is an explicit, documented exception.
- Aggregate asynchronous callback results into typed result models so callers can see success, failure, and platform error details.
- Keep state transitions, logging, and risk follow-up in callbacks or completion handlers that run after the platform returns a trade result.
- Avoid blocking async order handling with `.Result`, `.Wait()`, `GetAwaiter().GetResult()`, busy waiting, or manual sleep loops.

## Batch Order Rule

When closing multiple orders or positions, placing multiple orders, modifying multiple orders, or cancelling multiple orders:

- Prefer the platform's native batch API when one exists.
- In cTrader/cBot Automate, `Robot` exposes single-position close APIs such as `ClosePosition(...)` and `ClosePositionAsync(...)`; do not assume a native `ClosePositions(...)` API exists.
- For cBot code that closes multiple positions, use an asynchronous helper that submits each close through `ClosePositionAsync(...)` and aggregates callback results.
- If no native batch API exists, create or use a single asynchronous batch-oriented helper that accepts a collection of positions, pending orders, order requests, or identifiers and processes them with shared validation, logging, and error aggregation.
- Avoid scattering repeated single-order calls across UI event handlers, strategy loops, or unrelated services.
- Return a batch result that can represent partial success, per-order failures, and any aggregate error state.
- Keep risk checks outside individual loop bodies when the same check applies to the whole batch. Re-check per order only when symbol, volume, margin, or execution context can differ.
- Ensure batch operations are idempotent where practical, especially for retry logic.

Preferred shape:

```csharp
/// <summary>
/// 异步批量关闭指定持仓，并通过回调返回每个持仓的关闭结果。
/// </summary>
/// <param name="robot">执行平仓操作的 cBot 实例。</param>
/// <param name="positions">需要关闭的持仓集合。</param>
/// <param name="onCompleted">全部异步平仓回调完成后触发的汇总回调。</param>
private static void ClosePositionsAsync(
    Robot robot,
    IReadOnlyCollection<Position> positions,
    Action<PositionBatchCloseResult> onCompleted)
{
    // Validate once, submit each close through ClosePositionAsync, collect callback outcomes.
}
```

Avoid this shape in new code:

```csharp
foreach (var position in positions)
{
    robot.ClosePosition(position);
}
```

Use a loop only inside the batch helper or where the platform API requires it, and keep logging, exception handling, and result collection centralized there. For cBot multi-position close code, the helper must call `ClosePositionAsync(...)` for each position and aggregate callback results. Synchronous order APIs are allowed only for explicit, documented compatibility exceptions.

## Review Checklist

Before finishing a C# trading-code task, verify:

- Every touched class-like type has a meaningful XML `<summary>`.
- Every touched method or constructor has XML docs, including `<param>`, `<returns>`, and exception notes when helpful.
- Every touched field has XML docs, including private fields.
- All order handling uses asynchronous cBot APIs by default.
- Multiple close operations use centralized asynchronous helpers when the platform has no native batch close API.
- Multiple place/modify/cancel operations are represented as centralized asynchronous batch helpers when the platform has no native batch API.
- Batch operations surface partial failures instead of hiding them behind a single boolean.
- Order execution code avoids blocking async calls with `.Result`, `.Wait()`, or `GetAwaiter().GetResult()`.
