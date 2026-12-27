/** Independent, dependency-free OHLCV studies. No commercial library code is used. */
const PINE = 'https://www.tradingview.com/charting-library-docs/latest/custom_studies/PineJS-Utility-Functions/';
const CATALOG = 'https://www.tradingview.com/charting-library-docs/latest/ui_elements/indicators/Indicators-List/';
const OVERRIDES = 'https://www.tradingview.com/charting-library-docs/latest/api/interfaces/Charting_Library.StudyOverrides/';
const OPEN_ORACLE = 'https://registry.npmjs.org/@ixjb94/indicators/-/indicators-1.2.6.tgz';
const QUADCODE = 'https://github.com/quadcode-tech/quadcodescript-library/blob/fa4081f73f1919387fbdbbe815a05824ecb12ed5/';
const HELP = 'https://www.tradingview.com/support/solutions/';
const SOURCES = {
  ma: HELP + '43000502589-moving-averages/',
  hma: HELP + '43000589149-hull-moving-average/',
  rsi: HELP + '43000502338-relative-strength-index-rsi/',
  atr: HELP + '43000501823-average-true-range-atr/',
  bb: HELP + '43000501840-bollinger-bands-bb/',
  dmi: HELP + '43000502250-directional-movement-dmi/',
  adx: HELP + '43000589099-average-directional-index-adx/',
  ichimoku: HELP + '43000589152-ichimoku-cloud/',
  supertrend: HELP + '43000634738-supertrend/',
};
const period = (key = 'length', value = 14, label = 'Length', min = 1) => ({ key, label, default: value, min, max: 10000, integer: true });
const real = (key, value, label, min, max) => ({ key, label, default: value, min, max });
const choice = (key, value, label, options) => ({ key, label, default: value, min: null, max: null, options });
const source = () => choice('source', 'close', 'Source', ['close', 'open', 'high', 'low', 'hl2', 'hlc3', 'ohlc4']);
const seed = () => choice('seed', 'sma', 'EMA seed', ['sma', 'first']);
const calendarParameter = (key, value, label, dataType) => ({ key, label, default: value, min: null, max: null, dataType, required: false });
const dataParameter = (key, label, dataType, required = true) => ({ key, label, default: null, min: null, max: null, dataType, required });
const smooth = (value = 'rma') => choice('smoothing', value, 'Smoothing', ['sma', 'ema', 'wma', 'rma']);
const entry = (id, name, group, overlay, parameters, formula, urls = [PINE]) => ({
  id, name, group, overlay, parameters, sourceUrls: urls, formula,
  validation: { implementation: 'INDEPENDENT_FORMULA', referenceComparison: 'NOT_RUN' },
});

/** Registry fields are serializable and can be used by an embedding application's controls. */
export const INDICATORS = [
  entry('sma', 'Simple Moving Average', 'Moving averages', true, [period('length', 9), source()], 'Arithmetic mean of the trailing N values.', [SOURCES.ma, PINE]),
  entry('ema', 'Exponential Moving Average', 'Moving averages', true, [period('length', 9), source(), seed()], 'EMA alpha=2/(N+1), with an explicit initialization policy.', [SOURCES.ma, PINE]),
  entry('wma', 'Weighted Moving Average', 'Moving averages', true, [period('length', 9), source()], 'Trailing weights 1 through N, newest has weight N.', [SOURCES.ma, PINE]),
  entry('rma', 'Wilder Moving Average', 'Moving averages', true, [period('length', 7), source()], 'SMA-seeded exponential mean, alpha=1/N.', [PINE]),
  entry('hma', 'Hull Moving Average', 'Moving averages', true, [period('length', 9, 'Length', 1), source()], 'WMA of 2 WMA(round(N/2)) minus WMA(N), final length floor(sqrt(N)).', [SOURCES.hma]),
  entry('dema', 'Double Exponential Moving Average', 'Moving averages', true, [period('length', 9), source(), seed()], '2 EMA(x) minus EMA(EMA(x)).', [SOURCES.ma, OVERRIDES]),
  entry('tema', 'Triple Exponential Moving Average', 'Moving averages', true, [period('length', 9), source(), seed()], '3 EMA(x) minus 3 EMA(EMA(x)) plus EMA(EMA(EMA(x))).', [SOURCES.ma, OVERRIDES]),
  entry('trima', 'Triangular Moving Average', 'Moving averages', true, [period('length', 20), source()], 'SMA(SMA(x,ceil((N+1)/2)),floor((N+1)/2)).'),
  entry('alma', 'Arnaud Legoux Moving Average', 'Moving averages', true, [period('length', 9), source(), real('almaOffset', 0.85, 'Gaussian center', 0, 1), real('sigma', 6, 'Sigma', 0.01, 100)], 'Gaussian weights centered at floor(offset*(N−1)) over the trailing window.'),
  entry('vwma', 'Volume Weighted Moving Average', 'Moving averages', true, [period('length', 20), source()], 'Sum(price*volume)/sum(volume) over the trailing N bars.'),
  entry('kama', 'Kaufman Adaptive Moving Average', 'Moving averages', true, [period('length', 10), period('fastLength', 2, 'Fast length'), period('slowLength', 30, 'Slow length'), source()], 'Squared adaptive smoothing from the efficiency ratio.'),
  entry('moving_average_adaptive', 'Moving Average Adaptive', 'Moving averages', true, [period('length', 10, 'Length', 2), source()], 'Prior state plus price deviation times min(0.1*absolute normalized N-bar log trend,1); unknown normalization resets the state to observed price.', [PINE, OVERRIDES]),
  entry('rsi', 'Relative Strength Index', 'Momentum', false, [period(), source()], 'Wilder-smoothed gains and losses, transformed to 0–100.', [SOURCES.rsi, PINE]),
  entry('macd', 'MACD', 'Momentum', false, [period('fastLength', 12, 'Fast length'), period('slowLength', 26, 'Slow length'), period('signalLength', 9, 'Signal length'), source(), choice('oscillatorType', 'ema', 'Oscillator MA', ['sma', 'ema', 'wma']), choice('signalType', 'ema', 'Signal MA', ['sma', 'ema', 'wma']), seed()], 'Fast MA minus slow MA, independently smoothed signal and difference histogram.'),
  entry('bollinger', 'Bollinger Bands', 'Volatility', true, [period('length', 20), real('multiplier', 2, 'Deviation multiplier', 0.01, 100), source(), choice('basisType', 'sma', 'Basis MA', ['sma', 'ema', 'wma', 'rma', 'vwma'])], 'Basis with trailing population standard deviation bands.', [SOURCES.bb, PINE]),
  entry('bb_percent_b', 'Bollinger Bands %B', 'Volatility', false, [period('length', 20), real('multiplier', 2, 'Deviation multiplier', 0.01, 100), source()], 'Fractional position between lower and upper Bollinger bands.', [SOURCES.bb]),
  entry('bb_width', 'Bollinger Bands Width', 'Volatility', false, [period('length', 20), real('multiplier', 2, 'Deviation multiplier', 0.01, 100), source()], '(upper-lower)/basis in fractional units.', [SOURCES.bb]),
  entry('atr', 'Average True Range', 'Volatility', false, [period(), smooth()], 'Smoothed max(high-low,abs(high-prevClose),abs(low-prevClose)).', [SOURCES.atr, PINE]),
  entry('true_range', 'True Range', 'Volatility', false, [], 'First bar high-low; thereafter the maximum of range and close gaps.', [SOURCES.atr, PINE]),
  entry('stochastic', 'Stochastic', 'Momentum', false, [period(), period('smoothK', 1, 'K smoothing'), period('smoothD', 3, 'D smoothing')], 'Smoothed close position within trailing high-low extrema.'),
  entry('stoch_rsi', 'Stochastic RSI', 'Momentum', false, [period('rsiLength', 14, 'RSI length'), period('length', 14, 'Stochastic length'), period('smoothK', 3, 'K smoothing'), period('smoothD', 3, 'D smoothing'), source()], 'Stochastic normalization of RSI, followed by K and D SMA smoothing.', [SOURCES.rsi, PINE]),
  entry('cci', 'Commodity Channel Index', 'Momentum', false, [period('length', 20), choice('source', 'hlc3', 'Source', ['close', 'open', 'high', 'low', 'hl2', 'hlc3', 'ohlc4'])], '(source-SMA)/(0.015*mean absolute deviation).'),
  entry('adx', 'Average Directional Index', 'Trend', false, [period(), period('adxLength', 14, 'ADX smoothing')], 'Wilder-smoothed absolute directional difference ratio.', [SOURCES.adx, PINE]),
  entry('dmi', 'Directional Movement', 'Trend', false, [period(), period('adxLength', 14, 'ADX smoothing')], '+DI, -DI and ADX with separate Wilder smoothing lengths.', [SOURCES.adx, SOURCES.dmi, PINE]),
  entry('roc', 'Rate of Change', 'Momentum', false, [period('length', 9), source()], '100*(source-source[N])/source[N].'),
  entry('momentum', 'Momentum', 'Momentum', false, [period('length', 10), source()], 'source-source[N].'),
  entry('obv', 'On Balance Volume', 'Volume', false, [], 'Cumulative signed volume of close-to-close moves; first baseline is zero.'),
  entry('mfi', 'Money Flow Index', 'Volume', false, [period()], 'Positive and negative typical-price money flow ratio over N changes.'),
  entry('vwap', 'Volume Weighted Average Price', 'Volume', true, [choice('source', 'hlc3', 'Source', ['close', 'open', 'high', 'low', 'hl2', 'hlc3', 'ohlc4']), choice('anchor', 'utc_day', 'Anchor', ['dataset', 'utc_day', 'utc_week', 'utc_month']), real('bandMultiplier', 1, 'Band multiplier', 0, 100)], 'Cumulative volume-weighted price and weighted dispersion within each explicit anchor.'),
  entry('donchian', 'Donchian Channels', 'Trend', true, [period('length', 20)], 'Trailing high maximum, low minimum and their midpoint.'),
  entry('ichimoku', 'Ichimoku Cloud', 'Trend', true, [period('conversionLength', 9, 'Conversion length'), period('baseLength', 26, 'Base length'), period('spanLength', 52, 'Span B length'), period('displacement', 25, 'Leading display offset (native periods minus one)', 0), period('lagDisplacement', 25, 'Lagging display offset (native periods minus one)', 0)], 'High-low midpoint lines, spans and lagging close with display-only offsets.', [SOURCES.ichimoku]),
  entry('supertrend', 'Supertrend', 'Trend', true, [period('length', 10, 'ATR length'), real('multiplier', 3, 'ATR multiplier', 0.01, 100)], 'ATR bands with trailing limits and close-based trend transitions.', [SOURCES.supertrend, SOURCES.atr]),
  entry('awesome_oscillator', 'Awesome Oscillator', 'Momentum', false, [period('fastLength', 5, 'Fast length'), period('slowLength', 34, 'Slow length')], 'Fast minus slow SMA of median price.'),
  entry('accelerator', 'Accelerator Oscillator', 'Momentum', false, [period('fastLength', 5, 'Fast length'), period('slowLength', 34, 'Slow length'), period('signalLength', 5, 'Signal length')], 'Awesome Oscillator minus its SMA.'),
  entry('bull_bear_power', 'Bull Bear Power', 'Momentum', false, [period('length', 13), seed()], 'High minus EMA(close), and low minus EMA(close).'),
  entry('cmf', 'Chaikin Money Flow', 'Volume', false, [period('length', 20)], 'Sum(close-location multiplier*volume)/sum(volume).'),
  entry('adl', 'Accumulation/Distribution', 'Volume', false, [], 'Cumulative close-location volume; zero-range bars contribute zero.'),
  entry('chaikin_oscillator', 'Chaikin Oscillator', 'Volume', false, [period('fastLength', 3, 'Fast length'), period('slowLength', 10, 'Slow length'), seed()], 'Fast EMA of ADL minus slow EMA of ADL.'),
  entry('chaikin_volatility', 'Chaikin Volatility', 'Volatility', false, [period('length', 10, 'EMA length'), period('rocLength', 10, 'ROC length'), seed()], 'Percentage change of EMA(high-low) across the ROC length.'),
  entry('choppiness', 'Choppiness Index', 'Volatility', false, [period('length', 14, 'Length', 2)], '100*log10(sum(TR)/(highestHigh-lowestLow))/log10(N).'),
  entry('williams_r', 'Williams %R', 'Momentum', false, [period()], '-100*(highestHigh-close)/(highestHigh-lowestLow).'),
  entry('aroon', 'Aroon', 'Trend', false, [period('length', 14)], 'Percent recency of the last extreme over N+1 bars; latest tie wins.'),
  entry('aroon_oscillator', 'Aroon Oscillator', 'Trend', false, [period('length', 14)], 'Aroon up minus Aroon down.'),
  entry('ultimate_oscillator', 'Ultimate Oscillator', 'Momentum', false, [period('shortLength', 7, 'Short length'), period('middleLength', 14, 'Middle length'), period('longLength', 28, 'Long length')], '4:2:1 weighted buying-pressure/true-range ratios over three trailing windows.'),
  entry('tsi', 'True Strength Index', 'Momentum', false, [period('longLength', 25, 'Long length'), period('shortLength', 13, 'Short length'), period('signalLength', 13, 'Signal length'), source(), seed()], '100 times double-smoothed changes divided by double-smoothed absolute changes.'),
  entry('trix', 'TRIX', 'Momentum', false, [period('length', 18), period('signalLength', 9, 'Signal length'), source(), seed()], 'One-bar difference of triple-smoothed log prices times 10000; optional SMA signal is an extension.'),
  entry('dpo', 'Detrended Price Oscillator', 'Momentum', false, [period('length', 21, 'Length', 2), source(), choice('centered', 'off', 'Centered display', ['off', 'on'])], 'Uncentered: current source minus SMA[floor(N/2)+1]; centered: prior source minus current SMA with display-only negative offset.'),
  entry('keltner', 'Keltner Channels', 'Volatility', true, [period('length', 20, 'Basis length'), period('atrLength', 20, 'Range EMA length'), real('multiplier', 1, 'Range multiplier', 0.01, 100), source(), choice('useTrueRange', 'on', 'True range', ['off', 'on']), seed()], 'EMA basis plus/minus EMA(true range or high-low) multiplied by the band factor.'),
  entry('envelopes', 'Envelopes', 'Volatility', true, [period('length', 20), real('percent', 10, 'Percent', 0, 1000), source(), choice('basisType', 'sma', 'Basis MA', ['sma', 'ema']), seed()], 'SMA/EMA multiplied by 1 plus/minus a percentage.'),
  entry('fisher_transform', 'Fisher Transform', 'Momentum', false, [period('length', 9)], 'Recursively normalized median-price range, clamped and transformed by log odds.'),
  entry('parabolic_sar', 'Parabolic SAR', 'Trend', true, [real('start', 0.02, 'Initial acceleration', 0.0001, 1), real('increment', 0.02, 'Acceleration step', 0.0001, 1), real('maximum', 0.2, 'Maximum acceleration', 0.0001, 1)], 'Wilder stop-and-reverse with previous two bars limiting each stop.'),
  entry('linear_regression', 'Linear Regression', 'Trend', true, [period('length', 20, 'Length', 2), source(), real('deviations', 2, 'Residual deviations', 0, 100)], 'Trailing least-squares endpoint plus/minus population residual deviation.'),
  entry('coppock', 'Coppock Curve', 'Momentum', false, [period('longLength', 14, 'Long ROC length'), period('shortLength', 11, 'Short ROC length'), period('length', 10, 'WMA length'), source()], 'WMA of the sum of long and short percentage ROC.'),
  entry('kst', 'Know Sure Thing', 'Momentum', false, [period('roc1', 10, 'ROC 1'), period('roc2', 15, 'ROC 2'), period('roc3', 20, 'ROC 3'), period('roc4', 30, 'ROC 4'), period('sma1', 10, 'Smooth 1'), period('sma2', 10, 'Smooth 2'), period('sma3', 10, 'Smooth 3'), period('sma4', 15, 'Smooth 4'), period('signalLength', 9, 'Signal length'), source()], '1:2:3:4 weighted four smoothed ROC series, plus SMA signal.'),
  entry('smi', 'Stochastic Momentum Index', 'Momentum', false, [period('length', 10, 'Range length'), period('smoothLength', 3, 'Double smoothing'), period('signalLength', 3, 'Signal length'), seed()], '200*double-smoothed close deviation from range midpoint / double-smoothed range.'),
  entry('smi_ergodic', 'SMI Ergodic Indicator/Oscillator', 'Momentum', false, [period('longLength', 20, 'Long length'), period('shortLength', 5, 'Short length'), period('signalLength', 5, 'Signal length'), source(), seed()], 'Fractional TSI, EMA signal and difference oscillator.'),
  entry('relative_vigor', 'Relative Vigor Index', 'Momentum', false, [period('length', 10)], 'Ratio of SMA of symmetric four-bar close-open and high-low means; symmetric signal.'),
  entry('relative_volatility', 'Relative Volatility Index', 'Volatility', false, [period('length', 10, 'Deviation length'), period('smoothingLength', 14, 'EMA smoothing'), seed()], '100*EMA(standard deviation on up closes) / EMA(up plus down deviation).'),
  entry('volume', 'Volume', 'Volume', false, [period('length', 20, 'Volume MA length')], 'Observed bar volume and its trailing SMA; missing volume remains unknown.'),
  entry('volume_oscillator', 'Volume Oscillator', 'Volume', false, [period('fastLength', 5, 'Fast EMA length'), period('slowLength', 10, 'Slow EMA length'), seed()], '100*(fast volume EMA-slow volume EMA)/slow volume EMA.'),
  entry('pvt', 'Price Volume Trend', 'Volume', false, [], 'Cumulative volume*close-to-close percentage change in fractional units.'),
  entry('nvi', 'Negative Volume Index', 'Volume', false, [real('initial', 1000, 'Initial index', 0.0001, 1e9)], 'Compound close return only on bars with lower volume than the previous bar.'),
  entry('pvi', 'Positive Volume Index', 'Volume', false, [real('initial', 1000, 'Initial index', 0.0001, 1e9)], 'Compound close return only on bars with higher volume than the previous bar.'),
  entry('eom', 'Ease of Movement', 'Volume', false, [period('length', 14), real('divisor', 10000, 'Volume scale divisor', 0.0001, 1e12)], 'SMA of median-price movement divided by the volume/range box ratio.'),
  entry('historical_volatility', 'Historical Volatility', 'Volatility', false, [period('length', 10, 'Length', 2), real('annualPeriods', 365, 'Annualization factor', 1, 1e7), choice('resolutionKind', 'intraday', 'Native resolution category', ['intraday', 'one_day', 'other'])], 'Population deviation of log returns times 100*sqrt(365 for intraday/one-day, otherwise 365/7); custom annual factor is explicit.'),
  entry('close_to_close_volatility', 'Volatility Close-to-Close', 'Volatility', false, [period('length', 10, 'Length', 2), real('annualPeriods', 252, 'Trading days per year', 1, 1e7)], 'Sample standard deviation of log returns times 100*sqrt(annualPeriods).', [CATALOG, OVERRIDES]),
  entry('standard_deviation', 'Standard Deviation', 'Volatility', false, [period('length', 5), real('multiplier', 1, 'Deviation multiplier', 0, 1000), source()], 'Trailing population standard deviation multiplied by an explicit factor.'),
  entry('mass_index', 'Mass Index', 'Volatility', false, [period('emaLength', 9, 'EMA length'), period('length', 10, 'Sum length'), seed()], 'Trailing sum of EMA(range)/EMA(EMA(range)).'),
  entry('balance_of_power', 'Balance of Power', 'Momentum', false, [], '(close-open)/(high-low); zero-range values are undefined.'),
  entry('price_oscillator', 'Price Oscillator', 'Momentum', false, [period('fastLength', 10, 'Fast length'), period('slowLength', 21, 'Slow length'), source()], '100*(fast price SMA-slow price SMA)/slow price SMA.'),
  entry('alligator', 'Williams Alligator', 'Trend', true, [period('jawLength', 21, 'Jaw length'), period('teethLength', 13, 'Teeth length'), period('lipsLength', 8, 'Lips length'), period('jawOffset', 8, 'Jaw display offset', 0), period('teethOffset', 5, 'Teeth display offset', 0), period('lipsOffset', 3, 'Lips display offset', 0)], 'Wilder-smoothed median prices with three display-only forward offsets.'),
  entry('fractals', 'Williams Fractals', 'Trend', true, [period('leftBars', 2, 'Bars left'), period('rightBars', 2, 'Bars to confirm')], 'Native delayed 0/1 extrema flags, allowing up to four preceding weak/equal bars before a strict left window; separately emits price markers with knownAt.'),
  entry('average_price', 'Average Price', 'Price transforms', true, [], '(open+high+low+close)/4.', [PINE]),
  entry('median_price', 'Median Price', 'Price transforms', true, [], '(high+low)/2.', [PINE]),
  entry('typical_price', 'Typical Price', 'Price transforms', true, [], '(high+low+close)/3.', [PINE]),
  entry('high_low_52_week', '52 Week High/Low', 'Trend', true, [choice('highSource', 'close', 'High source', ['close', 'high']), choice('lowSource', 'close', 'Low source', ['close', 'low']), calendarParameter('interval', '60', 'Primary resolution', 'resolution'), calendarParameter('timezone', 'Etc/UTC', 'Symbol timezone', 'timezone'), dataParameter('asOf', 'Explicit observation cutoff UTC seconds', 'time', false), dataParameter('dailyBars', 'Daily OHLCV with availableAt', 'ObservedOHLCV[]', false)], 'Latest available daily extrema strictly after the native current-UTC-year day span with timezone offset correction; current horizontal-line snapshot, not rolling historical plots.', [CATALOG, OVERRIDES]),
  entry('chande_kroll', 'Chande Kroll Stop', 'Trend', true, [period('length', 10, 'ATR/extrema length'), period('stopLength', 9, 'Stop trailing length'), real('multiplier', 1, 'ATR multiplier', 0.01, 100)], 'Trailing extrema of high-minus-ATR and low-plus-ATR stops.', [HELP + '43000589105-chande-kroll-stop/', OVERRIDES]),
  entry('cmo', 'Chande Momentum Oscillator', 'Momentum', false, [period('length', 9), source()], '100*(sum(gains)-sum(losses))/(sum(gains)+sum(losses)).', [OPEN_ORACLE]),
  entry('connors_rsi', 'Connors RSI', 'Momentum', false, [period('rsiLength', 3, 'Price RSI'), period('streakLength', 2, 'Streak RSI'), period('rankLength', 100, 'Percent-rank length'), source()], 'Mean of price RSI, signed-streak RSI and one-bar ROC percentile among preceding bars.', [CATALOG]),
  entry('force_index', "Elder's Force Index", 'Volume', false, [period('length', 13), seed()], 'EMA(volume*(close-prevClose)).', [OPEN_ORACLE]),
  entry('ema_cross', 'EMA Cross', 'Moving averages', true, [period('fastLength', 9, 'Fast EMA'), period('slowLength', 26, 'Slow EMA'), source(), seed()], 'Two independent EMA curves and causal crossing events.', [PINE, OVERRIDES]),
  entry('ma_cross', 'MA Cross', 'Moving averages', true, [period('fastLength', 9, 'Fast SMA'), period('slowLength', 26, 'Slow SMA'), source()], 'Two SMA curves and causal crossing events.', [PINE, OVERRIDES]),
  entry('ma_ema_cross', 'MA with EMA Cross', 'Moving averages', true, [period('fastLength', 10, 'SMA length'), period('slowLength', 10, 'EMA length'), source(), seed()], 'SMA and EMA curves with causal crossing events.', [PINE, OVERRIDES]),
  entry('guppy', 'Guppy Multiple Moving Average', 'Moving averages', true, [source(), ...[3, 5, 8, 10, 12, 15, 30, 35, 40, 45, 50, 60].map((length, i) => period(`length${i + 1}`, length, `${i < 6 ? 'Trader' : 'Investor'} EMA ${i % 6 + 1}`)), seed()], 'Twelve independently parameterized EMA curves.', [PINE, OVERRIDES]),
  entry('moving_average_double', 'Moving Average Double', 'Moving averages', true, [period('fastLength', 14, 'First MA'), period('slowLength', 21, 'Second MA'), source(), choice('basisType', 'sma', 'Method', ['sma', 'ema', 'wma']), seed()], 'Two separately parameterized MA curves; this is not DEMA.', [PINE, OVERRIDES]),
  entry('moving_average_triple', 'Moving Average Triple', 'Moving averages', true, [period('shortLength', 14, 'First MA'), period('middleLength', 21, 'Second MA'), period('longLength', 35, 'Third MA'), source(), choice('basisType', 'sma', 'Method', ['sma', 'ema', 'wma']), seed()], 'Three separately parameterized MA curves; this is not TEMA.', [PINE, OVERRIDES]),
  entry('moving_average_multiple', 'Moving Average Multiple', 'Moving averages', true, [source(), choice('basisType', 'sma', 'Method', ['sma', 'ema', 'wma']), ...[14, 21, 35, 50, 100, 200].map((length, i) => period(`length${i + 1}`, length, `MA ${i + 1}`)), seed()], 'Six independently parameterized MA curves.', [PINE, OVERRIDES]),
  entry('moving_average_channel', 'Moving Average Channel', 'Moving averages', true, [period('length', 20, 'High MA length'), period('lowerLength', 20, 'Low MA length'), period('highOffset', 0, 'High display offset', 0), period('lowOffset', 0, 'Low display offset', 0), choice('basisType', 'sma', 'Basis MA', ['sma', 'ema']), seed()], 'Trailing high MA and low MA form a price channel.', [PINE, OVERRIDES]),
  entry('hamming', 'Moving Average Hamming', 'Moving averages', true, [period('length', 10), source()], 'Native asymmetric sine weights sin((N−j+1)*pi/(2*N)), j oldest to newest.', [CATALOG]),
  entry('majority_rule', 'Majority Rule', 'Momentum', false, [period('length', 14)], 'Percent of observed bars that close above their open within N bars.', [CATALOG]),
  entry('lsma', 'Least Squares Moving Average', 'Moving averages', true, [period('length', 25, 'Length', 2), source(), real('regressionOffset', 0, 'Regression position offset', -10000, 10000)], 'Least-squares fitted value at N−1−regressionOffset using only the trailing window.', [PINE]),
  entry('linear_regression_curve', 'Linear Regression Curve', 'Trend', true, [period('length', 9, 'Length', 2), source()], 'Trailing least-squares endpoint.', [PINE, OPEN_ORACLE]),
  entry('linear_regression_slope', 'Linear Regression Slope', 'Trend', false, [period('length', 14, 'Length', 2), source()], 'Slope of the trailing least-squares price line.', [PINE, OPEN_ORACLE]),
  entry('standard_error', 'Standard Error', 'Volatility', false, [period('length', 14, 'Length', 3), source()], 'Least-squares residual standard error sqrt(SSE/(N−2)).', [PINE]),
  entry('standard_error_bands', 'Standard Error Bands', 'Volatility', true, [period('length', 21, 'Length', 3), real('multiplier', 2, 'Residual error multiplier', 0, 100), period('averagingLength', 3, 'Averaging length'), choice('basisType', 'sma', 'Averaging method', ['sma', 'ema', 'wma']), source()], 'Trailing regression endpoint and residual-standard-error bands, each independently smoothed by the averaging length.', [CATALOG, OVERRIDES]),
  entry('rank_correlation', 'Rank Correlation Index', 'Momentum', false, [period('length', 12, 'Length', 2), source()], 'Classic 1−6*sum(rankDifference²)/(N*(N²−1)), fractional units with price ties assigned midranks.', [CATALOG]),
  entry('trend_strength_index', 'Trend Strength Index', 'Momentum', false, [period('length', 14, 'Length', 2), source()], 'Pearson correlation of trailing prices with chronological bar indices.', [CATALOG]),
  entry('vortex', 'Vortex Indicator', 'Trend', false, [period()], 'Sum(abs(high-prevLow)) and sum(abs(low-prevHigh)), each divided by trailing TR.', [OPEN_ORACLE]),
  entry('zero_trend_volatility', 'Volatility Zero Trend Close-to-Close', 'Volatility', false, [period('length', 10, 'Length', 2), real('annualPeriods', 252, 'Trading days per year', 1, 1e7), real('barSeconds', 0, 'Interval seconds (0 = observed elapsed time)', 0, 31557600)], 'Root-mean-square log return scaled by annual trading days and each observed elapsed interval.', [CATALOG, OVERRIDES]),
  entry('klinger', 'Klinger Oscillator', 'Volume', false, [period('fastLength', 34, 'Fast EMA'), period('slowLength', 55, 'Slow EMA'), period('signalLength', 13, 'Signal EMA'), choice('forceConvention', 'native_signed_volume', 'Volume-force convention', ['native_signed_volume', 'documented', 'tulip_abs']), seed()], 'Native default: two EMAs of hlc3-change signed volume; documented-range and Tulip-force variants are explicit extensions.', [HELP + '43000589157-klinger-oscillator/', OPEN_ORACLE]),
  entry('mcginley', 'McGinley Dynamic', 'Moving averages', true, [period('length', 14), source()], 'Previous mean plus price deviation divided by N*(price/previous mean)^4.', [HELP + '43000589175-mcginley-dynamic/', OVERRIDES]),
  entry('pivot_points', 'Pivot Points Standard', 'Trend', true, [choice('pivTimeFrame', 'auto', 'Pivots timeframe', ['auto', 'daily', 'weekly', 'monthly', 'yearly']), choice('pivotType', 'traditional', 'Pivot formula', ['traditional', 'fibonacci', 'woodie', 'classic', 'dm', 'camarilla', 'floor']), period('lookBack', 15, 'Periods retained'), choice('showHistoricalPivots', 'on', 'Historical periods', ['off', 'on']), calendarParameter('interval', '60', 'Primary resolution', 'resolution'), calendarParameter('timezone', 'Etc/UTC', 'Symbol timezone', 'timezone'), calendarParameter('session', null, 'Session for calendar boundaries', 'session'), dataParameter('asOf', 'Explicit observation cutoff UTC seconds', 'time', false), dataParameter('periodBars', 'Selected-period OHLCV with availability fields', 'ObservedPeriodOHLCV[]', false), calendarParameter('periodResolution', null, 'Resolution of periodBars', 'resolution')], 'Native Auto-selected period levels from available completed prior OHLC and current open; horizontal segment snapshots with explicit availability and period data.', [HELP + '43000521824-pivot-points-standard/', OVERRIDES]),
  entry('correlation', 'Correlation Coefficient', 'Comparison', false, [period('length', 20, 'Length', 2), source(), dataParameter('secondaryBars', 'Aligned comparison OHLCV', 'OHLCV[]')], 'Trailing Pearson correlation on exact timestamp intersections, without filling gaps.', [PINE, OVERRIDES]),
  entry('correlation_log', 'Correlation - Log', 'Comparison', false, [period('length', 25, 'Length', 2), source(), choice('logTransform', 'return', 'Explicit logarithm convention', ['price', 'return']), dataParameter('secondaryBars', 'Aligned comparison OHLCV', 'OHLCV[]')], 'Trailing Pearson correlation of log prices or log returns; positive-domain observations only.', [PINE, OVERRIDES]),
  entry('ratio', 'Ratio', 'Comparison', false, [source(), real('primaryMultiplier', 1, 'Primary multiplier', -1e9, 1e9), real('secondaryMultiplier', 1, 'Secondary multiplier', -1e9, 1e9), dataParameter('secondaryBars', 'Aligned denominator OHLCV', 'OHLCV[]')], 'Primary price divided by exactly time-aligned secondary price.', [OVERRIDES]),
  entry('spread', 'Spread', 'Comparison', false, [source(), real('primaryMultiplier', 1, 'Primary multiplier', -1e9, 1e9), real('secondaryMultiplier', 1, 'Secondary multiplier', -1e9, 1e9), dataParameter('secondaryBars', 'Aligned secondary OHLCV', 'OHLCV[]')], 'Scaled primary price minus scaled secondary price on exact timestamps.', [OVERRIDES]),
  entry('advance_decline', 'Advance/Decline', 'Breadth', false, [period('length', 10), choice('breadthMode', 'bars', 'Explicit breadth formula', ['bars', 'net', 'cumulative', 'ratio', 'normalized_cumulative']), choice('barDirection', 'body', 'Bar direction convention', ['body', 'close_change']), dataParameter('breadth', 'Optional dated market advance/decline counts', 'Breadth[]', false)], 'Default trailing advancing-bar / declining-bar ratio; separate explicit market-breadth extensions require counts.', [HELP + '43000644914-advance-decline-ratio-bars/', OVERRIDES]),
  entry('net_volume', 'Net Volume', 'Volume', false, [choice('flowMode', 'bar_change', 'Explicit volume convention', ['bar_change', 'observed_flow']), dataParameter('volumeFlow', 'Optional observed up/down volume', 'VolumeFlow[]', false)], 'Native default is close-change signed bar volume; observed directional-flow extension requires explicit records.', [HELP + '43000589192-net-volume/']),
  ...['fixed', 'visible'].map(kind => entry(`volume_profile_${kind}`, `Volume Profile ${kind === 'fixed' ? 'Fixed' : 'Visible'} Range`, 'Volume profile', true, [dataParameter('trades', 'Observed price-level trades', 'Trade[]', false), dataParameter('lowerBars', 'Explicit lower-timeframe OHLCV', 'OHLCV[]', false), choice('allocationMethod', 'observed_trades', 'Price distribution', ['observed_trades', 'uniform_range']), choice('directionMethod', 'body', 'Lower-bar direction', ['body', 'native_folded']), dataParameter('tickSize', 'Provider tick size', 'positiveNumber'), dataParameter('rangeFrom', 'Range start UTC seconds', 'time'), dataParameter('rangeTo', 'Range end UTC seconds', 'time'), choice('gridConvention', 'inclusive_tick_grid', 'Profile grid convention', ['inclusive_tick_grid', 'native_v33']), choice('rangeEndMode', 'timestamp', 'Range end convention', ['timestamp', 'chart_bar']), dataParameter('chartInterval', 'Explicit primary chart interval', 'resolution', false), dataParameter('observedAsOf', 'Explicit available-through UTC seconds', 'time', false), period('rowSize', 24, 'Row count / ticks per row'), choice('rowsLayout', 'number_of_rows', 'Rows layout', ['number_of_rows', 'ticks_per_row']), real('valueAreaPercent', 70, 'Value area volume %', 0, 100), choice('volumeMode', 'up_down', 'Volume display', ['up_down', 'total', 'delta']), choice('valueAreaMethod', 'documented_no_overshoot', 'Value area convention', ['documented_no_overshoot', 'include_to_target', 'native_v33_absolute_0_01']), choice('pocTie', 'lower', 'POC tie convention', ['lower', 'higher', 'closest_midpoint'])], 'Observed trades on an explicit grid, or explicitly selected lower-OHLCV overlap estimates; POC and contiguous value area retain declared conventions.', [HELP + '43000502040-volume-profile-indicators-basic-concepts/', OVERRIDES])),
  entry('asi', 'Accumulative Swing Index', 'Momentum', false, [real('limitMove', 10, 'Limit move value', 0.1, 100000), choice('zeroRangePolicy', 'zero', 'Zero-range convention', ['undefined', 'zero'])], 'Cumulative Wilder swing score from consecutive candle bodies, weighted true range and limit move.', [QUADCODE + 'trend/accumulative_swing_index.lua', OVERRIDES]),
  entry('chop_zone', 'Chop Zone', 'Trend', false, [period('rangeLength', 30, 'Price range length'), period('length', 34, 'EMA length'), choice('angleRounding', 'integer', 'Published angle rounding', ['integer', 'two_decimals', 'none']), choice('showAngle', 'off', 'Show angle diagnostic', ['off', 'on']), seed()], 'Range-normalized EMA angle categorized into nine colored zones; published rounding convention is explicit.', [QUADCODE + 'trend/chop_zone.lua', HELP + '43000589111-chop-zone/']),
  entry('zigzag', 'Zig Zag', 'Trend', true, [period('depth', 10, 'Total pivot legs (ceil(depth/2) per side)', 2), real('deviation', 5, 'Reversal percentage', 0.001, 100), choice('projectedPivots', 'off', 'Projected pivots', ['off', 'on'])], 'Asymmetric-tie pivots confirmed after ceil(depth/2), strict absolute change divided by new pivot price, replaceable last endpoint and knownAt geometry.', [HELP + '43000591664-zigzag-indicator/', 'https://www.tradingview.com/pine-script-docs/v4/essential/drawings/']),
  entry('ohlc_volatility', 'Volatility O-H-L-C', 'Volatility', false, [period('length', 10), real('marketClosedPercentage', 0, 'Market closed fraction', 0, 0.999), real('daysPerYear', 252, 'Trading days per year', 1, 366), real('barSeconds', 0, 'Resolution seconds (0 = verify regular spacing)', 0, 31557600)], 'Per-elapsed-time annualized Garman-Klass variance; positive market-closed fraction adds 0.12 overnight variance and 0.88 intraday variance with duration weights.', ['https://www.tradesviz.com/tradingview-indicators/', OVERRIDES]),
  entry('volatility_index', 'Volatility Index', 'Trend', true, [period('length', 10), real('multiplier', 3, 'ATR multiplier', 0.001, 1000), choice('smoothing', 'rma', 'ATR method', ['rma', 'ema'])], 'Prior-period Wilder stop-and-reverse threshold, close extrema since direction change, with explicit native initialization and repeated-close handling.', [OVERRIDES]),
];

