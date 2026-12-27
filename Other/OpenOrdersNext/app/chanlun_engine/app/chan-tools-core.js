(function () {
  'use strict';
  // Display calculations only. The caller supplies the visible complete prefix;
  // this module does not select an observation clock or make structural claims.
  const LIMITS = Object.freeze({period_min: 1, period_max: 1000, max_lines: 8, boll_mult_min: 0.1, boll_mult_max: 10});
  const DEFAULT_SETTINGS = Object.freeze({
    ma: Object.freeze([5, 10, 20].map(period => Object.freeze({period, enabled: true}))),
    ema: Object.freeze([12, 26].map(period => Object.freeze({period, enabled: true}))),
    boll: Object.freeze({period: 20, mult: 2, enabled: true}),
    macd: Object.freeze({fast: 12, slow: 26, signal: 9, enabled: true})
  });
  const own = (value, key, fallback) => Object.hasOwn(value, key) ? value[key] : fallback;
  function object(value, keys, label) {
    if (!value || typeof value !== 'object' || Array.isArray(value) || Object.keys(value).some(key => !keys.includes(key))) throw new TypeError(label + '设置格式或字段无效。');
    return value;
  }
  function period(value, label) {
    if (!Number.isInteger(value) || value < LIMITS.period_min || value > LIMITS.period_max) throw new RangeError(label + '周期须为1—1000的整数。');
    return value;
  }
  function enabled(value, label) {
    if (typeof value !== 'boolean') throw new TypeError(label + '开关须为布尔值。');
    return value;
  }
  function lines(value, label) {
    if (!Array.isArray(value) || value.length > LIMITS.max_lines) throw new RangeError(label + '须为最多8条均线的数组。');
    const seen = new Set();
    return Array.from(value, item => {
      object(item, ['period', 'enabled'], label);
      const n = period(item.period, label);
      if (seen.has(n)) throw new RangeError(label + '周期不能重复。');
      seen.add(n);
      return {period: n, enabled: enabled(own(item, 'enabled', true), label)};
    });
  }
  function normalizeSettings(input) {
    const value = input === undefined ? {} : object(input, ['ma', 'ema', 'boll', 'macd'], '指标');
    const boll = object(own(value, 'boll', {}), ['period', 'mult', 'enabled'], 'BOLL');
    const macd = object(own(value, 'macd', {}), ['fast', 'slow', 'signal', 'enabled'], 'MACD');
    const result = {
      ma: lines(own(value, 'ma', DEFAULT_SETTINGS.ma), 'MA'),
      ema: lines(own(value, 'ema', DEFAULT_SETTINGS.ema), 'EMA'),
      boll: {
        period: period(own(boll, 'period', DEFAULT_SETTINGS.boll.period), 'BOLL'),
        mult: own(boll, 'mult', DEFAULT_SETTINGS.boll.mult),
        enabled: enabled(own(boll, 'enabled', DEFAULT_SETTINGS.boll.enabled), 'BOLL')
      },
      macd: {
        fast: period(own(macd, 'fast', DEFAULT_SETTINGS.macd.fast), 'MACD快线'),
        slow: period(own(macd, 'slow', DEFAULT_SETTINGS.macd.slow), 'MACD慢线'),
        signal: period(own(macd, 'signal', DEFAULT_SETTINGS.macd.signal), 'MACD信号线'),
        enabled: enabled(own(macd, 'enabled', DEFAULT_SETTINGS.macd.enabled), 'MACD')
      }
    };
    if (typeof result.boll.mult !== 'number' || !Number.isFinite(result.boll.mult) || result.boll.mult < LIMITS.boll_mult_min || result.boll.mult > LIMITS.boll_mult_max) throw new RangeError('BOLL倍数须为0.1—10的有限数值。');
    if (result.macd.fast >= result.macd.slow) throw new RangeError('MACD快线周期须小于慢线周期。');
    return result;
  }
  function priceBar(bar, index) {
    if (!bar || typeof bar !== 'object' || Array.isArray(bar)) throw new TypeError('第' + (index + 1) + '根K线无效。');
    for (const key of ['open', 'high', 'low', 'close']) if (typeof bar[key] !== 'number' || !Number.isFinite(bar[key])) throw new TypeError('第' + (index + 1) + '根' + key + '须为有限数值。');
    if (bar.high < Math.max(bar.open, bar.close, bar.low) || bar.low > Math.min(bar.open, bar.close, bar.high)) throw new RangeError('第' + (index + 1) + '根最高/最低价与OHLC不一致。');
    return bar;
  }
  function finiteResult(value) {
    if (!Number.isFinite(value)) throw new RangeError('计算结果超出有限数值范围。');
    return value;
  }
  const unknown = count => Array(count).fill(null);
  function sma(closes, n) {
    const values = unknown(closes.length);
    // Compensated, period-scaled rolling sum avoids losing small contributions
    // when a much larger value enters or leaves the trailing window.
    let sum = 0, correction = 0;
    const add = value => {
      const next = sum + value;
      correction += Math.abs(sum) >= Math.abs(value) ? (sum - next) + value : (value - next) + sum;
      sum = next;
    };
    for (let i = 0; i < closes.length; i++) {
      if (i >= n) add(-closes[i - n] / n);
      add(closes[i] / n);
      if (i >= n - 1) values[i] = finiteResult(sum + correction);
    }
    return values;
  }
  function ema(closes, n) {
    if (!closes.length) return [];
    let value = closes[0];
    return closes.map(price => {
      value += (price - value) * (2 / (n + 1));
      return finiteResult(value);
    });
  }
  function indicators(bars, input) {
    if (!Array.isArray(bars)) throw new TypeError('K线须为数组。');
    const settings = normalizeSettings(input), closes = Array.from(bars, (bar, index) => priceBar(bar, index).close), count = bars.length;
    const result = {
      ma: settings.ma.map(line => ({period: line.period, values: line.enabled ? sma(closes, line.period) : unknown(count)})),
      ema: settings.ema.map(line => ({period: line.period, values: line.enabled ? ema(closes, line.period) : unknown(count)})),
      boll: {upper: unknown(count), middle: unknown(count), lower: unknown(count)},
      macd: {dif: unknown(count), dea: unknown(count), histogram: unknown(count)},
      convention: {
        input: 'caller_supplied_visible_complete_prefix', price_field: 'close',
        ma: 'trailing_SMA_full_window',
        ema: {seed: 'first_visible_close', alpha: '2/(period+1)', adjust: false, warmup: 0},
        boll: {middle: 'trailing_SMA_full_window', standard_deviation: 'population', ddof: 0},
        macd: {fast: settings.macd.fast, slow: settings.macd.slow, signal: settings.macd.signal, ema_seed: 'first_visible_close', dea_seed: 0, histogram_factor: 2, adjust: false, warmup: 0, engine_default_parameters: [12, 26, 9], matches_engine_default: settings.macd.fast === 12 && settings.macd.slow === 26 && settings.macd.signal === 9},
        disabled: 'aligned_null_values'
      }
    };
    if (settings.boll.enabled) {
      const n = settings.boll.period, middle = sma(closes, n);
      result.boll.middle = middle;
      for (let i = n - 1; i < count; i++) {
        let scale = 0, squares = 0;
        for (let j = i - n + 1; j <= i; j++) scale = Math.max(scale, Math.abs(closes[j]));
        if (scale) for (let j = i - n + 1; j <= i; j++) {
          const delta = closes[j] - middle[i];
          const normalized = Number.isFinite(delta) ? delta / scale : closes[j] / scale - middle[i] / scale;
          squares += normalized * normalized;
        }
        const width = Math.sqrt(squares / n) * scale * settings.boll.mult;
        result.boll.upper[i] = finiteResult(middle[i] + width);
        result.boll.lower[i] = finiteResult(middle[i] - width);
      }
    }
    if (settings.macd.enabled && count) {
      // Same seed and operation order as engine/pattern_analysis.py macd().
      let fast = closes[0], slow = closes[0], dea = 0;
      for (let i = 0; i < count; i++) {
        fast += (closes[i] - fast) * (2 / (settings.macd.fast + 1));
        slow += (closes[i] - slow) * (2 / (settings.macd.slow + 1));
        const dif = fast - slow;
        dea += (dif - dea) * (2 / (settings.macd.signal + 1));
        result.macd.dif[i] = finiteResult(dif);
        result.macd.dea[i] = finiteResult(dea);
        result.macd.histogram[i] = finiteResult(2 * (dif - dea));
      }
    }
    return result;
  }
  function timestamp(value) {
    const parts = typeof value === 'string' && /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d{1,3})?(Z|[+-]\d{2}:\d{2})$/.exec(value);
    if (!parts) throw new TypeError('测量时间须为含时区的ISO时刻。');
    const year = Number(parts[1]), month = Number(parts[2]), day = Number(parts[3]), zone = parts[7], check = new Date(0);
    check.setUTCFullYear(year, month - 1, day); check.setUTCHours(0, 0, 0, 0);
    const stamp = Date.parse(value);
    if (year < 1 || check.getUTCFullYear() !== year || check.getUTCMonth() !== month - 1 || check.getUTCDate() !== day || Number(parts[4]) > 23 || Number(parts[5]) > 59 || Number(parts[6]) > 59 || zone !== 'Z' && (Number(zone.slice(1, 3)) > 23 || Number(zone.slice(4)) > 59) || !Number.isFinite(stamp)) throw new RangeError('测量时间无效。');
    return stamp;
  }
  function measureRange(bars, startIndex, endIndex) {
    if (!Array.isArray(bars)) throw new TypeError('K线须为数组。');
    if (![startIndex, endIndex].every(index => Number.isInteger(index) && index >= 0 && index < bars.length)) throw new RangeError('测量索引须为K线数组内的真实整数位置。');
    const lo = Math.min(startIndex, endIndex), hi = Math.max(startIndex, endIndex);
    let high = -Infinity, low = Infinity, volume = 0, knownVolume = true, previous = -Infinity;
    for (let i = lo; i <= hi; i++) {
      const bar = priceBar(bars[i], i), stamp = timestamp(bar.timestamp);
      if (stamp <= previous) throw new RangeError('测量区间时间须严格递增。');
      previous = stamp; high = Math.max(high, bar.high); low = Math.min(low, bar.low);
      if (bar.volume == null) knownVolume = false;
      else {
        if (typeof bar.volume !== 'number' || !Number.isFinite(bar.volume) || bar.volume < 0) throw new RangeError('测量区间成交量须为非负有限数值或未知。');
        volume += bar.volume;
      }
    }
    const start = bars[startIndex], end = bars[endIndex], change = finiteResult(end.close - start.close);
    return {
      start_index: startIndex, end_index: endIndex, start_time: start.timestamp, end_time: end.timestamp,
      start_price: start.close, end_price: end.close, price_change: change,
      pct_change: start.close === 0 ? null : finiteResult(change / start.close * 100),
      interval_count: hi - lo, bar_count: hi - lo + 1, high, low,
      elapsed_ms: Math.abs(timestamp(end.timestamp) - timestamp(start.timestamp)),
      volume: knownVolume ? finiteResult(volume) : null
    };
  }
  const API = {DEFAULT_SETTINGS, LIMITS, normalizeSettings, indicators, measureRange};
  if (typeof module !== 'undefined' && module.exports) module.exports = API;
  if (typeof window !== 'undefined') window.ChanTools = API;
})();
