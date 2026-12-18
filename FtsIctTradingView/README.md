# FTS free TradingView indicators (ICT)

Three free, open-source **Pine Script v6** indicators for **ICT / smart money concepts** traders, published on
TradingView by [Freedom Trading School](https://freedomtradingschool.com/en?utm_source=github&utm_medium=repo&utm_campaign=free-indicators).

They **draw** what ICT traders look for on a chart. They do not place trades and give no entries, stops, targets or
alerts: the indicator spots, the trader decides.

| Indicator | What it draws | TradingView | Guide |
|---|---|---|---|
| **FTS ICT Concepts** | Killzones (New York time), session and daily liquidity (PDH/PDL, PWH/PWL), midnight / 8:30 / 9:30 opens, fair value gaps and inversion FVGs, market structure (BOS / CHoCH), premium / discount, a daily bias panel | [Open on TradingView](https://www.tradingview.com/script/4xBwYGLg-FTS-ICT-Concepts-Killzones-FVG-Structure-Daily-Bias/) | [Page](https://freedomtradingschool.com/en/free-ict-indicator-tradingview?utm_source=github&utm_medium=repo&utm_campaign=free-indicators) |
| **FTS Breaker & Unicorn** | ICT breaker blocks with the liquidity sweep that made them, and unicorns (a breaker overlapping a fair value gap), decided on candle closes, with a note on every zone | [Open on TradingView](https://www.tradingview.com/script/2PF3z3vp-FTS-Breaker-Unicorn-ICT-Breaker-Blocks-with-FVG-Overlap/) | [Page](https://freedomtradingschool.com/en/breaker-unicorn-indicator-tradingview?utm_source=github&utm_medium=repo&utm_campaign=free-indicators) |
| **FTS SMT Divergence** | SMT divergences between two correlated markets (NQ ↔ ES, MNQ ↔ MES by default) on structural swings, decided on candle closes | [Open on TradingView](https://www.tradingview.com/script/Gy9tFTSl-FTS-SMT-Divergence-NQ-vs-ES-SMT-on-Structural-Swings/) | [Page](https://freedomtradingschool.com/en/smt-divergence-indicator-tradingview?utm_source=github&utm_medium=repo&utm_campaign=free-indicators) |

## FTS ICT Concepts

![FTS ICT Concepts on the Nasdaq futures, 5-minute chart](images/nq-5m-2026-11-10.png)

Source: [`fts-ict-concepts.pine`](fts-ict-concepts.pine). The daily bias panel describes the context (which side the
previous day took, where it closed, price against the midnight open, the nearest liquidity). It is context, not a
signal.

## FTS Breaker & Unicorn

![A unicorn drawn by FTS Breaker & Unicorn on the Nasdaq futures](images/bu-nq-unicorn-en.png)

Source: [`fts-breaker-unicorn.pine`](fts-breaker-unicorn.pine). A breaker is only drawn once the candle that confirms
it has closed; the note on each zone says what made it (the sweep, the break, the overlap with a gap).

## FTS SMT Divergence

| Nasdaq (NQ) | S&P 500 (ES) |
|---|---|
| ![SMT divergence, NQ side](images/smt-a-nq-en.png) | ![SMT divergence, ES side](images/smt-a-es-en.png) |

Source: [`fts-smt.pine`](fts-smt.pine). One market makes a new swing high (or low), the other does not: the
divergence is drawn on both charts, on structural swings by default (« All swings » adds every other swing).

## Install

The simplest way is TradingView itself: open the script's page (links above) and click **Add to favorites**, then
find it under **Indicators → Favorites**. To run the code from this repository instead: TradingView → **Pine Editor**
→ paste the `.pine` file → **Add to chart**.

## Learn the concepts

Every concept these indicators draw is explained, with a real market chart, in the free
[ICT glossary](https://freedomtradingschool.com/en/ict-glossary?utm_source=github&utm_medium=repo&utm_campaign=free-indicators)
and the free [ICT concepts PDF](https://freedomtradingschool.com/en/ict-concepts-pdf?utm_source=github&utm_medium=repo&utm_campaign=free-indicators).
All three indicators, and the paid one, side by side:
[TradingView indicators](https://freedomtradingschool.com/en/tradingview-indicators?utm_source=github&utm_medium=repo&utm_campaign=free-indicators).

## Disclaimer

Educational tools. Trading carries a substantial risk of loss; nothing here is investment advice, a signal or a promise
of results. Not affiliated with or endorsed by Michael J. Huddleston (ICT) or TradingView.

## License

[Mozilla Public License 2.0](LICENSE), as published on TradingView. © lois_fts · Freedom Trading School.