// Explicit name alignment identifies a candidate implementation; it does not assert original parity.
const officialMapping = {
  sma: ['moving-average'], ema: ['moving-average-exponential'], wma: ['moving-average-weighted'], rma: ['smoothed-moving-average'],
  hma: ['hull-moving-average'], dema: ['double-ema'], tema: ['triple-ema'], alma: ['arnaud-legoux-moving-average'], vwma: ['vwma'], moving_average_adaptive: ['moving-average-adaptive'],
  rsi: ['relative-strength-index'], macd: ['macd'], bollinger: ['bollinger-bands'], bb_percent_b: ['bollinger-bands-percent-b'], bb_width: ['bollinger-bands-width'], atr: ['average-true-range'],
  stochastic: ['stochastic'], stoch_rsi: ['stochastic-rsi'], cci: ['commodity-channel-index'], adx: ['average-directional-index'], dmi: ['directional-movement'], roc: ['rate-of-change'], momentum: ['momentum'],
  obv: ['on-balance-volume'], mfi: ['money-flow-index'], vwap: ['vwap'], donchian: ['donchian-channels', 'price-channel'], ichimoku: ['ichimoku-cloud'], supertrend: ['supertrend'],
  awesome_oscillator: ['awesome-oscillator'], accelerator: ['accelerator-oscillator'], cmf: ['chaikin-money-flow'], adl: ['accumulation-distribution'], chaikin_oscillator: ['chaikin-oscillator'], chaikin_volatility: ['chaikin-volatility'], choppiness: ['choppiness-index'],
  williams_r: ['williams-percent-r'], aroon: ['aroon'], ultimate_oscillator: ['ultimate-oscillator'], tsi: ['true-strength-indicator'], trix: ['trix'], dpo: ['detrended-price-oscillator'], keltner: ['keltner-channels'], envelopes: ['envelopes'],
  fisher_transform: ['fisher-transform'], parabolic_sar: ['parabolic-sar'], coppock: ['coppock-curve'], kst: ['know-sure-thing'], smi_ergodic: ['smi-ergodic-indicator-oscillator'], relative_vigor: ['relative-vigor-index'], relative_volatility: ['relative-volatility-index'],
  volume: ['volume'], volume_oscillator: ['volume-oscillator'], pvt: ['price-volume-trend'], eom: ['ease-of-movement'], historical_volatility: ['historical-volatility'], close_to_close_volatility: ['volatility-close-to-close'], standard_deviation: ['standard-deviation'], mass_index: ['mass-index'], balance_of_power: ['balance-of-power'],
  price_oscillator: ['price-oscillator'], alligator: ['williams-alligator'], fractals: ['williams-fractal'], average_price: ['average-price'], median_price: ['median-price'], typical_price: ['typical-price'], high_low_52_week: ['52-week-high-low'],
  chande_kroll: ['chande-kroll-stop'], cmo: ['chande-momentum-oscillator'], connors_rsi: ['connors-rsi'], force_index: ['elder-s-force-index'], ema_cross: ['ema-cross'], ma_cross: ['ma-cross'], ma_ema_cross: ['ma-with-ema-cross'], guppy: ['guppy-multiple-moving-average'],
  moving_average_double: ['moving-average-double'], moving_average_triple: ['moving-average-triple'], moving_average_multiple: ['moving-average-multiple'], moving_average_channel: ['moving-average-channel'], hamming: ['moving-average-hamming'], majority_rule: ['majority-rule'],
  lsma: ['least-squares-moving-average'], linear_regression_curve: ['linear-regression-curve'], linear_regression_slope: ['linear-regression-slope'], standard_error: ['standard-error'], standard_error_bands: ['standard-error-bands'], rank_correlation: ['rank-correlation-index'], trend_strength_index: ['trend-strength-index'], vortex: ['vortex-indicator'], zero_trend_volatility: ['volatility-zero-trend-close-to-close'],
  klinger: ['klinger-oscillator'], mcginley: ['mcginley-dynamic'], pivot_points: ['pivot-points-standard'],
  correlation: ['correlation-coefficient'], correlation_log: ['correlation-log'], ratio: ['ratio'], spread: ['spread'], advance_decline: ['advance-decline'], net_volume: ['net-volume'], volume_profile_fixed: ['volume-profile-fixed-range'], volume_profile_visible: ['volume-profile-visible-range'],
  asi: ['accumulative-swing-index'], chop_zone: ['chop-zone'], zigzag: ['zig-zag'],
  ohlc_volatility: ['volatility-o-h-l-c'],
  volatility_index: ['volatility-index'],
};
for (const definition of INDICATORS) {
  definition.officialIds = (officialMapping[definition.id] ?? []).map(id => `indicator.${id}`);
  definition.validation.defaultsAndWarmup = 'NOT_CALIBRATED';
  definition.implementationStatus = 'IMPLEMENTED_CANDIDATE';
  definition.formulaReferenceStatus = 'PUBLIC_FORMULA_CANDIDATE';
  const required = definition.parameters.filter(parameter => parameter.required);
  if (definition.id === 'high_low_52_week') definition.dataRequirements = [{ key: 'dailyBars', schema: 'ObservedOHLCV[]', required: true, unlessPrimaryInterval: '1D' }];
  if (definition.id === 'pivot_points') definition.dataRequirements = [{ key: 'periodBars', schema: 'ObservedPeriodOHLCV[]', required: true }, { key: 'periodResolution', schema: 'resolution', required: true }];
  if (required.length) definition.dataRequirements = required.map(parameter => ({ key: parameter.key, schema: parameter.dataType, required: true }));
  if (definition.id.startsWith('volume_profile_')) definition.inputAlternatives = [{ allocationMethod: 'observed_trades', requiredInputs: ['trades'] }, { allocationMethod: 'uniform_range', requiredInputs: ['lowerBars'] }];
  if (definition.officialIds.length) definition.sourceUrls = [...new Set(definition.sourceUrls.concat(CATALOG))];
}
// Runtime v33 input metadata captured in the controlled official-reference fixture.
for (const [id, key, bounds] of [['pivot_points', 'lookBack', { max: 5000 }], ['rsi', 'length', { max: 2000 }], ['atr', 'length', { max: 2000 }], ['macd', 'fastLength', { max: 2000 }], ['macd', 'slowLength', { max: 2000 }], ['macd', 'signalLength', { max: 50 }], ['bollinger', 'multiplier', { min: 0.001, max: 50 }]]) Object.assign(INDICATORS.find(definition => definition.id === id).parameters.find(parameter => parameter.key === key), bounds);

