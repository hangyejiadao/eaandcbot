# MultiTime

`MultiTime` is a cTrader custom indicator that opens a draggable chart panel and draws OHLC candles inside that panel with time on the X axis and price on the Y axis. It is a visualization tool only: it does not place orders, close positions, modify orders, or read account-sensitive data.

## Files

```text
MultiTime/
  1.md
  README.md
  MultiTime.slnx
  MultiTime/
    MultiTime.csproj
    MultiTimeCandles.cs
```

## Build

```powershell
cd MultiTime
dotnet restore
dotnet build MultiTime/MultiTime.csproj
```

If local NuGet access is unavailable, copy `MultiTime/MultiTimeCandles.cs` into a cTrader Algo custom indicator project and run Save and build there.

## Key Defaults

- `Calculation Mode`: `ClosedBarOnly`
- `Show Live Candle`: `true`
- `Update Last Candle On Price Change`: `true`
- Time frame selector: 5M, 30M, 1H, 4H, 1D. Default selection: 4H.
- Chart mode: draggable overlay panel (`IsOverlay = true`).
- Panel defaults: width 760, height 320, grid enabled.
- Per-candle top labels: hidden.
- Panel history scrolling: the candle area is a horizontal `ScrollViewer`; scroll right to inspect older candles. The bottom time axis moves with the candles, while the left price axis stays fixed.
- Access rights: `AccessRights.None`

The last unclosed target candle updates its close, high, low, body, wick, and color as price changes. It is always marked as `Live` and must not be treated as a confirmed historical candle.

## Manual Checks

1. Build in cTrader Algo.
2. Attach to any chart and confirm a draggable panel appears on the main chart.
3. Drag the panel by its grip and confirm it moves normally.
4. Use the dropdown to switch between 5M, 30M, 1H, 4H, and 1D.
5. Confirm only the selected timeframe is drawn inside the panel.
6. Confirm candle-top labels are hidden and the panel Y axis follows the rendered candle price range.
7. Confirm the latest unclosed target candle changes with price and is marked `Live` in the status row.
8. Use the candle area's horizontal scrollbar; confirm candles and bottom time labels move together, with older candles to the right.
9. Confirm the left price axis stays visible while the candle area scrolls.
10. Switch symbols and chart time frames, then confirm the panel refreshes without accumulating chart objects.
