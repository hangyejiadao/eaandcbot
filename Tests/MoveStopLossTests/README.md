# MoveStopLoss Unit Tests

MQL5 script project stored in the repository for `YunXian/MoveStopLoss.mqh`.

## Design

- `TestStopMoveLoss` derives from the production `StopMoveLoss` class.
- It overrides only the IO seam: positions, BID/ASK, and stop modification.
- No live positions are read and no live trade request is sent.
- Tests call the real production `Execute()` method.

## Running

1. Open `MoveStopLossTests.mqproj` in MetaEditor.
2. Compile `MoveStopLossTests.mq5`.
3. Run `MoveStopLossTests` from MetaTrader Navigator/Scripts.
4. Read the Experts journal for PASS/FAIL details.

## Current status

The suite intentionally encodes the expected risk-control contract. Some tests
currently fail until the production implementation is fixed:

- BUY trigger must use BID (the closing side).
- SELL never activates because the stop-distance sign is reversed.
- Foreign magic and symbol positions must be ignored.
- The profit anchor must update after a successful trail step.
- A failed stop modification must not activate the cache.

The test `Current contract clears TP when trailing starts` documents the
current TP=0 behavior; change it if TP preservation becomes the requirement.