/** Real study implementations whose default contract requires explicit additional data. */
export const DATA_DEPENDENT_INDICATORS = [
  { id: 'indicator.52-week-high-low', name: '52 Week High/Low', requiredInputs: ['daily source and availability times, unless primary interval is 1D'], reason: 'Intraday closes cannot replace native daily source values.' },
  { id: 'indicator.pivot-points-standard', name: 'Pivot Points Standard', requiredInputs: ['Auto-selected period bars, resolution tag and availability times'], reason: 'The native study uses a separate selected-period OHLC source, not an implicit UTC aggregation.' },
  { id: 'indicator.correlation-coefficient', name: 'Correlation Coefficient', requiredInputs: ['second-symbol price series', 'timestamp alignment policy'], reason: 'A comparison symbol must be supplied and aligned without forward filling unknown observations.' },
  { id: 'indicator.correlation-log', name: 'Correlation - Log', requiredInputs: ['positive second-symbol prices', 'timestamp alignment policy'], reason: 'A second series and valid log-price domain are required.' },
  { id: 'indicator.ratio', name: 'Ratio', requiredInputs: ['second-symbol price series'], reason: 'The denominator symbol is not supplied by single-symbol OHLCV.' },
  { id: 'indicator.spread', name: 'Spread', requiredInputs: ['second-symbol price series', 'symbol units and multipliers'], reason: 'Two aligned symbols and explicit units are required.' },
  { id: 'indicator.volume-profile-fixed-range', name: 'Volume Profile Fixed Range', requiredInputs: ['either explicit trades or explicitly selected lower OHLCV estimate', 'provider tick grid', 'explicit selected range'], reason: 'An OHLCV bar does not reveal the price-level distribution of its total volume.' },
  { id: 'indicator.volume-profile-visible-range', name: 'Volume Profile Visible Range', requiredInputs: ['either explicit trades or explicitly selected lower OHLCV estimate', 'provider tick grid', 'visible viewport range'], reason: 'Accurate profile calculation depends on both the volume source and viewport.' },
].map(item => {
  const definition = INDICATORS.find(candidate => candidate.officialIds.includes(item.id));
  return { ...item, registryId: definition?.id, dataRequirements: definition?.dataRequirements, implementationStatus: definition ? 'IMPLEMENTED_CANDIDATE_DATA_REQUIRED' : 'DATA_DEPENDENT_NOT_IMPLEMENTED', acceptanceStatus: 'NOT_RUN', sourceUrls: definition?.sourceUrls ?? [CATALOG] };
}).filter(item => item.dataRequirements?.length);

const definitions = new Map(INDICATORS.map(item => [item.id, item]));
const aliases = { bb: 'bollinger', bollinger_bands: 'bollinger', stoch: 'stochastic', stochrsi: 'stoch_rsi', donchian_channels: 'donchian', psar: 'parabolic_sar', accumulation_distribution: 'adl', ao: 'awesome_oscillator', smma: 'rma', rvi: 'relative_vigor', hv: 'historical_volatility', williams: 'williams_r' };
const officialAliases = new Map(INDICATORS.flatMap(definition => definition.officialIds.map(id => [id, definition.id])));
for (const [id, defaultLength] of [['sma', 9], ['ema', 9], ['rsi', 14], ['obv', 9]]) {
  const definition = definitions.get(id);
  definition.parameters.push(choice('smoothingType', 'sma', 'Smoothing line', ['sma', 'ema', 'wma']), period('smoothingLength', defaultLength, 'Smoothing length'), choice('showSmoothing', 'off', 'Show hidden smoothing plot', ['off', 'on']));
}
// Scoped evidence from v33 controlled synthetic captures; these are not full feature-equivalence claims.
const nativeStaticObserved = ["sma","ema","rsi","macd","atr","bollinger","asi","chop_zone","ohlc_volatility","volatility_index","advance_decline","net_volume","correlation_log","alma","hma","bb_width","chande_kroll","connors_rsi","dpo","standard_error","standard_error_bands","historical_volatility","close_to_close_volatility","zero_trend_volatility","keltner","klinger","mass_index","mcginley","moving_average_adaptive","hamming","price_oscillator","rank_correlation","dmi","adx","ema_cross","ma_cross","ma_ema_cross","relative_vigor","relative_volatility","trix","tema","tsi","smi_ergodic","rma","volume_oscillator","alligator","ichimoku","supertrend","parabolic_sar","fractals","guppy","chaikin_volatility","obv","pvt","zigzag","accelerator","choppiness","standard_deviation","moving_average_channel"];
const nativeAvailableHistoryMatches = ["advance_decline","alma","aroon","average_price","awesome_oscillator","balance_of_power","bollinger","bb_percent_b","bb_width","cmf","cmo","chop_zone","choppiness","cci","connors_rsi","coppock","correlation","correlation_log","dpo","donchian","eom","envelopes","historical_volatility","hma","kst","lsma","linear_regression_curve","linear_regression_slope","ma_cross","median_price","momentum","mfi","sma","moving_average_channel","wma","moving_average_double","moving_average_triple","hamming","moving_average_multiple","majority_rule","net_volume","price_oscillator","rank_correlation","roc","ratio","standard_error","standard_deviation","stochastic","spread","trend_strength_index","typical_price","ultimate_oscillator","close_to_close_volatility","zero_trend_volatility","ohlc_volatility","vwap","vwma","vortex","volume","williams_r","fractals"];
const nativeWindowMatches = ["accelerator","adl","asi","adx","atr","chaikin_oscillator","chaikin_volatility","chande_kroll","dmi","dema","force_index","ema_cross","fisher_transform","guppy","ichimoku","keltner","klinger","ma_ema_cross","mass_index","mcginley","macd","ema","moving_average_adaptive","obv","parabolic_sar","pvt","rsi","relative_vigor","relative_volatility","standard_error_bands","smi_ergodic","rma","stoch_rsi","supertrend","trix","tema","tsi","volatility_index","volume_oscillator","alligator"];
for (const definition of INDICATORS) {
  if (nativeStaticObserved.includes(definition.id)) definition.formulaReferenceStatus = 'NATIVE_STATIC_DEFINITION_OBSERVED';
  if (nativeAvailableHistoryMatches.includes(definition.id)) definition.validation.nativeDefaultFixture = '300_ROWS_AVAILABLE_HISTORY_MATCH_ALTERNATE_SETTINGS_NOT_RUN';
  if (nativeWindowMatches.includes(definition.id)) definition.validation.nativeDefaultFixture = '300_ROWS_DECLARED_NATIVE_CONTEXT_MATCH_FULL_DISPATCH_NOT_RUN';
  if (definition.id === 'chop_zone') definition.validation.nativeDefaultFixture = 'CONSTANT_PLOT_MATCH_COLORS_NOT_EXPORTED';
  if (definition.id === 'zigzag') definition.validation.nativeDefaultFixture = '6_DEFAULT_PIVOT_ANCHORS_MATCH_CONFIRMATION_AND_REVISIONS_NOT_RUN';
  if (definition.id.startsWith('volume_profile_')) definition.validation.nativeDefaultFixture = 'NON_SERIES_GRAPHICS_ORACLE_OBSERVED_NATIVE_LAYOUT_NOT_CALIBRATED';
  if (['high_low_52_week', 'pivot_points'].includes(definition.id)) { definition.formulaReferenceStatus = 'NATIVE_STATIC_NON_SERIES_DEFINITION_OBSERVED'; definition.validation.nativeDefaultFixture = 'NON_SERIES_GRAPHICS_ORACLE_MATCH_DEFAULT_UTC_24X7_EXPLICIT_DATA'; }
}
function requiredData(key) {
  const error = new Error(`DATA_REQUIRED: Provide explicit ${key}; no synthetic or forward-filled substitute is used`);
  error.name = 'IndicatorDataRequiredError';
  error.code = 'DATA_REQUIRED';
  error.parameter = key;
  return error;
}
const valid = value => typeof value === 'number' && Number.isFinite(value);
const empty = length => Array(length).fill(null);
const div = (numerator, denominator) => {
  if (numerator === null || numerator === undefined || denominator === null || denominator === undefined || denominator === 0) return null;
  if (!valid(numerator) || !valid(denominator)) throw new RangeError('Indicator arithmetic produced a non-finite intermediate value');
  const result = numerator / denominator;
  if (!valid(result)) throw new RangeError('Indicator division produced a non-finite value');
  return result;
};
const combine = (a, b, fn) => a.map((value, i) => {
  if (!valid(value) || !valid(b[i])) return null;
  const result = fn(value, b[i], i);
  if (result !== null && !valid(result)) throw new RangeError('Indicator arithmetic produced a non-finite value');
  return result;
});
const changes = (values, length = 1) => values.map((value, i) => i >= length && valid(value) && valid(values[i - length]) ? value - values[i - length] : null);
const pctChanges = (values, length = 1) => values.map((value, i) => i >= length && valid(value) && valid(values[i - length]) ? div(100 * (value - values[i - length]), values[i - length]) : null);

function validateBars(bars) {
  if (!Array.isArray(bars)) throw new TypeError('bars must be an array');
  let previous = -Infinity;
  for (let i = 0; i < bars.length; i += 1) {
    const bar = bars[i];
    if (!bar || typeof bar !== 'object') throw new TypeError(`bars[${i}] must be an OHLCV object`);
    if (!Number.isSafeInteger(bar.time) || Math.abs(bar.time) >= 1e11) throw new RangeError(`bars[${i}].time must be a signed safe UTC timestamp in seconds with absolute value below 1e11, not milliseconds`);
    if (bar.time <= previous) throw new RangeError(`bars[${i}].time must be strictly increasing; duplicate or unsorted time`);
    for (const key of ['open', 'high', 'low', 'close']) if (!valid(bar[key])) throw new TypeError(`bars[${i}].${key} must be a finite number`);
    if (bar.high < Math.max(bar.open, bar.close, bar.low) || bar.low > Math.min(bar.open, bar.close, bar.high)) throw new RangeError(`bars[${i}] has inconsistent OHLC bounds`);
    if (bar.volume !== undefined && bar.volume !== null && (!valid(bar.volume) || bar.volume < 0)) throw new RangeError(`bars[${i}].volume must be a finite nonnegative number when supplied`);
    previous = bar.time;
  }
}

function parametersFor(definition, params) {
  if (!params || typeof params !== 'object' || Array.isArray(params)) throw new TypeError('params must be an object');
  const output = {};
  if (definition.id.startsWith('volume_profile_')) {
    const hasTrades = params.trades !== null && params.trades !== undefined;
    const hasLower = params.lowerBars !== null && params.lowerBars !== undefined;
    if (hasTrades && hasLower) throw new RangeError('Profile inputs are mutually exclusive: supply trades or lowerBars, never both');
    if (!hasTrades && !hasLower) throw requiredData('trades or explicitly selected lowerBars');
    if (hasLower && params.allocationMethod !== 'uniform_range') throw new RangeError('lowerBars requires explicit allocationMethod=uniform_range; no distribution estimate is inferred');
    if (hasTrades && params.allocationMethod !== undefined && params.allocationMethod !== 'observed_trades') throw new RangeError('trades requires allocationMethod=observed_trades');
    if (hasTrades && params.directionMethod !== undefined && params.directionMethod !== 'body') throw new RangeError('directionMethod applies only to lowerBars; observed trade directions are not inferred');
  }
  const allowed = new Set(definition.parameters.map(item => item.key).concat('offset', 'calculationContext'));
  for (const key of Object.keys(params)) if (!allowed.has(key)) throw new RangeError(`Unknown ${definition.id} parameter: ${key}`);
  for (const item of definition.parameters) {
    const value = params[item.key] === undefined ? item.default : params[item.key];
    if (item.dataType) {
      if (item.required && (value === null || value === undefined)) throw requiredData(item.key);
    } else if (item.options) {
      if (!item.options.includes(value)) throw new RangeError(`${item.key} must be one of ${item.options.join(', ')}`);
    } else if (!valid(value) || (item.integer && !Number.isInteger(value)) || value < item.min || value > item.max) {
      throw new RangeError(`${item.key} must be ${item.integer ? 'an integer' : 'a number'} in [${item.min}, ${item.max}]`);
    }
    output[item.key] = value;
  }
  if (definition.id.startsWith('volume_profile_')) {
    if (output.gridConvention === 'native_v33') {
      if (output.allocationMethod !== 'uniform_range') throw new RangeError('native_v33 grid requires explicit lowerBars with allocationMethod=uniform_range; observed trades remain a separate distribution');
      if (params.directionMethod === undefined) output.directionMethod = 'native_folded';
      if (params.pocTie === undefined) output.pocTie = 'closest_midpoint';
    }
    if (output.observedAsOf !== null && (!Number.isSafeInteger(output.observedAsOf) || Math.abs(output.observedAsOf) >= 1e11)) throw new RangeError('observedAsOf must be explicit UTC seconds, not milliseconds');
    if (output.chartInterval !== null) {
      const interval = parseResolution(output.chartInterval);
      if (output.rangeEndMode === 'chart_bar' && ['M', 'T'].includes(interval.unit)) throw new RangeError('chart_bar requires a fixed chartInterval in minutes/S/D/W; monthly or tick intervals require an explicit provider bar-end contract');
    }
    if (output.rangeEndMode === 'chart_bar') {
      if (output.chartInterval === null) throw requiredData('chartInterval for chart_bar end');
      if (output.observedAsOf === null) throw requiredData('observedAsOf for chart_bar end');
    }
  }
  if (params.offset !== undefined) {
    if (!Number.isInteger(params.offset) || Math.abs(params.offset) > 10000) throw new RangeError('offset must be an integer in [-10000, 10000]');
    output.offset = params.offset;
  }
  if (params.calculationContext !== undefined) {
    const context = params.calculationContext;
    if (!context || typeof context !== 'object' || Array.isArray(context) || !['available_history', 'native_window'].includes(context.mode)) throw new RangeError('calculationContext requires mode available_history or native_window');
    for (const key of Object.keys(context)) if (!['mode', 'fromTime'].includes(key)) throw new RangeError(`Unknown calculationContext field: ${key}`);
    if (context.mode === 'native_window' && (!Number.isSafeInteger(context.fromTime) || Math.abs(context.fromTime) >= 1e11)) throw new RangeError('native_window requires an explicit primary fromTime in UTC seconds');
    output.calculationContext = { ...context };
  }
  if (definition.id === 'parabolic_sar' && output.maximum < output.start) throw new RangeError('maximum must be at least start');
  if (definition.id === 'ultimate_oscillator' && !(output.shortLength <= output.middleLength && output.middleLength <= output.longLength)) throw new RangeError('shortLength <= middleLength <= longLength is required');
  return output;
}

function priceSource(bars, name = 'close') {
  return bars.map(bar => name === 'hl2' ? bar.high / 2 + bar.low / 2 : name === 'hlc3' ? bar.high / 3 + bar.low / 3 + bar.close / 3 : name === 'ohlc4' ? bar.open / 4 + bar.high / 4 + bar.low / 4 + bar.close / 4 : bar[name]);
}

function rollingSum(values, length) {
  const output = empty(values.length);
  let sum = 0;
  let count = 0;
  for (let i = 0; i < values.length; i += 1) {
    if (valid(values[i])) { sum += values[i]; count += 1; }
    if (i >= length && valid(values[i - length])) { sum -= values[i - length]; count -= 1; }
    if (!valid(sum)) throw new RangeError('Rolling sum produced a non-finite value; input magnitude exceeds numeric range');
    if (i >= length - 1 && count === length) output[i] = sum;
  }
  return output;
}

// Native St.sum initializes missing derived terms to zero; used only where that explicit study convention applies.
function sumInitialized(values, length) {
  let sum = 0;
  return values.map((value, i) => {
    sum += valid(value) ? value : 0;
    if (i >= length) sum -= valid(values[i - length]) ? values[i - length] : 0;
    if (!valid(sum)) throw new RangeError('Initialized sum exceeded the finite numeric range');
    return sum;
  });
}

const sma = (values, length) => rollingSum(values, length).map(value => valid(value) ? value / length : null);

function exponential(values, length, alpha, initialization = 'sma') {
  const output = empty(values.length);
  let state = null;
  let seedSum = 0;
  let run = 0;
  for (let i = 0; i < values.length; i += 1) {
    const value = values[i];
    if (!valid(value)) { state = null; seedSum = 0; run = 0; continue; }
    run += 1;
    if (initialization === 'first') state = state === null ? value : alpha * value + (1 - alpha) * state;
    else if (state === null) {
      seedSum += value;
      if (run === length) state = seedSum / length;
    } else state = alpha * value + (1 - alpha) * state;
    if (run >= length) output[i] = state;
  }
  return output;
}

const ema = (values, length, initialization = 'sma') => exponential(values, length, 2 / (length + 1), initialization);
const rma = (values, length) => exponential(values, length, 1 / length);

function wma(values, length) {
  const output = empty(values.length);
  let sum = 0;
  let weighted = 0;
  let run = 0;
  const denominator = length * (length + 1) / 2;
  for (let i = 0; i < values.length; i += 1) {
    if (!valid(values[i])) { sum = 0; weighted = 0; run = 0; continue; }
    if (run < length) { run += 1; sum += values[i]; weighted += run * values[i]; }
    else { weighted += length * values[i] - sum; sum += values[i] - values[i - length]; }
    if (run >= length) output[i] = weighted / denominator;
  }
  return output;
}

function extrema(values, length, highest) {
  const output = empty(values.length);
  const deque = [];
  let head = 0;
  let run = 0;
  for (let i = 0; i < values.length; i += 1) {
    if (!valid(values[i])) { deque.length = 0; head = 0; run = 0; continue; }
    run += 1;
    while (head < deque.length && deque[head] <= i - length) head += 1;
    while (deque.length > head && (highest ? values[deque.at(-1)] <= values[i] : values[deque.at(-1)] >= values[i])) deque.pop();
    deque.push(i);
    if (run >= length) output[i] = values[deque[head]];
    if (head > 4096) { deque.splice(0, head); head = 0; }
  }
  return output;
}

function deviation(values, length, absolute = false) {
  const output = empty(values.length);
  const means = sma(values, length);
  for (let i = length - 1; i < values.length; i += 1) {
    if (!valid(means[i])) continue;
    let sum = 0;
    for (let j = i - length + 1; j <= i; j += 1) sum += absolute ? Math.abs(values[j] - means[i]) : (values[j] - means[i]) ** 2;
    output[i] = absolute ? sum / length : Math.sqrt(sum / length);
  }
  return output;
}

function volumeWeighted(values, volume, length) {
  const weighted = combine(values, volume, (price, amount) => price * amount);
  return combine(rollingSum(weighted, length), rollingSum(volume, length), (sum, amount) => div(sum, amount));
}

function movingAverage(values, length, type, initialization = 'sma', volume = []) {
  if (type === 'sma') return sma(values, length);
  if (type === 'ema') return ema(values, length, initialization);
  if (type === 'wma') return wma(values, length);
  if (type === 'rma') return rma(values, length);
  if (type === 'vwma') return volumeWeighted(values, volume, length);
  throw new RangeError(`Unsupported MA type: ${type}`);
}

function trueRange(bars, firstRange = true) {
  return bars.map((bar, i) => {
    const result = i === 0 ? firstRange ? bar.high - bar.low : null : Math.max(bar.high - bar.low, Math.abs(bar.high - bars[i - 1].close), Math.abs(bar.low - bars[i - 1].close));
    if (result !== null && !valid(result)) throw new RangeError('True range produced a non-finite value; input magnitude exceeds numeric range');
    return result;
  });
}

function relativeStrength(values, length) {
  const delta = changes(values);
  const gains = rma(delta.map(value => valid(value) ? Math.max(value, 0) : null), length);
  const losses = rma(delta.map(value => valid(value) ? Math.max(-value, 0) : null), length);
  return combine(gains, losses, (gain, loss) => loss === 0 ? 100 : gain === 0 ? 0 : 100 - 100 / (1 + gain / loss));
}

function directional(bars, length, adxLength, initialMoveZero = false) {
  const up = empty(bars.length);
  const down = empty(bars.length);
  if (initialMoveZero && bars.length) { up[0] = 0; down[0] = 0; }
  for (let i = 1; i < bars.length; i += 1) {
    const highChange = bars[i].high - bars[i - 1].high;
    const lowChange = bars[i - 1].low - bars[i].low;
    up[i] = highChange > lowChange && highChange > 0 ? highChange : 0;
    down[i] = lowChange > highChange && lowChange > 0 ? lowChange : 0;
  }
  const tr = rma(trueRange(bars, false), length);
  const plus = combine(rma(up, length), tr, (value, range) => div(100 * value, range));
  const minus = combine(rma(down, length), tr, (value, range) => div(100 * value, range));
  const dx = combine(plus, minus, (a, b) => a + b === 0 ? 0 : 100 * Math.abs(a - b) / (a + b));
  return { plus, minus, dx, adx: rma(dx, adxLength) };
}

function accumulate(values) {
  let total = 0;
  let known = true;
  return values.map(value => {
    if (!valid(value)) known = false;
    if (!known) return null;
    total += value;
    return total;
  });
}

function closeLocationVolume(bars, volume) {
  return bars.map((bar, i) => !valid(volume[i]) ? null : bar.high === bar.low ? 0 : (2 * bar.close - bar.high - bar.low) / (bar.high - bar.low) * volume[i]);
}

const swma = values => values.map((value, i) => i >= 3 && values.slice(i - 3, i + 1).every(valid) ? (values[i - 3] + 2 * values[i - 2] + 2 * values[i - 1] + value) / 6 : null);

function sourceFingerprint(bars) {
  // Stable non-cryptographic identification, not a security or authenticity hash.
  let hash = 2166136261;
  for (const bar of bars) {
    const part = JSON.stringify([bar.time, bar.open, bar.high, bar.low, bar.close, bar.volume ?? null]);
    for (let i = 0; i < part.length; i += 1) { hash ^= part.charCodeAt(i); hash = Math.imul(hash, 16777619); }
  }
  return `fnv1a32:${(hash >>> 0).toString(16).padStart(8, '0')}`;
}

const line = (name, data, warmup = 0, options = {}) => ({ name, data, warmup, type: 'line', ...options });

function calculate(definition, bars, p, warnings) {
  const id = definition.id;
  const x = priceSource(bars, p.source);
  const h = priceSource(bars, 'high');
  const l = priceSource(bars, 'low');
  const c = priceSource(bars, 'close');
  const volume = bars.map(bar => valid(bar.volume) ? bar.volume : null);
  const n = p.length;
  const usesVolume = ['vwma', 'obv', 'mfi', 'vwap', 'cmf', 'adl', 'chaikin_oscillator', 'volume', 'volume_oscillator', 'pvt', 'nvi', 'pvi', 'eom', 'force_index', 'klinger'].includes(id) || p.basisType === 'vwma';
  if (usesVolume && volume.some(value => value === null)) warnings.add('MISSING_VOLUME: Unknown volume is retained; cumulative studies stay unknown after a gap until an explicit reset anchor.');
  if (p.seed === 'first') warnings.add('EMA_FIRST_SEED: Recurrence begins at the first available value; output still hides the declared warmup.');
  if (p.seed === 'sma' && ['ema', 'dema', 'tema', 'macd', 'tsi', 'trix', 'keltner', 'smi', 'smi_ergodic'].includes(id)) warnings.add('EMA_CONTEXT_NOT_CALIBRATED_FOR_ALL_SETTINGS: SMA initialization matches the observed native primitive; chart-window depth/default setting combinations have only scoped fixture verification.');
  if (['rsi', 'stoch_rsi', 'mfi', 'cci', 'williams_r', 'stochastic', 'bb_percent_b', 'bb_width', 'vwap', 'vwma', 'cmf', 'roc', 'volume_oscillator', 'price_oscillator', 'eom', 'historical_volatility', 'choppiness', 'relative_volatility', 'smi', 'tsi', 'smi_ergodic', 'relative_vigor', 'balance_of_power', 'pvt', 'nvi', 'pvi', 'chaikin_volatility', 'mass_index'].includes(id)) warnings.add('UNDEFINED_DOMAIN: Formula-undefined ratios, missing volume or invalid log domains retain null; explicit native limit conventions are documented separately.');

  if (['sma', 'ema', 'wma', 'rma', 'vwma'].includes(id)) return [line(definition.name, movingAverage(x, n, id, p.seed, volume), n - 1)];
  if (id === 'hma') {
    const half = Math.max(1, Math.round(n / 2));
    const root = Math.max(1, Math.floor(Math.sqrt(n)));
    return [line('HMA', wma(combine(wma(x, half), wma(x, n), (a, b) => 2 * a - b), root), n + root - 2)];
  }
  if (id === 'dema' || id === 'tema') {
    const one = ema(x, n, p.seed);
    const two = ema(one, n, p.seed);
    if (id === 'dema') return [line('DEMA', combine(one, two, (a, b) => 2 * a - b), 2 * (n - 1))];
    const three = ema(two, n, p.seed);
    return [line('TEMA', combine(combine(one, two, (a, b) => 3 * a - 3 * b), three, (a, b) => a + b), 3 * (n - 1))];
  }
  if (id === 'trima') return [line('TRIMA', sma(sma(x, Math.ceil((n + 1) / 2)), Math.floor((n + 1) / 2)), n - 1)];
  if (id === 'alma') {
    const center = Math.floor(p.almaOffset * (n - 1));
    const scale = n / p.sigma;
    const weights = Array.from({ length: n }, (_, i) => Math.exp(-((i - center) ** 2) / (2 * scale * scale)));
    const total = weights.reduce((a, b) => a + b, 0);
    const data = x.map((value, i) => i >= n - 1 ? weights.reduce((sum, weight, j) => sum + weight * x[i - n + 1 + j], 0) / total : null);
    return [line('ALMA', data, n - 1)];
  }
  if (id === 'moving_average_adaptive') {
    const logs = x.map(value => value > 0 ? Math.log(value) : null);
    const changesOfLog = changes(logs);
    const std = deviation(changesOfLog, n);
    const data = empty(bars.length);
    let state = null;
    for (let i = 0; i < x.length; i += 1) {
      const trend = i >= n && valid(logs[i]) && valid(logs[i - n]) && valid(std[i]) ? div(logs[i] - logs[i - n], std[i] * Math.sqrt(n)) : null;
      const speed = trend === null ? null : Math.min(0.1 * Math.abs(trend), 1);
      state = speed === null || state === null ? x[i] : state + (x[i] - state) * speed;
      data[i] = state;
    }
    warnings.add('ADAPTIVE_DOMAIN: Undefined normalized log trend resets the state to current observed price, as in the native study. This is separate from the KAMA extension.');
    return [line('Adaptive MA', data)];
  }
  if (id === 'kama') {
    const data = empty(bars.length);
    const movement = rollingSum(changes(x).map(value => valid(value) ? Math.abs(value) : null), n);
    let state = null;
    const fast = 2 / (p.fastLength + 1);
    const slow = 2 / (p.slowLength + 1);
    for (let i = n; i < x.length; i += 1) {
      const ratio = movement[i] === 0 ? 0 : Math.abs(x[i] - x[i - n]) / movement[i];
      const alpha = (ratio * (fast - slow) + slow) ** 2;
      if (state === null) state = x[i - 1];
      state += alpha * (x[i] - state);
      data[i] = state;
    }
    return [line('KAMA', data, n)];
  }
  if (id === 'rsi') return [line('RSI', relativeStrength(x, n), n)];
  if (id === 'macd' || id === 'price_oscillator') {
    const fast = movingAverage(x, p.fastLength, p.oscillatorType ?? (id === 'price_oscillator' ? 'sma' : 'ema'), p.seed);
    const slow = movingAverage(x, p.slowLength, p.oscillatorType ?? (id === 'price_oscillator' ? 'sma' : 'ema'), p.seed);
    if (id === 'price_oscillator') return [line('Price Oscillator', combine(fast, slow, (a, b) => div(100 * (a - b), b)), p.slowLength - 1)];
    const data = combine(fast, slow, (a, b) => a - b);
    const signal = movingAverage(data, p.signalLength, p.signalType, p.seed);
    return [line('MACD', data, p.slowLength - 1), line('Signal', signal, p.slowLength + p.signalLength - 2), line('Histogram', combine(data, signal, (a, b) => a - b), p.slowLength + p.signalLength - 2, { type: 'histogram' })];
  }
  if (['bollinger', 'bb_percent_b', 'bb_width'].includes(id)) {
    const basis = movingAverage(x, n, p.basisType ?? 'sma', 'sma', volume);
    const std = deviation(x, n);
    const upper = combine(basis, std, (a, b) => a + p.multiplier * b);
    const lower = combine(basis, std, (a, b) => a - p.multiplier * b);
    if (id === 'bb_percent_b') return [line('%B', combine(combine(x, lower, (a, b) => a - b), combine(upper, lower, (a, b) => a - b), div), n - 1)];
    if (id === 'bb_width') return [line('Bandwidth', combine(combine(upper, lower, (a, b) => a - b), basis, div), n - 1)];
    return [line('Basis', basis, n - 1), line('Upper', upper, n - 1), line('Lower', lower, n - 1)];
  }
  if (id === 'atr') return [line('ATR', movingAverage(trueRange(bars, false), n, p.smoothing), n)];
  if (id === 'true_range') return [line('True Range', trueRange(bars))];
  if (id === 'stochastic' || id === 'stoch_rsi') {
    const values = id === 'stoch_rsi' ? relativeStrength(x, p.rsiLength) : c;
    const high = extrema(id === 'stoch_rsi' ? values : h, n, true);
    const low = extrema(id === 'stoch_rsi' ? values : l, n, false);
    const raw = values.map((value, i) => valid(value) && valid(high[i]) && valid(low[i]) ? div(100 * (value - low[i]), high[i] - low[i]) : null);
    const k = sma(raw, p.smoothK);
    const d = sma(k, p.smoothD);
    const start = (id === 'stoch_rsi' ? p.rsiLength : 0) + n + p.smoothK - 2;
    return [line('%K', k, start), line('%D', d, start + p.smoothD - 1)];
  }
  if (id === 'cci') return [line('CCI', combine(combine(x, sma(x, n), (a, b) => a - b), deviation(x, n, true), (a, b) => div(a, 0.015 * b)), n - 1)];
  if (id === 'adx' || id === 'dmi') {
    const values = directional(bars, n, p.adxLength, id === 'adx');
    const adx = line('ADX', values.adx, n + p.adxLength - 1);
    const adxr = values.adx.map((value, i) => i >= n - 1 && valid(value) && valid(values.adx[i - n + 1]) ? (value + values.adx[i - n + 1]) / 2 : null);
    return id === 'adx' ? [adx] : [line('+DI', values.plus, n), line('-DI', values.minus, n), line('DX', values.dx, n), adx, line('ADXR', adxr, 2 * n + p.adxLength - 2)];
  }
  if (id === 'roc') return [line('ROC %', pctChanges(x, n), n)];
  if (id === 'momentum') return [line('Momentum', changes(x, n), n)];
  if (id === 'obv') return [line('OBV', accumulate(bars.map((bar, i) => i === 0 ? valid(volume[i]) ? 0 : null : valid(volume[i]) ? Math.sign(c[i] - c[i - 1]) * volume[i] : null)))];
  if (id === 'mfi') {
    const typical = priceSource(bars, 'hlc3');
    const flow = combine(typical, volume, (price, amount) => price * amount);
    const plus = flow.map((value, i) => i === 0 || !valid(value) ? null : typical[i] > typical[i - 1] ? value : 0);
    const minus = flow.map((value, i) => i === 0 || !valid(value) ? null : typical[i] < typical[i - 1] ? value : 0);
    return [line('MFI', combine(rollingSum(plus, n), rollingSum(minus, n), (a, b) => a + b === 0 ? null : b === 0 ? 100 : 100 - 100 / (1 + a / b)), n)];
  }
  if (id === 'vwap') return calculateVwap(bars, x, volume, p, warnings);
  if (id === 'donchian' || id === 'ichimoku') {
    const midpoint = length => combine(extrema(h, length, true), extrema(l, length, false), (a, b) => (a + b) / 2);
    if (id === 'donchian') return [line('Upper', extrema(h, n, true), n - 1), line('Basis', midpoint(n), n - 1), line('Lower', extrema(l, n, false), n - 1)];
    const conversion = midpoint(p.conversionLength);
    const base = midpoint(p.baseLength);
    warnings.add('DISPLAY_OFFSET: Leading spans are calculated from present/past bars then displayed ahead; lagging close is recorded at its true observation time.');
    return [line('Conversion', conversion, p.conversionLength - 1), line('Base', base, p.baseLength - 1), line('Leading A', combine(conversion, base, (a, b) => (a + b) / 2), Math.max(p.conversionLength, p.baseLength) - 1, { offset: p.displacement }), line('Leading B', midpoint(p.spanLength), p.spanLength - 1, { offset: p.displacement }), line('Lagging close', c, 0, { offset: -p.lagDisplacement })];
  }
  if (id === 'supertrend') return calculateSupertrend(bars, p);
  if (id === 'awesome_oscillator' || id === 'accelerator') {
    const median = priceSource(bars, 'hl2');
    const ao = combine(sma(median, p.fastLength), sma(median, p.slowLength), (a, b) => a - b);
    return id === 'awesome_oscillator' ? [line('AO', ao, p.slowLength - 1, { type: 'histogram' })] : [line('AC', combine(ao, sma(ao, p.signalLength), (a, b) => a - b), p.slowLength + p.signalLength - 2, { type: 'histogram' })];
  }
  if (id === 'bull_bear_power') {
    const mean = ema(c, n, p.seed);
    return [line('Bull power', combine(h, mean, (a, b) => a - b), n - 1), line('Bear power', combine(l, mean, (a, b) => a - b), n - 1)];
  }
  if (id === 'adl' || id === 'cmf' || id === 'chaikin_oscillator') {
    const flow = closeLocationVolume(bars, volume);
    if (id === 'cmf') return [line('CMF', combine(rollingSum(flow, n), rollingSum(volume, n), div), n - 1)];
    const adl = accumulate(flow);
    if (id === 'adl') return [line('ADL', adl)];
    return [line('Chaikin oscillator', combine(ema(adl, p.fastLength, p.seed), ema(adl, p.slowLength, p.seed), (a, b) => a - b), p.slowLength - 1)];
  }
  if (id === 'chaikin_volatility') return [line('Chaikin volatility %', pctChanges(ema(combine(h, l, (a, b) => a - b), n, p.seed), p.rocLength), n + p.rocLength - 1)];
  if (id === 'choppiness') {
    const total = rollingSum(trueRange(bars), n);
    const range = combine(extrema(h, n, true), extrema(l, n, false), (a, b) => a - b);
    return [line('CHOP', combine(total, range, (a, b) => a > 0 && b > 0 ? 100 * Math.log10(a / b) / Math.log10(n) : null), n - 1)];
  }
  if (id === 'williams_r') {
    const high = extrema(h, n, true);
    const low = extrema(l, n, false);
    return [line('Williams %R', c.map((value, i) => valid(high[i]) && valid(low[i]) ? div(-100 * (high[i] - value), high[i] - low[i]) : null), n - 1)];
  }
  if (id === 'aroon' || id === 'aroon_oscillator') {
    const up = empty(bars.length);
    const down = empty(bars.length);
    for (let i = n; i < bars.length; i += 1) {
      let hi = i - n;
      let lo = i - n;
      for (let j = i - n + 1; j <= i; j += 1) { if (h[j] >= h[hi]) hi = j; if (l[j] <= l[lo]) lo = j; }
      up[i] = 100 * (n - i + hi) / n;
      down[i] = 100 * (n - i + lo) / n;
    }
    return id === 'aroon' ? [line('Aroon up', up, n), line('Aroon down', down, n)] : [line('Aroon oscillator', combine(up, down, (a, b) => a - b), n)];
  }
  if (id === 'ultimate_oscillator') {
    const pressure = bars.map((bar, i) => i ? bar.close - Math.min(bar.low, bars[i - 1].close) : null);
    const tr = trueRange(bars, false);
    const ratio = length => combine(rollingSum(pressure, length), rollingSum(tr, length), div);
    const result = combine(combine(ratio(p.shortLength), ratio(p.middleLength), (a, b) => 4 * a + 2 * b), ratio(p.longLength), (a, b) => 100 * (a + b) / 7);
    return [line('Ultimate oscillator', result, p.longLength)];
  }
  if (id === 'tsi' || id === 'smi_ergodic') {
    const delta = changes(x);
    const twice = values => ema(ema(values, p.longLength, p.seed), p.shortLength, p.seed);
    const scale = id === 'tsi' ? 100 : 1;
    const data = combine(twice(delta), twice(delta.map(value => valid(value) ? Math.abs(value) : null)), (a, b) => div(scale * a, b));
    const signal = ema(data, p.signalLength, p.seed);
    const start = p.longLength + p.shortLength - 1;
    const lines = [line(id === 'tsi' ? 'TSI' : 'SMI Ergodic', data, start), line('Signal', signal, start + p.signalLength - 1)];
    if (id === 'smi_ergodic') lines.push(line('Ergodic oscillator', combine(data, signal, (a, b) => a - b), start + p.signalLength - 1, { type: 'histogram' }));
    return lines;
  }
  if (id === 'trix') {
    const logs = x.map(value => value > 0 ? Math.log(value) : null);
    const triple = ema(ema(ema(logs, n, p.seed), n, p.seed), n, p.seed);
    const result = changes(triple).map(value => valid(value) ? 10000 * value : null);
    return [line('TRIX', result, 3 * (n - 1) + 1), line('Signal', sma(result, p.signalLength), 3 * (n - 1) + p.signalLength)];
  }
  if (id === 'dpo') {
    const mean = sma(x, n);
    const shift = Math.floor(n / 2) + 1;
    const centered = p.centered === 'on';
    const data = x.map((value, i) => centered ? i >= shift && valid(mean[i]) ? x[i - shift] - mean[i] : null : i >= shift && valid(mean[i - shift]) ? value - mean[i - shift] : null);
    return [line('DPO', data, centered ? Math.max(n - 1, shift) : n - 1 + shift, { offset: centered ? -shift : 0 })];
  }
  if (id === 'keltner' || id === 'envelopes') {
    const basis = movingAverage(x, n, p.basisType ?? 'ema', p.seed);
    if (id === 'envelopes') return [line('Basis', basis, n - 1), line('Upper', basis.map(value => valid(value) ? value * (1 + p.percent / 100) : null), n - 1), line('Lower', basis.map(value => valid(value) ? value * (1 - p.percent / 100) : null), n - 1)];
    const range = ema(p.useTrueRange === 'on' ? trueRange(bars, false) : combine(h, l, (a, b) => a - b), p.atrLength, p.seed);
    return [line('Basis', basis, n - 1), line('Upper', combine(basis, range, (a, b) => a + p.multiplier * b), Math.max(n, p.atrLength) - 1), line('Lower', combine(basis, range, (a, b) => a - p.multiplier * b), Math.max(n, p.atrLength) - 1)];
  }
  if (id === 'fisher_transform') {
    const median = priceSource(bars, 'hl2');
    const high = extrema(median, n, true);
    const low = extrema(median, n, false);
    const data = empty(bars.length);
    const trigger = empty(bars.length);
    let normalized = 0;
    let fisher = 0;
    for (let i = n - 1; i < bars.length; i += 1) {
      const raw = 0.66 * ((median[i] - low[i]) / Math.max(high[i] - low[i], 0.001) - 0.5) + 0.67 * normalized;
      normalized = raw < -0.99 ? -0.999 : raw > 0.99 ? 0.999 : raw;
      trigger[i] = i > n - 1 ? fisher : null;
      fisher = 0.5 * Math.log((1 + normalized) / Math.max(1 - normalized, 0.001)) + 0.5 * fisher;
      data[i] = fisher;
    }
    return [line('Fisher', data, n - 1), line('Trigger', trigger, n - 1)];
  }
  if (id === 'parabolic_sar') return [line('SAR', calculateSar(bars, p), 1, { display: 'points' })];
  if (id === 'linear_regression') return calculateRegression(x, p);
  if (id === 'coppock') return [line('Coppock', wma(combine(pctChanges(x, p.longLength), pctChanges(x, p.shortLength), (a, b) => a + b), n), Math.max(p.longLength, p.shortLength) + n - 1)];
  if (id === 'kst') {
    const terms = [1, 2, 3, 4].map(i => sma(pctChanges(x, p[`roc${i}`]), p[`sma${i}`]));
    const data = x.map((value, i) => terms.every(term => valid(term[i])) ? terms.reduce((sum, term, j) => sum + (j + 1) * term[i], 0) : null);
    const start = Math.max(...[1, 2, 3, 4].map(i => p[`roc${i}`] + p[`sma${i}`] - 1));
    return [line('KST', data, start), line('Signal', sma(data, p.signalLength), start + p.signalLength - 1)];
  }
  if (id === 'smi') {
    const high = extrema(h, n, true);
    const low = extrema(l, n, false);
    const twice = values => ema(ema(values, p.smoothLength, p.seed), p.smoothLength, p.seed);
    const center = combine(high, low, (a, b) => (a + b) / 2);
    const width = twice(combine(high, low, (a, b) => a - b));
    const data = combine(twice(combine(c, center, (a, b) => a - b)), width, (a, b) => div(200 * a, b));
    const start = n - 1 + 2 * (p.smoothLength - 1);
    return [line('SMI', data, start), line('Signal', ema(data, p.signalLength, p.seed), start + p.signalLength - 1)];
  }
  if (id === 'relative_vigor') {
    const numerator = sumInitialized(swma(combine(c, priceSource(bars, 'open'), (a, b) => a - b)), n);
    const denominator = sumInitialized(swma(combine(h, l, (a, b) => a - b)), n);
    const data = combine(numerator, denominator, div);
    return [line('RVI', data, 3), line('Signal', swma(data), 6)];
  }
  if (id === 'relative_volatility') {
    const std = deviation(c, n);
    const up = std.map((value, i) => i && c[i] <= c[i - 1] ? 0 : value);
    const down = std.map((value, i) => i && c[i] > c[i - 1] ? 0 : value);
    const nativeEma = values => {
      const sums = sumInitialized(values, p.smoothingLength);
      let state = null;
      return values.map((value, i) => {
        if (i < p.smoothingLength - 1 || !valid(values[i - p.smoothingLength + 1])) state = null;
        else if (state === null) state = sums[i] / p.smoothingLength;
        else state = valid(value) ? state + 2 / (p.smoothingLength + 1) * (value - state) : null;
        return state;
      });
    };
    const pos = p.seed === 'first' ? ema(up, p.smoothingLength, p.seed) : nativeEma(up);
    const neg = p.seed === 'first' ? ema(down, p.smoothingLength, p.seed) : nativeEma(down);
    return [line('RVI volatility', combine(pos, neg, (a, b) => div(100 * a, a + b)), Math.max(1, n - 1) + p.smoothingLength - 1)];
  }
  if (id === 'volume') return [line('Volume', volume, 0, { type: 'histogram' }), line('Volume SMA', sma(volume, n), n - 1)];
  if (id === 'volume_oscillator') return [line('Volume oscillator %', combine(ema(volume, p.fastLength, p.seed), ema(volume, p.slowLength, p.seed), (a, b) => div(100 * (a - b), b)), p.slowLength - 1)];
  if (id === 'pvt') {
    const flow = volume.map((amount, i) => i === 0 ? valid(amount) ? 0 : null : valid(amount) ? div(amount * (c[i] - c[i - 1]), c[i - 1]) : null);
    return [line('PVT', accumulate(flow))];
  }
  if (id === 'nvi' || id === 'pvi') {
    const data = empty(bars.length);
    let state = p.initial;
    let known = true;
    for (let i = 0; i < bars.length; i += 1) {
      if (!valid(volume[i]) || (i && !valid(volume[i - 1]))) known = false;
      if (known && i && (id === 'nvi' ? volume[i] < volume[i - 1] : volume[i] > volume[i - 1])) {
        const ratio = div(c[i] - c[i - 1], c[i - 1]);
        if (ratio === null) known = false;
        else state *= 1 + ratio;
      }
      data[i] = known ? state : null;
    }
    return [line(id.toUpperCase(), data)];
  }
  if (id === 'eom') {
    const median = priceSource(bars, 'hl2');
    const raw = bars.map((bar, i) => i && valid(volume[i]) ? div((median[i] - median[i - 1]) * (bar.high - bar.low) * p.divisor, volume[i]) : null);
    return [line('EOM', sma(raw, n), n)];
  }
  if (id === 'historical_volatility' || id === 'close_to_close_volatility') {
    const logReturns = c.map((value, i) => i && value > 0 && c[i - 1] > 0 ? Math.log(value / c[i - 1]) : null);
    const isSample = id === 'close_to_close_volatility';
    const scale = Math.sqrt(p.annualPeriods / (id === 'historical_volatility' && p.resolutionKind === 'other' ? 7 : 1) * (isSample ? n / (n - 1) : 1));
    warnings.add('ANNUALIZATION: Historical Volatility uses a native resolution category; Close-to-Close uses sample variance and explicit trading days. Provider resolution and trading calendar remain explicit integration inputs.');
    return [line(isSample ? 'Close-to-close volatility %' : 'Historical volatility %', deviation(logReturns, n).map(value => valid(value) ? 100 * scale * value : null), n)];
  }
  if (id === 'standard_deviation') return [line('Standard deviation', deviation(x, n).map(value => valid(value) ? p.multiplier * value : null), n - 1)];
  if (id === 'mass_index') {
    const one = ema(combine(h, l, (a, b) => a - b), p.emaLength, p.seed);
    const two = ema(one, p.emaLength, p.seed);
    return [line('Mass index', sumInitialized(combine(one, two, div), n))];
  }
  if (id === 'balance_of_power') return [line('BOP', bars.map(bar => div(bar.close - bar.open, bar.high - bar.low)))];
  if (id === 'alligator') {
    const median = priceSource(bars, 'hl2');
    warnings.add('DISPLAY_OFFSET: Alligator offsets only affect where the historical calculation is drawn.');
    return [line('Jaw', rma(median, p.jawLength), p.jawLength - 1, { offset: p.jawOffset }), line('Teeth', rma(median, p.teethLength), p.teethLength - 1, { offset: p.teethOffset }), line('Lips', rma(median, p.lipsLength), p.lipsLength - 1, { offset: p.lipsOffset })];
  }
  if (id === 'fractals') {
    const high = Array(bars.length).fill(0);
    const low = Array(bars.length).fill(0);
    const markers = [];
    for (let i = p.leftBars + p.rightBars; i < bars.length; i += 1) {
      const pivot = i - p.rightBars;
      const isExtreme = (values, greater) => {
        const level = values[pivot];
        for (let j = pivot + 1; j <= i; j += 1) if (!(greater ? values[j] < level : values[j] > level)) return false;
        // Up to four equal or weaker preceding observations may precede a strict left window.
        for (let skip = 0; skip <= 4; skip += 1) {
          if (pivot - skip - p.leftBars < 0) continue;
          let allowed = true;
          for (let j = 1; j <= skip; j += 1) if (!(greater ? values[pivot - j] <= level : values[pivot - j] >= level)) allowed = false;
          for (let j = 1; j <= p.leftBars; j += 1) if (!(greater ? values[pivot - skip - j] < level : values[pivot - skip - j] > level)) allowed = false;
          if (allowed) return true;
        }
        return false;
      };
      if (isExtreme(h, true)) { high[i] = 1; markers.push({ time: bars[pivot].time, price: h[pivot], shape: 'arrowUp', color: '#089981', knownAt: bars[i].time }); }
      if (isExtreme(l, false)) { low[i] = 1; markers.push({ time: bars[pivot].time, price: l[pivot], shape: 'arrowDown', color: '#F23645', knownAt: bars[i].time }); }
    }
    warnings.add('CONFIRMED_PIVOTS: Native plots are 0/1 flags at confirmation, with a negative display offset. Price markers record their earlier pivot time and later knownAt; preceding ties up to four bars are accepted only with a further strict left window.');
    return { lines: [line('Fractal high', high, 0, { offset: -p.rightBars, display: 'markers' }), line('Fractal low', low, 0, { offset: -p.rightBars, display: 'markers' })], markers };
  }
  if (['average_price', 'median_price', 'typical_price'].includes(id)) return [line(definition.name, priceSource(bars, id === 'average_price' ? 'ohlc4' : id === 'median_price' ? 'hl2' : 'hlc3'))];
  if (id === 'high_low_52_week') return calculate52Week(bars, p, warnings);
  if (id === 'chande_kroll') {
    const atr = rma(trueRange(bars, false), n);
    const initialLong = combine(extrema(h, n, true), atr, (a, b) => a - p.multiplier * b);
    const initialShort = combine(extrema(l, n, false), atr, (a, b) => a + p.multiplier * b);
    return [line('Long stop', extrema(initialShort, p.stopLength, false), n + p.stopLength - 1), line('Short stop', extrema(initialLong, p.stopLength, true), n + p.stopLength - 1)];
  }
  if (id === 'cmo') {
    const delta = changes(x);
    const gains = rollingSum(delta.map(value => valid(value) ? Math.max(0, value) : null), n);
    const losses = rollingSum(delta.map(value => valid(value) ? Math.max(0, -value) : null), n);
    return [line('CMO', combine(gains, losses, (a, b) => div(100 * (a - b), a + b)), n)];
  }
  if (id === 'connors_rsi') {
    const streak = Array(bars.length).fill(0);
    for (let i = 1; i < x.length; i += 1) {
      if (x[i] > x[i - 1]) streak[i] = streak[i - 1] > 0 ? streak[i - 1] + 1 : 1;
      else if (x[i] < x[i - 1]) streak[i] = streak[i - 1] < 0 ? streak[i - 1] - 1 : -1;
    }
    const priceRsi = relativeStrength(x, p.rsiLength);
    const streakRsi = relativeStrength(streak, p.streakLength);
    const roc = pctChanges(x);
    const ranks = empty(bars.length);
    for (let i = p.rankLength; i < x.length; i += 1) {
      if (!valid(roc[i])) continue;
      let count = 0;
      let known = true;
      for (let j = i - p.rankLength + 1; j < i; j += 1) {
        if (!valid(roc[j])) { known = false; break; }
        if (roc[j] <= roc[i]) count += 1;
      }
      if (known) ranks[i] = 100 * count / p.rankLength;
    }
    warnings.add('PERCENT_RANK_POLICY: Native rank counts current ROC greater than or equal to the preceding rankLength−1 observations, then divides by rankLength; the current bar is not counted.');
    const result = x.map((value, i) => [priceRsi[i], streakRsi[i], ranks[i]].every(valid) ? (priceRsi[i] + streakRsi[i] + ranks[i]) / 3 : null);
    return [line('Connors RSI', result, Math.max(p.rsiLength, p.streakLength, p.rankLength))];
  }
  if (id === 'force_index') return [line('Force index', ema(combine(changes(c), volume, (a, b) => a * b), n, p.seed), n)];
  if (['ema_cross', 'ma_cross', 'ma_ema_cross', 'moving_average_double'].includes(id)) {
    const fast = id === 'moving_average_double' ? movingAverage(x, p.fastLength, p.basisType, p.seed) : id === 'ema_cross' ? ema(x, p.fastLength, p.seed) : sma(x, p.fastLength);
    const slow = id === 'moving_average_double' ? movingAverage(x, p.slowLength, p.basisType, p.seed) : id === 'ema_cross' || id === 'ma_ema_cross' ? ema(x, p.slowLength, p.seed) : sma(x, p.slowLength);
    const lines = [line('Fast', fast, p.fastLength - 1), line('Slow', slow, p.slowLength - 1)];
    if (id !== 'moving_average_double') {
      // Native cross stores its sign only after first allocation; three valid average pairs are needed.
      const crossings = x.map((value, i) => i >= 2 && [fast[i], slow[i], fast[i - 1], slow[i - 1], fast[i - 2], slow[i - 2]].every(valid) && Math.sign(fast[i] - slow[i]) !== Math.sign(fast[i - 1] - slow[i - 1]) ? fast[i] : null);
      lines.push(line('Cross', crossings, Math.max(p.fastLength, p.slowLength) + 1, { pane: 'price', display: 'points' }));
    }
    return lines;
  }
  if (id === 'moving_average_triple') return [line('Short', movingAverage(x, p.shortLength, p.basisType, p.seed), p.shortLength - 1), line('Middle', movingAverage(x, p.middleLength, p.basisType, p.seed), p.middleLength - 1), line('Long', movingAverage(x, p.longLength, p.basisType, p.seed), p.longLength - 1)];
  if (id === 'guppy' || id === 'moving_average_multiple') {
    const lengths = Array.from({ length: id === 'guppy' ? 12 : 6 }, (_, i) => p[`length${i + 1}`]);
    const type = id === 'guppy' ? 'ema' : p.basisType;
    warnings.add('MULTIPLE_MA_INPUTS: All curve lengths are independently parameterized; public override defaults are documented, original initialization and plot equivalence are NOT_RUN.');
    return lengths.map((length, i) => line(`${id === 'guppy' ? i < 6 ? `Trader ${i + 1}` : `Investor ${i - 5}` : `MA ${i + 1}`} (${type.toUpperCase()} ${length})`, movingAverage(x, length, type, p.seed), length - 1));
  }
  if (id === 'moving_average_channel') return [line('High MA', movingAverage(h, n, p.basisType, p.seed), n - 1, { offset: p.highOffset }), line('Low MA', movingAverage(l, p.lowerLength, p.basisType, p.seed), p.lowerLength - 1, { offset: p.lowOffset })];
  if (id === 'hamming') {
    if (n === 1) return [line('Hamming MA', x)];
    const weights = Array.from({ length: n }, (_, i) => Math.sin((n - i + 1) * Math.PI / (2 * n)));
    const total = weights.reduce((a, b) => a + b, 0);
    return [line('Hamming MA', x.map((value, i) => i >= n - 1 ? weights.reduce((sum, weight, j) => sum + weight * x[i - n + 1 + j], 0) / total : null), n - 1)];
  }
  if (id === 'majority_rule') return [line('Majority rule %', rollingSum(bars.map(bar => bar.close > bar.open ? 1 : 0), n).map(value => valid(value) ? 100 * value / n : null), n - 1)];
  if (['lsma', 'linear_regression_curve', 'linear_regression_slope', 'standard_error_bands'].includes(id)) {
    const regression = calculateRegression(x, { length: n, deviations: 0 });
    const endpoint = regression[0].data;
    const slopes = regression[3].data;
    if (id === 'lsma') return [line('LSMA', combine(endpoint, slopes, (a, b) => a - p.regressionOffset * b), n - 1)];
    if (id === 'linear_regression_curve') return [line('Regression curve', endpoint, n - 1)];
    if (id === 'linear_regression_slope') return [line('Regression slope', slopes, n - 1)];
    const residual = calculateRegression(x, { length: n, deviations: 1 });
    const error = combine(residual[1].data, endpoint, (a, b) => (a - b) * Math.sqrt(n / (n - 2)));
    const average = values => movingAverage(values, p.averagingLength, p.basisType);
    const start = n + p.averagingLength - 2;
    return [line('Regression basis', average(endpoint), start), line('Upper', average(combine(endpoint, error, (a, b) => a + p.multiplier * b)), start), line('Lower', average(combine(endpoint, error, (a, b) => a - p.multiplier * b)), start)];
  }
  if (id === 'standard_error') {
    const regression = calculateRegression(x, { length: n, deviations: 1 });
    return [line('Standard error', combine(regression[1].data, regression[0].data, (a, b) => (a - b) * Math.sqrt(n / (n - 2))), n - 1)];
  }
  if (id === 'rank_correlation' || id === 'trend_strength_index') {
    const data = empty(bars.length);
    const centeredTime = Array.from({ length: n }, (_, i) => i - (n - 1) / 2);
    const timeVariance = n * (n * n - 1) / 12;
    for (let i = n - 1; i < bars.length; i += 1) {
      let values = x.slice(i - n + 1, i + 1);
      if (id === 'rank_correlation') {
        const original = values;
        const sorted = values.slice().sort((a, b) => a - b);
        const ranks = new Map();
        for (let start = 0; start < n;) {
          let end = start + 1;
          while (end < n && sorted[end] === sorted[start]) end += 1;
          ranks.set(sorted[start], (start + end - 1) / 2);
          start = end;
        }
        values = original.map(value => ranks.get(value));
      }
      if (id === 'rank_correlation') {
        const differences = values.reduce((sum, rank, j) => sum + (rank - j) ** 2, 0);
        data[i] = 1 - 6 * differences / (n * (n * n - 1));
        continue;
      }
      const mean = values.reduce((a, b) => a + b, 0) / n;
      let covariance = 0;
      let variance = 0;
      for (let j = 0; j < n; j += 1) { covariance += centeredTime[j] * (values[j] - mean); variance += (values[j] - mean) ** 2; }
      data[i] = div(covariance, Math.sqrt(timeVariance * variance));
    }
    return [line(definition.name, data, n - 1)];
  }
  if (id === 'vortex') {
    const plus = bars.map((bar, i) => i ? Math.abs(bar.high - bars[i - 1].low) : null);
    const minus = bars.map((bar, i) => i ? Math.abs(bar.low - bars[i - 1].high) : null);
    const tr = rollingSum(trueRange(bars, false), n);
    return [line('VI+', combine(rollingSum(plus, n), tr, div), n), line('VI−', combine(rollingSum(minus, n), tr, div), n)];
  }
  if (id === 'zero_trend_volatility') {
    const squares = c.map((value, i) => i && value > 0 && c[i - 1] > 0 ? Math.log(value / c[i - 1]) ** 2 * p.annualPeriods * 86400 / (p.barSeconds || bars[i].time - bars[i - 1].time) : null);
    warnings.add('ANNUALIZATION: Each observed elapsed interval scales the log return; annualPeriods denotes trading days per year, not bars per year.');
    return [line('Zero trend volatility %', sma(squares, n).map(value => valid(value) ? 100 * Math.sqrt(value) : null), n)];
  }
  if (id === 'klinger') {
    const force = empty(bars.length);
    let previousTrend = null;
    let accumulatedRange = 0;
    if (p.forceConvention === 'native_signed_volume') {
      const typical = priceSource(bars, 'hlc3');
      for (let i = 0; i < bars.length; i += 1) force[i] = valid(volume[i]) ? (i && typical[i] >= typical[i - 1] ? 1 : -1) * volume[i] : null;
    }
    for (let i = 1; p.forceConvention !== 'native_signed_volume' && i < bars.length; i += 1) {
      const current = bars[i];
      const previous = bars[i - 1];
      const trend = current.high + current.low + current.close > previous.high + previous.low + previous.close ? 1 : -1;
      const range = current.high - current.low;
      accumulatedRange = trend === previousTrend ? accumulatedRange + range : previous.high - previous.low + range;
      previousTrend = trend;
      if (!valid(volume[i]) || accumulatedRange === 0) continue;
      const factor = p.forceConvention === 'documented' ? 2 * (range / accumulatedRange - 1) : Math.abs(2 * range / accumulatedRange - 1);
      force[i] = volume[i] * factor * trend * 100;
    }
    warnings.add('KLINGER_SOURCE_CONFLICT: TradingView Help Center and the pinned MIT oracle specify different volume-force formulas; forceConvention selects one explicitly. The observed native v33 study uses signed total volume, selected by native_signed_volume.');
    const data = combine(ema(force, p.fastLength, p.seed), ema(force, p.slowLength, p.seed), (a, b) => a - b);
    const start = Math.max(p.fastLength, p.slowLength) - (p.forceConvention === 'native_signed_volume' ? 1 : 0);
    return [line('Klinger', data, start), line('Signal', ema(data, p.signalLength, p.seed), start + p.signalLength - 1)];
  }
  if (id === 'mcginley') {
    const data = empty(bars.length);
    const fallback = ema(x, n);
    let state = null;
    for (let i = 0; i < x.length; i += 1) {
      if (state === null) state = fallback[i];
      else {
        const ratio = x[i] / state;
        const step = (x[i] - state) / (n * ratio ** 4);
        state = valid(step) ? state + step : fallback[i];
      }
      data[i] = state;
    }
    warnings.add('MCGINLEY_INITIALIZATION: SMA-seeded EMA initializes or recovers an undefined previous state; divisions outside the finite domain remain null until a valid seed.');
    return [line('McGinley', data, n - 1)];
  }
  if (id === 'pivot_points') return calculatePivots(bars, p, warnings);
  if (['correlation', 'correlation_log', 'ratio', 'spread'].includes(id)) {
    validateBars(p.secondaryBars);
    const secondary = new Map(p.secondaryBars.map((bar, i) => [bar.time, priceSource([bar], p.source)[0]]));
    let primaryValues = x;
    let secondaryValues = bars.map(bar => secondary.get(bar.time) ?? null);
    if (secondaryValues.some(value => value === null)) warnings.add('ALIGNMENT_GAPS: Secondary data is matched at identical timestamps only; missing observations remain null.');
    if (id === 'ratio') return [line('Ratio', combine(primaryValues, secondaryValues, (a, b) => div(p.primaryMultiplier * a, p.secondaryMultiplier * b)))];
    if (id === 'spread') {
      warnings.add('SPREAD_UNITS: Caller-supplied multipliers are explicit; compatible currency/contract units require provider verification.');
      return [line('Spread', combine(primaryValues, secondaryValues, (a, b) => p.primaryMultiplier * a - p.secondaryMultiplier * b))];
    }
    if (id === 'correlation_log') {
      const logPrice = values => values.map(value => valid(value) && value > 0 ? Math.log(value) : null);
      primaryValues = logPrice(primaryValues);
      secondaryValues = logPrice(secondaryValues);
      if (p.logTransform === 'return') { primaryValues = changes(primaryValues); secondaryValues = changes(secondaryValues); }
      warnings.add('LOG_NATIVE_RETURN: Native static definition uses log returns and rounds correlation to three decimals. The log-price option is an independent extension; strict alignment deliberately preserves missing observations.');
    }
    const data = pearson(primaryValues, secondaryValues, n);
    return [line('Correlation', id === 'correlation_log' ? data.map(value => valid(value) ? Math.round(1000 * value) / 1000 : null) : data, n - 1 + (id === 'correlation_log' && p.logTransform === 'return' ? 1 : 0))];
  }
  if (id === 'advance_decline') {
    if (p.breadthMode === 'bars') {
      const direction = bars.map((bar, i) => p.barDirection === 'body' ? Math.sign(bar.close - bar.open) : i ? Math.sign(bar.close - bars[i - 1].close) : null);
      const up = rollingSum(direction.map(value => value === null ? null : value > 0 ? 1 : 0), n);
      const down = rollingSum(direction.map(value => value === null ? null : value < 0 ? 1 : 0), n);
      warnings.add('BAR_DIRECTION_NATIVE: Static native definition confirms body (close/open) direction. When declining-bar count is zero, native definition returns advancing count; alternate close_change is an explicit extension.');
      return [line('Advance/Decline', combine(up, down, (a, b) => b === 0 ? a : a / b), n - 1 + (p.barDirection === 'close_change' ? 1 : 0))];
    }
    if (!p.breadth) throw requiredData('breadth for the selected market-breadth extension');
    const observations = alignedRecords(bars, p.breadth, 'breadth', ['advances', 'declines'], { integers: true, optional: ['unchanged'] });
    const net = observations.map(row => row ? row.advances - row.declines : null);
    let data = net;
    if (p.breadthMode === 'cumulative') data = accumulate(net);
    if (p.breadthMode === 'ratio') data = observations.map(row => row ? div(row.advances, row.declines) : null);
    if (p.breadthMode === 'normalized_cumulative') data = accumulate(observations.map(row => {
      if (!row || row.unchanged === undefined) return null;
      const normalized = (row.advances - row.declines) / (row.unchanged + 1);
      return Math.sign(normalized) * Math.sqrt(Math.abs(normalized));
    }));
    warnings.add('BREADTH_EXTENSION: Market breadth is an explicit optional extension; native default is the bar-based ratio, not these external-count forms.');
    warnings.add('BREADTH_BASELINE: Cumulative forms start from zero at the first supplied observation; missing counts invalidate the cumulative total.');
    warnings.add('BREADTH_SMOOTHING: length applies an explicit SMA to the selected breadth form; original length semantics are NOT_RUN.');
    return [line('Advance/Decline', sma(data, n), n - 1)];
  }
  if (id === 'net_volume') {
    if (p.flowMode === 'bar_change') return [line('Net Volume', bars.map((bar, i) => !valid(volume[i]) ? null : i ? Math.sign(bar.close - bars[i - 1].close) * volume[i] : 0), 0, { type: 'histogram' })];
    if (!p.volumeFlow) throw requiredData('volumeFlow for the observed-flow extension');
    const observations = alignedRecords(bars, p.volumeFlow, 'volumeFlow', ['upVolume', 'downVolume']);
    for (let i = 0; i < bars.length; i += 1) if (observations[i] && valid(bars[i].volume) && Math.abs(observations[i].upVolume + observations[i].downVolume - bars[i].volume) > 1e-8 * Math.max(1, bars[i].volume)) warnings.add('VOLUME_RECONCILIATION: Supplied directional volume does not reconcile with total bar volume; provider coverage/units require verification.');
    return [line('Net Volume', observations.map(row => row ? row.upVolume - row.downVolume : null), 0, { type: 'histogram' })];
  }
  if (id.startsWith('volume_profile_')) return { lines: [], profile: calculateVolumeProfile(bars, p, warnings) };
  if (id === 'asi') {
    const data = empty(bars.length);
    let state = 0;
    let known = true;
    for (let i = 1; i < bars.length; i += 1) {
      const bar = bars[i];
      const previous = bars[i - 1];
      const up = Math.abs(bar.high - previous.close);
      const down = Math.abs(bar.low - previous.close);
      const range = bar.high - bar.low;
      const bodyWeight = Math.abs(previous.close - previous.open) / 4;
      const weightedRange = up >= Math.max(down, range) ? up - down / 2 + bodyWeight : down >= Math.max(up, range) ? down - up / 2 + bodyWeight : range + bodyWeight;
      const directedMove = bar.close - previous.close + (bar.close - bar.open) / 2 + (previous.close - previous.open) / 4;
      const score = weightedRange === 0 && p.zeroRangePolicy === 'zero' ? 0 : div(50 * directedMove * Math.max(up, down), weightedRange * p.limitMove);
      if (score === null) known = false;
      if (known) { state += score; data[i] = state; }
    }
    warnings.add('ASI_CONVENTIONS: Dataset-relative accumulation; zeroRangePolicy explicitly selects undefined or a zero swing for two flat bars. Original tie/zero initialization is NOT_RUN.');
    return [line('ASI', data, 1)];
  }
  if (id === 'chop_zone') {
    // Numerical definition adapted from Quadcode Script Library (Apache-2.0), revision above.
    // Independent JS implementation; source and license notice are retained in docs/indicator-engine.md.
    const high = extrema(h, p.rangeLength, true);
    const low = extrema(h, p.rangeLength, false);
    const mean = ema(c, n, p.seed);
    const typical = priceSource(bars, 'hlc3');
    const data = empty(bars.length);
    const angles = empty(bars.length);
    const colors = empty(bars.length);
    const palette = ['#26C6DA', '#43A047', '#A5D6A7', '#089981', '#D50000', '#E91E63', '#FF6D00', '#FFB74D', '#FDD835'];
    for (let i = 1; i < bars.length; i += 1) {
      if (![high[i], low[i], mean[i], mean[i - 1]].every(valid)) continue;
      const normalized = div((mean[i - 1] - mean[i]) * 25 * low[i], typical[i] * (high[i] - low[i]));
      if (normalized === null) continue;
      let angle = Math.atan(Math.abs(normalized)) * 180 / Math.PI;
      if (p.angleRounding === 'integer') angle = Math.round(angle);
      if (p.angleRounding === 'two_decimals') angle = Math.round(angle * 100) / 100;
      if (normalized > 0) angle = -angle;
      const zone = angle >= 5 ? 0 : angle >= 3.57 ? 1 : angle >= 2.14 ? 2 : angle >= 0.71 ? 3 : angle <= -5 ? 4 : angle <= -3.57 ? 5 : angle <= -2.14 ? 6 : angle <= -0.71 ? 7 : 8;
      data[i] = 1;
      angles[i] = angle;
      colors[i] = palette[zone];
    }
    warnings.add('CHOP_ZONE_STATIC_OBSERVED: Native definition uses high/high range normalization, integer angular rounding and a nine-color palette. Native export only contains the constant histogram plot; runtime colors still require visible comparison.');
    const output = [line('Chop Zone', data, Math.max(p.rangeLength - 1, n), { type: 'histogram', colors })];
    if (p.showAngle === 'on') output.push(line('EMA angle', angles, Math.max(p.rangeLength - 1, n)));
    return output;
  }
  if (id === 'zigzag') return calculateZigzag(bars, p, warnings);
  if (id === 'ohlc_volatility') {
    const annualVariance = bars.map((bar, i) => {
      const seconds = p.barSeconds || (i ? bar.time - bars[i - 1].time : null);
      if (!seconds || ![bar.open, bar.high, bar.low, bar.close].every(value => value > 0)) return null;
      let variance = 0.5 * (Math.log(bar.high) - Math.log(bar.low)) ** 2 - (Math.log(4) - 1) * (Math.log(bar.close) - Math.log(bar.open)) ** 2;
      if (p.marketClosedPercentage > 0) {
        if (!i || bars[i - 1].close <= 0) return null;
        const overnight = Math.log(bar.open) - Math.log(bars[i - 1].close);
        variance = 0.12 * overnight ** 2 / p.marketClosedPercentage + 0.88 * variance / (1 - p.marketClosedPercentage);
      }
      return variance * p.daysPerYear * 86400 / seconds;
    });
    warnings.add('OHLC_TIME_INTERVAL: Native definition scales each variance term by elapsed UTC seconds; explicit barSeconds overrides it. Closed fraction uses 0.12 overnight and 0.88 intrabar weights. Nonpositive log domains stay null.');
    return [line('OHLC volatility %', sma(annualVariance, n).map(value => valid(value) && value >= 0 ? 100 * Math.sqrt(value) : null), p.barSeconds && p.marketClosedPercentage === 0 ? n - 1 : n)];
  }
  if (id === 'volatility_index') return calculateVolatilityIndex(bars, p, warnings);
  throw new RangeError(`No implementation for ${id}`);
}

function alignedRecords(bars, records, label, fields, { integers = false, optional = [] } = {}) {
  if (!Array.isArray(records)) throw new TypeError(`${label} must be an array`);
  let previous = -Infinity;
  for (let i = 0; i < records.length; i += 1) {
    const row = records[i];
    if (!row || !Number.isSafeInteger(row.time) || Math.abs(row.time) >= 1e11 || row.time <= previous) throw new RangeError(`${label}[${i}].time must be strictly increasing UTC seconds`);
    for (const key of fields.concat(optional.filter(key => row[key] !== undefined))) if (!valid(row[key]) || row[key] < 0 || (integers && !Number.isSafeInteger(row[key]))) throw new RangeError(`${label}[${i}].${key} must be a finite nonnegative ${integers ? 'integer' : 'number'}`);
    previous = row.time;
  }
  const byTime = new Map(records.map(row => [row.time, row]));
  return bars.map(bar => byTime.get(bar.time) ?? null);
}

function pearson(a, b, length) {
  const output = empty(a.length);
  for (let i = length - 1; i < a.length; i += 1) {
    let sumA = 0;
    let sumB = 0;
    let scaleA = 0;
    let scaleB = 0;
    let known = true;
    for (let j = i - length + 1; j <= i; j += 1) { if (!valid(a[j]) || !valid(b[j])) { known = false; break; } sumA += a[j]; sumB += b[j]; scaleA = Math.max(scaleA, Math.abs(a[j])); scaleB = Math.max(scaleB, Math.abs(b[j])); }
    if (!known) continue;
    const meanA = sumA / length;
    const meanB = sumB / length;
    let covariance = 0;
    let varianceA = 0;
    let varianceB = 0;
    for (let j = i - length + 1; j <= i; j += 1) { covariance += (a[j] - meanA) * (b[j] - meanB); varianceA += (a[j] - meanA) ** 2; varianceB += (b[j] - meanB) ** 2; }
    if (varianceA <= length * (16 * Number.EPSILON * scaleA) ** 2 || varianceB <= length * (16 * Number.EPSILON * scaleB) ** 2) continue;
    output[i] = div(covariance, Math.sqrt(varianceA * varianceB));
    if (valid(output[i])) output[i] = Math.max(-1, Math.min(1, output[i]));
  }
  return output;
}

function calculateVolumeProfile(bars, p, warnings) {
  const estimated = p.allocationMethod === 'uniform_range';
  const nativeGrid = p.gridConvention === 'native_v33';
  if (!valid(p.tickSize) || p.tickSize <= 0) throw new RangeError('tickSize must be a finite positive provider value');
  for (const key of ['rangeFrom', 'rangeTo']) if (!Number.isSafeInteger(p[key]) || Math.abs(p[key]) >= 1e11) throw new RangeError(`${key} must be UTC seconds`);
  if (p.rangeTo < p.rangeFrom) throw new RangeError('rangeTo must be at least rangeFrom');
  const toTicks = (price, label) => {
    const ticks = Math.round(price / p.tickSize);
    if (!Number.isSafeInteger(ticks) || Math.abs(price / p.tickSize - ticks) > 1e-7) throw new RangeError(`${label} is not on the supplied tick grid`);
    return ticks;
  };
  let endExclusive = null;
  let selectedLastChartOpen = null;
  let endTime = bars.length ? Math.min(p.rangeTo, bars.at(-1).time, p.observedAsOf ?? Infinity) : null;
  if (p.rangeEndMode === 'chart_bar') {
    const interval = parseResolution(p.chartInterval);
    const seconds = interval.count * (interval.unit === 'minutes' ? 60 : interval.unit === 'S' ? 1 : interval.unit === 'D' ? 86400 : 604800);
    const lastPrimary = bars.findLast(bar => bar.time <= p.rangeTo && bar.time <= p.observedAsOf);
    selectedLastChartOpen = lastPrimary?.time ?? null;
    endExclusive = lastPrimary ? lastPrimary.time + seconds : null;
    if (endExclusive !== null && (!Number.isSafeInteger(endExclusive) || Math.abs(endExclusive) >= 1e11)) throw new RangeError('chart_bar end exceeds the supported UTC seconds range');
    endTime = endExclusive === null ? null : Math.min(p.observedAsOf, endExclusive - 1);
    if (['D', 'W'].includes(interval.unit)) warnings.add('PROFILE_FIXED_UTC_CALENDAR_SPAN: D/W chart_bar uses its explicitly declared fixed UTC duration; exchange-session/DST bar-end parity is not calibrated. Monthly/tick intervals are rejected.');
  }
  const inRange = time => endTime !== null && time >= p.rangeFrom && time <= endTime && (endExclusive === null || time < endExclusive);
  const selected = [];
  if (estimated) {
    validateBars(p.lowerBars);
    for (let i = 0; i < p.lowerBars.length; i += 1) {
      const bar = p.lowerBars[i];
      if (bar.volume === undefined || bar.volume === null) throw requiredData(`lowerBars[${i}].volume`);
      if (!nativeGrid) for (const key of ['open', 'high', 'low', 'close']) toTicks(bar[key], `lowerBars[${i}].${key}`);
      if (inRange(bar.time)) selected.push({ ...bar, lowTicks: nativeGrid ? bar.low : toTicks(bar.low, 'low'), highTicks: nativeGrid ? bar.high : toTicks(bar.high, 'high') });
    }
    warnings.add('PROFILE_ESTIMATED_LOWER_OHLCV: Volume is distributed uniformly over each explicitly supplied bar range. Price-level trades and tick direction were not observed; native grid/context/complete geometry remain NOT_RUN.');
    warnings.add(p.rangeEndMode === 'chart_bar' ? 'LOWER_BAR_TIME_CONTRACT: Complete last-chart-period range is explicit; only supplied lower timestamps before interval end and at/before observedAsOf are consumed. Availability, resolution/session and completion remain caller declarations.' : 'LOWER_BAR_TIME_CONTRACT: Lower OHLCV records must already be available at their declared observation timestamps; symbol, resolution and bar-completion provenance are caller responsibilities. No record after the latest primary timestamp is consumed.');
  } else {
    if (!Array.isArray(p.trades)) throw new TypeError('trades must be an array');
    let previous = -Infinity;
    for (let i = 0; i < p.trades.length; i += 1) {
      const trade = p.trades[i];
      if (!trade || !Number.isSafeInteger(trade.time) || Math.abs(trade.time) >= 1e11 || trade.time < previous) throw new RangeError(`trades[${i}].time must be nondecreasing UTC seconds; same-second ticks preserve input order`);
      if (!valid(trade.price) || !valid(trade.volume) || trade.volume < 0) throw new RangeError(`trades[${i}] requires finite price and nonnegative volume`);
      if (trade.direction !== undefined && !['up', 'down'].includes(trade.direction)) throw new RangeError(`trades[${i}].direction must be up or down; buy/sell is a different semantic`);
      if (p.volumeMode !== 'total' && trade.direction === undefined) throw requiredData(`trades[${i}].direction for Up/Down or Delta`);
      const ticks = toTicks(trade.price, `trades[${i}].price`);
      previous = trade.time;
      if (inRange(trade.time)) selected.push({ ...trade, ticks });
    }
    warnings.add('PROFILE_OBSERVED_INPUTS: Profile uses only explicitly supplied trades and tick size; completeness, volume units and original lower-timeframe allocation are not inferred.');
  }
  warnings.add(p.rangeEndMode === 'chart_bar' ? 'PROFILE_SNAPSHOT: This snapshot uses an explicit completed-chart-period bound and observedAsOf; it is not a backdated predictive bar series.' : 'PROFILE_SNAPSHOT: Price bins/POC/VA describe the selected observed range at the latest primary timestamp; this is a snapshot, not a backdated predictive bar series.');
  const distribution = estimated ? 'estimated_lower_ohlcv' : 'observed_price_level';
  const method = p.allocationMethod;
  const source = { kind: estimated ? 'explicit_lower_ohlcv' : 'explicit_trades', count: selected.length, requestedFrom: p.rangeFrom, requestedTo: p.rangeTo, observedThrough: endTime, rangeEndMode: p.rangeEndMode, chartInterval: p.chartInterval, observedAsOf: p.observedAsOf, selectedLastChartOpen, rangeEndExclusive: endExclusive, lastConsumedTime: selected.at(-1)?.time ?? null, volumeUnits: 'caller_supplied_unknown', coverage: 'observed_inputs_only', distribution, method, estimated, directionMethod: estimated ? p.directionMethod : 'observed_trade_direction' };
  const algorithm = { grid: p.rowsLayout, gridConvention: p.gridConvention, gridStatus: nativeGrid ? 'SOURCE_DEFINED_NATIVE_V33' : 'NOT_CALIBRATED', tickSize: p.tickSize, rowSize: p.rowSize, valueAreaMethod: p.valueAreaMethod, valueAreaTolerance: p.valueAreaMethod === 'native_v33_absolute_0_01' ? 'BUILD_V33_ABSOLUTE_0_01' : p.valueAreaMethod === 'include_to_target' ? 'INDEPENDENT_ALLOW_OVERSHOOT' : 'DOCUMENTED_SCALE_AWARE_ROUNDOFF', pocTie: p.pocTie, allocationMethod: method, directionMethod: source.directionMethod, sourceReference: HELP + '43000502040-volume-profile-indicators-basic-concepts/', originalParity: 'NOT_RUN', ...(estimated || p.pocTie === 'closest_midpoint' || p.valueAreaMethod === 'native_v33_absolute_0_01' ? { staticReferenceWorkerSHA256: '92a19de07f80d81df591dd5efb8735c9534cebedd2756b1982711b59576a1ab5' } : {}), ...(estimated ? { allocationFormulaReference: 'NATIVE_STATIC_RANGE_OVERLAP_OBSERVED', gridBoundaryConvention: nativeGrid ? 'RAW_PRICE_NATIVE_V33_LAYOUT' : 'DECLARED_INCLUSIVE_TICK_GRID_INDEPENDENT_OF_NATIVE_LAYOUT' } : {}) };
  const sumVolume = records => {
    let sum = 0;
    let correction = 0;
    for (const record of records) {
      const adjusted = record.volume - correction;
      const next = sum + adjusted;
      correction = (next - sum) - adjusted;
      sum = next;
    }
    if (!valid(sum)) throw new RangeError('Profile total volume sum overflow');
    return sum;
  };
  source.totalInputVolume = sumVolume(selected);
  const meta = { distribution, method, volumeMode: p.volumeMode, source, algorithm };
  if (!selected.length) return { rows: [], poc: null, pocIndex: null, val: null, vah: null, totalVolume: 0, valueAreaVolume: 0, valueAreaTarget: 0, ...meta };
  let minTick = Infinity;
  let maxTick = -Infinity;
  for (const row of selected) { minTick = Math.min(minTick, estimated ? row.lowTicks : row.ticks); maxTick = Math.max(maxTick, estimated ? row.highTicks : row.ticks); }
  let origin = minTick;
  let ticksPerRow;
  let rowCount;
  let nativeFirstGridIndex = null;
  if (nativeGrid) {
    const spanTicks = Math.round((maxTick - minTick) / p.tickSize);
    if (!Number.isSafeInteger(spanTicks) || spanTicks < 0) throw new RangeError('Native Profile span exceeds safe tick-count precision');
    if (p.rowsLayout === 'number_of_rows') {
      const narrow = Math.max(1, Math.floor(spanTicks / p.rowSize));
      const wider = narrow + 1;
      const useWider = Math.abs(p.rowSize - Math.ceil(spanTicks / narrow)) > Math.abs(p.rowSize - Math.ceil(spanTicks / wider));
      ticksPerRow = (useWider ? wider : narrow) * p.tickSize;
      rowCount = Math.max(1, Math.ceil((maxTick - minTick) / ticksPerRow));
    } else {
      ticksPerRow = p.rowSize * p.tickSize;
      const lastIndex = Math.ceil(maxTick / ticksPerRow) - 1;
      nativeFirstGridIndex = Math.min(Math.floor(minTick / ticksPerRow), lastIndex);
      if (![lastIndex, nativeFirstGridIndex].every(Number.isSafeInteger)) throw new RangeError('Native ticks-per-row index exceeds safe integer range');
      origin = nativeFirstGridIndex * ticksPerRow;
      rowCount = lastIndex - nativeFirstGridIndex + 1;
    }
  } else {
    const tickSpan = maxTick - minTick + 1;
    if (!Number.isSafeInteger(tickSpan)) throw new RangeError('Profile tick span exceeds safe integer range; use a coarser provider tick grid');
    ticksPerRow = p.rowsLayout === 'ticks_per_row' ? p.rowSize : Math.max(1, Math.ceil(tickSpan / p.rowSize));
    rowCount = Math.ceil(tickSpan / ticksPerRow);
  }
  if (!valid(ticksPerRow) || ticksPerRow <= 0 || !Number.isSafeInteger(rowCount) || rowCount < 1) throw new RangeError('Profile layout produced an invalid width or row count');
  if (rowCount > 100000) throw new RangeError('Profile would exceed 100000 rows; increase row size or narrow the selected range');
  let rows = Array.from({ length: rowCount }, (_, i) => ({ priceFrom: nativeGrid ? nativeFirstGridIndex === null ? origin + i * ticksPerRow : (nativeFirstGridIndex + i) * ticksPerRow : (origin + i * ticksPerRow) * p.tickSize, priceTo: nativeGrid ? nativeFirstGridIndex === null ? origin + (i + 1) * ticksPerRow : (nativeFirstGridIndex + i + 1) * ticksPerRow : (origin + (i + 1) * ticksPerRow) * p.tickSize, volume: 0, upVolume: 0, downVolume: 0, unclassifiedVolume: 0 }));
  if (rows.some(row => !valid(row.priceFrom) || !valid(row.priceTo) || row.priceTo <= row.priceFrom)) throw new RangeError('Profile price bounds exceed finite numeric range or cannot represent the declared row width');
  const rowCorrections = estimated ? rows.map(() => ({ volume: 0, upVolume: 0, downVolume: 0, unclassifiedVolume: 0 })) : null;
  const add = (index, amount, direction) => {
    const row = rows[index];
    if (!row || !valid(amount) || amount < 0) throw new RangeError('Profile allocation produced an invalid amount or row');
    const directionKey = direction === 'up' ? 'upVolume' : direction === 'down' ? 'downVolume' : 'unclassifiedVolume';
    for (const key of ['volume', directionKey]) {
      if (estimated) {
        const adjusted = amount - rowCorrections[index][key];
        const next = row[key] + adjusted;
        rowCorrections[index][key] = (next - row[key]) - adjusted;
        row[key] = next;
      } else row[key] += amount;
      if (!valid(row[key])) throw new RangeError('Profile volume sum overflow');
    }
  };
  let previousClose = null;
  let previousUp = false;
  for (const record of selected) {
    if (!estimated) { add(Math.floor((record.ticks - minTick) / ticksPerRow), record.volume, record.direction); continue; }
    let isUp = record.close >= record.open;
    if (p.directionMethod === 'native_folded') {
      const doji = Math.abs(record.close - record.open) <= 1e-10;
      isUp = doji && previousClose !== null ? Math.abs(record.close - previousClose) <= 1e-10 ? previousUp : record.close - previousClose > 1e-10 : record.close - record.open > 1e-10;
    }
    previousClose = record.close;
    previousUp = isUp;
    const direction = isUp ? 'up' : 'down';
    let first = nativeGrid && nativeFirstGridIndex !== null ? Math.floor(record.lowTicks / ticksPerRow) - nativeFirstGridIndex : Math.floor((record.lowTicks - origin) / ticksPerRow);
    let last = nativeGrid && nativeFirstGridIndex !== null ? Math.ceil(record.highTicks / ticksPerRow) - 1 - nativeFirstGridIndex : Math.ceil((record.highTicks - origin) / ticksPerRow) - 1;
    if (nativeGrid) { last = Math.max(last, 0); first = Math.min(Math.max(first, 0), last); }
    if (record.highTicks === record.lowTicks) { add(first, record.volume, direction); continue; }
    const span = record.highTicks - record.lowTicks;
    const amounts = [];
    let allocated = 0;
    let correction = 0;
    let largest = 0;
    for (let index = first; index <= last; index += 1) {
      const rowLow = nativeGrid ? rows[index]?.priceFrom : origin + index * ticksPerRow;
      const rowHigh = nativeGrid ? rows[index]?.priceTo : rowLow + ticksPerRow;
      const overlap = Math.max(0, Math.min(record.highTicks, rowHigh) - Math.max(record.lowTicks, rowLow));
      const amount = record.volume * (overlap / span);
      amounts.push({ index, amount });
      if (amount > amounts[largest].amount) largest = amounts.length - 1;
      const adjusted = amount - correction;
      const next = allocated + adjusted;
      correction = (next - allocated) - adjusted;
      allocated = next;
    }
    // Adjust only floating summation residue on the largest allocation; no price-level trades are fabricated.
    amounts[largest].amount += record.volume - allocated;
    for (const item of amounts) add(item.index, item.amount, direction);
  }
  if (nativeGrid) rows = rows.filter(row => row.volume > 0);
  if (!rows.length) return { rows: [], poc: null, pocIndex: null, val: null, vah: null, totalVolume: 0, valueAreaVolume: 0, valueAreaTarget: 0, ...meta };
  let pocIndex = 0;
  for (let i = 1; i < rows.length; i += 1) if (rows[i].volume > rows[pocIndex].volume || (rows[i].volume === rows[pocIndex].volume && p.pocTie === 'higher')) pocIndex = i;
  if (p.pocTie === 'closest_midpoint') {
    const active = rows.map((row, index) => ({ row, index })).filter(item => item.row.volume > 0);
    if (active.length) {
      const middle = active[Math.floor(active.length / 2)].row;
      const level = active.length % 2 ? middle.priceFrom / 2 + middle.priceTo / 2 : middle.priceFrom;
      for (const item of active) if (item.row.volume === rows[pocIndex].volume) {
        const distance = Math.abs(item.row.priceFrom / 2 + item.row.priceTo / 2 - level);
        const current = Math.abs(rows[pocIndex].priceFrom / 2 + rows[pocIndex].priceTo / 2 - level);
        if (distance < current || (distance === current && item.index < pocIndex)) pocIndex = item.index;
      }
    }
  }
  const totalVolume = estimated ? sumVolume(rows) : rows.reduce((sum, row) => sum + row.volume, 0);
  if (!valid(totalVolume)) throw new RangeError('Profile total volume sum overflow');
  if (totalVolume === 0) return { rows: rows.map(row => ({ ...row, delta: 0, inValueArea: false })), poc: null, pocIndex: null, val: null, vah: null, totalVolume, valueAreaVolume: 0, valueAreaTarget: 0, ...meta };
  const target = totalVolume * (p.valueAreaPercent / 100);
  let lowIndex = pocIndex;
  let highIndex = pocIndex;
  let included = rows[pocIndex].volume;
  while ((p.valueAreaMethod === 'native_v33_absolute_0_01' ? included <= target + 0.01 : included < target) && (lowIndex > 0 || highIndex < rows.length - 1)) {
    const above = highIndex + 1 < rows.length ? highIndex + 1 : null;
    const below = lowIndex > 0 ? lowIndex - 1 : null;
    let chosen;
    if (above === null) chosen = below;
    else if (below === null) chosen = above;
    else if (rows[above].volume !== rows[below].volume) chosen = rows[above].volume > rows[below].volume ? above : below;
    else chosen = above - pocIndex <= pocIndex - below ? above : below;
    const roundoff = p.valueAreaMethod === 'native_v33_absolute_0_01' ? 0.01 : 8 * Number.EPSILON * Math.max(Math.abs(target), Math.abs(included), Math.abs(rows[chosen].volume));
    if (p.valueAreaMethod !== 'include_to_target' && included + rows[chosen].volume > target + roundoff) break;
    included += rows[chosen].volume;
    if (chosen === above) highIndex = chosen;
    else lowIndex = chosen;
  }
  for (let i = 0; i < rows.length; i += 1) {
    const row = rows[i];
    row.inValueArea = i >= lowIndex && i <= highIndex;
    row.delta = row.unclassifiedVolume ? null : row.upVolume - row.downVolume;
    if (row.unclassifiedVolume) { row.upVolume = null; row.downVolume = null; warnings.add('PROFILE_DIRECTION_UNKNOWN: Total volume is observed, directional volume is unknown where no direction was supplied.'); }
  }
  return { rows, poc: rows[pocIndex].priceFrom / 2 + rows[pocIndex].priceTo / 2, pocIndex, val: rows[lowIndex].priceFrom, vah: rows[highIndex].priceTo, totalVolume, valueAreaVolume: included, valueAreaTarget: target, ...meta };
}

function calculateVolatilityIndex(bars, p, warnings) {
  const data = empty(bars.length);
  const postSeedRanges = [];
  let accepted = 0;
  let priorClose = null;
  let atr = null;
  let seededSum = 0;
  let extreme = null;
  let direction = null;
  let pendingStop = null;
  let lastPublished = null;
  let emaState = null;
  for (let i = 0; i < bars.length; i += 1) {
    const bar = bars[i];
    if (priorClose !== null && bar.close === priorClose) { data[i] = lastPublished; continue; }
    const range = priorClose === null ? bar.high - bar.low : Math.max(bar.high - bar.low, bar.high - priorClose, priorClose - bar.low);
    if (accepted === 0) {
      // Native context's first accepted close establishes a previous observation, not ATR.
    } else if (accepted === 1) {
      seededSum = bar.high - bar.low;
      extreme = bar.close;
    } else if (accepted <= p.length) {
      seededSum += range;
      extreme = Math.max(extreme, bar.close);
      if (accepted === p.length) { atr = seededSum / p.length; direction = 1; pendingStop = extreme - p.multiplier * atr; }
    } else {
      const published = pendingStop;
      if (direction === 1 && bar.close < pendingStop) { direction = -1; extreme = bar.close; }
      else if (direction === -1 && bar.close > pendingStop) { direction = 1; extreme = bar.close; }
      else if (direction === 1) extreme = Math.max(extreme, bar.close);
      else if (direction === -1) extreme = Math.min(extreme, bar.close);
      if (p.smoothing === 'rma') atr = atr === null ? null : (1 - 1 / p.length) * atr + range / p.length;
      else {
        postSeedRanges.push(range);
        if (emaState === null && postSeedRanges.length >= p.length) emaState = postSeedRanges.slice(-p.length).reduce((a, b) => a + b, 0) / p.length;
        else if (emaState !== null) emaState += 2 / (p.length + 1) * (range - emaState);
        atr = emaState;
      }
      pendingStop = atr === null || direction === null ? null : extreme - direction * p.multiplier * atr;
      data[i] = published;
      lastPublished = published;
    }
    priorClose = bar.close;
    accepted += 1;
  }
  warnings.add('VOLATILITY_INDEX_CONTEXT: Native state machine publishes the prior pending stop, skips repeated closes and initializes long after N changing-close range samples. Actual chart-context start and EMA allocation warmup require native fixture comparison.');
  if (p.length === 1) warnings.add('VOLATILITY_INDEX_LENGTH_ONE: Native conditional initialization does not establish a direction at length=1; values remain undefined.');
  return [line('Volatility Index', data, p.length + 1)];
}

function calculateZigzag(bars, p, warnings) {
  const right = Math.ceil(p.depth / 2);
  const data = empty(bars.length);
  const events = [];
  const pivots = [];
  const significant = (from, to) => Math.abs(from - to) / to > p.deviation / 100;
  for (let i = 2 * right; i < bars.length; i += 1) {
    const origin = i - right;
    let highPivot = true;
    let lowPivot = true;
    for (let j = origin - right; j < origin; j += 1) {
      if (bars[j].high >= bars[origin].high) highPivot = false;
      if (bars[j].low <= bars[origin].low) lowPivot = false;
    }
    for (let j = origin + 1; j <= i; j += 1) {
      if (bars[j].high > bars[origin].high) highPivot = false;
      if (bars[j].low < bars[origin].low) lowPivot = false;
    }
    for (const kind of ['high', 'low']) {
      if (!(kind === 'high' ? highPivot : lowPivot)) continue;
      const pivot = { time: bars[origin].time, price: bars[origin][kind], kind, knownAt: bars[i].time, originIndex: origin, final: false };
      const last = pivots.at(-1);
      if (!last) { pivots.push(pivot); events.push({ ...pivot, event: 'first_local_pivot' }); data[i] = pivot.price; }
      else if (last.kind === kind) {
        if (kind === 'high' ? pivot.price > last.price : pivot.price < last.price) { pivots[pivots.length - 1] = pivot; events.push({ ...pivot, event: 'last_pivot_replaced', replacesTime: last.time }); data[i] = pivot.price; }
      } else if (significant(last.price, pivot.price)) {
        last.final = true;
        pivots.push(pivot);
        events.push({ ...pivot, event: 'reversal_pivot' });
        data[i] = pivot.price;
      }
    }
  }
  let projection = null;
  if (p.projectedPivots === 'on' && pivots.length && bars.length) {
    // Projection is a latest-state snapshot and is never written into historical calculation values.
    let last = pivots.at(-1);
    let invalidated = false;
    for (let i = last.originIndex + 1; i < bars.length; i += 1) if ((last.kind === 'high' && bars[i].high > last.price) || (last.kind === 'low' && bars[i].low < last.price)) { invalidated = true; break; }
    if (invalidated && pivots.length > 1) {
      const removed = pivots.pop();
      last = pivots.at(-1);
      last.final = false;
      events.push({ ...removed, knownAt: bars.at(-1).time, event: 'projection_invalidated_last_pivot' });
    }
    const kind = last.kind === 'high' ? 'low' : 'high';
    let selected = null;
    for (let i = Math.max(right, last.originIndex + 1); i < bars.length; i += 1) {
      let leftValid = true;
      for (let j = i - right; j < i; j += 1) if (kind === 'high' ? bars[j].high >= bars[i].high : bars[j].low <= bars[i].low) leftValid = false;
      if (!leftValid || !significant(last.price, bars[i][kind])) continue;
      if (!selected || (kind === 'high' ? bars[i].high > selected.price : bars[i].low < selected.price)) selected = { time: bars[i].time, price: bars[i][kind], kind, knownAt: bars.at(-1).time, originIndex: i, status: 'UNCONFIRMED' };
    }
    if (selected) projection = { from: { ...last }, to: selected, invalidatedLast: invalidated, status: 'UNCONFIRMED' };
  }
  const segments = pivots.slice(1).map((pivot, i) => ({ from: { ...pivots[i] }, to: { ...pivot }, knownAt: pivot.knownAt, final: pivot.final }));
  warnings.add('ZIGZAG_REPAINT: Local pivots are recognized only after right-side confirmation; last endpoint/projection may be replaced. Series times are confirmation times; geometry anchors retain separate historical time and knownAt.');
  if (pivots.some(pivot => pivot.price <= 0)) warnings.add('ZIGZAG_PERCENT_DOMAIN: Native strict reversal divides by the new pivot price: a nonzero move to zero passes the infinite limit; a negative new price does not pass. This nonstandard domain convention is retained explicitly.');
  return { lines: [line('Confirmed pivot events', data, 2 * right)], geometry: { type: 'zigzag', pivots, segments, projection, events, confirmationBars: right, referenceParity: 'NOT_RUN' } };
}

function calendarKey(time, anchor) {
  if (anchor === 'utc_day') return Math.floor(time / 86400);
  if (anchor === 'utc_week') return Math.floor((time + 3 * 86400) / 604800);
  const date = new Date(time * 1000);
  if (anchor === 'utc_month') return `${date.getUTCFullYear()}-${date.getUTCMonth()}`;
  return date.getUTCFullYear();
}

function pivotLevels(previous, currentOpen, type) {
  const { high, low, close, open } = previous;
  const range = high - low;
  let basis = (high + low + close) / 3;
  if (type === 'woodie') basis = (high + low + 2 * currentOpen) / 4;
  if (type === 'dm') {
    const weighted = open === close ? high + low + 2 * close : close > open ? 2 * high + low + close : high + 2 * low + close;
    return { P: weighted / 4, R1: weighted / 2 - low, S1: weighted / 2 - high };
  }
  const result = { P: basis };
  if (type === 'fibonacci') {
    [0.382, 0.618, 1].forEach((factor, i) => { result[`R${i + 1}`] = basis + factor * range; result[`S${i + 1}`] = basis - factor * range; });
    return result;
  }
  if (type === 'camarilla') {
    [12, 6, 4, 2].forEach((denominator, i) => { result[`R${i + 1}`] = close + 1.1 * range / denominator; result[`S${i + 1}`] = close - 1.1 * range / denominator; });
    return result;
  }
  result.R1 = 2 * basis - low;
  result.S1 = 2 * basis - high;
  result.R2 = basis + range;
  result.S2 = basis - range;
  if (type === 'classic') {
    for (const i of [3, 4]) { result[`R${i}`] = basis + (i - 1) * range; result[`S${i}`] = basis - (i - 1) * range; }
  } else if (type === 'woodie') {
    result.R3 = high + 2 * (basis - low);
    result.S3 = low - 2 * (high - basis);
    result.R4 = result.R3 + range;
    result.S4 = result.S3 - range;
  } else {
    for (const i of type === 'floor' ? [3] : [3, 4, 5]) {
      result[`R${i}`] = (i - 1) * basis + high - (i - 1) * low;
      result[`S${i}`] = (i - 1) * basis + low - (i - 1) * high;
    }
  }
  if (type === 'floor') result.R3 = basis - result.S1 + result.R2;
  return result;
}

function parseResolution(value) {
  if (typeof value === 'string' && /^[SDWMT]$/.test(value)) value = '1' + value;
  if (typeof value !== 'string' || !/^[1-9]\d*(?:[SDWMT])?$/.test(value)) throw new RangeError('interval/periodResolution must be a positive TradingView-style resolution such as 60, 1D, 1W, 1M');
  const match = value.match(/^([1-9]\d*)([SDWMT]?)$/);
  const count = Number(match[1]);
  if (!Number.isSafeInteger(count) || count > 1000000) throw new RangeError('Resolution multiplier exceeds supported numeric range');
  return { count, unit: match[2] || 'minutes' };
}

function validateCalendar(p, bars) {
  const resolution = parseResolution(p.interval);
  if (typeof p.timezone !== 'string' || !p.timezone) throw new RangeError('timezone must be an explicit IANA timezone');
  try { new Intl.DateTimeFormat('en-US', { timeZone: p.timezone }).format(0); } catch { throw new RangeError(`Unknown timezone ${p.timezone}`); }
  const asOf = p.asOf === null ? bars.at(-1)?.time ?? null : p.asOf;
  if (asOf !== null && (!Number.isSafeInteger(asOf) || Math.abs(asOf) >= 1e11)) throw new RangeError('asOf must be signed UTC seconds');
  if (bars.length && asOf < bars.at(-1).time) throw new RangeError('asOf precedes a supplied primary observation');
  return { resolution, asOf };
}

function timezoneOffsetSeconds(time, timezone) {
  if (timezone === 'Etc/UTC' || timezone === 'UTC') return 0;
  const formatter = new Intl.DateTimeFormat('en-US', { timeZone: timezone, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23', era: 'short', calendar: 'gregory', numberingSystem: 'latn' });
  const parts = Object.fromEntries(formatter.formatToParts(new Date(time * 1000)).map(part => [part.type, part.value]));
  const date = new Date(0);
  const year = parts.era === 'BC' ? 1 - Number(parts.year) : Number(parts.year);
  date.setUTCFullYear(year, Number(parts.month) - 1, Number(parts.day));
  date.setUTCHours(Number(parts.hour), Number(parts.minute), Number(parts.second), 0);
  return date.getTime() / 1000 - time;
}

function nativeYearStart(time, timezone) {
  const year = new Date(time * 1000).getUTCFullYear();
  const leap = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0);
  const spanDays = leap ? 366 : 365;
  const uncorrected = time - spanDays * 86400;
  return { time: uncorrected + timezoneOffsetSeconds(time, timezone) - timezoneOffsetSeconds(uncorrected, timezone), spanDays };
}

function checkAvailability(record, key, label, required = true) {
  const value = record[key];
  if (value === null || value === undefined) { if (required) throw requiredData(`${label}.${key}`); return null; }
  if (!Number.isSafeInteger(value) || Math.abs(value) >= 1e11 || value < record.time) throw new RangeError(`${label}.${key} must be signed UTC seconds at or after its bar coordinate`);
  return value;
}

function calculate52Week(bars, p, warnings) {
  const { asOf, resolution } = validateCalendar(p, bars);
  const isPrimaryDaily = resolution.unit === 'D' && resolution.count === 1 && p.dailyBars === null;
  const input = isPrimaryDaily ? bars : p.dailyBars;
  if (input === null) throw requiredData('dailyBars; native 52Week requires daily data, or interval=1D primary');
  validateBars(input);
  const selected = [];
  for (let i = 0; i < input.length; i += 1) {
    const record = input[i];
    const availableAt = isPrimaryDaily ? record.time : checkAvailability(record, 'availableAt', `dailyBars[${i}]`);
    if (asOf !== null && record.time <= asOf && availableAt <= asOf) selected.push({ record, availableAt });
  }
  const latest = selected.at(-1);
  const boundary = latest ? nativeYearStart(latest.record.time, p.timezone) : null;
  const graphics = { kind: 'horizontal_levels', snapshot: true, knownAt: asOf, lines: [], source: { kind: isPrimaryDaily ? 'primary_daily' : 'explicit_daily', interval: '1D', timezone: p.timezone, asOf, windowStart: boundary?.time ?? null, spanDays: boundary?.spanDays ?? null, boundaryConvention: 'CURRENT_UTC_YEAR_DAY_SPAN_DST_OFFSET_CORRECTED_STRICT_AFTER', completeness: 'NO_AVAILABLE_DAILY_DATA' } };
  if (!latest) return { lines: [], graphics };
  // The native upper-bound lookup requires at least one observed daily point at/before the cutoff.
  if (!selected.some(item => item.record.time <= boundary.time)) { graphics.source.completeness = 'INSUFFICIENT_ONE_YEAR_ANCHOR_HISTORY'; return { lines: [], graphics }; }
  const window = selected.filter(item => item.record.time > boundary.time);
  const high = Math.max(...window.map(item => item.record[p.highSource]));
  const low = Math.min(...window.map(item => item.record[p.lowSource]));
  const knownAt = Math.max(...window.map(item => item.availableAt));
  graphics.source.completeness = 'DECLARED_AVAILABLE_DAILY_WINDOW';
  graphics.source.observations = window.length;
  graphics.lines = [{ name: '52 week high', price: high }, { name: '52 week low', price: low }].map(item => ({ ...item, startTime: latest.record.time, endTime: latest.record.time, extendLeft: true, extendRight: true, knownAt, color: '#5D606B', lineWidth: 2, lineStyle: 'dashed' }));
  warnings.add('52W_CURRENT_SNAPSHOT: Native output is two current horizontal graphics, not a per-bar historical trading series. Native year span is UTC-year days with timezone offset correction.');
  return { lines: [], graphics };
}

function pivotResolution(p, resolution) {
  if (p.pivTimeFrame !== 'auto') return { daily: '1D', weekly: '1W', monthly: '1M', yearly: '12M' }[p.pivTimeFrame];
  return resolution.unit === 'W' || resolution.unit === 'M' ? '12M' : resolution.unit === 'D' ? '1M' : resolution.unit === 'minutes' && resolution.count > 15 ? '1W' : '1D';
}

function utcPeriodEnd(time, resolution) {
  if (resolution === '1D') return time + 86400;
  if (resolution === '1W') return time + 7 * 86400;
  const date = new Date(time * 1000);
  date.setUTCMonth(date.getUTCMonth() + (resolution === '12M' ? 12 : 1), 1);
  date.setUTCHours(0, 0, 0, 0);
  return date.getTime() / 1000;
}

function calculatePivots(bars, p, warnings) {
  const { resolution, asOf } = validateCalendar(p, bars);
  const selectedResolution = pivotResolution(p, resolution);
  if (p.session !== null && (typeof p.session !== 'string' || !p.session)) throw new RangeError('session must be a nonempty provider declaration, or null when unknown');
  const incompatible = (resolution.unit === 'D' && selectedResolution === '1D') || (resolution.unit === 'W' && ['1D', '1W'].includes(selectedResolution)) || (resolution.unit === 'M' && ['1D', '1W', '1M'].includes(selectedResolution));
  if (incompatible) throw new RangeError('Selected pivot timeframe cannot be displayed at this primary resolution in the native study');
  if (p.periodBars === null) throw requiredData(`periodBars at Auto/selected resolution ${selectedResolution}`);
  if (p.periodResolution === null) throw requiredData('periodResolution matching the explicitly supplied periodBars');
  const periodSpec = parseResolution(p.periodResolution);
  const canonicalPeriod = periodSpec.unit === 'minutes' ? String(periodSpec.count) : `${periodSpec.count}${periodSpec.unit}`;
  if (canonicalPeriod !== selectedResolution) throw new RangeError(`periodResolution ${p.periodResolution} differs from selected native ${selectedResolution}`);
  validateBars(p.periodBars);
  const available = p.periodBars.map((record, i) => {
    const availableAt = checkAvailability(record, 'availableAt', `periodBars[${i}]`);
    const openAvailableAt = checkAvailability(record, 'openAvailableAt', `periodBars[${i}]`);
    if (openAvailableAt > availableAt) throw new RangeError(`periodBars[${i}].openAvailableAt exceeds full-record availableAt`);
    const endTime = checkAvailability(record, 'endTime', `periodBars[${i}]`, false);
    if (endTime !== null && endTime <= record.time) throw new RangeError(`periodBars[${i}].endTime must be after period time`);
    return { record, availableAt, openAvailableAt, endTime };
  });
  const periods = [];
  for (let i = 1; asOf !== null && i < available.length; i += 1) {
    const previous = available[i - 1];
    const current = available[i];
    const knownAt = Math.max(previous.availableAt, current.openAvailableAt);
    if (current.record.time > asOf || knownAt > asOf) continue;
    const levels = pivotLevels(previous.record, current.record.open, p.pivotType);
    for (const value of Object.values(levels)) if (!valid(value)) throw new RangeError('Pivot level exceeded finite numeric range');
    const next = available[i + 1];
    const nextTime = next && next.record.time <= asOf && next.openAvailableAt <= asOf ? next.record.time : null;
    const endTime = current.endTime ?? nextTime ?? ((p.timezone === 'Etc/UTC' || p.timezone === 'UTC') && p.session === '24x7' ? utcPeriodEnd(current.record.time, selectedResolution) : null);
    periods.push({ startTime: current.record.time, endTime, knownAt, levels });
  }
  let retained = p.showHistoricalPivots === 'off' ? periods.slice(-1) : periods.slice(-p.lookBack);
  if (bars.length && retained.length) {
    const first = bars[0].time;
    const index = retained.findIndex(period => period.startTime > first);
    if (index > 1) retained = retained.slice(index - 1);
    else if (index < 0) retained = retained.slice(-1);
  }
  const lines = retained.flatMap(period => Object.entries(period.levels).map(([name, price]) => ({ name, price, startTime: period.startTime, endTime: period.endTime, extendLeft: false, extendRight: period.endTime === null, knownAt: period.knownAt, color: '#FF9800', lineWidth: 1, lineStyle: 'solid' })));
  warnings.add('PIVOT_NON_SERIES_SNAPSHOT: Period data/availability are explicit; Auto uses the native resolution mapping. Calendar end is derived only for UTC 24x7, otherwise supplied end/next-period coordinate or unknown. This is not a fabricated historical plot.');
  return { lines: [], graphics: { kind: 'horizontal_levels', snapshot: true, knownAt: asOf, lines, periods: retained, source: { kind: 'explicit_period_ohlcv', periodResolution: selectedResolution, interval: p.interval, timezone: p.timezone, session: p.session, asOf, availability: 'EXPLICIT_AVAILABLE_AT_AND_OPEN_AVAILABLE_AT', periodEndStatus: lines.some(line => line.endTime === null) ? 'PARTIAL_UNKNOWN_SESSION_END' : 'DECLARED_OR_UTC_24X7', originalParity: 'NOT_RUN' } } };
}

function calculateVwap(bars, values, volume, p, warnings) {
  const data = empty(bars.length);
  const upper = empty(bars.length);
  const lower = empty(bars.length);
  let weight = 0;
  let mean = 0;
  let m2 = 0;
  let known = true;
  let previousKey;
  const anchorKey = time => {
    if (p.anchor === 'utc_day') return Math.floor(time / 86400);
    if (p.anchor === 'utc_week') return Math.floor((time + 3 * 86400) / 604800);
    if (p.anchor === 'utc_month') { const date = new Date(time * 1000); return `${date.getUTCFullYear()}-${date.getUTCMonth()}`; }
    return 'dataset';
  };
  if (p.anchor !== 'dataset') warnings.add('UTC_ANCHOR: Calendar resets use UTC, not an inferred exchange session; session-accurate anchoring requires provider calendar integration.');
  else warnings.add('DATASET_ANCHOR: VWAP starts at the first supplied bar, which may be inside a trading session.');
  for (let i = 0; i < bars.length; i += 1) {
    const key = anchorKey(bars[i].time);
    if (key !== previousKey) { weight = 0; mean = 0; m2 = 0; known = true; previousKey = key; }
    if (!valid(volume[i])) known = false;
    if (!known) continue;
    if (volume[i] > 0) {
      const nextWeight = weight + volume[i];
      const delta = values[i] - mean;
      const nextMean = mean + volume[i] * delta / nextWeight;
      m2 += volume[i] * delta * (values[i] - nextMean);
      weight = nextWeight;
      mean = nextMean;
    }
    if (weight > 0) {
      const width = p.bandMultiplier * Math.sqrt(Math.max(0, m2 / weight));
      data[i] = mean;
      upper[i] = mean + width;
      lower[i] = mean - width;
    }
  }
  return [line('VWAP', data), line('Upper', upper), line('Lower', lower)];
}

function calculateSupertrend(bars, p) {
  const atr = rma(trueRange(bars, false), p.length);
  const up = empty(bars.length);
  const down = empty(bars.length);
  const trend = empty(bars.length);
  const upArrow = empty(bars.length);
  const downArrow = empty(bars.length);
  const direction = Array(bars.length).fill(0);
  let upper = 0;
  let lower = 0;
  let previousStop = null;
  for (let i = 0; i < bars.length; i += 1) {
    if (!valid(atr[i])) continue;
    const middle = (bars[i].high + bars[i].low) / 2;
    const basicUpper = middle + p.multiplier * atr[i];
    const basicLower = middle - p.multiplier * atr[i];
    const oldUpper = upper;
    lower = basicLower > lower || bars[i - 1].close < lower ? basicLower : lower;
    upper = basicUpper < upper || bars[i - 1].close > upper ? basicUpper : upper;
    const state = !valid(atr[i - 1]) ? 1 : previousStop === oldUpper ? bars[i].close > upper ? -1 : 1 : bars[i].close < lower ? 1 : -1;
    previousStop = state === -1 ? lower : upper;
    if (i < p.length) continue;
    direction[i] = state;
    trend[i] = previousStop;
    if (state === -1) up[i] = lower;
    else down[i] = upper;
    if (state !== direction[i - 1]) (state === -1 ? upArrow : downArrow)[i] = 1;
  }
  const markers = bars.flatMap((bar, i) => upArrow[i] === 1 ? [{ time: bar.time, price: bar.low, shape: 'arrowUp', color: '#00FF00', knownAt: bar.time }] : downArrow[i] === 1 ? [{ time: bar.time, price: bar.high, shape: 'arrowDown', color: '#FF0000', knownAt: bar.time }] : []);
  return { lines: [line('Supertrend', trend, p.length, { colors: direction.map(value => value === -1 ? '#008000' : '#800000') }), line('Up trend', up, p.length, { display: 'hidden' }), line('Down trend', down, p.length, { display: 'hidden' }), line('Direction', direction, 0, { pane: 'oscillator', display: 'hidden' }), line('Up Arrow', upArrow, p.length, { pane: 'price', display: 'markers' }), line('Down Arrow', downArrow, p.length, { pane: 'price', display: 'markers' })], markers };
}

function calculateSar(bars, p) {
  const output = empty(bars.length);
  if (bars.length < 2) return output;
  let rising = bars[1].close - bars[0].close > 1e-10;
  let state = rising ? bars[0].low : bars[0].high;
  let extreme = rising ? bars[1].high : bars[1].low;
  let acceleration = p.start;
  for (let i = 1; i < bars.length; i += 1) {
    const bar = bars[i];
    let next = state + acceleration * (extreme - state);
    let reversal = false;
    if (rising && next - bar.low > 1e-10) {
      rising = false; reversal = true; next = Math.max(bar.high, extreme); extreme = bar.low; acceleration = p.start;
    } else if (!rising && bar.high - next > 1e-10) {
      rising = true; reversal = true; next = Math.min(bar.low, extreme); extreme = bar.high; acceleration = p.start;
    }
    if (i > 1 && !reversal && (rising ? bar.high - extreme > 1e-10 : extreme - bar.low > 1e-10)) {
      extreme = rising ? bar.high : bar.low;
      acceleration = Math.min(p.maximum, acceleration + p.increment);
    }
    next = rising ? Math.min(next, bars[i - 1].low) : Math.max(next, bars[i - 1].high);
    if (i > 1) next = rising ? Math.min(next, bars[i - 2].low) : Math.max(next, bars[i - 2].high);
    output[i] = next;
    state = next;
  }
  return output;
}

function calculateRegression(values, p) {
  const endpoint = empty(values.length);
  const upper = empty(values.length);
  const lower = empty(values.length);
  const slopeValues = empty(values.length);
  const n = p.length;
  const xMean = (n - 1) / 2;
  const sxx = n * (n * n - 1) / 12;
  const means = sma(values, n);
  for (let i = n - 1; i < values.length; i += 1) {
    let covariance = 0;
    for (let j = 0; j < n; j += 1) covariance += (j - xMean) * (values[i - n + 1 + j] - means[i]);
    const slope = covariance / sxx;
    const intercept = means[i] - slope * xMean;
    let residual = 0;
    for (let j = 0; j < n; j += 1) residual += (values[i - n + 1 + j] - (intercept + slope * j)) ** 2;
    const width = p.deviations * Math.sqrt(residual / n);
    endpoint[i] = intercept + slope * (n - 1);
    upper[i] = endpoint[i] + width;
    lower[i] = endpoint[i] - width;
    slopeValues[i] = slope;
  }
  return [line('Regression', endpoint, n - 1), line('Upper', upper, n - 1), line('Lower', lower, n - 1), line('Slope', slopeValues, n - 1, { pane: 'oscillator' })];
}

/**
 * All output times are actual observation times. `offset` is only a rendering instruction.
 * warmup is the number of initial bars hidden before each plot's nominal first calculation.
 */
export function calculateIndicator(requestedId, bars, params = {}) {
  const exact = typeof requestedId === 'string' ? requestedId.trim().toLowerCase() : '';
  const normalized = exact.replace(/[\s-]+/g, '_');
  const id = officialAliases.get(exact) ?? aliases[normalized] ?? normalized;
  const definition = definitions.get(id);
  if (!definition) throw new RangeError(`Unknown indicator: ${String(requestedId)}`);
  validateBars(bars);
  const parameters = parametersFor(definition, params);
  const warnings = new Set();
  let startIndex = 0;
  let fromIndex = null;
  let contextReceipt = { mode: 'available_history', sourceStartTime: bars[0]?.time ?? null, sourceStartIndex: 0 };
  if (parameters.calculationContext?.mode === 'native_window') {
    fromIndex = bars.findIndex(bar => bar.time === parameters.calculationContext.fromTime);
    if (fromIndex < 0) throw new RangeError('calculationContext.fromTime must match an existing primary bar time');
    if (parameters.seed === 'first') throw new RangeError('native_window requires the observed SMA initialization; first seed is an independent extension');
    let depth;
    let provenance = 'STATIC_DEPTH_DECLARATION_WITH_NATIVE_FIXTURE_MATCH';
    if (['sma', 'ema', 'rsi'].includes(id)) depth = parameters.length + parameters.smoothingLength;
    else if (id === 'macd') depth = Math.max(parameters.fastLength, parameters.slowLength) + parameters.signalLength;
    else if (id === 'atr' || id === 'bollinger') depth = parameters.length;
    else if (id === 'dema') depth = 2 * parameters.length;
    else if (id === 'tema' || id === 'trix') depth = 3 * parameters.length;
    else if (id === 'adx') depth = parameters.length + parameters.adxLength;
    else if (id === 'dmi') depth = 2 * parameters.length + parameters.adxLength;
    else if (id === 'chaikin_volatility') depth = parameters.length + parameters.rocLength;
    else if (id === 'connors_rsi') depth = parameters.rankLength;
    else if (id === 'stoch_rsi') depth = parameters.rsiLength + parameters.length + parameters.smoothK + parameters.smoothD;
    else if (id === 'relative_volatility') depth = parameters.length + 12;
    else if (id === 'tsi' || id === 'smi_ergodic') depth = parameters.longLength + parameters.shortLength + parameters.signalLength;
    else if (id === 'klinger') { depth = parameters.forceConvention === 'native_signed_volume' && parameters.fastLength === 34 && parameters.slowLength === 55 && parameters.signalLength === 13 ? 66 : Math.max(parameters.fastLength, parameters.slowLength) + parameters.signalLength; provenance = 'STATIC_NATIVE_DEFAULT_DEPTH_PARAMETER_EXTENSION_NOT_CALIBRATED'; }
    else if (id === 'obv') depth = parameters.smoothingLength;
    else if (id === 'hma') depth = Math.ceil(parameters.length * 1.5);
    else if (id === 'dpo') depth = parameters.length + Math.floor(parameters.length / 2) + 1;
    else if (id === 'zero_trend_volatility') depth = parameters.length + 1;
    else if (id === 'guppy') depth = Math.max(...Array.from({ length: 12 }, (_, i) => parameters[`length${i + 1}`]));
    else if (id === 'alligator') depth = Math.max(parameters.jawLength, parameters.teethLength, parameters.lipsLength);
    else if (id === 'ema_cross' || id === 'ma_cross' || id === 'ma_ema_cross' || id === 'chaikin_oscillator' || id === 'volume_oscillator') depth = Math.max(parameters.fastLength, parameters.slowLength);
    else if (id === 'keltner') depth = Math.max(parameters.length, parameters.atrLength);
    else if (id === 'mass_index') depth = Math.max(parameters.length, parameters.emaLength);
    else if (id === 'chande_kroll') depth = Math.max(parameters.length, parameters.stopLength - 1);
    else if (['force_index', 'rma', 'mcginley', 'moving_average_adaptive', 'relative_vigor', 'supertrend'].includes(id)) depth = parameters.length;
    else if (id === 'fisher_transform' || id === 'standard_error_bands') depth = parameters.length - 1;
    else if (id === 'pvt' || id === 'adl') depth = 1;
    else if (id === 'pivot_points') depth = parameters.lookBack + 2;
    else if (id === 'high_low_52_week') depth = 0;
    else if (id === 'parabolic_sar') depth = 2;
    else if (id === 'accelerator') depth = Math.max(parameters.fastLength, parameters.slowLength, parameters.signalLength);
    else if (id === 'ichimoku') depth = Math.max(parameters.conversionLength, parameters.baseLength, parameters.spanLength) - 1;
    else if (id === 'fractals') depth = Math.max(parameters.rightBars, parameters.leftBars + parameters.rightBars + 4);
    else if (id === 'asi') { depth = 1; provenance = 'NO_EXTRA_DEPTH_DECLARATION_NATIVE_DATASET_BASELINE_MATCH'; }
    else if (id === 'volatility_index') { depth = parameters.smoothing === 'ema' ? 2 * parameters.length + 2 : parameters.length + 1; provenance = 'STATIC_STATE_WARMUP_WITH_CONTEXT_BOUNDARY_PENDING'; }
    else throw new RangeError(`REFERENCE_REQUIRED: native_window context depth is not calibrated for ${id}; use available_history`);
    startIndex = Math.max(0, fromIndex - depth);
    contextReceipt = { mode: 'native_window', fromTime: parameters.calculationContext.fromTime, sourceStartIndex: startIndex, sourceStartTime: bars[startIndex].time, warmupDepth: depth, provenance, windowDispatchStatus: 'NOT_RUN_OTHER_SETTINGS_OR_DATA', calibrationScope: 'NATIVE_V33_FIXED_SYNTHETIC_FIXTURES', referenceVersion: '33' };
    warnings.add('NATIVE_WINDOW_CONTEXT: Initialization is tied to caller-supplied fromTime and documented study depth; outputs before that time stay null. This is a declared context, not an arbitrary best-fit prefix.');
  }
  const calculationBars = bars.slice(startIndex);
  const calculation = calculate(definition, calculationBars, parameters, warnings);
  const lines = Array.isArray(calculation) ? calculation : calculation.lines;
  if (parameters.showSmoothing === 'on' && ['sma', 'ema', 'rsi', 'obv'].includes(id)) {
    const primary = lines[0];
    lines.push(line('Smoothed MA', movingAverage(primary.data, parameters.smoothingLength, parameters.smoothingType, 'sma'), primary.warmup + parameters.smoothingLength - 1));
  }
  const series = lines.map(plot => ({
    name: plot.name, type: plot.type, pane: plot.pane ?? (definition.overlay ? 'price' : 'oscillator'),
    warmup: plot.warmup, ...(plot.display ? { display: plot.display } : {}), offset: (plot.offset ?? 0) + (parameters.offset ?? 0),
    values: bars.map((bar, absoluteIndex) => {
      const i = absoluteIndex - startIndex;
      const value = i < 0 || (fromIndex !== null && absoluteIndex < fromIndex) ? null : plot.data[i];
      if (value !== null && !valid(value)) throw new RangeError(`${id}/${plot.name} produced a non-finite value at bars[${i}]; input magnitude exceeds numeric range`);
      return { time: bar.time, value, ...(i >= 0 && plot.colors?.[i] && value !== null ? { color: plot.colors[i] } : {}) };
    }),
  }));
  const fills = ['bollinger', 'donchian', 'keltner'].includes(id) ? [{ id: 'band_fill', from: 'Upper', to: 'Lower', color: '#2196F3', opacity: 0.05 }] : id === 'ichimoku' ? [{ id: 'cloud', from: 'Leading A', to: 'Leading B', color: '#000080', opacity: 0.1, colorValues: bars.flatMap((bar, i) => {
    const a = series.find(plot => plot.name === 'Leading A').values[i].value;
    const b = series.find(plot => plot.name === 'Leading B').values[i].value;
    return valid(a) && valid(b) ? [{ time: bar.time, color: a - b > 1e-10 ? '#43A047' : '#F23645' }] : [];
  }) }] : [];
  const markers = calculation.markers?.filter(marker => fromIndex === null || marker.knownAt >= parameters.calculationContext.fromTime);
  return { id, parameters, source_bar_fingerprint: sourceFingerprint(bars), calculationContext: contextReceipt, warmup: Math.max(0, ...series.map(plot => plot.warmup)), series, warnings: [...warnings], ...(fills.length ? { fills } : {}), ...(calculation.profile ? { profile: calculation.profile } : {}), ...(calculation.geometry ? { geometry: calculation.geometry } : {}), ...(calculation.graphics ? { graphics: calculation.graphics } : {}), ...(markers ? { markers } : {}) };
}
