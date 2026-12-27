/* app/chan-tools-core.js */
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

;
/* app/chan-force-evidence.js */
(function(root,factory){const api=factory();if(typeof module==='object'&&module.exports)module.exports=api;else root.ChanForceEvidence=api;})(typeof window==='object'?window:globalThis,function(){
'use strict';
const finite=x=>typeof x==='number'&&Number.isFinite(x);
const visible=(clock,snapshot)=>Number.isFinite(Date.parse(clock?.observed_at))&&Date.parse(clock.observed_at)<=Date.parse(snapshot?.as_of);
function evaluate(row,snapshot){
 const force=row?.force||{},closed=force.original_definition_measurement||{},window=force.MA_window_observation||{},aux=force.MACD_auxiliary||{};
 const metric=(key,label,value,clock,eligible=true)=>{
  const areas=value.areas||value.signed_histogram_areas;
  const measured=value.available===true&&visible(clock,snapshot)&&Array.isArray(areas)&&areas.length===2&&areas.every(finite);
  const comparable=measured&&areas[0]>0&&eligible;
  return {key,label,measured,comparable,areas:measured?areas.slice():null,weakening:comparable?areas[1]<areas[0]:null};
 };
 const mapped=force.terminal_actual_extreme_inside_measurement_geometry!==false;
 const ma=metric('MA_closed_subset','闭合均线面积',closed,closed.known_at,mapped);
 const observed=metric('MA_window_observation','均线面积',window,window.known_at,mapped);
 const macd=metric('MACD_auxiliary','MACD面积',aux,row?.known_at,mapped&&aux.price_sampling?.macd_context_eligible!==false);
 if(macd.weakening===true&&force.auxiliary_weakening_observed!==true)macd.weakening=false;
 const primary=ma.comparable?ma:observed.comparable?observed:macd.comparable?macd:null;
 const metrics=[ma.measured?ma:observed,macd].filter(x=>x.measured),votes=metrics.filter(x=>x.comparable);
 const weak=votes.filter(x=>x.weakening===true).length;
 const state=!votes.length?'pending':weak===votes.length?'weaker':weak?'mixed':'not_weaker';
 const labels={pending:'力度待核',weaker:'辅助减弱',mixed:'指标分歧',not_weaker:'未见减弱'};
 return {state,label:labels[state],weakening:state==='weaker'?true:state==='not_weaker'?false:null,
  structuralComplete:row?.structural_comparison_complete===true,closed:ma,window:observed,macd,metrics,
  primary,measurement:primary?.key||'unknown',areas:primary?.areas||null,
  note:state==='mixed'?'均线与MACD结论不一致，分别观察。':state==='weaker'?'本次测量范围内辅助减弱，背驰仍待确认。':state==='not_weaker'?'已测量，当前比较未见一致减弱。':'测量或可比性条件待核。'};
}
return {evaluate,visible};
});

;
/* app/chan-summary.js */
(function () {
  'use strict';
  const C = typeof module !== 'undefined' && module.exports ? require('./core.js') : window.ChanCore;
  const D = typeof module !== 'undefined' && module.exports ? require('./chan-display-core.js') : window.ChanDisplay;
  const F = typeof module !== 'undefined' && module.exports ? require('./chan-force-evidence.js') : window.ChanForceEvidence;
  const TYPES = ['uptrend', 'downtrend', 'consolidation'];
  const TYPE_NAMES = {uptrend: '上涨走势', downtrend: '下跌走势', consolidation: '盘整走势'};
  const stamp = value => typeof value === 'string' ? Date.parse(value) : NaN;
  const finite = value => typeof value === 'number' && Number.isFinite(value);
  const integer = value => Number.isInteger(value) && value >= 0;
  const unique = values => [...new Set(values.filter(value => typeof value === 'string' && value))];
  const periodName = value => ({'30m': '30分钟', '60m': '60分钟', '1d': '日线', '1w': '周线'}[value] || '所选');
  const section = (title, text, part, nodeIds = [], extra = {}) => ({title, text, part, nodeIds: unique(nodeIds), divergenceId: null, ...extra});

  function priceRangeText(low, high, settings) {
    let spec = D.priceSpec([], settings), values;
    while (true) {
      values = [D.formatPrice(low, spec), D.formatPrice(high, spec)];
      if (low === high || values[0] !== values[1]) return values.join('—');
      if (spec.precision === 8) break;
      spec = D.priceSpec([], {precision: spec.precision + 1});
    }
    // Display settings stop at eight decimals. A still narrower true range must
    // retain distinct endpoints, using each number's exact round-trip text.
    return [low, high].map(String).join('—');
  }

  function sourcePrefix(snapshot, options, recursive, proof, cutoff) {
    const bars = options.sourceBars, meta = options.sourceMeta || {}, declared = recursive.source || {};
    const result = {status: 'missing', visibleBarCount: 0, arrivalAssumed: false, warnings: [], latestPrice: null};
    const basis=snapshot?.structure_scope==='primary_model'?recursive.minimum_resolution:'30m';
    if (recursive.status === 'primary_context_incomplete' && Array.isArray(declared.missing_bucket_keys)) {
      const dates = unique(declared.missing_bucket_keys.filter(day => typeof day === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(day))).sort();
      if (dates.length) {
        result.status = 'incomplete'; result.missingBuckets = dates;
        result.warnings.push('历史连续性待核。');
        result.warnings.push((basis === '1w' ? '以下周区间' : '以下交易日') + '没有K线：' + dates.join('、') + '。');
        result.warnings.push('需要区分停牌与取数缺失。K线保留显示，完整结构判断等待来源核对。');
        return result;
      }
    }
    if (!Array.isArray(bars) || !bars.length || meta.timeframe !== basis) {
      result.warnings.push('缺少'+periodName(basis)+'基准来源，结构待核。'); return result;
    }
    if (!Number.isFinite(cutoff) || declared.base_timeframe !== basis || recursive.status === 'source_conflict' || declared.status === 'source_conflict') {
      result.status = 'pending'; result.warnings.push('来源或观察时点待核。'); return result;
    }
    if (!['bar_open', 'bar_close'].includes(meta.timestamp_semantics) ||
        !meta.instrument_id || meta.instrument_id !== declared.instrument_id ||
        !['none', 'forward', 'backward'].includes(meta.adjustment) || meta.adjustment !== declared.adjustment) {
      result.status = 'mismatch'; result.warnings.push('基准来源的证券、复权或时间口径与计算结果不一致。'); return result;
    }
    const timestamps = recursive.base_raw_timestamps;
    const expected = declared.base_closed_count;
    if (!integer(expected) || !expected || !Array.isArray(timestamps) || timestamps.length !== expected ||
        proof.observation_clock?.timestamp_semantics !== meta.timestamp_semantics) {
      result.status = 'pending'; result.warnings.push(periodName(basis)+'来源的时间轴证据不足。'); return result;
    }
    let last = -Infinity, watermark = -Infinity;
    const limit = Math.min(expected, bars.length);
    for (let i = 0; i < limit; i++) {
      const bar = bars[i], at = stamp(bar.timestamp ?? bar.date);
      if (!Number.isFinite(at) || at <= last || at !== stamp(timestamps[i])) {
        result.status = 'mismatch'; result.visibleBarCount = 0;
        result.warnings.push('提供的'+periodName(basis)+'时间轴与计算来源不一致。'); return result;
      }
      if (bar.complete === false || bar.gap_before === true) { result.warnings.push('仅使用缺口或未完成K线之前的完整前缀。'); break; }
      const price = bar.close ?? bar.c;
      if (!finite(price) || bar.completed_at != null && !Number.isFinite(stamp(bar.completed_at))) {
        result.warnings.push('来源时间或价格待核。'); break;
      }
      // A one-bar plan shares the workbench's actual period/arrival validation
      // without validating a later source row into an earlier observation.
      let plan;
      try { plan = C.observationPlan({...meta, bars: [{...bar, timestamp: bar.timestamp ?? bar.date}]}); }
      catch { result.warnings.push('来源时间或价格待核。'); break; }
      if (plan.blocked) { result.warnings.push(plan.blocked); break; }
      watermark = Math.max(watermark, stamp(plan.steps.at(-1)?.as_of));
      if (!Number.isFinite(watermark)) { result.warnings.push('来源时间待核。'); break; }
      if (watermark > cutoff) break;
      result.visibleBarCount = i + 1; last = at;
    }
    const clocks = proof.observation_clock?.watermarks;
    const n = result.visibleBarCount;
    if (n && n < expected && Array.isArray(clocks) && clocks.length === expected &&
        stamp(clocks[n]) === stamp(clocks[n - 1]) && stamp(clocks[n]) <= cutoff) {
      while (result.visibleBarCount && stamp(clocks[result.visibleBarCount - 1]) === stamp(clocks[n])) result.visibleBarCount--;
      result.warnings.push('同批到达的来源尚未齐全，未拆开该观察批次。');
    }
    result.status = result.visibleBarCount ? 'ready' : 'pending';
    result.arrivalAssumed = bars.slice(0, result.visibleBarCount).some(bar => bar.available_at == null);
    const excluded = declared.excluded_primary_indices;
    if (snapshot.structure_scope === 'primary_model' && Array.isArray(excluded) && excluded.length && excluded.every(integer))
      result.warnings.push('有 '+new Set(excluded).size+' 根'+periodName(basis)+'K线完整性未核验通过，未纳入本周期结构计算。');
    if (snapshot.structure_scope !== 'primary_model' && recursive.status === 'base_context_incomplete')
      result.warnings.push('仍有部分'+periodName(options.chartTimeframe)+'K线的30分钟组成未核验完整；细化结果不代表跨周期归属已确认。');
    if (result.visibleBarCount) result.latestPrice = bars[result.visibleBarCount - 1].close ?? bars[result.visibleBarCount - 1].c;
    return result;
  }

  function build(snapshot, options = {}) {
    const priceSettings = D.normalize({precision: options.pricePrecision === undefined ? 'auto' : options.pricePrecision});
    const recursive = snapshot?.recursive_structure || {}, proof = recursive.evidence || {};
    const nodes = proof.dag_nodes || {}, publications = proof.selected_publications;
    const requested = options.asOf == null ? stamp(snapshot?.as_of) : stamp(options.asOf);
    const observed = stamp(snapshot?.as_of), cutoff = Math.min(requested, observed);
    const chosen = Number.isInteger(options.centerLevel) ? options.centerLevel : recursive.center_level;
    const theory = Number.isInteger(chosen) && chosen >= 0 && chosen <= 8 ? chosen : 0;
    const chartTimeframe = options.chartTimeframe || null;
    const basis=snapshot?.structure_scope==='primary_model'?recursive.minimum_resolution:'30m';
    const level = {theory, sourceTimeframe:basis, chartTimeframe, label:snapshot?.structure_scope==='primary_model'?periodName(basis)+'基准'+(theory?'以上'+theory+'层':''):'L'+theory+' · 30分钟来源'};
    const source = sourcePrefix(snapshot, options, recursive, proof, cutoff);
    const fallback = {
      current: section('现状', '本级走势待核。', 'type', [], {type: null, completion: 'pending'}),
      center: section('中枢', '未见可核验的同级中枢。', 'center', [], {centerId: null, range: null, relation: 'unknown', stage: 'forming'}),
      force: section('力度', '完整比较段未齐，力度待核。', 'force', [], {measurement: 'unknown', areas: null, weakening: null}),
      next: section('下一步', '等待完整次级组成与中枢。', 'next')
    };
    const output = {schema: 'chanlun.summary.v1', asOf: Number.isFinite(cutoff) ? new Date(cutoff).toISOString() : null, level, source, sections: fallback};
    if (source.status !== 'ready') {
      fallback.current.text = source.warnings[0] || '当前来源待核。';
      fallback.next.text = source.status === 'incomplete' ? '核对缺少K线的日期是否停牌；其余缺口需要重新取数。' : '补齐同证券、同复权的'+periodName(basis)+'基准来源。';
      return output;
    }
    const count = source.visibleBarCount;
    const visibleClock = clock => clock && integer(clock.required_raw_i) && integer(clock.complete_prefix_count) &&
      clock.complete_prefix_count > clock.required_raw_i && clock.complete_prefix_count <= count &&
      Number.isFinite(stamp(clock.observed_at)) && stamp(clock.observed_at) <= cutoff;
    const hasPublication = (node, kind) => publications && publications[node.id]?.kind === kind && visibleClock(publications[node.id].availability);
    const memo = new Map(), visiting = new Set();
    function seedKnown(node) {
      if (!node || node.kind !== 'center' || !finite(node.zd) || !finite(node.zg) || node.zd > node.zg ||
          !visibleClock(node.formation_evidence?.availability) || !hasPublication(node, 'center_seed') ||
          !Array.isArray(node.seed_child_ids) || node.seed_child_ids.length !== 3 || new Set(node.seed_child_ids).size !== 3) return false;
      const seed = node.seed_child_ids.map(id => nodes[id]);
      return seed.every(child => known(child) && child.level === node.level - 1 && finite(child.actual_range?.low) && finite(child.actual_range?.high)) &&
        Math.max(...seed.map(child => child.actual_range.low)) === node.zd && Math.min(...seed.map(child => child.actual_range.high)) === node.zg;
    }
    function known(node, requireComplete = true) {
      if (!node || typeof node.id !== 'string') return false;
      const key = node.id + ':' + requireComplete;
      if (memo.has(key)) return memo.get(key);
      if (visiting.has(key)) return false;
      visiting.add(key);
      let valid = integer(node.start_i) && integer(node.end_i) && node.start_i <= node.end_i && node.end_i < count && visibleClock(node.availability);
      if (requireComplete) valid &&= node.complete === true;
      if (valid && TYPES.includes(node.kind) && node.complete) {
        valid &&= hasPublication(node, 'completed_movement') && Array.isArray(node.child_ids) && node.child_ids.length > 0 &&
          node.child_ids.every(id => known(nodes[id]));
        if (node.completion_evidence?.availability) valid &&= visibleClock(node.completion_evidence.availability);
      }
      if (valid && TYPES.includes(node.kind)) valid &&= Array.isArray(node.owned_center_ids) && node.owned_center_ids.length > 0 && node.owned_center_ids.every(id => seedKnown(nodes[id]));
      if (valid && node.kind === 'primitive_segment') valid &&= node.complete === true &&
        (proof.base_primitives || []).some(primitive => primitive.id === node.id);
      if (valid && !requireComplete && Array.isArray(node.child_ids)) valid &&= node.child_ids.every(id => known(nodes[id]));
      visiting.delete(key); memo.set(key, !!valid); return !!valid;
    }
    function centerView(alias) {
      const node = nodes[alias?.id];
      if (!node || node.level !== theory || !seedKnown(node)) return null;
      const seed = node.seed_child_ids.map(id => nodes[id]);
      const extentKnown = visibleClock(node.extent_evidence?.availability) && Array.isArray(node.child_ids) && node.child_ids.every(id => known(nodes[id]));
      const proof = node.closed_break_evidence;
      const breakIds = Array.isArray(proof?.departure_ids) && proof.departure_ids.length && typeof proof.return_child_id === 'string' ?
        [...proof.departure_ids, proof.return_child_id] : [];
      const breakKnown = !!(node.status === 'closed' && visibleClock(proof?.availability) && breakIds.length > 1 &&
        breakIds.every(id => known(nodes[id]) && nodes[id].level === node.level - 1));
      const stateKnown = extentKnown && visibleClock(node.availability) && integer(node.end_i) && node.end_i < count &&
        (node.status !== 'closed' || breakKnown) &&
        (!publications[node.id].state_availability || visibleClock(publications[node.id].state_availability));
      // A final center ID contains extent/break state. Before that state is
      // observable, link only its actually known seed components.
      const promoted=stateKnown&&alias.natural_status==='promoted'&&alias.promotion&&visibleClock(alias.promotion.availability);
      return {node, seed, extentKnown, stateKnown, breakKnown:stateKnown&&breakKnown, breakIds:stateKnown&&breakKnown?breakIds:[],
        promotedTo:promoted?alias.promotion.target_level:null, seedStart: seed[0].start_i,
        nodeIds: stateKnown ? [node.id] : node.seed_child_ids.slice()};
    }
    if (!publications) source.warnings.push('缺少结构依据时间，走势与中枢待核。');
    const layer = (recursive.levels || []).find(item => item.level === theory);
    const selected = new Set(proof.selected_movement_ids || []);
    const units = (layer?.units || []).filter(alias => alias.selected !== false && selected.has(alias.id)).map(alias => nodes[alias.id]).filter(node =>
      node && (TYPES.includes(node.kind) || node.kind === 'active_tail') && known(node, node.complete === true));
    units.sort((a, b) => a.start_i - b.start_i || a.end_i - b.end_i);
    const unit = units.at(-1);
    if (unit) {
      const complete = unit.complete === true, name = TYPE_NAMES[unit.kind];
      fallback.current = section('现状', name ? (complete ? '最近完成：' + name + '。' : name + '形成中。') : '末端形成中，走势待定。',
        'type', [unit.id], {type: unit.kind, completion: complete ? 'completed' : 'forming', tailForming: unit.end_i < count - 1});
      if (complete && unit.end_i < count - 1) fallback.current.text += ' 末端待观察。';
    }
    const centers = (layer?.natural_centers || layer?.centers || []).map(centerView).filter(Boolean).sort((a, b) => a.seedStart - b.seedStart);
    const center = centers.at(-1);
    if (!center) {
      if (theory === 0 && Array.isArray(proof.base_primitives)) {
        const completed = proof.base_primitives.filter(alias => known(nodes[alias.id])).length;
        fallback.center.readiness = {state:completed < 3 ? 'minimum_segments_pending' : 'overlap_pending',
          completedBaseSegments:completed, minimumSeedComponents:3, visibleSourceBars:count};
        fallback.center.text = '本次参与计算 '+count+' 根'+periodName(basis)+'K线，已确认 '+completed+' 条基准线段；'+
          (completed < 3 ? '尚不足三条连续完成线段形成最小中枢。' : '尚未见三条连续完成线段形成可核验的共同重叠。');
        fallback.next.text = '继续核对线段完成与三段重叠；没有中枢依据时，不补画本级买卖点。';
      }
      return output;
    }
    const node = center.node, price = source.latestPrice;
    const relation = price > node.zg ? 'above' : price < node.zd ? 'below' : price === node.zg ? 'touch_upper' : price === node.zd ? 'touch_lower' : 'inside';
    const location = {above: '价格在中枢上方', below: '价格在中枢下方', touch_upper: '触及中枢上沿', touch_lower: '触及中枢下沿', inside: '价格在中枢内'}[relation];
    const stage = center.promotedTo!==null ? 'center_promoted' : center.breakKnown ? 'center_closed' :
      relation === 'above' || relation === 'below' ? 'departure_pending' : relation.startsWith('touch') ? 'boundary_touch' : 'inside_position';
    fallback.center = section('中枢', '中枢 ' + priceRangeText(node.zd, node.zg, priceSettings) + '；' + location + '。' +
      (center.promotedTo!==null ? ' 已升至L'+center.promotedTo+'，此框保留升阶前的原核心。' : center.breakKnown ? ' 已由完整次级离开与首次不返回结束。' : !center.stateKnown ? ' 延伸/结束待核。' : ''), center.stateKnown ? 'center' : 'center_seed', center.nodeIds,
      {centerId: center.stateKnown ? node.id : null, range: {zd: node.zd, zg: node.zg}, relation, stage, extentKnown: center.extentKnown, stateKnown: center.stateKnown,
        closedBreakKnown:center.breakKnown, breakNodeIds:center.breakIds, promotedTo:center.promotedTo,
        extending:center.stateKnown&&center.promotedTo===null&&node.status==='active'&&node.child_ids.length>3});
    const rows = center.stateKnown ? (snapshot.pattern_analysis?.divergences || []).filter(row =>
      row.level === theory && (row.center_id === node.id || row.center_key === node.structural_key) && visibleClock(row.known_at) &&
      row.structural_comparison_complete === true && Array.isArray(row.compared_movement_ids) && row.compared_movement_ids.length === 2 &&
      row.compared_movement_ids.every(id => known(nodes[id]))) : [];
    rows.sort((a, b) => stamp(a.known_at.observed_at) - stamp(b.known_at.observed_at) ||
      Number(a.comparison_scope === 'last_center_oscillation_fallback') - Number(b.comparison_scope === 'last_center_oscillation_fallback'));
    const comparison = rows.at(-1);
    if (comparison) {
      const view=F.evaluate(comparison,{...snapshot,as_of:new Date(cutoff).toISOString()});
      const base={divergenceId:comparison.id,comparisonKind:comparison.kind,comparisonScope:comparison.comparison_scope||null};
      fallback.force=section('力度',view.note,'force',comparison.compared_movement_ids,
        {...base,measurement:view.measurement,areas:view.areas,weakening:view.weakening,forceState:view.state,metrics:view.metrics});
    }
    let next = relation === 'above' ? '等待完整次级回试，核对是否重入中枢；单根越界不算三类点。' :
      relation === 'below' ? '等待完整次级回抽，核对是否重入中枢；单根越界不算三类点。' :
      relation.startsWith('touch') ? '触边不代表离开；等待完整次级离开与首次回试。' :
      '观察中枢延伸或完整次级离开、首次回试。';
    if (center.promotedTo!==null) next = '切换L'+center.promotedTo+'查看上级中枢，后续结构按相应级别核对。';
    else if (center.breakKnown) next = '该中枢的完整离开与首次不返回已确认；继续观察后续中枢与走势。';
    else if (!center.stateKnown) next = '先核对中枢延伸/结束，再看后续完整次级走势。';
    fallback.next = section('下一步', next, 'next', center.nodeIds);
    return output;
  }
  const API = {build};
  if (typeof module !== 'undefined' && module.exports) module.exports = API;
  if (typeof window !== 'undefined') window.ChanSummary = API;
})();

;
/* app/chan-share.js */
(function () {
  'use strict';
  const qrFactory = typeof module !== 'undefined' && module.exports ? require('../vendor/ui/qrcode/qrcode.js') : null;
  const C=typeof module!=='undefined'&&module.exports?require('./core.js'):window.ChanCore;
  const FONT = 'system-ui, -apple-system, BlinkMacSystemFont, "PingFang SC", "Microsoft YaHei", sans-serif';
  let ui = null, generation = 0;
  function text(value, label, max, fallback) {
    if (value === undefined || value === null || value === '') return fallback;
    if (typeof value !== 'string' || Array.from(value).length > max || /[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f]/.test(value)) throw new Error(label + '须为最多' + max + '字的文本。');
    return value.replace(/\r\n?/g, '\n').trim() || fallback;
  }
  function parameters(input) {
    if (!input || typeof input !== 'object' || Array.isArray(input)) throw new Error('请提供当前图表和观察信息。');
    if (typeof input.chartDataUrl !== 'string' || input.chartDataUrl.length > 64 * 1024 * 1024 || !/^data:image\/png;base64,iVBORw0KGgo[A-Za-z0-9+/]*={0,2}$/.test(input.chartDataUrl)) throw new Error('请使用当前图表生成的本地PNG图片。');
    let url;
    try { url = new URL(input.url); } catch { throw new Error('二维码网址须为完整的HTTP或HTTPS网站入口。'); }
    if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password || url.search || url.hash || url.href.length > 512) throw new Error('二维码网址须为不含登录信息、查询参数或片段的HTTP或HTTPS网站入口，最长512字符。');
    return {
      chartDataUrl: input.chartDataUrl, url: url.href,
      title: text(input.title, '标题', 80, '缠论分析图'),
      symbol: text(input.symbol, '代码', 48, '未提供'),
      period: text(input.period, '周期', 24, '未提供'),
      asOf: text(input.asOf, '观察时点', 80, '未提供'),
      sourceLabel: text(input.sourceLabel, '数据来源', 200, '来源未说明；是否示例未知'),
      summaryText: text(input.summaryText, '当前结构描述', 400, '当前结构描述未提供。')
    };
  }
  function imageFrom(dataUrl) {
    return new Promise((resolve, reject) => {
      const image = new Image(), timer = setTimeout(() => reject(new Error('图表图片读取超时，请重试。')), 10000);
      image.onload = () => { clearTimeout(timer); resolve(image); };
      image.onerror = () => { clearTimeout(timer); reject(new Error('图表PNG无法读取，请重新生成图表后重试。')); };
      image.decoding = 'async'; image.src = dataUrl;
    });
  }
  function wrap(context, value, width) {
    const lines = [];
    for (const paragraph of value.split('\n')) {
      let line = '';
      for (const character of Array.from(paragraph)) {
        if (line && context.measureText(line + character).width > width) { lines.push(line.trimEnd()); line = character.trimStart(); }
        else line += character;
      }
      lines.push(line);
    }
    return lines;
  }
  function drawCard(image, value) {
    const factory = qrFactory || (typeof window !== 'undefined' && window.qrcode);
    if (typeof factory !== 'function') throw new Error('本地二维码组件未加载，请刷新页面后重试。');
    let qr;
    try { qr = factory(0, 'M'); qr.addData(value.url, 'Byte'); qr.make(); }
    catch { throw new Error('二维码生成失败，请使用更短的网站入口网址。'); }
    if (!image.naturalWidth || !image.naturalHeight) throw new Error('图表图片没有有效尺寸，请重新生成。');
    const width = Math.ceil(Math.max(1200, image.naturalWidth / 0.92)), unit = width / 1200, padding = Math.round(48 * unit), contentWidth = width - 2 * padding;
    const canvas = document.createElement('canvas'), context = canvas.getContext('2d');
    if (!context) throw new Error('浏览器无法绘制图片，请重新打开页面后重试。');
    const blocks = [], font = (size, weight) => (weight || 400) + ' ' + (size * unit) + 'px ' + FONT;
    let y = padding;
    const block = (content, size, lineHeight, gap, weight, colour, available = contentWidth) => {
      context.font = font(size, weight);
      const lines = wrap(context, content, available);
      blocks.push({lines, x: padding, y, font: font(size, weight), lineHeight: lineHeight * unit, colour: colour || '#171717'});
      y += lines.length * lineHeight * unit + gap * unit;
    };
    block(value.title, 36, 49, 12, 600);
    block('代码：' + value.symbol + '    周期：' + value.period, 25, 37, 5);
    block('截至：' + C.formatTime(value.asOf,{empty:value.asOf}), 23, 35, 5, 400, '#444444');
    block('数据来源：' + value.sourceLabel, 23, 35, 24, 400, '#444444');
    const chartY = Math.ceil(y), chartHeight = Math.ceil(contentWidth * image.naturalHeight / image.naturalWidth);
    y = chartY + chartHeight + 22 * unit;
    block('图表：TradingView Lightweight Charts · tradingview.com', 20, 31, 25, 400, '#444444');
    const modules = qr.getModuleCount(), cell = Math.max(4, Math.floor(260 * unit / (modules + 8))), qrSize = (modules + 8) * cell;
    const qrX = width - padding - qrSize, qrY = Math.ceil(y), footerStart = y;
    const summaryWidth = contentWidth - qrSize - 36 * unit;
    block('当前结构', 25, 37, 8, 600, '#171717', summaryWidth);
    block(value.summaryText, 25, 39, 0, 400, '#171717', summaryWidth);
    const qrCaptionHeight = 38 * unit;
    y = Math.max(y, footerStart + qrSize + qrCaptionHeight) + 26 * unit;
    block('网站入口：' + value.url, 20, 31, 0, 400, '#444444');
    const height = Math.ceil(y + padding);
    if (width > 16384 || height > 16384 || width * height > 16777216) throw new Error('分析图尺寸过大，请缩小图表范围后重试。');
    canvas.width = width; canvas.height = height;
    context.fillStyle = '#ffffff'; context.fillRect(0, 0, width, height); context.textBaseline = 'top';
    for (const item of blocks) {
      context.font = item.font; context.fillStyle = item.colour;
      item.lines.forEach((line, index) => context.fillText(line, item.x, item.y + index * item.lineHeight));
    }
    // Use the full source rectangle, including its original attribution. Never crop.
    context.imageSmoothingEnabled = true; context.drawImage(image, padding, chartY, contentWidth, chartHeight);
    context.imageSmoothingEnabled = false; context.fillStyle = '#ffffff'; context.fillRect(qrX, qrY, qrSize, qrSize); context.fillStyle = '#000000';
    for (let row = 0; row < modules; row++) for (let column = 0; column < modules; column++) if (qr.isDark(row, column)) context.fillRect(qrX + (column + 4) * cell, qrY + (row + 4) * cell, cell, cell);
    context.font = font(21); context.textAlign = 'center'; context.fillStyle = '#171717';
    context.fillText('扫码打开网站', qrX + qrSize / 2, qrY + qrSize + 10 * unit);
    const dataUrl = canvas.toDataURL('image/png');
    if (!dataUrl.startsWith('data:image/png;base64,')) throw new Error('图片导出失败，请缩小图表范围后重试。');
    return {dataUrl, width, height};
  }
  function pngFile(dataUrl, name) {
    try {
      if (typeof File !== 'function') return null;
      const binary = atob(dataUrl.slice(dataUrl.indexOf(',') + 1)), bytes = Uint8Array.from(binary, character => character.charCodeAt(0));
      return new File([bytes], name, {type: 'image/png'});
    } catch { return null; }
  }
  function canShare(file) {
    try { return !!file && typeof navigator !== 'undefined' && typeof navigator.share === 'function' && typeof navigator.canShare === 'function' && navigator.canShare({files: [file]}); }
    catch { return false; }
  }
  function ensureDialog() {
    if (ui) return ui;
    if (typeof document === 'undefined' || !document.body) throw new Error('浏览器页面尚未就绪，请稍后重试。');
    const style = document.createElement('style'); style.id = 'chanShareStyle';
    style.textContent = '.chan-share-dialog{width:min(980px,calc(100vw - 24px));max-width:calc(100vw - 24px);max-height:calc(100dvh - 24px);padding:0;border:1px solid var(--line,#35435c);border-radius:9px;background:var(--panel,#171e2b);color:var(--text,#e2e8f0);font:15px/1.6 ' + FONT + ';overflow:auto}.chan-share-dialog::backdrop{background:#050912a6}.chan-share-heading{display:flex;align-items:center;justify-content:space-between;gap:16px;padding:16px 20px}.chan-share-heading h2{margin:0;font-size:18px;font-weight:600}.chan-share-close{font:inherit;font-size:24px;line-height:1;border:0;background:transparent;color:inherit;min-width:42px;min-height:42px;cursor:pointer}.chan-share-status{margin:0;padding:0 20px 14px;font-size:14px;overflow-wrap:anywhere}.chan-share-view{overflow:auto;max-height:65dvh;margin:0 20px;border:1px solid var(--line,#35435c);background:#fff;touch-action:pan-x pan-y pinch-zoom}.chan-share-zoom{display:block;width:100%;padding:0;margin:0;border:0;background:#fff;cursor:zoom-in}.chan-share-zoom img{display:block;width:100%;height:auto}.chan-share-view.is-actual-size .chan-share-zoom{width:max-content;cursor:zoom-out}.chan-share-view.is-actual-size img{width:auto;max-width:none}.chan-share-help{padding:10px 20px 0;margin:0;font-size:13px;color:var(--muted,#a4b1c5)}.chan-share-actions{display:flex;align-items:center;justify-content:flex-end;flex-wrap:wrap;gap:10px;padding:16px 20px}.chan-share-actions .button{display:inline-flex;align-items:center;justify-content:center;min-height:42px;padding:8px 15px;font:inherit;text-decoration:none;border:1px solid var(--line,#526176);border-radius:5px;background:var(--bg,#101622);color:var(--text,#e2e8f0);cursor:pointer}.chan-share-actions .button:disabled{opacity:.55;cursor:wait}.chan-share-dialog :focus-visible{outline:2px solid var(--accent,#8db8fb);outline-offset:3px}.chan-share-dialog [hidden]{display:none!important}@media(max-width:600px){.chan-share-heading{padding:12px 14px}.chan-share-status{padding:0 14px 12px}.chan-share-view{margin:0 14px;max-height:62dvh}.chan-share-help{padding:10px 14px 0}.chan-share-actions{padding:14px;justify-content:stretch}.chan-share-actions .button{flex:1}}';
    const dialog = document.createElement('dialog'); dialog.id = 'chanShareDialog'; dialog.className = 'chan-share-dialog'; dialog.setAttribute('aria-labelledby', 'chanShareTitle');
    if (typeof dialog.showModal !== 'function') throw new Error('此浏览器不支持图片预览对话框，请使用更新的浏览器。');
    const heading = document.createElement('div'); heading.className = 'chan-share-heading';
    const title = document.createElement('h2'); title.id = 'chanShareTitle'; title.textContent = '分享分析图';
    const close = document.createElement('button'); close.id = 'chanShareClose'; close.type = 'button'; close.className = 'chan-share-close'; close.textContent = '×'; close.setAttribute('aria-label', '关闭分享预览'); close.autofocus = true;
    const status = document.createElement('p'); status.id = 'chanShareStatus'; status.className = 'chan-share-status'; status.setAttribute('role', 'status'); status.setAttribute('aria-live', 'polite');
    const view = document.createElement('div'); view.className = 'chan-share-view'; view.hidden = true;
    const zoom = document.createElement('button'); zoom.id = 'chanShareZoom'; zoom.type = 'button'; zoom.className = 'chan-share-zoom'; zoom.setAttribute('aria-label', '切换分析图原尺寸显示'); zoom.setAttribute('aria-pressed', 'false');
    const image = document.createElement('img'); image.id = 'chanShareImage';
    const help = document.createElement('p'); help.className = 'chan-share-help'; help.hidden = true;
    const actions = document.createElement('div'); actions.className = 'chan-share-actions';
    const download = document.createElement('a'); download.id = 'chanShareDownload'; download.className = 'button'; download.textContent = '下载图片'; download.hidden = true;
    const share = document.createElement('button'); share.id = 'chanShareSystem'; share.type = 'button'; share.className = 'button'; share.textContent = '系统分享'; share.hidden = true;
    heading.append(title, close); zoom.append(image); view.append(zoom); actions.append(download, share); dialog.append(heading, status, view, help, actions); document.head.append(style); document.body.append(dialog);
    ui = {dialog, status, view, zoom, image, help, download, share, file: null, title: '', previousFocus: null};
    close.addEventListener('click', () => dialog.close());
    dialog.addEventListener('close', () => { if (ui.previousFocus?.isConnected) ui.previousFocus.focus({preventScroll: true}); });
    zoom.addEventListener('click', () => { const actual = view.classList.toggle('is-actual-size'); zoom.setAttribute('aria-pressed', String(actual)); });
    share.addEventListener('click', async () => {
      if (!ui.file || !canShare(ui.file)) { status.textContent = '此浏览器不支持图片分享，请下载图片。'; return; }
      share.disabled = true;
      try { await navigator.share({files: [ui.file], title: ui.title}); status.textContent = '已交给系统分享；发送结果请以系统中的操作为准。'; }
      catch (error) { status.textContent = error?.name === 'AbortError' ? '已取消系统分享，仍可下载图片。' : '系统分享未完成，请下载图片后重试。'; }
      finally { share.disabled = false; }
    });
    return ui;
  }
  async function preview(input) {
    const request = ++generation, target = ensureDialog();
    target.file = null; target.download.hidden = true; target.share.hidden = true; target.view.hidden = true; target.help.hidden = true;
    target.status.setAttribute('role', 'status'); target.status.textContent = '正在本地生成分析图…';
    if (!target.dialog.open) { target.previousFocus = document.activeElement; target.dialog.showModal(); }
    try {
      const value = parameters(input);
      const [image] = await Promise.all([imageFrom(value.chartDataUrl),
        typeof window === 'undefined' ? null : window.ChanDeferredAssets?.qr()]);
      if (request !== generation) throw new Error('已有新的分享预览，本次生成已取消。');
      const card = drawCard(image, value), name = 'chanlun-' + value.symbol.replace(/[^\w\u4e00-\u9fff-]/g, '_').slice(0, 48) + '-analysis.png';
      target.image.src = card.dataUrl; target.image.alt = value.title + '（' + value.symbol + '）当前观察时点的分析图'; target.image.width = card.width; target.image.height = card.height;
      if (typeof target.image.decode === 'function') {
        try { await target.image.decode(); } catch { throw new Error('分析图预览无法显示，请重试。'); }
      }
      if (request !== generation) throw new Error('已有新的分享预览，本次生成已取消。');
      target.view.classList.remove('is-actual-size'); target.zoom.setAttribute('aria-pressed', 'false'); target.view.hidden = false;
      target.download.href = card.dataUrl; target.download.download = name; target.download.hidden = false;
      target.file = pngFile(card.dataUrl, name); target.title = value.title; target.share.hidden = !canShare(target.file);
      target.status.textContent = '已在本地生成分析图。';
      target.help.textContent = '点按图片可切换原尺寸查看。' + (target.share.hidden ? '此浏览器不支持系统文件分享，可下载图片。' : '系统分享仅在点击按钮后打开。'); target.help.hidden = false;
      return card.dataUrl;
    } catch (error) {
      if (request === generation) { target.status.setAttribute('role', 'alert'); target.status.textContent = '分析图未生成：' + (error?.message || '本地图片绘制失败，请重试。'); }
      throw error;
    }
  }
  const API = {preview};
  if (typeof module !== 'undefined' && module.exports) module.exports = API;
  if (typeof window !== 'undefined') window.ChanShare = API;
})();

;
/* app/chan-signal-explanation.js */
(function(root,factory){const api=factory(typeof module==='object'&&module.exports?require('./core.js'):root.ChanCore,typeof module==='object'&&module.exports?require('./chan-force-evidence.js'):root.ChanForceEvidence);if(typeof module==='object'&&module.exports)module.exports=api;else root.ChanSignalExplanation=api;})(typeof window==='object'?window:globalThis,function(C,F){
'use strict';
const finite=value=>typeof value==='number'&&Number.isFinite(value);
const number=value=>finite(value)?value!==0&&Math.abs(value)<0.0001?value.toExponential(3):value.toLocaleString('zh-CN',{maximumFractionDigits:4}):'待核';
const price=value=>typeof window==='object'&&window.ChanDisplay&&window.ChanWorkbench?window.ChanDisplay.formatPrice(value,window.ChanWorkbench.getPriceSpec()):finite(value)?value.toLocaleString('zh-CN',{minimumFractionDigits:1,maximumFractionDigits:1}):'待核';
const timeFormatter=timeZone=>(value,reference)=>C.formatTime(value,{reference,empty:'待核',timeZone});
const periodName=value=>({'1w':'周线','1d':'日线','60m':'60分钟','30m':'30分钟'}[value]||'待核');
const badge=row=>({first:1,second:2,third:3}[row?.pattern]&&['buy','sell'].includes(row?.side)?(row.side==='buy'?'B':'S')+{first:1,second:2,third:3}[row.pattern]:'');
function scopeLabel(snapshot,level=0){
 const graph=snapshot?.recursive_structure||{},basis=graph.scope_identity?.basis_timeframe||graph.minimum_resolution||'30m';
 return periodName(basis)+'基准'+(level?'以上'+level+'层':'');
}
const formationLabel=row=>{const v=C.patternFormation(row);return v?.formed&&row.formation?.evaluation_basis?.kind==='selected_minimum_segments'?'模型已形成':v?.state||'待核';};
function priceState(row,snapshot){
 const v=row.current_validity||{},clock=v.invalidated_at||v.raw_break?.known_at||v.known_at;
 if(['invalidated','rejected_at_initial_knowledge'].includes(v.status)&&visible(clock,snapshot))return '已观测价位越界';
 return v.status==='no_price_invalidation_observed'?'未观测价格越界':'后续价位待核';
}
function detail(row,snapshot,options={}){
 const time=timeFormatter(options.timeZone);
 const info=build(row,snapshot,options);if(!info)return null;
 const verdict=C.patternFormation(row),formed=verdict?verdict.formed:info.state==='已形成',clock=row.formation?.known_at||row.known_at||row.availability;
 const clockNote=formed?'结构依据取当前划分的依赖时间。回放首见按本次行情的已收盘数据核对。':null;
 const times=snapshot.recursive_structure?.base_raw_timestamps||[],rawTime=Number.isInteger(row.point?.raw_i)?times[row.point.raw_i]:null;
 const pointTime=Date.parse(rawTime)<=Date.parse(snapshot.as_of)?rawTime:null;
 const precise=value=>finite(value)?value.toLocaleString('zh-CN',{minimumFractionDigits:2,maximumFractionDigits:20}):'未知';
 const comparisonKnown=!row.comparison?.known_at||visible(row.comparison.known_at,snapshot);
 const areas=row.comparison?.available===true&&comparisonKnown?row.comparison.signed_histogram_areas:null;
 const ratio=Array.isArray(areas)&&areas.length===2&&areas.every(finite)&&Math.abs(areas[0])>0?Math.abs(areas[1]/areas[0]):null;
 const peers=formed?(snapshot.pattern_analysis?.patterns||[]).filter(p=>p.scope_id===row.scope_id&&p.level===row.level&&p.pattern===row.pattern&&p.side===row.side&&p.point?.raw_i===row.point?.raw_i&&p.point?.price===row.point?.price&&C.patternFormation(p)?.formed&&visible(p.formation?.known_at||p.known_at||p.availability,snapshot)):[];
 if(peers.length>1)info.evidence.push({label:'同点依据',text:'同一类、同一极值的'+peers.length+'项结构记录合并一个图上标记；各自中枢与形成依据仍分别保留。'});
 return {...info,...(peers.length>1?{patternLinksTitle:'同点结构记录',patternLinks:peers.map((p,i)=>({id:p.id,label:'依据'+(i+1)+' · '+time((p.formation?.known_at||p.known_at||p.availability)?.observed_at,snapshot.as_of)}))}:{}),title:patternName(row)+' · '+formationLabel(row),code:badge(row),side:row.side,fields:[
  {label:formed?'结构依据':'成立',value:formed?time(clock?.observed_at,snapshot.as_of):'尚未成立'},
  {label:'极值 K 线',value:pointTime?time(pointTime,snapshot.as_of):'未知'},
  {label:'价格',value:precise(row.point?.price)},
  {label:'状态',value:formationLabel(row)},
  {label:'强弱',value:'未分档'},
  {label:'力度比 · MACD',value:finite(ratio)?number(ratio):'未知'}
 ],clockNote,measurementNote:finite(ratio)?'力度比为后段 / 前段的同向 MACD 柱面积绝对值，仅作辅助。':'当前证据未提供可比力度比；强弱未采用原 App 的分档规则。'};
}
function nesting(row,snapshot,chartTimeframe,timeZone){
 const time=timeFormatter(timeZone);
 const ledger=snapshot?.pattern_analysis?.structural_nesting,proof=ledger?.records?.[row.id],cutoff=Date.parse(snapshot?.as_of),nodes=snapshot?.recursive_structure?.evidence?.dag_nodes||{},times=snapshot?.recursive_structure?.base_raw_timestamps||[];
 const scope=scopeLabel(snapshot,row.level)+' · '+periodName(chartTimeframe)+'图';
 const output={title:'内部结构',scope,summary:'所属基准模型与递归层分别核验；图表周期不自动构成上下级关系。',groups:[],pending:[],strictConfirmation:false};
 if(ledger?.schema!=='chanlun.structural-nesting.v1'||!proof||proof.operating_level!==row.level||proof.timeframe_assignment!=='not_inferred_from_chart_period'){
  output.pending.push('缺少内部结构链，嵌套待核。');return output;
 }
 const known=(clock,bound)=>Number.isInteger(clock?.complete_prefix_count)&&Number.isInteger(bound?.complete_prefix_count)&&clock.complete_prefix_count<=bound.complete_prefix_count&&Number.isFinite(Date.parse(clock.observed_at))&&Date.parse(clock.observed_at)<=Math.min(cutoff,Date.parse(bound.observed_at));
 const initial=row.formation?.known_at||row.known_at||row.availability;
 if(proof.initial_known_at?.complete_prefix_count!==initial?.complete_prefix_count||Date.parse(proof.initial_known_at?.observed_at)!==Date.parse(initial?.observed_at)){output.pending.push('依据时间不一致，嵌套待核。');return output;}
 const publications=snapshot.recursive_structure?.evidence?.selected_publications,atoms=new Set((snapshot.recursive_structure?.evidence?.base_primitives||[]).map(n=>n.id));
 function nodeKnown(id,bound,seen=new Set()){
  const node=nodes[id];if(!node||seen.has(id)||node.complete!==true||!known(node.availability,bound))return false;
  if(publications?.[id]&&!known(publications[id].availability,bound))return false;
  if(node.kind==='primitive_segment')return node.level===-1&&atoms.has(id);
  if(!['uptrend','downtrend','consolidation'].includes(node.kind)||!node.child_ids?.length||!node.owned_center_ids?.length||!known(node.completion_evidence?.availability,bound))return false;
  const path=new Set(seen);path.add(id);
  return node.child_ids.every(k=>nodes[k]?.level===node.level-1&&nodeKnown(k,bound,path))&&node.owned_center_ids.every(k=>{
   const c=nodes[k];return c?.kind==='center'&&c.level===node.level&&c.seed_child_ids?.length===3&&known(c.formation_evidence?.availability,bound)&&(!publications?.[k]||known(publications[k].availability,bound))&&c.seed_child_ids.every(s=>node.child_ids.includes(s)&&nodeKnown(s,bound,path));
  });
 }
 const roles={terminal:'末段',opposite_turn:'转折',origin:'前置末段',first_rebound:'反向走势',first_retest:'回试',departure:'离开',first_return:'首次回试'};
 const kinds={primitive_segment:'线段',uptrend:'上涨走势',downtrend:'下跌走势',consolidation:'盘整走势'};
 const span=indices=>Array.isArray(indices)&&times[indices[0]]&&times[indices[1]]?C.formatRange(times[indices[0]],times[indices[1]],{reference:snapshot.as_of,timeZone}):'原始区间待核';
 const group=(data,bound,title)=>{
  const items=[];
  for(const part of data?.components||[]){
   const node=nodes[part.id];if(!node||node.level!==row.level-1||!nodeKnown(part.id,bound)||!known(part.known_at,bound)||node.actual_range?.low!==part.actual_range?.low||node.actual_range?.high!==part.actual_range?.high){items.push({title:roles[part.role]||'组成',text:'组成或依据时间待核。',nodeIds:[]});continue;}
   items.push({title:'L'+part.level+' '+(kinds[part.kind]||'组成')+' · '+(roles[part.role]||'组成'),text:span(part.source_raw_span)+' · '+price(part.actual_range?.low)+'—'+price(part.actual_range?.high)+' · 依据 '+time(part.known_at.observed_at,snapshot.as_of)+'。',nodeIds:[part.id]});
  }
  for(const step of data?.internal_comparisons||[]){
   const scopeNode=nodes[step.scope_id],ids=step.compared_ids||[];
   if(!scopeNode||scopeNode.level!==step.level||!nodeKnown(step.scope_id,bound)||!known(step.known_at,bound)||step.comparison_level!==step.level-1||ids.length!==2||!ids.every(id=>scopeNode.child_ids?.includes(id)&&nodeKnown(id,bound)))continue;
   items.push({title:'L'+step.level+' → L'+step.comparison_level+' 比较',text:(step.context_kind==='trend'?'趋势':'盘整')+'内部；新极值：'+(step.new_extreme&&step.terminal_is_scope_extreme?'已见':'待核')+'；MACD减弱：'+(step.auxiliary_weakening_observed?'已见':'未证实')+'；闭合均线面积减弱：'+(step.closed_MA_weakening_observed?'已见':'待核')+'。仅作力度观察。',nodeIds:ids});
  }
  const owned=new Set(),pending=[nodes[proof.focus_node_id]];
  while(pending.length){const n=pending.pop();if(!n||owned.has(n.id))continue;owned.add(n.id);for(const id of n.child_ids||[])pending.push(nodes[id]);}
  for(const lower of data?.lower_points||[]){
   const other=snapshot.pattern_analysis.patterns.find(p=>p.id===lower.pattern_id);
   const terminal=other?.pattern==='first'?other.terminal_id:other?.pattern==='second'?other.first_return_id:other?.return_id;
   if(!other||other.level>=row.level||other.level!==lower.level||other.side!==lower.side||other.pattern!==lower.pattern||terminal!==lower.terminal_id||(other.formation?C.patternFormation(other).failed:other.status==='rejected')||!known(other.formation?.known_at||other.known_at,bound)||!known(lower.known_at,bound)||!nodeKnown(proof.focus_node_id,bound)||!owned.has(lower.terminal_id)||!nodeKnown(lower.terminal_id,bound)||other.point?.raw_i!==lower.point?.raw_i||other.point?.price!==lower.point?.price)continue;
   const verdict=C.patternFormation(other);
   if(verdict){items.push({title:'内部 L'+lower.level+' '+patternName(lower)+' · '+verdict.state,text:'点位 '+price(lower.point?.price)+' · 判断 '+time((other.formation.known_at).observed_at,snapshot.as_of)+'。'+(lower.side===row.side?'属于当前末段。':'方向相反，分开观察。'),nodeIds:[lower.terminal_id]});continue;}
   const invalid=lower.relation==='invalidated_internal_observation';if(invalid&&!known(other.current_validity?.invalidated_at,bound))continue;
   const unverified=lower.relation==='unverified_internal_observation'||other.point?.actual_wick_verified!==true||other.current_validity?.status==='not_evaluated';
   items.push({title:'内部 L'+lower.level+' '+({first:'一',second:'二',third:'三'}[lower.pattern]||'')+(lower.side==='buy'?'买':'卖')+(invalid?' · 已失效':unverified?' · 待核':'候选'),text:'点位 '+price(lower.point?.price)+' · 依据 '+time(lower.known_at.observed_at,snapshot.as_of)+'。'+(invalid?'已失效，不作佐证。':unverified?'价格或有效性待核，不作佐证。':lower.side===row.side?'位于末段内，结构与力度仍待核。':'方向相反，不作同向佐证。'),nodeIds:[lower.terminal_id]});
  }
  if((data?.overlap_only_points||[]).some(p=>known(p.known_at,bound)))items.push({title:'归属未明',text:'仅时间相近，缺少归属证明，不作佐证。',nodeIds:[]});
  return {title,items};
 };
 output.groups.push(group(proof.at_initial_knowledge,initial,'最初依据'));
 if(proof.observation_clock_known&&Date.parse(proof.observation_at)<=cutoff&&JSON.stringify(proof.at_observation)!==JSON.stringify(proof.at_initial_knowledge)){
  const bound={complete_prefix_count:snapshot.recursive_structure?.source?.base_closed_count,observed_at:snapshot.as_of},current=group(proof.at_observation,bound,'后续变化'),before=new Set(output.groups[0].items.map(item=>JSON.stringify(item)));current.items=current.items.filter(item=>!before.has(JSON.stringify(item)));if(current.items.length)output.groups.push(current);
 }
 const missing=proof.at_observation?.missing||[];
 if(missing.includes('minimum_segments_do_not_certify_internal_completed_types'))output.pending.push('仅有线段，完整次级走势待核。');
 if(!missing.includes('minimum_segments_do_not_certify_internal_completed_types')&&missing.includes('owned_internal_lower_point_not_observed'))output.pending.push('内部同向候选未齐。');
 if(missing.includes('completed_same_sublevel_components_missing'))output.pending.push('完整次级组成待核。');
 if(row.small_to_large){
  const initial=row.small_to_large.necessary_third_condition,current=row.current_small_to_large?.necessary_third_condition;
  const observed=p=>p?.necessary_condition_met===true&&p.center_break_price_proof===true&&Number.isFinite(Date.parse(p.known_at?.observed_at))&&Date.parse(p.known_at.observed_at)<=cutoff;
  output.groups.push({title:'小级别转大级别',items:[{title:'末次级中枢三类点',text:'最初：'+(observed(initial)?'必要条件已见':'未齐')+'；当前：'+(observed(current)?'必要条件已见':'未齐')+'。'+(observed(current)?'末次级中枢 L'+current.level+'，区间 '+current.core?.map(price).join('—')+' · 依据 '+time(current.known_at.observed_at,snapshot.as_of)+'。':'')+'必要条件，不保证大级别转折（原著44讲）。',nodeIds:observed(current)?[current.departure_id,current.return_id].filter(Boolean):[]}]});
 }
 if(row.pattern==='second'){
  const links=snapshot.pattern_analysis?.second_first_links?.records?.[row.id],bound={complete_prefix_count:snapshot.recursive_structure?.source?.base_closed_count,observed_at:snapshot.as_of};
  const checked=(links?.at_observation||[]).filter(link=>{
   const child=snapshot.pattern_analysis.patterns.find(p=>p.id===link.child_pattern_id);
   return child?.pattern==='first'&&child.side===row.side&&child.level===row.level-1&&C.patternFormation(row)?.formed&&C.patternFormation(child)?.formed&&link.scope_id===snapshot.recursive_structure?.scope_identity?.id&&child.scope_id===row.scope_id&&known(row.formation.known_at,link.known_at)&&known(child.formation.known_at,link.known_at)&&known(link.known_at,bound)&&link.ownership_path?.[0]===row.first_return_id&&link.ownership_path.at(-1)===child.terminal_id&&link.ownership_path.every((id,i,path)=>nodeKnown(id,link.known_at)&&(!i||nodes[path[i-1]]?.child_ids?.includes(id)))&&child.point?.raw_i===row.point?.raw_i&&child.point?.price===row.point?.price;
  });
  output.groups.push({title:row.side==='buy'?'二买与次级一买':'二卖与次级一卖',items:checked.map(link=>({title:'同根、同位的次级一类点已核',text:'真实归属路径 '+link.ownership_path.length+' 项 · 依据 '+time(link.known_at.observed_at,snapshot.as_of)+'。双方形成条件分别通过，跨观察模型不沿用此结论。',nodeIds:link.ownership_path})).concat(checked.length?[]:[{title:'同位次级记录待核',text:'当前未核到满足归属和形成时钟的同位一类记录；本二类点仍按自身形成条件判断。',nodeIds:[]}])});
  const shared=snapshot.recursive_structure?.refinement_structure,candidates=snapshot.recursive_structure?.cross_scope_candidates?.records?.[row.id]||[];
  const items=candidates.filter(link=>link.structural_membership_verified===false&&Date.parse(link.known_at)<=cutoff).map(link=>{const child=shared?.pattern_analysis?.patterns?.find(p=>p.id===link.child_pattern_id);return child&&C.patternFormation(child)?.formed?{title:scopeLabel({recursive_structure:shared},child.level)+'同位'+patternName(child)+'候选',text:'价位 '+price(child.point.price)+' · 依据 '+time(link.known_at,snapshot.as_of)+'。共同来源已对齐，跨模型结构包含仍待核，不能当作已确认的上下级关系。',nodeIds:[]}:null;}).filter(Boolean);
  if(items.length)output.groups.push({title:'共同30分钟细化观察',items});
 }
 if(!row.formation)output.pending.push('严格买卖点确认仍待核。');
 return output;
}
const missingText={
 first_return_reentered_core:'首次回试重入中枢，三类条件未通过。',
 minimum_segment_atoms_are_not_completed_sublevel_types:'仅有线段，完整次级走势待核。',
 first_return_not_completed_or_not_yet_visible:'首次回试未完成或尚不可知。',
 leave_then_first_opposite_subtype_chain_not_proved:'离开与首次回试未接续。',
 unique_completed_previous_and_actual_terminal_same_direction_types_missing:'完整同向比较段未齐。',
 actual_terminal_and_turn_completion_witness_not_yet_visible:'末段与转折的完成依据未齐。',
 MACD_and_price_rate_are_auxiliary_not_exact_original_strength_proof:'MACD仅作辅助，背驰力度待核。',
 first_point_strength_support_not_established:'前置一类点力度待核。',
 first_sublevel_rebound_not_completed_connected_opposite:'首次反向次级走势未完成或未接续。',
 first_sublevel_retest_not_completed_connected_opposite:'首次次级回试未完成或未接续。',
 completed_lower_level_turn_after_actual_terminal_missing:'末段后的次级转折未完成。',
 comparison_uses_minimum_segment_atoms_not_completed_sublevel_types:'仅有线段，完整次级走势待核。',
 terminal_did_not_make_new_price_extreme:'末段没有相对前段创出方向一致的新高或新低。',
 proposed_terminal_not_extreme_of_prior_trend_context:'所选末段并非此前同级趋势的实际极值。',
 terminal_extreme_already_broken_before_initial_confirmation:'在确认所需证据齐备之前，所选末端极值已被突破。',
 same_direction_independent_trend_centers_not_proved:'尚未证明至少两个同级中枢具有独立的同向趋势关系。',
 trend_centers_not_same_level:'参与判断的趋势中枢级别尚未统一。',
 comparison_skips_or_mixes_level:'比较对象的级别关系尚未通过核验。',
 comparison_is_not_same_direction:'比较对象尚未证明方向一致。',
 terminal_movement_is_not_after_last_owned_center:'末段尚未证明位于最后一个所属中枢之后。',
 computed_MACD_area_does_not_support_weaker_terminal:'本次MACD辅助面积未显示末段力度减弱。',
 MACD_context_or_geometry_window_does_not_support_terminal_measurement:'MACD的测量范围与末段结构尚未完全对应。',
 lower_reference_connection_basis_not_proved:'较低级别参照段与当前走势的连接依据尚未齐备。',
 small_to_large_new_extreme_requires_comparable_weakness_evidence:'小级别转向涉及新极值，仍需对应区间的可比力度依据。'
};
function formationCard(row,snapshot,options){
 const time=timeFormatter(options.timeZone);
 const view=C.patternFormation(row),clock=row.formation.known_at,graph=snapshot.recursive_structure||{},nodes=graph.evidence?.dag_nodes||{},times=graph.base_raw_timestamps||[];
 if(!visible(clock,snapshot))return null;
 const evidence=view.conditions.map(c=>({label:c.pending?'待完成':c.met?'已满足':'未满足',text:c.text+(Array.isArray(c.areas)?'：'+c.areas.map(number).join(' → '):finite(c.return_price)&&finite(c.boundary)?'：回试 '+price(c.return_price)+'，边界 '+price(c.boundary)+(c.return_price!==c.boundary&&price(c.return_price)===price(c.boundary)?'（原始价'+(c.return_price>c.boundary?'高于':'低于')+'边界）':''):'')+'。'}));
 if(row.pattern==='third'){
  const center=(row.evidence_chain||[]).find(part=>['three_completed_center_components','center'].includes(part.stage)&&(!row.center_id||part.center_id===row.center_id));
  const core=center?.core,valid=Array.isArray(core)&&core.length===2&&core.every(finite)&&core[0]<=core[1];
  evidence.unshift({label:'中枢',text:valid?'L'+row.level+' · '+core.map(value=>value.toLocaleString('zh-CN',{minimumFractionDigits:2,maximumFractionDigits:20})).join('—')+'；本记录所用区间。':'本记录的中枢区间待核。'});
 }
 const chain=row.evidence_chain||[];
 if(row.pattern==='first'){
  const scoped=chain.find(part=>part.stage==='observed_same_level_trend_centers')?.centers;
  const owned=chain.flatMap(part=>part.relations||[]).at(-1)?.center_ids;
  const cores=scoped?.slice(-2).map(center=>center.core)||owned?.map(id=>[nodes[id]?.zd,nodes[id]?.zg]);
  if(cores?.length===2&&cores.every(core=>core?.length===2&&core.every(finite))){
   evidence.unshift({label:'同级趋势中枢',text:cores.map(core=>core.map(price).join('—')).join(' → ')+'。'});
  }
 }
 const anchor=row.pattern==='second'?(snapshot.pattern_analysis?.patterns||[]).find(p=>p.id===row.anchor_pattern_id):null;
 if(anchor&&visible(anchor.formation?.known_at||anchor.known_at,snapshot)){
  evidence.unshift({label:'前置点',text:'L'+anchor.level+' '+patternName(anchor)+' · '+price(anchor.point?.price)+' · '+formationLabel(anchor)+'。'});
 }
 const prior=chain.find(part=>part.stage==='previous_comparable')?.node_ids?.[0];
 const legs=row.pattern==='first'?[['同向前段',prior],['末段',row.terminal_id],['首次反向走势',row.turn_id]]
    :row.pattern==='second'?[['首次反向走势',row.first_rebound_id],['首次回试',row.first_return_id]]
    :[['离开',row.departure_id],['首次回试',row.return_id]];
 for(const [label,id] of legs){
  const node=nodes[id];if(node&&times[node.start_i]&&times[node.end_i])evidence.push({label,text:C.formatRange(times[node.start_i],times[node.end_i],{reference:snapshot.as_of,timeZone:options.timeZone})+' · '+price(node.actual_range?.low)+'—'+price(node.actual_range?.high)+'。'});
 }
 const v=row.current_validity||{},follow=v.invalidated_at||v.raw_break?.known_at;
 if(visible(follow,snapshot))evidence.push({label:'后续价格',text:time(follow.observed_at,snapshot.as_of)+' '+(row.pattern==='third'?'重入中枢':'越过原点位')+'；单列观察，不改写形成结论。'});
 const book=[...new Set(view.conditions.flatMap(c=>c.source_lessons||[]))].sort((a,b)=>a-b).join('、');
 evidence.push({label:'判断依据',text:'原著'+book+'讲；'+(row.formation.evaluation_basis?.kind==='selected_minimum_segments'?'选定最低观察起点的已完成线段模型；更细内部结构未认证。':row.pattern==='third'?'完整次级走势与不触枢条件。':'结构条件与MACD辅助核验。')});
 const internal=nesting(row,snapshot,options.chartTimeframe,options.timeZone);
 if(internal.pending.length)internal.groups.push({title:'更细结构范围',items:internal.pending.map(text=>({title:'来源范围',text,nodeIds:[]}))});
 internal.pending=[];
 return {id:row.id,title:patternName(row)+' · '+view.state,state:view.state,summary:view.reason,
  evidence,pending:[],next:view.status==='forming'?'待当前未完成走势结束后复核。':view.failed?'本次结构未形成该类点；新的结构另行核验。':'当前分解满足形成条件；后续价格另行观察。',
  scope:scope(snapshot,row.level)+' · '+periodName(options.chartTimeframe),point:finite(row.point?.price)?'点位 '+price(row.point.price)+(times[row.point.raw_i]?' · '+time(times[row.point.raw_i],snapshot.as_of):''):view.failed?'本次结构未形成该类点。':'当前走势尚未结束，点位未定。',
  clock:'判断 '+time(clock.observed_at,snapshot.as_of)+' · 截至 '+time(snapshot.as_of),nesting:internal};
}
function build(row,snapshot,options={}){
 const cutoff=Date.parse(snapshot?.as_of),known=row?.known_at||row?.availability;
 if(!row||!['first','second','third'].includes(row.pattern)||!['buy','sell'].includes(row.side)||!Number.isFinite(cutoff)||!Number.isFinite(Date.parse(known?.observed_at))||Date.parse(known.observed_at)>cutoff)return null;
 if(row.formation)return formationCard(row,snapshot,options);
 const graph=snapshot.recursive_structure||{},nodes=graph.evidence?.dag_nodes||{},rawTimes=graph.base_raw_timestamps||[];
 const reference=rawTimes[row.point?.raw_i]||snapshot.as_of,year=C.formatTime(reference,{timeZone:options.timeZone}).match(/^\d+年/)?.[0]||'',time=value=>C.formatTime(value,{reference,empty:'待核',timeZone:options.timeZone});
 const node=id=>{const n=nodes[id],at=Date.parse(n?.availability?.observed_at);return n&&Number.isFinite(at)&&at<=cutoff?n:null;};
 const chain=Array.isArray(row.evidence_chain)?row.evidence_chain:[],find=stage=>chain.find(x=>x.stage===stage);
 const span=n=>n&&rawTimes[n.start_i]&&rawTimes[n.end_i]?C.formatRange(rawTimes[n.start_i],rawTimes[n.end_i],{reference,timeZone:options.timeZone}):'范围待核';
 const buy=row.side==='buy',name=({first:'一',second:'二',third:'三'}[row.pattern])+(buy?'买':'卖'),v=row.current_validity||{};
 const invalidated=v.status==='invalidated'&&Date.parse(v.invalidated_at?.observed_at)<=cutoff;
 const rejected=row.status==='rejected'||v.status==='rejected_at_initial_knowledge';
 const formed=row.status==='structure_complete'&&v.status==='no_price_invalidation_observed'&&row.initialization_scope!=='minimum_segment_pattern';
 const state=invalidated?'已失效':rejected?'未成立':formed?'已形成':'候选';
 const evidence=[],pending=(row.missing||[]).map(key=>missingText[key]||'其他结构条件待核');
 let summary='',next='',boundary=null;
 if(row.pattern==='third'){
  const center=chain.find(x=>Array.isArray(x.core)&&x.core.length===2),core=center?.core;
  const dep=node(row.departure_id||find('completed_departure')?.node_ids?.[0]||find('departure')?.node_ids?.[0]);
  const ret=node(row.return_id||find('completed_first_return')?.node_ids?.[0]);
  const proof=find('completed_first_return'),extreme=finite(proof?.return_extreme)?proof.return_extreme:ret?.actual_range?.[buy?'low':'high'];
  boundary=finite(proof?.boundary)?proof.boundary:finite(row.invalidation?.boundary)?row.invalidation.boundary:core?.[buy?1:0];
  evidence.push({label:'中枢',text:core?.every(finite)?price(core[0])+'—'+price(core[1]):'中枢边界待核。'});
  evidence.push({label:buy?'向上离开':'向下离开',text:dep?span(dep)+'；末价 '+price(dep.end_price)+'。':'离开范围待核。'});
  const relation=finite(extreme)&&finite(boundary)?(buy?extreme>=boundary:extreme<=boundary):null;
  evidence.push({label:buy?'首次回试':'首次反弹',text:(ret?span(ret)+'；':'')+(finite(extreme)?(buy?'最低价 ':'最高价 ')+price(extreme)+(finite(boundary)&&!(extreme!==boundary&&price(extreme)===price(boundary))?(buy?(relation?' ≥ ':' < '):(relation?' ≤ ':' > '))+price(boundary):'')+'。'+(relation===true?(extreme===boundary?'触边，仅通过价格条件。':'未重入中枢。'):relation===false?'已重入中枢。':'边界关系待核。'):'回试极值待核。')});
  summary=invalidated?name+'价格条件已破坏。':rejected?'首次回试未通过，'+name+'未成立。':formed?'中枢、离开及首次回试条件已齐。':relation===true?(buy?'首次回试未重入中枢，':'首次反弹未重入中枢，')+name+'待确认。':'首次回试待核，'+name+'仍为候选。';
  next=invalidated||rejected?'等待新的离开与首次回试。':finite(boundary)?(formed?'观察边界；':'等待完整次级走势；')+(buy?'跌破 ':'突破 ')+price(boundary)+' 则失效。':'中枢边界待核。';
 }else if(row.pattern==='first'){
  const trend=node(row.trend_id),prior=node(find('previous_comparable')?.node_ids?.[0]),terminal=node(row.terminal_id);
  const context=row.trend_context,centers=context?.centers;
  const observed=context?.schema==='chanlun.first-point-context.v1'&&Array.isArray(centers)&&centers.length===2&&centers.every(c=>Array.isArray(c.core)&&c.core.length===2&&c.core.every(finite))&&Date.parse(context.known_at?.observed_at)<=cutoff;
  evidence.push({label:'趋势背景',text:trend?(trend.kind==='downtrend'?'同级下跌走势':trend.kind==='uptrend'?'同级上涨走势':'走势类型待核')+'；'+span(trend)+'。':observed?'两个同级中枢'+(context.direction==='down'?'依次向下':'依次向上')+'独立新生；前枢 '+centers[0].core.map(price).join('—')+'，后枢 '+centers[1].core.map(price).join('—')+'；末段之前已可知。':'同级趋势与两个独立中枢待核。'});
  evidence.push({label:'比较前段',text:prior?span(prior)+' · '+price(prior.actual_range?.low)+'—'+price(prior.actual_range?.high)+'。':'前段走势待核。'});
  evidence.push({label:'比较末段',text:terminal?span(terminal)+' · '+price(terminal.actual_range?.low)+'—'+price(terminal.actual_range?.high)+'。':'末段走势待核。'});
  const turn=node(row.turn_id),areas=row.comparison?.signed_histogram_areas;
  if(turn)evidence.push({label:'首次转折',text:span(turn)+'；反向且已完成。'});
  if(row.comparison?.available===true&&Array.isArray(areas)&&areas.length===2&&areas.every(finite))evidence.push({label:'MACD面积',text:number(areas[0])+' → '+number(areas[1])+'；'+(row.comparison.auxiliary_support_usable?'辅助减弱。':'辅助力度待核。')});
  summary=invalidated||rejected?'价格条件已破坏，等待新结构。':formed?'结构条件已齐，严格背驰仍待核。':turn&&terminal?'末段出现反向转折，力度依据仍待核。':'趋势或转折依据未齐，一类点待确认。';
  next='核对末段极值、力度和次级转折。';
 }else{
  const anchor=(snapshot.pattern_analysis?.patterns||[]).find(x=>x.id===row.anchor_pattern_id),rebound=node(row.first_rebound_id),ret=node(row.first_return_id);
  evidence.push({label:'前置一类点',text:anchor&&Date.parse(anchor.known_at?.observed_at)<=cutoff?'L'+anchor.level+' '+(anchor.side==='buy'?'一买':'一卖')+'候选，结构与力度待核。':'前置一类点待核。'});
  evidence.push({label:'反向走势',text:rebound?span(rebound)+' · '+price(rebound.actual_range?.low)+'—'+price(rebound.actual_range?.high)+'。':'首次反向走势尚未完成。'});
  evidence.push({label:'首次回试',text:ret?span(ret)+' · '+price(ret.actual_range?.low)+'—'+price(ret.actual_range?.high)+'。':'随后首次回试尚未完成。'});
  boundary=v.price_boundary;summary='二类点'+(state==='候选'?'待确认':state)+'；核对前置一类点、反向走势与首次回试。';
  next=finite(boundary)?'回试边界 '+price(boundary)+'；'+(buy?'跌破':'突破')+'则价格条件失效。':'等待完整回试，按回试自身边界判断。';
 }
 if(invalidated)evidence.push({label:'后续失效',text:time(v.invalidated_at?.observed_at,snapshot.as_of)+' 已观察'+(buy?'向下':'向上')+'越过价格边界'+(finite(v.price_boundary)?' '+price(v.price_boundary):'')+'。'});
 if(v.status==='rejected_at_initial_knowledge'){
  const brokenAt=v.invalidated_at||v.raw_break?.known_at||v.known_at,breakPrice=v.price??v.raw_break?.price,limit=v.price_boundary??row.invalidation?.price;
  if(Date.parse(brokenAt?.observed_at)<=cutoff)evidence.push({label:'形成前已破坏',text:time(brokenAt.observed_at,snapshot.as_of)+'，'+(finite(breakPrice)?'价格 '+price(breakPrice)+' 已':'价格已')+(buy?'跌破':'突破')+(row.pattern==='second'?'本次回试':'本次末端')+'边界'+(finite(limit)?' '+price(limit):'')+'；确认前已破坏。'});
 }
 if((invalidated||rejected)&&row.pattern!=='third')next='价格条件已破坏，等待新结构。';
 if(['second','third'].includes(row.pattern)&&finite(row.point?.price)&&Number.isInteger(row.point?.raw_i)){
  const other=(snapshot.pattern_analysis?.patterns||[]).find(p=>p.pattern===(row.pattern==='second'?'third':'second')&&p.level===row.level&&p.side===row.side&&p.point?.raw_i===row.point.raw_i&&p.point.price===row.point.price&&Date.parse(p.known_at?.observed_at)<=cutoff);
  if(other){const status=other.status==='rejected'||['not_established','rejected_at_initial_knowledge'].includes(other.current_validity?.status)?'未成立':other.current_validity?.status==='invalidated'&&Date.parse(other.current_validity.invalidated_at?.observed_at)<=cutoff?'已失效':other.status==='structure_complete'&&other.initialization_scope!=='minimum_segment_pattern'?'结构已齐':'候选';evidence.push({label:'同点核验',text:'同一来源位置还检出'+(other.pattern==='second'?'二':'三')+(buy?'买':'卖')+' · '+status+'；二、三类可重合，分别核验。'});}
 }
 if(v.status==='not_evaluated')pending.push('后续价格有效性待核。');
 return {id:row.id,title:name+' · '+state,state,summary,evidence,pending,next,
  scope:scopeLabel(snapshot,row.level)+' · '+periodName(options.chartTimeframe)+'图'+(year?' · '+year:'')+(row.formation?.evaluation_basis?.kind==='selected_minimum_segments'?' · 最低观察模型':row.initialization_scope==='minimum_segment_pattern'?' · 最低线段候选':''),
  point:'点位 '+price(row.point?.price)+(Number.isInteger(row.point?.raw_i)&&rawTimes[row.point.raw_i]?' · '+time(rawTimes[row.point.raw_i],snapshot.as_of):''),
  clock:'依据 '+time(known.observed_at,snapshot.as_of)+' · 截至 '+time(snapshot.as_of),nesting:nesting(row,snapshot,options.chartTimeframe,options.timeZone)};
}
const patternName=row=>({first:'一',second:'二',third:'三'}[row.pattern]||'')+(row.side==='buy'?'买':'卖');
const visible=(clock,snapshot)=>Number.isFinite(Date.parse(clock?.observed_at))&&Date.parse(clock.observed_at)<=Date.parse(snapshot?.as_of);
const scope=(snapshot,level)=>scopeLabel(snapshot,level);
const divergenceConditions={base_named_trend_geometry:'两个独立同级中枢的趋势',terminal_is_complete_sublevel_type:'末段为完整次级走势',reference_level_not_above_terminal:'前段级别不高于末段',same_direction:'前后段同向',terminal_has_two_named_own_level_centers:'末段内部中枢',B_third_point_inside_terminal_verified:'末段包含B中枢三类点',reference_connection_basis_verified:'前段连接依据',single_named_center:'同一所属中枢',complete_same_sublevel_legs:'完整同级比较段',contiguous_observed_oscillation:'连续震荡结构',same_center_scope:'比较段围绕同枢',owned_B_extent_and_comparison_clock_visible:'中枢范围与依据已可知'};
const forceMissing={multiple_directional_lobes_in_geometry_window:'多组均线面积无法唯一配对，闭合力度待核。',geometry_window_cuts_kiss_boundary_or_has_no_unique_directional_lobe:'区间截断均线交叉边界，闭合力度待核。',unclosed_directional_lobe:'均线面积尚未闭合。',left_kiss_not_observed:'起始交叉边界未完整观察。',insufficient_SMA_warmup:'均线预热数据不足。',movement_window_not_visible:'比较区间尚未完整可知。',empty_or_reversed_geometry_window:'比较区间无效。',comparison_geometry_windows_overlap_or_are_out_of_order:'比较区间重叠或顺序不符。',arrival_clock_missing_for_requested_as_of:'缺少该时点的数据可知依据。',no_closed_directional_lobe_in_geometry_window:'区间内无完整闭合均线面积。'};
const metricText=m=>m.measured?m.areas.map(number).join(' → ')+'；'+(!m.comparable?'采样或比较基准不适用。':m.weakening?'观察到减弱。':'未减弱。'):'未完成，数值未知。';
function divergenceDetails(row,snapshot,view,options){
 const nodes=snapshot.recursive_structure?.evidence?.dag_nodes||{},known=n=>n&&visible(n.availability,snapshot),groups=[],items=[];
 for(const [key,met] of Object.entries(row.structural_gates||{}))items.push({title:divergenceConditions[key]||'其他结构条件',text:met?'已具备。':'待核。',nodeIds:[]});
 if(row.new_extreme_required)items.push({title:'末段新极值',text:row.structural_gates?.base_named_trend_geometry?'已通过趋势背景检查。':'结合完整趋势核对新高或新低。',nodeIds:[]});
 for(const [i,id] of (row.compared_movement_ids||[]).entries())if(known(nodes[id]))items.push({title:i?'后段':'前段',text:'定位实际来源结构。',nodeIds:[id]});
 if(known(nodes[row.center_id]))items.push({title:'B中枢',text:'定位所属中枢。',nodeIds:[row.center_id]});
 groups.push({title:'结构条件与定位',items});
 const force=row.force||{},ma=force.original_definition_measurement||{},win=force.MA_window_observation||{},aux=force.MACD_auxiliary||{},method=[];
 for(const key of ma.missing||[])method.push({title:'闭合均线面积',text:forceMissing[key]||'闭合测量条件待核。',nodeIds:[]});
 if(view.window.measured){
  method.push({title:'均线区间观察',text:'SMA'+(win.periods||[5,10]).join('/')+'，按结构边界合计同向面积；多组交叉及截断边界均保留，不等于原著完整缠绕面积。',nodeIds:[]});
  if(Array.isArray(win.averages)&&win.averages.every(finite))method.push({title:'区间平均面积 / 根',text:win.averages.map(number).join(' → ')+'；只描述固定区间，不外推最终力度。',nodeIds:[]});
  if(win.parts?.length===2)method.push({title:'后段均线间距',text:win.parts[1].distance_shortening_observed?'最近一根间距缩短，仅作观察。':'最近一根未观察到间距缩短。',nodeIds:[]});
 }
 const zero=aux.B_zero_axis_measurement;
 if(aux.available)method.push({title:'MACD观察',text:'固定12/26/9，柱值为2×(DIF−DEA)；累计区间内全部同向柱组，不重复共享起点。',nodeIds:[]});
 if(zero?.status==='measured_not_a_near_zero_gate')method.push({title:'B段零轴',text:(zero.dif_crosses_zero&&zero.dea_crosses_zero?'DIF、DEA均经过零轴。':'两线未同时过零，是否靠近零轴仍需核对。')+'“附近”没有统一数值阈值，不据此单独确认。',nodeIds:[]});
 if(aux.price_sampling?.macd_context_eligible===false)method.push({title:'特殊采样',text:'比较段含连续单价变化，MACD辅助不适用；未据OHLC认定涨跌停。',nodeIds:[]});
 method.push({title:'原著依据',text:'15讲力度与平均力度；24、25讲辅助工具；37讲趋势资格；43、44讲转折边界；61讲内部定位。弱/强收敛的模糊边界尚需人工核对。',nodeIds:[]});
 groups.push({title:'测量范围与原著',items:method});
 const internal=[],owned=new Set(),stack=[nodes[row.compared_movement_ids?.[1]]];
 while(stack.length){const n=stack.pop();if(!n||owned.has(n.id))continue;owned.add(n.id);for(const id of n.child_ids||[])stack.push(nodes[id]);}
 for(const step of row.internal_force_chain?.steps||[]){
  const n=nodes[step.scope_id],ids=step.compared_ids||[],measurement=row.current_internal_force_measurements?.find(x=>x.scope_id===step.scope_id)?.measurement;
  if(!owned.has(step.scope_id)||!known(n)||n.complete!==true||!visible(step.known_at,snapshot)||n.level!==step.level||ids.length!==2||!ids.every(id=>known(nodes[id])&&nodes[id].complete===true&&n.child_ids?.includes(id)&&nodes[id].level===n.level-1))continue;
  const result=F.evaluate({known_at:step.known_at,structural_comparison_complete:true,force:{original_definition_measurement:measurement,MA_window_observation:measurement?.window_observation,MACD_auxiliary:step.force,auxiliary_weakening_observed:step.auxiliary_weakening_observed}},snapshot);
  internal.push({title:'L'+step.level+' → L'+(step.level-1)+' '+(step.context_kind==='trend'?'趋势':'盘整'),text:(step.new_extreme&&step.terminal_is_scope_extreme?'末段新极值已见；':'新极值待核；')+result.metrics.map(m=>m.label+' '+metricText(m)).join(' ')+' '+result.label+'。',nodeIds:ids});
 }
 if(internal.length)groups.push({title:'末段内部比较',items:internal});
 else groups.push({title:'末段内部比较',items:[{title:'内部定位待核',text:'最低来源为30分钟；尚无完整可比的内部走势。四个显示周期不代替区间套证据。',nodeIds:[]}]});
 const origin=snapshot.pattern_analysis?.patterns?.find(p=>p.id===row.origin_pattern_id&&p.terminal_id===row.compared_movement_ids?.[1]&&visible(p.known_at,snapshot));
 if(origin){
  const ownedProof=nesting(origin,snapshot,'30m',options.timeZone);
  for(const group of ownedProof.groups){const items=group.items.filter(item=>item.title.startsWith('内部 L')||group.title==='小级别转大级别');if(items.length)groups.push({title:group.title,items});}
 }
 return {scope:scope(snapshot,row.level),summary:'结构级别与显示周期分开；内部减弱不自动提升为大级别背驰。',groups,pending:[],strictConfirmation:false};
}
function divergence(row,snapshot,options={}){
 const time=timeFormatter(options.timeZone);
 if(!row||!visible(row.known_at,snapshot))return null;
 const nodes=snapshot.recursive_structure?.evidence?.dag_nodes||{},times=snapshot.recursive_structure?.base_raw_timestamps||[];
 const ma=row.force?.original_definition_measurement||{},view=F.evaluate(row,snapshot);
 const structural=row.structural_comparison_complete===true;
 const weaker=structural&&view.state==='weaker';
 const kind=row.kind==='trend'?'趋势背驰':'盘整背驰',state=weaker?'力度减弱，背驰待确认':view.state==='mixed'?'指标分歧，背驰待核':view.state==='not_weaker'?'未见减弱，背驰待核':'背驰待确认';
 const evidence=(row.compared_movement_ids||[]).map((id,index)=>{const n=nodes[id],known=n&&visible(n.availability,snapshot);return {label:index?'后段':'前段',text:known&&times[n.start_i]&&times[n.end_i]?C.formatRange(times[n.start_i],times[n.end_i],{reference:snapshot.as_of,timeZone:options.timeZone})+'；'+(row.direction==='up'?'向上':'向下')+'，价格 '+price(n.actual_range?.low)+'—'+price(n.actual_range?.high)+'。':'完整结构范围待核。'};});
 const center=nodes[row.center_id];
 evidence.unshift({label:'中枢',text:center&&visible(center.formation_evidence?.availability||center.availability,snapshot)?'L'+center.level+'，区间 '+price(center.zd)+'—'+price(center.zg)+'。':'中枢边界待核。'});
 for(const m of view.metrics)evidence.push({label:m.label,text:metricText(m)});
 if(!view.metrics.length)evidence.push({label:'力度',text:'未完成，数值未知。'});
 const missing=(row.missing_structure||[]).map(k=>(divergenceConditions[k]||'其他结构条件')+'待核。');
 const pending=[...(!structural?(missing.length?missing.slice(0,2):['结构比较条件未齐。']):[]),...(!view.closed.measured?(ma.missing||[]).slice(0,1).map(key=>forceMissing[key]||'闭合均线测量待核。'):[])];
 pending.push('辅助值不等于背驰确认。');
 return {id:row.id,title:kind+' · '+state,scope:scope(snapshot,row.level),summary:(row.kind==='trend'?'同级趋势的前后段比较。':'同枢两段同向比较；盘整减弱不等于一类点。')+(structural?'结构已齐；':'结构待核；')+view.label+'；内部定位'+(row.internal_force_ready?'已具有限测量':'待核')+'。',evidence,pending,next:view.state==='mixed'?'分别核对均线与MACD区间，继续观察内部结构。':'核对内部结构；后续延伸可能否定背驰段。',point:'比较方向 '+(row.direction==='up'?'向上':'向下'),clock:'依据 '+time(row.known_at.observed_at,snapshot.as_of)+' · 截至 '+time(snapshot.as_of),nesting:divergenceDetails(row,snapshot,view,options)};
}
function coverage(snapshot,{level=snapshot?.recursive_structure?.center_level??0,timeZone}={}){
 const time=timeFormatter(timeZone);
 const graph=snapshot?.recursive_structure,analysis=snapshot?.pattern_analysis;
 if(!analysis||!Array.isArray(analysis.patterns)||!Array.isArray(analysis.divergences)||!['source_reconciled','base_context_incomplete'].includes(graph?.status)||snapshot.runtime_guard?.status==='FAIL')return null;
 const all=analysis.patterns.filter(row=>visible(row.formation?.known_at||row.known_at||row.availability,snapshot)),patterns=all.filter(row=>row.level===level),rows=analysis.divergences.filter(row=>row.level===level&&visible(row.known_at,snapshot));
 const state=row=>C.patternFormation(row)?.state||(row.current_validity?.status==='invalidated'&&visible(row.current_validity.invalidated_at,snapshot)?'已失效':row.status==='rejected'||['not_established','rejected_at_initial_knowledge'].includes(row.current_validity?.status)?'未成立':!finite(row.point?.price)?'待定位':row.status==='structure_complete'&&row.initialization_scope!=='minimum_segment_pattern'&&row.current_validity?.status==='no_price_invalidation_observed'?'已形成':'候选');
 const countText=list=>{const counts=new Map();for(const row of list){const s=state(row);counts.set(s,(counts.get(s)||0)+1);}return ['已形成','未形成','形成中','候选','待定位','未成立','已失效'].filter(s=>counts.has(s)).map(s=>s+' '+counts.get(s)).join(' · ');};
 const noRecord={first:'未检出；趋势末段与力度待核。',second:'未检出；前置转折与首次回试待核。',third:'未检出；离开、首次回试及不重入条件待核。'};
 const evidence=[];for(const pattern of ['first','second','third'])for(const side of ['buy','sell']){const selected=patterns.filter(row=>row.pattern===pattern&&row.side===side);evidence.push({label:patternName({pattern,side}),text:selected.length?countText(selected):analysis.pattern_policy==='evidence_formation_separate_price_followup_v18'?'未检出满足本类结构的记录。':noRecord[pattern]});}
 const other=all.filter(row=>row.level!==level&&row.pattern!=='third');
 const v18=all.every(row=>row.formation),pending=v18?['未形成逐项列出原因；形成中仅指当前未完成走势。','二、三类可同点，分别核验。']:['一类点仍为候选；未检出不等于不存在。','二、三类可同点。三类点按中枢、连续离开与首次回试判断。'];
 if(other.length)pending.push('其他级别另有：'+other.map(row=>'L'+row.level+' '+patternName(row)+' · '+state(row)).join('；')+'；不同级别分开显示。');
 if(patterns.length&&patterns.every(row=>row.initialization_scope==='minimum_segment_pattern'))pending.push('当前模型在本级使用最小线段观察，完整次级结构仍待核；这不表示市场没有买卖点，其他级别的记录分别列示。');
 const caption=['first','second','third'].map((kind,index)=>{const selected=patterns.filter(row=>row.pattern===kind),active=selected.filter(row=>['已形成','形成中','候选','待定位'].includes(state(row)));const forming=active.filter(row=>state(row)==='形成中').length,formed=active.filter(row=>state(row)==='已形成').length,candidates=active.filter(row=>state(row)==='候选').length;return ['一类','二类','三类'][index]+(formed?'已形成 '+formed:forming?'形成中 '+forming:candidates?'候选 '+candidates:active.length?'待定位 '+active.length:selected.length?(v18?'未形成 '+selected.length:'暂无有效候选'):'未检出');}).join(' · ');
 const signals={title:scopeLabel(snapshot,level)+'买卖点覆盖',caption,scope:scope(snapshot,level),summary:v18?'六类点分列；结构形成与后续价格分开记录。':'六类点分列；未成立、失效及待定位不计为已形成。',evidence,pending,next:'点选标记看依据；在“更多图层”切换级别。',point:'含当前数据中的图外历史记录。',clock:'截至 '+time(snapshot.as_of)};
 signals.allRecords=all.map(row=>{
  const verdict=C.patternFormation(row);
  return {id:row.id,label:patternName(row),code:badge(row),side:row.side,level:row.level,state:state(row),displayState:formationLabel(row),scopeLabel:scopeLabel(snapshot,row.level),scopeId:row.scope_id,priceState:priceState(row,snapshot),formed:verdict?verdict.formed:state(row)==='已形成',failed:verdict?verdict.failed:['未成立','已失效'].includes(state(row)),
   reason:verdict?.reason||'结构条件与价格状态见依据。',price:finite(row.point?.price)?row.point.price:null,rawIndex:row.point?.raw_i,
   knownAt:(row.formation?.known_at||row.known_at||row.availability)?.observed_at,
   pointTime:graph.base_raw_timestamps?.[row.point?.raw_i]||null,
   localizable:row.chart_scope?.point_in_verified_chart===true&&row.point?.actual_wick_verified===true&&Number.isInteger(row.point?.raw_i)&&finite(row.point?.price)&&Date.parse(row.chart_scope.projection_available_at)<=Date.parse(snapshot.as_of)&&visible(row.formation?.known_at||row.known_at||row.availability,snapshot)};
 }).sort((a,b)=>Date.parse(b.knownAt)-Date.parse(a.knownAt));
 signals.records=signals.allRecords.filter(row=>row.level===level);
 signals.levels=[...new Set(all.map(row=>row.level))].sort((a,b)=>a-b).map(value=>{
  const selected=all.filter(row=>row.level===value);
  return {level:value,formed:selected.filter(row=>state(row)==='已形成').length,forming:selected.filter(row=>['形成中','候选','待定位'].includes(state(row))).length};
 });
 if(v18){signals.patternLinksTitle='历史核验';signals.patternLinks=patterns.filter(r=>finite(r.point?.price)||C.patternFormation(r).failed).slice().sort((a,b)=>Date.parse(b.formation.known_at.observed_at)-Date.parse(a.formation.known_at.observed_at)).map(r=>({id:r.id,label:patternName(r)+' · '+state(r)+' · '+(C.patternFormation(r).formed?'结构依据 ':'判断依据 ')+time(r.formation.known_at.observed_at,snapshot.as_of)}));}
 const count=items=>{const values=items.map(row=>F.evaluate(row,snapshot));return ['weaker','mixed','not_weaker','pending'].map((s,i)=>[values.filter(v=>v.structuralComplete&&v.state===s).length,['减弱','分歧','未减弱','测量待核'][i]]).filter(x=>x[0]).map(x=>x.join('组')).concat(items.some(row=>!row.structural_comparison_complete)?['另有结构待核']:[]).join(' · ');};
 const divEvidence=['trend','consolidation'].map(kind=>{const items=rows.filter(row=>row.kind===kind);return {label:kind==='trend'?'趋势背驰':'盘整背驰',text:items.length?items.length+'组比较；'+count(items)+'。':'当前级别尚无满足记录条件的比较，不能据此判定不存在背驰。'};});
 const weak=rows.filter(row=>row.structural_comparison_complete&&F.evaluate(row,snapshot).state==='weaker').length,mixed=rows.filter(row=>row.structural_comparison_complete&&F.evaluate(row,snapshot).state==='mixed').length;
 const comparisonLinks=rows.slice().sort((a,b)=>Date.parse(b.known_at.observed_at)-Date.parse(a.known_at.observed_at)).map(row=>({id:row.id,label:(row.kind==='trend'?'趋势':'盘整')+' · '+(row.direction==='up'?'向上':'向下')+' · '+F.evaluate(row,snapshot).label+' · '+time(row.known_at.observed_at,snapshot.as_of)}));
 return {signals,divergence:{title:'背驰判断 · L'+level,caption:'待确认 · '+(weak?weak+'组力度减弱':rows.length+'组比较')+(mixed?' · '+mixed+'组分歧':''),scope:scope(snapshot,level),summary:'分别核对趋势与盘整；力度减弱不等于背驰。',evidence:divEvidence,pending:['辅助减弱仅作观察，背驰待确认。'],next:'展开历史比较，可查看依据并定位前后段。',point:'含当前数据中的图外历史比较。',clock:'截至 '+time(snapshot.as_of),comparisonLinks}};
}
function nestingOverview(snapshot,{level=snapshot?.recursive_structure?.center_level??0,chartTimeframe,timeZone}={}){
 const time=timeFormatter(timeZone);
 if(!snapshot?.pattern_analysis||snapshot.runtime_guard?.status==='FAIL')return null;
 const rows=snapshot.pattern_analysis.patterns.filter(r=>r.level===level&&visible(r.formation?.known_at||r.known_at,snapshot)&&finite(r.point?.price)&&(r.formation?C.patternFormation(r).status!=='not_formed':r.status!=='rejected'&&!['not_established','rejected_at_initial_knowledge'].includes(r.current_validity?.status))).sort((a,b)=>Date.parse(b.known_at.observed_at)-Date.parse(a.known_at.observed_at));
 const seen=new Set(),links=rows.filter(r=>{const key=[r.pattern,r.side,r.level,r.point.raw_i,r.point.price].join(':');if(seen.has(key))return false;seen.add(key);return true;}).slice(0,4).map(r=>({id:r.id,label:scopeLabel(snapshot,r.level)+' '+patternName(r)+' · '+price(r.point.price)+' · '+(C.patternFormation(r)?.state||(r.current_validity?.status==='invalidated'&&visible(r.current_validity.invalidated_at,snapshot)?'已失效':r.status==='structure_complete'&&r.initialization_scope!=='minimum_segment_pattern'&&r.current_validity?.status==='no_price_invalidation_observed'?'已形成':'候选'))}));
 return {title:'多周期与结构级别',scope:scope(snapshot,level),summary:snapshot.structure_scope==='primary_model'?'各周期以真实已闭合K线建立各自基准，内部继续递归；跨根关系须另核。':'共同30分钟结构可投影到不同图表，不能称为各图独立确认。',evidence:[{label:'显示周期',text:'主图：'+periodName(chartTimeframe)+'；四种周期不自动对应四个级别。'},{label:'结构级别',text:scopeLabel(snapshot,level)+'，按实际完整组成核验；技术编号L'+level+'。'},{label:'原著核验路径',text:'本级背景 → 末段 → 内部结构。小转大仍需核对末次级中枢，必要条件不保证转折。'}],pending:['最低来源为'+periodName(snapshot.recursive_structure?.source?.base_timeframe)+'；内部证据不足时待核。'],next:'选择具体标记查看父级条件、真实归属路径与有效形成时钟。',point:'原著37、44、61、63讲正文及图61-1。',clock:'截至 '+time(snapshot.as_of),patternLinks:links};
}
// Count evidence records in the actual chart time window, using the same exact
// source-to-chart projection as drawing. This does not change signal validity.
function windowCoverage(records,snapshot,range,count){
 if(!Array.isArray(records)||!range||!finite(range.start)||!finite(range.end)||range.end<range.start||!Number.isInteger(count)||count<1)return null;
 const from=Math.max(0,range.start/100*count),to=Math.min(count-1,range.end/100*count),visibleRecords=[];
 const graph=snapshot?.recursive_structure||{},cutoff=Date.parse(snapshot?.as_of);
 const matches=(graph.source?.matches||[]).filter(row=>Date.parse(row.available_at)<=cutoff);
 for(const row of records){
  if(row.failed||!row.localizable)continue;
  const candidates=matches.filter(match=>match.base_raw_start<=row.rawIndex&&row.rawIndex<=match.base_raw_end);
  if(candidates.length!==1)continue;
  const projected=C.sourceChartSpan({recursive_structure:{source:{matches:candidates}}},row.rawIndex,row.rawIndex,count);
  if(projected&&projected.start>=from-1e-7&&projected.start<=to+1e-7)visibleRecords.push(row);
 }
 return {formed:visibleRecords.filter(row=>row.formed).length,forming:visibleRecords.filter(row=>!row.formed).length,
  recordIds:visibleRecords.map(row=>row.id),from,to};
}
return {build,detail,badge,divergence,coverage,nesting,nestingOverview,scopeLabel,formationLabel,windowCoverage};
});

;
/* app/chan-product-runtime.js */
(function () {
  'use strict';
  const W = window.ChanWorkbench, C = window.ChanCore, R = window.ChanResearch, T = window.ChanTools;
  const PERIODS = ['1w', '1d', '60m', '30m'];
  const labels = {'1w': '周线', '1d': '日线', '60m': '60分钟', '30m': '30分钟'};
  const esc = value => String(value ?? '').replace(/[&<>"']/g, ch => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'}[ch]));
  const finite = value => typeof value === 'number' && Number.isFinite(value);
  const price = value => typeof window==='object'&&window.ChanDisplay?window.ChanDisplay.formatPrice(value,W.getPriceSpec()):finite(value)?value.toLocaleString('zh-CN',{minimumFractionDigits:1,maximumFractionDigits:1}):'未知';
  const stamp = value => Date.parse(typeof value === 'string' ? value : value?.observed_at);
  const known = (value, cutoff) => Number.isFinite(stamp(value)) && stamp(value) <= stamp(cutoff);
  const cleanStock = value => {
    const symbol = String(value?.symbol || value?.instrument_id || '').trim();
    if (!symbol || symbol.length > 64 || /[\x00-\x1f<>]/.test(symbol)) throw new Error('证券代码无效。');
    return {symbol, name: String(value.name || value.display_name || symbol).slice(0, 100), ...(value.dataset_id || value.id ? {dataset_id: value.dataset_id || value.id} : {})};
  };
  let visual = {moves: true, signals: true, divergence: true, pivotLevels: false, volume: true, macd: true};
  let indicators = T.normalizeSettings({ema: [{period: 12, enabled: false}, {period: 26, enabled: false}], boll: {enabled: false}});
  let watchlist = [], tool = 'none', measurement = null, comparison = null, compareIds = [], toolError = '', compareBusy = false;
  let focusReturn = null;
  let selectionGeneration = 0, selectingStock = 0, selectionController = null, periodController = null;
  let selectedTiming = null, lastPainted = null;
  let current = null, frame = 0, initialized = false, identity = '', periodGeneration = 0, periodSummaries = [];
  const subscribers = new Set(), periodCache = new Map();
  const marketInterval=60000;
  const marketQuickInterval=8000, marketQuickCheckLimit=15;
  let marketStatus=null,marketStatusKey='',marketStatusAt=0,marketStatusRequest=null,marketStatusTimer=null;
  let marketQuickChecks=0;
  let lastBoundaryChecked=0;
  let marketRead=null,marketAttempt=null;
  let weeklyPreview=null,weeklyRead=null,weeklyAttempt=null;
  const marketVisible=base=>base?.route==='workbench'&&!document.hidden&&!base.dataset.synthetic;
  const verifiedCache=base=>window.Site?.session?.online_only===true&&base.dataset.market?.cache_status==='last_verified';
  const loadedCloses=new WeakMap();
  function loadedClose(dataset){
    if(!loadedCloses.has(dataset))loadedCloses.set(dataset,C.lastClosedAt(dataset));
    return loadedCloses.get(dataset);
  }
  function marketFreshness(base,status){
    if(!verifiedCache(base))return null;
    const d=base.dataset,loaded=loadedClose(d);
    const expected=Date.parse(status?.expected_closed_at?.[d.timeframe]??(d.timeframe==='30m'?status?.target_closed_at:null));
    const online=Date.parse(status?.last_closed_at?.[d.timeframe]);
    const behind=expected>loaded,update=status?.update_state;
    const pending=behind&&!(online>=expected)&&['queued','running'].includes(update);
    const failed=update==='error'&&(behind||!Number.isFinite(expected));
    const unknown=!status||['status_unavailable','calendar_unverified'].includes(update);
    const messages=[];
    if(behind)messages.push('行情落后，应到 '+C.formatTime(expected,{timeZone:d.timezone}));
    if(pending)messages.push('正在补更');
    if(failed)messages.push('补更未完成，保留已验证行情');
    if(unknown)messages.push('更新状态待核');
    return {state:failed?'error':behind?'stale':unknown?'unknown':'ready',text:messages.join(' · '),pending};
  }
  function newerCacheClose(base,status){
    if(!verifiedCache(base)||status?.source_mode!=='cache_only'||status.symbol!==base.dataset.instrument_id||
        (status.provider!==base.dataset.market.provider&&status.cache_switch_verified!==true)||!/^[a-f0-9]{64}$/.test(status.generation||''))return null;
    const online=Date.parse(status.last_closed_at?.[base.dataset.timeframe]),local=loadedClose(base.dataset);
    const revised=status.cache_switch_verified===true&&(status.provider!==base.dataset.market?.provider||status.generation!==base.dataset.market?.cache_generation);
    return Number.isFinite(local)&&(online>local||online===local&&revised)?online:null;
  }
  function canFollowMarket(base){
    if(!marketVisible(base)||base.clock!==null||base.replayOpen||base.loading||!base.snapshot||base.selected||
        selectingStock||tool!=='none'||focusReturn||document.activeElement?.matches('input,textarea,[contenteditable="true"]')||
        document.querySelector('dialog[open],.tool-menu[open]'))return false;
    const range=W.viewport?.()?.range,count=base.step.count;
    return !range||range.end*count/100>=count-1.05;
  }
  async function refreshMarketStatus(force=false){
    const base=W.context(),symbol=base?.dataset?.instrument_id;
    if(!symbol||!marketVisible(base)||!window.ChanMarket?.status)return;
    if(marketStatusRequest?.symbol===symbol||!force&&marketStatusKey===symbol&&Date.now()-marketStatusAt<marketInterval)return;
    if(marketStatusKey!==symbol){
      marketStatus=null;marketStatusKey=symbol;marketStatusAt=0;marketQuickChecks=0;lastBoundaryChecked=0;
    }
    clearTimeout(marketStatusTimer);
    const request={symbol};
    marketStatusRequest=request;
    let value;
    try{
      value=await window.ChanMarket.status(symbol);
    }catch{/* The chart can keep displaying the last verified cache. */}
    if(marketStatusRequest!==request)return;
    marketStatusRequest=null;
    if(W.context()?.dataset?.instrument_id!==symbol){schedule();return;}
    const priorTarget=marketStatus?.target_closed_at;
    marketStatus=value?.symbol===symbol?value:{update_state:'status_unavailable'};
    marketStatusAt=Date.now();schedule();
    const waiting=['queued','running'].includes(marketStatus.update_state);
    if(!waiting||priorTarget!==marketStatus.target_closed_at)marketQuickChecks=0;
    let delay=marketInterval;
    if(waiting&&marketQuickChecks<marketQuickCheckLimit){delay=marketQuickInterval;marketQuickChecks++;}
    // Check at the server's scheduled publication time across a bar close.
    const boundary=Date.parse(marketStatus.next_update_at);
    const untilBoundary=boundary-Date.now()+500;
    const checkBoundary=boundary>lastBoundaryChecked&&untilBoundary>=-marketInterval&&untilBoundary<delay;
    if(checkBoundary)delay=Math.max(1000,untilBoundary);
    marketStatusTimer=setTimeout(()=>{
      if(checkBoundary&&marketStatusKey===symbol)lastBoundaryChecked=boundary;
      void refreshMarketStatus(true);
    },delay);
  }
  async function readNewCache(base,status,automatic){
    const target=newerCacheClose(base,status),old=base.dataset,generation=selectionGeneration;
    if(target===null||marketRead||selectingStock)return null;
    const attempt={dataset:old,generation:status.generation,at:Date.now(),error:false};
    marketAttempt=attempt;marketRead=attempt;schedule();
    const accept=()=>{
      const now=W.context();
      return marketVisible(now)&&now.dataset===old&&now.step.as_of===base.step.as_of&&now.clock===base.clock&&
        now.replayOpen===base.replayOpen&&now.centerLevel===base.centerLevel&&now.structureScope===base.structureScope&&
        generation===selectionGeneration&&!selectingStock&&(!automatic||canFollowMarket(now));
    };
    try{
      const {dataset,sources=[]}=await window.ChanMarket.load(old.instrument_id,old.timeframe,{name:old.display_name});
      if(!accept())return null;
      if(status.cache_switch_verified===true&&dataset?.market?.cache_generation!==status.generation){
        void refreshMarketStatus(true);
        throw new Error('行情缓存刚更新，正在重新核验。');
      }
      // A new forward-adjusted generation may rebase earlier candles. Replace
      // the whole verified packet; never append it to an older price basis.
      if(!verifiedCache({dataset})||dataset.instrument_id!==old.instrument_id||dataset.timeframe!==old.timeframe||
          dataset.synthetic||(status.cache_switch_verified===true&&dataset.market.provider!==status.provider)||(status.cache_switch_verified!==true&&(dataset.market.provider!==old.market.provider||dataset.source!==old.source))||
          dataset.timezone!==old.timezone||dataset.timestamp_semantics!==old.timestamp_semantics||
          dataset.adjustment!==old.adjustment||(status.cache_switch_verified!==true&&(dataset.adjustment_method!==old.adjustment_method||
          dataset.market.adjustment_method!==old.market.adjustment_method))||!(loadedClose(dataset)>=target)||
          (old.timeframe!=='30m'&&!sources.some(d=>d.timeframe==='30m'&&R.compatible(dataset,d)&&C.sourceCoversChart(dataset,d)))){
        throw new Error('新缓存尚未通过来源和收盘时点核对，已保留原图。');
      }
      if(base.clock!==null&&!R.compatible(old,dataset))throw new Error('复权批次已变化，请先返回最新观察。');
      return await W.importBundle(dataset,sources,{accept,followLatest:base.clock===null});
    }catch(error){
      if(error?.name==='AbortError'||!accept())return null;
      attempt.error=true;
      if(!automatic)throw error;
    }finally{marketRead=null;schedule();}
  }
  function followMarket(base,status){
    if(marketRead||!window.ChanMarket?.load||!canFollowMarket(base)||newerCacheClose(base,status)===null)return;
    if(marketAttempt?.dataset===base.dataset&&marketAttempt.generation===status.generation&&Date.now()-marketAttempt.at<marketInterval)return;
    void readNewCache(base,status,true);
  }
  function liveWeeklyView(base){
    return base?.route==='workbench' && base.clock===null && !base.replayOpen &&
      base.dataset.timeframe==='1w' && !base.dataset.synthetic && verifiedCache(base);
  }
  function showWeeklyPreview(base,status){
    const dataset=base.dataset, live=liveWeeklyView(base), now=Date.now();
    const closedWeek=Date.parse(status?.last_closed_at?.['1w']);
    const candle=live && weeklyPreview?.dataset===dataset && now<weeklyPreview.candle.expiresAt &&
      !(closedWeek>=Date.parse(weeklyPreview.candle.timestamp)) ? weeklyPreview.candle : null;
    W.setWeeklyPreview?.(dataset,candle);
    const through=Date.parse(status?.last_closed_at?.['30m']);
    if(!live||!marketVisible(base)||selectingStock||weeklyRead||!window.ChanMarket?.load||
        status?.source_mode!=='cache_only'||status.symbol!==dataset.instrument_id||
        status.provider!==dataset.market.provider||!/^[a-f0-9]{64}$/.test(status.generation||'')||
        !(through>loadedClose(dataset))||closedWeek>loadedClose(dataset)||through>now) return candle;

    const generation=status.generation;
    if(weeklyAttempt?.dataset===dataset&&weeklyAttempt.generation===generation&&
        (weeklyAttempt.checked||now-weeklyAttempt.at<marketInterval))return candle;
    const attempt={dataset,generation,at:now,checked:false};
    weeklyAttempt=weeklyRead=attempt;
    void (async()=>{
      try{
        // Read the same verified cache without importing the 30m source or
        // moving the weekly analysis clock.
        const {dataset:source}=await window.ChanMarket.load(dataset.instrument_id,'30m',{name:dataset.display_name});
        const current=W.context();
        if(!liveWeeklyView(current)||current.dataset!==dataset||marketStatus?.generation!==generation||
            !source||!verifiedCache({dataset:source})||source.market.provider!==dataset.market.provider||
            (source.market.cache_generation&&source.market.cache_generation!==generation)||
            loadedClose(source)!==through)return;
        const next=R.formingWeek(dataset,source);
        weeklyPreview=next?{dataset,candle:next}:null;
        attempt.checked=true;
      }catch{
        // Keep a preview already read for this week with its actual data time.
        // The next regular status check can retry a failed cache read.
      }finally{
        weeklyRead=null;schedule();
      }
    })();
    return candle;
  }
  document.addEventListener('visibilitychange',()=>{if(document.visibilityState!=='hidden')refreshMarketStatus(true);});
  let resolvePreferences;
  const preferencesReady = new Promise(resolve => { resolvePreferences = resolve; });
  const emit = () => { for (const fn of subscribers) { try { fn(current); } catch (error) { window.ChanTelemetry?.report(error);console.error('Product view:', error); } } };
  const schedule = () => { if (!frame) frame = requestAnimationFrame(() => { frame = 0; refresh(); }); };
  const toast = text => W.toast(text);
  const download = (value, filename) => {
    const blob = new Blob([JSON.stringify(value, null, 2)], {type: 'application/json'}), url = URL.createObjectURL(blob), link = document.createElement('a');
    link.href = url; link.download = filename; link.click(); setTimeout(() => URL.revokeObjectURL(url), 1000);
  };
  async function persistSettings() { await W.writeLocal('product-settings-v1', {visual, indicators,display:W.getDisplaySettings()}); }
  function sourceFor(snapshot, dataset, datasets) {
    if(snapshot?.structure_scope==='primary_model')return {...dataset,bars:(snapshot.recursive_structure?.source?.matches||[]).map(m=>dataset.bars[m.primary_index])};
    if (dataset.timeframe === '30m') return dataset;
    const source = snapshot?.recursive_structure?.source || {};
    return datasets.filter(d => d.timeframe === '30m' && R.compatible(dataset, d) && d.instrument_id === source.instrument_id)
      .sort((a, b) => b.bars.length - a.bars.length)[0] || null;
  }
  function summarize(snapshot, dataset, datasets, level = 0) {
    if (!snapshot) return null;
    const source = sourceFor(snapshot, dataset, datasets);
    return window.ChanSummary.build(snapshot, {sourceBars: source?.bars || [], sourceMeta: source ? {...source, ...C.sourceContextMetadata(source)} : null,
      asOf: snapshot.as_of, centerLevel: level, chartTimeframe: dataset.timeframe, pricePrecision:W.getDisplaySettings?.().precision});
  }
  function patternStatus(row) {
    const verdict=C.patternFormation(row);if(verdict)return {formed:'confirmed',not_formed:'not_formed',forming:'forming'}[verdict.status];
    const validity = row.current_validity?.status;
    if (['invalidated', 'rejected_at_initial_knowledge'].includes(validity) || row.status === 'rejected') return 'failed';
    if (row.status === 'structure_complete' && validity === 'no_price_invalidation_observed') return 'confirmed';
    if (row.status === 'candidate') return 'candidate';
    return 'pending';
  }
  function snapshotRows(snapshot, dataset) {
    if(snapshot.engine_version==='local-0.21.1'&&(snapshot.pattern_analysis?.patterns||[]).some(r=>!r.formation))throw new Error('买卖点计算错误：缺少形成判断。');
    if(snapshot.runtime_guard?.status==='FAIL')throw new Error('运行时证据检查失败，不能生成信号列表。');
    if(['source_conflict','base_context_pending','base_context_missing','base_identity_or_adjustment_missing'].includes(snapshot.recursive_structure?.status))throw new Error('30分钟来源尚未核对：'+snapshot.recursive_structure.status);
    const rows = [], asOf = snapshot.as_of, names = {first: '一类', second: '二类', third: '三类'};
    for (const row of snapshot.pattern_analysis?.patterns || []) {
      if (!known(row.known_at || row.availability, asOf)) continue;
      rows.push({id: row.id, symbol: dataset.instrument_id, name: dataset.display_name, period: dataset.timeframe, dataset_id: dataset.id,
        as_of: asOf, source: dataset.source, kind: row.pattern, side: row.side, status: patternStatus(row),
        label: (names[row.pattern] || '结构') + (row.side === 'buy' ? '买点' : '卖点'), price: finite(row.point?.price) ? row.point.price : null,
        known_at: (row.formation?.known_at||row.known_at)?.observed_at, event_time: row.point?.timestamp || row.point?.time || null,
        reason: C.patternFormation(row)?.reason || (patternStatus(row) === 'confirmed' ? '结构条件已形成；当前未观察到价格失效。' : patternStatus(row) === 'failed' ? '已失效或形成时条件未成立。' : '条件待齐，仅记录候选结构。'), level: row.level,
        evidence: row, summaryText: ''});
    }
    for (const row of snapshot.pattern_analysis?.divergences || []) {
      if (!known(row.known_at, asOf)) continue;
      const forceView = window.ChanForceEvidence.evaluate(row, snapshot);
      rows.push({id: row.id, symbol: dataset.instrument_id, name: dataset.display_name, period: dataset.timeframe, dataset_id: dataset.id,
        as_of: asOf, source: dataset.source, kind: 'divergence', side: row.direction === 'up' ? 'sell' : 'buy', status: 'candidate',
        label: (row.kind === 'trend' ? '趋势' : '盘整') + '力度观察', price: null, known_at: row.known_at.observed_at, event_time: null,
        reason: forceView.state === 'weaker' ? '本次测量范围内减弱，结构待核。' : forceView.note, level: row.level,
        evidence: row, summaryText: ''});
    }
    rows.sort((a, b) => stamp(b.known_at) - stamp(a.known_at));
    if (!rows.length) rows.push({id: dataset.id + ':none', symbol: dataset.instrument_id, name: dataset.display_name, period: dataset.timeframe,
      dataset_id: dataset.id, as_of: asOf, source: dataset.source, kind: 'none', side: null, status: 'none', label: '暂无可知信号', price: null,
      known_at: null, event_time: null, reason: '当前完整数据前缀没有满足记录条件的买卖点或力度比较。', level: null, summaryText: ''});
    return rows;
  }
  function observations(summary, snapshot) {
    const center = summary?.sections.center, force = summary?.sections.force, next = summary?.sections.next;
    const range = center?.range;
    if (!range) return {branches: [], levels: null, phaseSteps: [
      {id: 'center', label: '中枢形成', state: 'unknown', detail: center?.text || '完整结构待核', evidenceIds: []},
      {id: 'departure', label: '离开与回试', state: 'pending', detail: next?.text || '等待完整次级证据', evidenceIds: []}
    ], message: next?.text || '等待当前完整前缀的结构证据。'};
    const node=snapshot?.recursive_structure?.evidence?.dag_nodes?.[center.centerId];
    const boundary = {zd: range.zd, zg: range.zg, gg: center.stateKnown&&finite(node?.gg)?node.gg:null, dd: center.stateKnown&&finite(node?.dd)?node.dd:null};
    const closed=center.closedBreakKnown===true, promoted=center.stage==='center_promoted';
    const evidenceScope=closed?'center_closed':promoted?'center_promoted':'price_position';
    return {levels: boundary, message: next.text, branches: [
      {id: 'above', label: '上方离开后', condition: '完整次级向上离开，再观察首次回试是否回到中枢。', meaning: '严格核对三类点结构；价格越界本身不足以确认。', active: center.relation === 'above', evidenceIds: center.nodeIds},
      {id: 'inside', label: '仍在中枢内', condition: '继续观察重叠、延伸和完整离开证据。', meaning: '中枢延伸与走势结束分开判断。', active: center.relation === 'inside' || center.relation?.startsWith('touch'), evidenceIds: center.nodeIds},
      {id: 'below', label: '下方离开后', condition: '完整次级向下离开，再观察首次回抽是否回到中枢。', meaning: '结合力度与次级结构核验；不从价格单独推断反转。', active: center.relation === 'below', evidenceIds: center.nodeIds}
    ], phaseSteps: [
      {id: 'center', label: '中枢形成', state: 'known', detail: center.text, evidenceIds: center.nodeIds},
      {id: 'extension', label: '中枢震荡', state: closed||promoted ? 'known' : center.relation === 'inside' ? 'current' : 'pending',
        evidenceScope, detail: closed||promoted ? center.text : '价格位置已知，延伸状态待核。', evidenceIds: center.nodeIds},
      {id: 'departure', label: closed ? '完整离开与首次不返回' : '中枢价格位置', state: closed ? 'known' : !promoted&&['above', 'below'].includes(center.relation) ? 'current' : 'pending',
        evidenceScope, detail: closed||promoted ? next.text : '核对完整次级离开与首次回试。', evidenceIds: closed ? [...center.nodeIds,...center.breakNodeIds] : center.nodeIds},
      {id: 'force', label: '力度比较', state: force.measurement === 'unknown' ? 'pending' : 'known', detail: force.text, evidenceIds: force.nodeIds}
    ]};
  }
  function refresh() {
    const base = W.context(); if (!base) return;
    const painted = W.structureDisplayed?.() !== false;
    const key = [base.dataset.id, base.step.as_of, base.step.count, base.centerLevel, painted && base.snapshot?.input_sha256 || 'pending'].join('|');
    if (identity && identity !== key) { tool = 'none'; measurement = null; comparison = null; compareIds = []; toolError = ''; if(focusReturn&&focusReturn.sourceKey!==focusInputKey(base))focusReturn=null;sourceDialog?.close();W.tool?.('none'); }
    // Cache keys already bind dataset, clock, level, scope and engine; drop entries only when loaded data itself changes.
    const datasetsKey = (base.datasets || []).map(d => d.id + ':' + (d.bars?.length || 0) + ':' + (d.bars?.at(-1)?.timestamp || '')).join(',');
    if (datasetsKey !== periodCache.datasetsKey) { periodCache.clear(); periodCache.datasetsKey = datasetsKey; }
    const changed = key !== identity; identity = key;
    // Reset card scope before subscribers can see a new stock or level.
    if (changed) loadPeriodSummaries(painted ? base : {...base, snapshot:null});
    const summary = base.snapshot ? window.ChanSummary.build(base.snapshot, {sourceBars: base.sourceBars, sourceMeta: base.sourceMeta,
      asOf: base.step.as_of, centerLevel: base.centerLevel, chartTimeframe: base.dataset.timeframe, pricePrecision:W.getDisplaySettings?.().precision}) : null;
    const status=!base.dataset.synthetic&&marketStatusKey===base.dataset.instrument_id?marketStatus:null;
    const formingWeek=showWeeklyPreview(base,status);
    current = {...base, visual: {...visual}, indicators, watchlist: watchlist.slice(), tool, measurement, comparison, compareIds: compareIds.slice(), compareBusy, toolError, focusReturn:!!focusReturn,
      summary, observations: observations(summary, base.snapshot), periodSummaries, market: {available: !!window.ChanMarket, status, formingWeek, newerClose:newerCacheClose(base,status),
        freshness:window.ChanMarket?marketFreshness(base,status):null,
        reading:marketRead?.dataset===base.dataset, readFailed:marketAttempt?.dataset===base.dataset&&marketAttempt.generation===status?.generation&&marketAttempt.error}};
    try { W.setIndicators(indicators); W.setVisual(visual); W.highlight(compareIds); } catch (error) { toolError = error.message; }
    renderFocusReturn();renderReplayJump();emit();
    if (!initialized) { initialized = true; restore(); }
    refreshMarketStatus();followMarket(base,status);
  }

  function finishSelection(timing, outcome) {
    if (selectedTiming !== timing) return;
    selectedTiming = null;
    window.ChanTelemetry?.performance?.('stock_query', {durationMs: performance.now()-timing.start, outcome});
  }
  function checkSelectionPaint(timing) {
    const d = W.context()?.dataset;
    if (d && timing.id === d.id && timing.symbol === d.instrument_id && timing.period === d.timeframe &&
        lastPainted?.id === d.id && W.structureDisplayed?.()) finishSelection(timing, lastPainted.complete ? 'success' : 'failure');
  }
  window.addEventListener('chan-workbench-structure-ready', event => {
    lastPainted = event.detail;
    if (selectedTiming) checkSelectionPaint(selectedTiming);
    schedule();
  });
  window.addEventListener('chan-workbench-chart-failed', () => {
    if (selectedTiming?.id && selectedTiming.id === W.context()?.dataset?.id) finishSelection(selectedTiming, 'failure');
  });
  window.addEventListener('chan-account-locked', () => {
    if (selectedTiming) finishSelection(selectedTiming, 'cancelled');
    selectionController?.abort();
    periodController?.abort();
  });
  window.addEventListener('hashchange', () => {
    if (selectedTiming?.id && W.context()?.route !== 'workbench') finishSelection(selectedTiming, 'cancelled');
  });
  async function restore() {
    try {
      const [storedWatch, settings] = await Promise.all([W.readLocal('product-watchlist-v1'), W.readLocal('product-settings-v1')]);
      if (Array.isArray(storedWatch)) watchlist = [...new Map(storedWatch.map(cleanStock).map(row => [row.symbol, row])).values()].slice(0, 300);
      if (settings?.indicators) indicators = T.normalizeSettings(settings.indicators);
      if (settings?.display) W.setDisplaySettings(settings.display);
      if (settings?.visual) for (const key of Object.keys(visual)) if (typeof settings.visual[key] === 'boolean') visual[key] = settings.visual[key];
    } catch (error) { toast('本机偏好读取未完成：' + error.message); }
    schedule();
    resolvePreferences();
  }
  async function loadPeriodSummaries(base) {
    periodController?.abort();
    const controller=periodController=new AbortController();
    const generation = ++periodGeneration, related = R.relatedDatasets(base.dataset, base.datasets);
    periodSummaries = PERIODS.map(period => {
      const d = related[period];
      return {period, label: labels[period], instrument_id:base.dataset.instrument_id,center_level:base.structureScope==='primary_model'&&period!==base.dataset.timeframe?0:base.centerLevel,structure_scope:base.structureScope||'base30m', available: !!d, dataset_id: d?.id || null, loading: !!d || !!window.ChanMarket?.preview && !base.dataset.synthetic, as_of: base.step.as_of,
        summary: null, signalCounts: null, message: d ? '核对同一观察时点…' : '尚未载入此周期', canLoad: !d && !!window.ChanMarket && !base.dataset.synthetic};
    });
    schedule();
    // The first main snapshot owns the worker. Pending cards keep their scope
    // visible, then refresh starts their work after that snapshot is published.
    if (!base.snapshot) return;
    const cards = [...periodSummaries].sort((a,b) => Number(b.period === base.dataset.timeframe) - Number(a.period === base.dataset.timeframe));
    for (const card of cards) {
      if (!card.available && !(card.canLoad && window.ChanMarket?.preview)) continue;
      try {
        let d = related[card.period];
        const cacheKey = JSON.stringify([d?.id || base.dataset.instrument_id + ':' + card.period, base.step.as_of, card.center_level,card.structure_scope,C.calendarMetadata(d||base.dataset),C.sourceContextMetadata(d||base.dataset),base.snapshot.engine_profile?.config_fingerprint,base.snapshot.input_sha256,base.dataset.market?.cache_generation,d?.market?.cache_generation]);
        let value = periodCache.get(cacheKey);
        if (!value) {
          const preview = !d ? await window.ChanMarket.preview(base.dataset.instrument_id, card.period, base.step.as_of, card.center_level,card.structure_scope,{signal:controller.signal}) : null;
          if (generation !== periodGeneration || controller.signal.aborted) return;
          if (preview) d = preview.dataset;
          const snapshot = preview ? preview.snapshot : d.id === base.dataset.id && base.snapshot ? base.snapshot : await W.snapshotFor(d.id, base.step.as_of, card.center_level, 'multicycle',card.structure_scope,{signal:controller.signal});
          if (generation !== periodGeneration || controller.signal.aborted) return;
          const summary = summarize(snapshot, d, preview ? [...base.datasets, ...preview.sources] : base.datasets, card.center_level), rows = snapshotRows(snapshot, d);
          value = {summary, rows,dataset_id:d.id,centerExtending:summary?.sections.center.extending===true}; periodCache.set(cacheKey, value); if (periodCache.size > 30) periodCache.delete(periodCache.keys().next().value);
        }
        if (generation !== periodGeneration) return;
        card.loading = false;card.available=true;card.dataset_id=value.dataset_id;
        const center=value.summary?.sections.center;
        card.summary = {title: value.summary?.sections.current.text || '走势待核', text: center?.text || '',
          sourceStatus:value.summary?.source.status,centerStateKnown:center?.stateKnown===true,centerExtending:value.centerExtending===true,
          range: value.summary?.sections.center.range, relation: value.summary?.sections.center.relation,
          stage: value.summary?.sections.center.stage || 'unknown', direction: value.summary?.sections.current.type || 'unknown',level:value.summary?.level.theory};
        const scopedRows=value.rows.filter(row=>row.level===card.center_level);
        card.signalCounts = {confirmed: scopedRows.filter(r => r.status === 'confirmed').length, pending: scopedRows.filter(r => ['pending', 'candidate','forming'].includes(r.status)).length,
          failed: scopedRows.filter(r => ['failed','not_formed'].includes(r.status)).length};
        const latest=scopedRows.find(row=>['first','second','third'].includes(row.kind)&&row.status==='confirmed'&&
          row.evidence.chart_scope?.point_in_verified_chart===true&&finite(row.price));
        card.latestSignal=latest?{name:({first:'一',second:'二',third:'三'}[latest.kind]||'')+(latest.side==='buy'?'买':'卖'),scope_label:value.summary.level.label,code:window.ChanSignalExplanation.badge(latest.evidence),side:latest.side,status:latest.status,known_at:latest.known_at}:null;
        card.message = '同一截至时间';
      } catch (error) { if (generation !== periodGeneration || controller.signal.aborted) return; window.ChanTelemetry?.report(error,{module:'multicycle'});card.loading = false; card.error = true; card.message = error.message; }
      schedule();
    }
  }
  async function searchStocks(query, {signal} = {}) {
    const q = String(query || '').trim().slice(0, 80);
    if (window.ChanMarket) {
      const controller = new AbortController(); let timer, cancel;
      try {
        const response = await new Promise((resolve, reject) => {
          cancel = () => { controller.abort(); reject(Object.assign(new Error('搜索已取消。'), {name: 'AbortError'})); };
          if (signal?.aborted) { cancel(); return; }
          signal?.addEventListener('abort', cancel, {once: true});
          timer = setTimeout(() => { controller.abort(); reject(new Error('搜索超时，请检查网络后重试。')); }, 20000);
          Promise.resolve().then(() => window.ChanMarket.search(q, {signal: controller.signal})).then(resolve, reject);
        });
        if (!Array.isArray(response.stocks)) throw new Error('行情搜索未返回可核对的列表。');
        return {stocks: response.stocks.map(cleanStock), mode: 'cache', message: response.message || '搜索已有行情目录'};
      } finally { clearTimeout(timer); if (cancel) signal?.removeEventListener('abort', cancel); }
    }
    const datasets = W.context()?.datasets || [], matches = datasets.filter(d => !q || (d.instrument_id + ' ' + d.display_name).toLowerCase().includes(q.toLowerCase()));
    return {stocks: [...new Map(matches.map(d => [d.instrument_id, cleanStock(d)])).values()], mode: 'local', message: '已载入的本机数据；可在设置中导入其他证券。'};
  }
  async function loadStock(stock, period = '30m', compatibleWith = null) {
    selectionController?.abort();periodController?.abort();
    if (selectedTiming) finishSelection(selectedTiming, 'cancelled');
    const timing = window.ChanTelemetry?.performance && !compatibleWith ?
      {start:performance.now(), symbol:String(stock?.symbol || stock?.instrument_id || '').trim(), period, id:null} : null;
    selectedTiming = timing;
    const controller=selectionController=new AbortController();
    const generation=++selectionGeneration;selectingStock=generation;
    try{
      const selected=await loadSelectedStock(stock,period,compatibleWith,generation,controller.signal);
      if (timing && selectedTiming===timing) {
        if (selected && !controller.signal.aborted) { timing.id=selected.id; checkSelectionPaint(timing); }
        else finishSelection(timing,'cancelled');
      }
      return selected;
    }catch(error){
      if (timing) finishSelection(timing,error?.name==='AbortError'?'cancelled':'failure');
      throw error;
    }
    finally{if(selectingStock===generation){selectingStock=0;selectionController=null;schedule();}}
  }
  async function loadSelectedStock(stock,period,compatibleWith,generation,signal){
    const wanted = cleanStock(stock); if (!PERIODS.includes(period)) throw new Error('当前支持30分钟、60分钟、日线与周线。');
    const base = W.context(), loaded = base?.datasets.filter(d => d.instrument_id === wanted.symbol && d.timeframe === period && (!compatibleWith || R.compatible(compatibleWith,d))).sort((a,b)=>Date.parse(b.bars.at(-1).timestamp)-Date.parse(a.bars.at(-1).timestamp))[0];
    if (loaded) {
      // A 30m source context may not yet be registered as a selectable chart.
      if (period === '30m') { const inserted=await W.importBundle(loaded); W.setStructureScope?.('primary_model');W.navigate('workbench'); return inserted; }
      W.selectDataset(loaded.id);W.setStructureScope?.('primary_model'); W.navigate('workbench'); return loaded;
    }
    if (!window.ChanMarket) throw new Error('此证券尚无本机数据，请从设置导入。');
    let bundle;
    try { bundle = await window.ChanMarket.load(wanted.symbol, period, {name:wanted.name,signal}); }
    catch (error) { if (generation !== selectionGeneration) return null; throw error; }
    if (generation !== selectionGeneration || base && W.context()?.dataset.id !== base.dataset.id) return null;
    if (!bundle?.dataset || bundle.dataset.instrument_id !== wanted.symbol || bundle.dataset.timeframe !== period || !bundle.dataset.bars?.length) throw new Error('缓存返回的证券、周期或K线不匹配。');
    if(compatibleWith&&!R.compatible(compatibleWith,bundle.dataset))throw new Error('该周期的来源或复权口径与当前主图不一致，已保留主图。');
    const sources = bundle.sources || [];
    if (period !== '30m' && !sources.some(d => d.timeframe === '30m' && R.compatible(bundle.dataset, d)) && !(base?.datasets || []).some(d => d.timeframe === '30m' && R.compatible(bundle.dataset, d))) throw new Error('缺少同来源30分钟上下文，已保留当前图表。');
    const inserted=await W.importBundle(bundle.dataset, sources);W.setStructureScope?.('primary_model'); W.navigate('workbench'); return inserted;
  }
  async function refreshMarketData(){
    const base=W.context();if(!base||!window.ChanMarket?.load)throw new Error('当前没有在线缓存入口。');
    if(verifiedCache(base)){
      const status=marketStatusKey===base.dataset.instrument_id?marketStatus:null;
      if(newerCacheClose(base,status)===null){await refreshMarketStatus(true);return null;}
      return readNewCache(base,status,false);
    }
    const bundle=await window.ChanMarket.load(base.dataset.instrument_id,base.dataset.timeframe,{name:base.dataset.display_name});
    if(base.clock!==null&&!R.compatible(base.dataset,bundle.dataset))throw new Error('新缓存的来源或复权批次不同，请先返回最新观察再载入。');
    const inserted=await W.importBundle(bundle.dataset,bundle.sources||[]);
    W.setStructureScope?.(base.structureScope||'base30m');W.setCenterLevel(base.centerLevel);
    if(base.clock!==null&&R.compatible(base.dataset,inserted))W.restoreObservation?.(base.clock,base.step.as_of,base.replayOpen);
    await refreshMarketStatus(true);schedule();return inserted;
  }
  let searchBox = null, searchGeneration = 0, searchTimer = null, searchRows = [], searchActive = -1, searchController = null;
  function mountSearch() {
    if (searchBox) return;
    const old = document.getElementById('openStockSearch'); if (!old) return;
    searchBox = document.createElement('div'); searchBox.className = 'product-search';
    searchBox.innerHTML = '<div id="openStockSearch" class="stock-search-trigger" role="search"><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5"/></svg><input id="productSearchInput" type="search" role="combobox" aria-label="搜索证券或本机数据" aria-autocomplete="list" aria-controls="productSearchResults" aria-expanded="false" autocomplete="off" placeholder="搜索代码或名称"><kbd>⌘ K</kbd></div><div id="productSearchPanel" class="product-search-dropdown" hidden><p id="productSearchStatus" role="status"></p><button type="button" class="button" id="productSearchRetry" hidden>重试搜索</button><div id="productSearchResults" role="listbox" aria-label="搜索结果"></div></div>';
    old.replaceWith(searchBox);
    const input = searchBox.querySelector('input');
    input.autocapitalize = 'none'; input.spellcheck = false; input.enterKeyHint = 'search';
    if (window.ChanMarket) input.placeholder = '名称、代码或拼音首字母';
    searchBox.querySelector('#productSearchRetry').onclick = () => { input.focus({preventScroll: true}); renderSearch(); };
    input.addEventListener('focus', () => API.openSearch());
    // Chinese keyboards keep Latin initials in composition until a candidate is
    // committed. Searching provisional text is safe; Enter still belongs to IME.
    input.addEventListener('input', queueSearch);
    input.addEventListener('compositionend', queueSearch);
    input.addEventListener('keydown', event => {
      if (event.isComposing) return;
      if (event.key === 'Escape') { event.preventDefault(); event.stopPropagation(); closeSearch(); }
      else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault(); openSearch();
        if (searchRows.length) setSearchActive((searchActive + (event.key === 'ArrowDown' ? 1 : -1) + searchRows.length) % searchRows.length);
      } else if (event.key === 'Enter') {
        event.preventDefault(); clearTimeout(searchTimer);
        if (!searchBox.querySelector('#productSearchPanel').hidden && searchRows.length) selectSearchStock(searchRows[Math.max(0, searchActive)]);
        else { openSearch(); renderSearch(); }
      }
    });
    input.addEventListener('click', () => API.openSearch());
    searchBox.addEventListener('focusout', event => { if (!searchBox.contains(event.relatedTarget) && !searchBox.closest('dialog[open]')) closeSearch(); });
    document.addEventListener('pointerdown', event => { if (!searchBox.contains(event.target)) closeSearch(); });
  }
  function openSearch() {
    mountSearch(); if (!searchBox) return;
    const panel = searchBox.querySelector('#productSearchPanel'), input = searchBox.querySelector('input'), wasHidden = panel.hidden;
    panel.hidden = false; input.setAttribute('aria-expanded', 'true'); input.focus({preventScroll: true});
    if (wasHidden) renderSearch();
  }
  function closeSearch() {
    if (!searchBox) return;
    clearTimeout(searchTimer); searchGeneration++;
    searchController?.abort(); searchController = null;
    searchBox.querySelector('#productSearchPanel').hidden = true;
    const input = searchBox.querySelector('input'); input.setAttribute('aria-expanded', 'false'); input.removeAttribute('aria-activedescendant');
  }
  function queueSearch() {
    clearTimeout(searchTimer); searchGeneration++; searchRows = []; searchActive = -1;
    searchController?.abort(); searchController = null;
    searchBox.querySelector('#productSearchRetry').hidden = true;
    searchBox.querySelector('#productSearchResults').replaceChildren();
    searchBox.querySelector('#productSearchPanel').hidden = false;
    searchBox.querySelector('input').setAttribute('aria-expanded', 'true');
    searchBox.querySelector('input').removeAttribute('aria-activedescendant');
    searchBox.querySelector('#productSearchStatus').textContent = '正在查找…';
    searchTimer = setTimeout(renderSearch, 220);
  }
  function setSearchActive(index) {
    searchActive = index;
    searchBox.querySelectorAll('[role="option"]').forEach((node, i) => node.setAttribute('aria-selected', String(i === index)));
    const option = searchBox.querySelector('[data-search-open="' + index + '"]');
    if (option) { searchBox.querySelector('input').setAttribute('aria-activedescendant', option.id); option.scrollIntoView({block: 'nearest'}); }
  }
  async function selectSearchStock(row) {
    if (!row) return;
    const generation = ++searchGeneration, status = searchBox.querySelector('#productSearchStatus');
    searchController?.abort(); searchController = null;
    status.textContent = '正在载入 ' + row.name + '…';
    try { await loadStock(row); if (generation === searchGeneration) closeSearch(); }
    catch (error) { if (generation === searchGeneration) status.textContent = error.message; }
  }
  async function renderSearch() {
    const generation = ++searchGeneration, result = searchBox.querySelector('#productSearchResults'), status = searchBox.querySelector('#productSearchStatus');
    searchController?.abort(); const controller = searchController = new AbortController();
    searchBox.querySelector('#productSearchRetry').hidden = true;
    result.replaceChildren();
    const query = searchBox.querySelector('input').value.trim();
    status.textContent = query ? '正在查找…' : '输入证券代码或名称';
    searchRows = []; searchActive = -1;
    try {
      const base = W.context(), local = (base?.datasets || []).filter(d => !query || (d.instrument_id + ' ' + d.display_name).toLowerCase().includes(query.toLowerCase()));
      const localRows = [...new Map(local.map(d => [d.instrument_id, cleanStock(d)])).values()];
      let response;
      if (!query) response = {stocks: localRows, message: localRows.length ? '最近载入' : '输入证券代码或名称'};
      else {
        try { response = await searchStocks(query, {signal: controller.signal}); }
        catch (error) { if (error.name === 'AbortError' || !localRows.length) throw error; response = {stocks: localRows, message: '行情搜索暂不可用，显示本机数据'}; }
      }
      if (generation !== searchGeneration) return;
      searchRows = response.stocks.slice(0, 20); status.textContent = searchRows.length ? response.message || '搜索结果' : query ? '没有找到匹配证券' : response.message || '输入证券代码或名称';
      result.innerHTML = searchRows.map((row, i) => '<button type="button" role="option" tabindex="-1" id="productSearchOption' + i + '" aria-selected="false" data-search-open="' + i + '"><strong>' + esc(row.name) + '</strong><span>' + esc(row.symbol) + '</span></button>').join('');
      result.querySelectorAll('[data-search-open]').forEach(button => {
        // WebKit suppresses a touch click when pointerdown is cancelled. The
        // modal keeps results visible while focus moves to the selected button.
        button.onclick = () => selectSearchStock(searchRows[+button.dataset.searchOpen]);
      });
    } catch (error) { if (error.name === 'AbortError' || generation !== searchGeneration) return; window.ChanTelemetry?.report(error,{module:'stock'});status.textContent = '搜索未完成：' + error.message; result.replaceChildren(); searchBox.querySelector('#productSearchRetry').hidden = false; }
    finally { if (searchController === controller) searchController = null; }
  }
  async function toggleWatch(value) {
    const stock = cleanStock(value), exists = watchlist.some(row => row.symbol === stock.symbol);
    if (!exists && watchlist.length >= 300) throw new Error('最多保存300个自选，请先整理列表。');
    watchlist = exists ? watchlist.filter(row => row.symbol !== stock.symbol) : [...watchlist, stock];
    await W.writeLocal('product-watchlist-v1', watchlist); schedule();
  }
  async function compareStroke(id) {
    const base = W.context(), item = base?.groups.stroke.find(item => item.id === id);
    if (!item || item.status === 'open' || item.value?.status !== 'completed_standard_role') throw new Error('请选择当前时点已完成的笔。');
    if (compareBusy) return;
    const first = base.groups.stroke.find(row => row.id === compareIds[0]);
    if (compareIds.includes(id)) compareIds = compareIds.filter(x => x !== id);
    else {
      if (first && first.geometry[4] !== item.geometry[4]) throw new Error('请选择两条同方向、互不重叠的已完成笔。');
      if (compareIds.length >= 2) compareIds = [];
      compareIds.push(id);
    }
    comparison = null; toolError = ''; schedule();
    if (compareIds.length !== 2) return;
    const inputIdentity = identity, ids = [...compareIds]; compareBusy = true; schedule();
    try {
      const response = await W.compare(ids.map(key => base.groups.stroke.find(row => row.id === key).geometry));
      if (identity !== inputIdentity || JSON.stringify(compareIds) !== JSON.stringify(ids)) return;
      if (response.input_sha256 !== W.context()?.snapshot?.input_sha256 || response.as_of !== W.context()?.snapshot?.as_of) throw new Error('比较结果与当前输入不一致，已忽略。');
      comparison = response;
    } catch (error) { window.ChanTelemetry?.report(error,{module:'compare'});if (identity === inputIdentity) toolError = error.message; }
    finally { compareBusy = false; schedule(); }
  }
  function startTool(mode) {
    if (!['none', 'measure', 'interval', 'compare'].includes(mode)) throw new Error('未知图表工具。');
    const next = tool === mode ? 'none' : mode;
    if (next !== 'none' && !W.context()?.snapshot) { toast('请等待当前图表计算完成。'); return; }
    tool = next; measurement = null; comparison = null; compareIds = []; toolError = '';
    W.tool(tool === 'compare' ? 'none' : tool); schedule();
  }
  async function onToolComplete(value) {
    if(value.mode==='none'&&value.cancelled){tool='none';measurement=null;comparison=null;compareIds=[];schedule();return;}
    const base = W.context(); if (!base || !['measure', 'interval'].includes(tool) || value.mode !== tool) return;
    try {
      measurement = T.measureRange(base.dataset.bars.slice(0, base.step.count), value.start_index, value.end_index);
      measurement.mode = tool;
      if(Array.isArray(value.anchors)&&value.anchors.length===2&&value.anchors.every(a=>finite(a.price))){const [a,b]=value.anchors.map(a=>a.price);measurement={...measurement,start_price:a,end_price:b,price_change:b-a,pct_change:a===0?null:(b-a)/Math.abs(a)*100,price_basis:'selected_OHLC_anchors'};}
      if (tool === 'interval') {
        const start = measurement.start_time, end = measurement.end_time;
        W.drillSpan(stamp(start) <= stamp(end) ? start : end, stamp(start) <= stamp(end) ? end : start);
        tool = 'none'; measurement = null;
      }
    } catch (error) { window.ChanTelemetry?.report(error,{module:'drawing'});toolError = error.message; toast(error.message); }
    schedule();
  }
  let replayJump=null;
  function renderReplayJump(){
    const panel=document.querySelector('#replayPanel');if(!panel||!current)return;
    if(!replayJump){replayJump=document.createElement('form');replayJump.className='product-replay-jump';replayJump.innerHTML='<label><span>跳转时点</span><input type="datetime-local" step="1" required aria-label="回放跳转时点"></label><button class="button" type="submit">跳转</button><small></small>';panel.append(replayJump);replayJump.onsubmit=event=>{event.preventDefault();try{const at=C.timestamp(replayJump.querySelector('input').value,W.context().dataset.timezone);W.seekReplay(at);}catch(error){toast(error.message);}};}
    const bounds=W.replayBounds(),local=value=>value?new Date(Date.parse(value)+(bounds.timezone==='Asia/Shanghai'?28800000:0)).toISOString().slice(0,19):'';
    const input=replayJump.querySelector('input');input.min=local(bounds.first);input.max=local(bounds.last);if(document.activeElement!==input)input.value=local(current.step.as_of);const help=replayJump.querySelector('small');help.textContent=bounds.timezone;help.title='跳至不晚于所选时刻的完整观察批次';
  }
  function focusInputKey(base){if(base?.input){const {center_level,structure_scope,...input}=base.input;return JSON.stringify(input);}return base?.snapshot?.input_sha256;}
  function rememberViewport(){if(!focusReturn)focusReturn={sha:W.context()?.snapshot?.input_sha256,sourceKey:focusInputKey(W.context()),view:W.viewport()};schedule();}
  let focusReturnBar=null;
  function renderFocusReturn(){if(!focusReturnBar){const panel=document.querySelector('.workspace>.chart-panel');if(!panel)return;focusReturnBar=document.createElement('div');focusReturnBar.className='product-focus-return';focusReturnBar.innerHTML='<span>已定位来源区间</span><button class="button">返回原图</button>';panel.prepend(focusReturnBar);focusReturnBar.querySelector('button').onclick=()=>API.returnFocus();}focusReturnBar.hidden=!focusReturn;}
  function focusDivergence(id, part) {
    const base = W.context(), row = base?.snapshot?.pattern_analysis?.divergences?.find(row => row.id === id);
    const located = R.divergencePart(row, base?.snapshot, part);
    if (!located) throw new Error('这个结构的来源区间尚不能精确投影到当前图表。');
    rememberViewport();const bars = base.dataset.bars; W.focusSpan(bars[located.start].timestamp, bars[located.end].timestamp);
  }
  let sourceDialog = null;
  window.ChanTerms?.onSource?.((id, original) => {
    try {
      const base=W.context(),active=base?.snapshot,source=original?.recursive_structure,now=active?.recursive_structure;
      if(!active||!source?.source||!now?.source||source.source.instrument_id!==now.source.instrument_id||source.source.adjustment!==now.source.adjustment||original.as_of!==active.as_of||source.evidence?.source_sha256!==now.evidence?.source_sha256)throw new Error('观察时点或来源已变化，请在当前图表重新打开这条证据。');
      const node=now.evidence?.dag_nodes?.[id];if(!node||!known(node.availability,active.as_of))throw new Error('这条组成在当前观察时点尚不可定位。');
      const located=R.divergencePart({compared_movement_ids:[id],known_at:node.availability},active,'first');
      if(!located)throw new Error('该组成暂不能精确投影到当前K线图，请切换30分钟查看。');
      rememberViewport();W.focusSpan(base.dataset.bars[located.start].timestamp,base.dataset.bars[located.end].timestamp);schedule();
    }catch(error){toast(error.message);}
  });
  function inspect(kind, id) {
    const base = W.context(), item = base?.groups[kind]?.find(item => item.id === id);
    if (item) return W.inspect(kind, id);
    const node = base?.snapshot?.recursive_structure?.evidence?.dag_nodes?.[id];
    if (node && known(node.availability, base.step.as_of)) {
      const mock = {center_id: id, known_at: node.availability}, located = R.divergencePart(mock, base.snapshot, 'center');
      if (!sourceDialog) { sourceDialog = document.createElement('dialog'); sourceDialog.className = 'product-source-dialog'; document.body.append(sourceDialog); }
      const names = {uptrend: '上涨走势', downtrend: '下跌走势', consolidation: '盘整走势', center: '中枢', primitive_segment: '来源线段', active_tail: '形成中末端'};
      const span = node.source_raw_span, range = node.actual_range;
      sourceDialog.innerHTML = '<div class="product-dialog-heading"><h2>结构依据</h2><button class="icon-button" data-source-close aria-label="关闭结构依据">×</button></div><h3>' + esc(names[node.kind] || '来源结构') + ' · L' + esc(node.level) + '</h3><dl><dt>当前基准来源范围</dt><dd>' + esc(Array.isArray(span) ? 'K' + (span[0] + 1) + '—K' + (span[1] + 1) : '未知') + '</dd><dt>依据时间</dt><dd>' + esc(C.formatTime(node.availability?.observed_at,{reference:base.snapshot.as_of,empty:'未知'})) + '</dd><dt>状态</dt><dd>' + (node.complete === true ? '已完成' : '形成中') + '</dd><dt>价格范围</dt><dd>' + esc(range && finite(range.low) && finite(range.high) ? price(range.low) + '—' + price(range.high) : '未知') + '</dd><dt>直接组成</dt><dd>' + (Array.isArray(node.child_ids) ? node.child_ids.length + ' 个来源结构' : '未声明') + '</dd></dl><p class="quiet">L为结构级别，与K线周期分开。</p><button class="button" data-source-locate ' + (located ? '' : 'disabled') + '>' + (located ? '定位到主图' : '当前图表无法精确定位') + '</button>';
      if(node.kind==='center'){
        const natural=base.groups.center.find(row=>row.value.id===id),
          container=base.groups.center.find(row=>row.value.partition_center_ids?.includes(id));
        const details=sourceDialog.querySelector('dl');
        details.insertAdjacentHTML('afterbegin','<dt>中枢核心</dt><dd>'+esc(price(node.zd)+'—'+price(node.zg))+'</dd>');
        const status=[...details.querySelectorAll('dt')].find(term=>term.textContent==='状态');
        if(status)status.nextElementSibling.textContent=natural?.value.natural_status==='promoted'?'已升至L'+natural.value.promotion.target_level:
          container&&!natural?'升阶重组的子中枢':node.status==='closed'?'已被完整离开与不返回破坏':'延伸或离开待核';
        const note=document.createElement('p');note.className='quiet';
        note.textContent=container&&!natural?'此对象是升阶重组保留的子中枢。主图连续显示原自然中枢，各自核心区间保留。':
          natural?.value.natural_status==='promoted'?'主图保留升阶前的自然延伸和原核心；切换L'+natural.value.promotion.target_level+'查看上级中枢。':'自然延伸保持前三个完整组成确定的核心区间。';
        details.after(note);
      }
      sourceDialog.querySelector('[data-source-close]').onclick = () => sourceDialog.close();
      sourceDialog.querySelector('[data-source-locate]').onclick = () => { const active=W.context(); if(active?.snapshot?.input_sha256!==base.snapshot.input_sha256){sourceDialog.close();toast('图表输入已变化，请重新打开依据。');return;} rememberViewport();W.focusSpan(base.dataset.bars[located.start].timestamp, base.dataset.bars[located.end].timestamp); sourceDialog.close(); };
      if (!sourceDialog.open) sourceDialog.showModal(); return;
    }
    throw new Error('当前图表没有可精确定位的这个结构。可在数据管理导出完整依据。');
  }
  async function share() {
    const base = current; if (!base?.snapshot) throw new Error('请等待当前结构计算完成。');
    return window.ChanShare.preview({chartDataUrl: await W.png(), title: base.dataset.display_name + ' · 缠论分析', symbol: base.dataset.instrument_id,
      period: labels[base.dataset.timeframe], asOf: base.step.as_of, sourceLabel: (base.dataset.synthetic ? '合成教学示例 · ' : '历史数据 · ') + base.dataset.source,
      summaryText: [base.summary?.sections.current.text, base.summary?.sections.center.text, base.summary?.sections.force.text].filter(Boolean).join('\n'), url: new URL('./', location.href).href});
  }
  async function fullscreen() {
    const panel = document.querySelector('#view-workbench .workspace'); if (!panel) return;
    if (document.fullscreenElement) return document.exitFullscreen();
    if (document.body.classList.contains('product-fullscreen')) { document.body.classList.remove('product-fullscreen'); return; }
    try { if (panel.requestFullscreen) return await panel.requestFullscreen(); } catch {}
    document.body.classList.add('product-fullscreen');
  }
  document.addEventListener('keydown', event => { if (event.key === 'Escape') { document.body.classList.remove('product-fullscreen'); if (tool !== 'none') API.clearTool(); } });
  const API = {
    preferencesReady,
    context: () => current, subscribe(fn) { subscribers.add(fn); if (current) fn(current); return () => subscribers.delete(fn); },
    navigate: route => W.navigate(route), openSearch, searchStocks, loadStock,
    selectDataset(id) { selectionGeneration++;selectionController?.abort();periodController?.abort(); W.selectDataset(id); W.navigate('workbench'); },
    selectPeriod(period) { const base = W.context(); return loadStock({symbol: base.dataset.instrument_id, name: base.dataset.display_name}, period, base.dataset); },
    setCenterLevel: level => W.setCenterLevel(level), inspect, openNotes() { W.navigate('workbench'); requestAnimationFrame(() => W.openNotes()); }, toggleWatch,
    setStructureScope: scope => W.setStructureScope(scope),
    async refreshMarketData() {
      const start=window.ChanTelemetry?.performance ? performance.now() : null;
      try {
        const data=await refreshMarketData();
        if(start!==null && (data || marketStatus?.update_state==='status_unavailable'))window.ChanTelemetry.performance('market_refresh',{
          durationMs:performance.now()-start,outcome:data?'success':'failure',
        });
        return data;
      } catch(error) {
        if(start!==null)window.ChanTelemetry.performance('market_refresh',{durationMs:performance.now()-start,outcome:error?.name==='AbortError'?'cancelled':'failure'});
        throw error;
      }
    },
    getDisplaySettings:()=>W.getDisplaySettings(),
    async setDisplaySettings(value){W.setDisplaySettings(value);await persistSettings();schedule();},
    async replaceWatchlist(rows){if(!Array.isArray(rows)||rows.length>300)throw new Error('自选列表无效。');const normalized=[...new Map(rows.map(cleanStock).map(row=>[row.symbol,row])).values()];await W.writeLocal('product-watchlist-v1',normalized);watchlist=normalized;schedule();},
    async removeWatch(symbol) { if(watchlist.some(row=>row.symbol===symbol))return toggleWatch(watchlist.find(row=>row.symbol===symbol)); },
    setLayers: layers => W.setLayers(layers),
    async setVisualLayers(partial) { for (const key of Object.keys(partial)) { if (!Object.hasOwn(visual, key) || typeof partial[key] !== 'boolean') throw new Error('图层设置无效。'); } visual = {...visual, ...partial}; await persistSettings(); schedule(); },
    async setIndicators(value) { indicators = T.normalizeSettings(value); await persistSettings(); schedule(); },
    focusSignal(id) {
      const base=W.context(),signals=window.ChanSignalExplanation.coverage(base?.snapshot,{level:base?.centerLevel})?.signals,record=(signals?.allRecords||signals?.records||[]).find(row=>row.id===id);
      if(!record?.formed||!record.localizable)throw new Error('该记录尚无已形成的图上点位。');
      const span=C.sourceChartSpan(base.snapshot,record.rawIndex,record.rawIndex,base.step.count);
      if(!span)throw new Error('该信号无法精确投影到当前周期。');
      const from=Math.max(0,span.start-12),to=Math.min(base.step.count-1,span.end+12);
      rememberViewport();visual.signals=true;W.setVisual(visual);W.resetChartView();if(record.level!==base.centerLevel)W.setCenterLevel(record.level);W.focusSpan(base.dataset.bars[from].timestamp,base.dataset.bars[to].timestamp);requestAnimationFrame(()=>requestAnimationFrame(()=>(document.querySelector('#nativeChartContext')||document.querySelector('#chartStage'))?.scrollIntoView?.({block:'start',behavior:'smooth'})));schedule();
    },
    startTool, clearTool() { tool = 'none'; measurement = null; comparison = null; compareIds = []; toolError = ''; W.tool('none'); schedule(); },
    compareStroke, captureSelection(item) { if (tool !== 'compare') return false; if (item.kind === 'stroke') compareStroke(item.id).catch(error => { toolError = error.message; schedule(); }); else toast('请点选已完成的笔。'); return true; },
    onToolComplete, focusSpan: (start, end) => W.focusSpan(start, end), drillSpan: (start, end) => W.drillSpan(start, end), focusDivergence,
    focusComparison(part) { const row = comparison?.[part]; if (!row) throw new Error('尚未完成比较。');rememberViewport(); W.focusSpan(row.start_time, row.end_time); },
    returnFocus(){if(!focusReturn)return;if(focusReturn.sourceKey!==focusInputKey(W.context())){focusReturn=null;schedule();return;}const saved=focusReturn;focusReturn=null;if(saved.view.structureScope&&saved.view.structureScope!==W.context()?.structureScope)W.setStructureScope(saved.view.structureScope);if(saved.view.centerLevel!==W.context()?.centerLevel)W.setCenterLevel(saved.view.centerLevel);W.restoreViewport(saved.view);schedule();},
    exportComparison() { if (!comparison || comparison.input_sha256 !== W.context()?.snapshot?.input_sha256) throw new Error('当前没有与输入绑定的有效比较。'); download({comparison, input: W.context().input}, 'chanlun-stroke-comparison.json'); },
    setNoteMarkers(value){W.setNoteMarkers(value);},openNote(id){W.openNote(id);},
    seekReplay(timestamp){const value=C.timestamp(timestamp,W.context().dataset.timezone);if(!value)throw new Error('观察时点格式无效。');W.seekReplay(value);},
    toggleReplay: () => W.toggleReplay(), toggleLinked: () => W.toggleLinked(), fit: () => W.fit(), zoom: factor => W.zoom(factor), resetChartView: () => W.resetChartView(),
    fullscreen, share,
    exportExtras(expectedSha) {const b=W.context();if(!b?.snapshot||b.snapshot.input_sha256!==expectedSha)throw new Error('导出观察输入已变化，请重试。');const summary=window.ChanSummary.build(b.snapshot,{sourceBars:b.sourceBars,sourceMeta:b.sourceMeta,asOf:b.step.as_of,centerLevel:b.centerLevel,chartTimeframe:b.dataset.timeframe,pricePrecision:W.getDisplaySettings?.().precision});return {summary,operation_scope:b.snapshot.recursive_structure?.scope_identity,manual_comparison:comparison?.input_sha256===expectedSha&&comparison?.as_of===b.snapshot.as_of?structuredClone(comparison):null};},
    exportProject: () => W.exportProject(), toast
  };
  window.ChanApp = API;
  window.addEventListener('chan-chart-display-change',event=>{if(event.detail?.chartId!=='chart')return;W.setDisplaySettings(event.detail.settings);persistSettings().catch(error=>toast('显示设置尚未保存：'+error.message));});
  mountSearch();
  document.addEventListener('keydown', event => { if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'k') { event.preventDefault(); event.stopImmediatePropagation(); API.openSearch(); searchBox.querySelector('input').select(); } }, true);
  document.addEventListener('click',event=>{const button=event.target.closest('[data-divergence-row][data-divergence-part]');if(!button)return;const row=W.context()?.snapshot?.pattern_analysis?.divergences?.[+button.dataset.divergenceRow];if(row)try{focusDivergence(row.id,button.dataset.divergencePart);}catch(error){toast(error.message);}});
  window.addEventListener('chan-workbench-context', schedule);
  window.addEventListener('chan-market-ready', () => { periodGeneration++; const base=W.context();if(base)loadPeriodSummaries(base);schedule(); });
  schedule();
})();

;
/* app/chan-product-ui.js */
(function () {
  'use strict';

  const $ = id => document.getElementById(id);
  const esc = value => String(value == null ? '' : value).replace(/[&<>"']/g, char => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'}[char]));
  const periods = {'30m': '30分钟', '60m': '60分钟', '1d': '日线', '1w': '周线'};
  const kindNames = {fractal: '分型', stroke: '笔', segment: '线段', center: '中枢'};
  const routes = [['workbench', '分析'], ['watch', '自选'], ['learn', '学习']];
  const learningKey = 'chanlun-product-learning-v1';
  const accountMode = !!document.querySelector?.('meta[name="chanlun-account-mode"]');
  function learningStorageKey() {
    if (!accountMode) return learningKey;
    const workspace = window.ChanAccount?.workspaceName;
    if (!workspace) throw new Error('请先登录工作区。');
    return learningKey + ':' + workspace;
  }
  const iconPaths = {
    watch: '<path d="m12 3 2.8 5.8 6.4.9-4.6 4.5 1.1 6.3L12 17.5l-5.7 3 1.1-6.3L2.8 9.7l6.4-.9Z"/>',
    workbench: '<path d="M4 4v16h16M7 14l4-5 4 3 5-7"/>',
    learn: '<path d="M12 5v15M3 4h5a4 4 0 0 1 4 3 4 4 0 0 1 4-3h5v14h-5a4 4 0 0 0-4 2 4 4 0 0 0-4-2H3Z"/>',
    settings: '<circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2"/>',
    share: '<path d="M12 15V3m-4 4 4-4 4 4M5 12v8h14v-8"/>',
    notes: '<path d="M14 3H4v18h16V9M14 3v6h6M8 13h8M8 17h6"/>',
    fullscreen: '<path d="M9 4H4v5m11-5h5v5M4 15v5h5m11-5v5h-5"/>',
    search: '<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5"/>'
  };
  const icon = name => '<svg viewBox="0 0 24 24" aria-hidden="true">' + (iconPaths[name] || '') + '</svg>';
  const statusNames = {confirmed: '已形成', not_formed: '未形成', candidate: '候选', failed: '已失效', pending: '待计算', unknown: '未知', error: '读取失败', none: '未检出', known: '已有证据', current: '当前阶段', ready: '已计算', unavailable: '不可用', forming: '形成中', open: '形成中', complete: '已完成', completed: '已完成'};
  const stageNames = {forming: '形成中', center_closed: '中枢已结束', center_promoted: '中枢已升阶', departure_pending: '离开后待核', boundary_touch: '触及中枢边界', inside_position: '中枢区间内', unknown: '阶段待核'};
  const directionNames = {uptrend: '上涨走势', downtrend: '下跌走势', consolidation: '盘整走势', active_tail: '末端形成中'};
  const stageText = value => stageNames[value] || value;
  const stateText = status => statusNames[status] || (status ? String(status) : '待计算');
  const number = value => typeof value === 'number' && Number.isFinite(value) ? (value !== 0 && Math.abs(value) < 0.0001 ? value.toExponential(3) : value.toLocaleString('zh-CN', {maximumFractionDigits: 4})) : '未知';
  const price = value => typeof window==='object'&&window.ChanDisplay&&window.ChanWorkbench?window.ChanDisplay.formatPrice(value,window.ChanWorkbench.getPriceSpec()):typeof value==='number'&&Number.isFinite(value)?value.toLocaleString('zh-CN',{minimumFractionDigits:1,maximumFractionDigits:1}):'未知';
  const duration = value => {
    if (typeof value !== 'number' || !Number.isFinite(value) || value < 0) return '未知';
    const seconds = Math.floor(value / 1000), days = Math.floor(seconds / 86400), hours = Math.floor(seconds % 86400 / 3600), minutes = Math.floor(seconds % 3600 / 60), remaining = seconds % 60;
    return [days ? days + '天' : '', hours ? hours + '小时' : '', minutes ? minutes + '分' : '', remaining ? remaining + '秒' : ''].filter(Boolean).join(' ') || '0秒';
  };
  const stamp = (value, timezone = context?.dataset?.timezone) => window.ChanCore.formatTime(value,{empty:'未知',timeZone:timezone});
  function signalDate(value, reference, timezone) {
    if(!Number.isFinite(Date.parse(value))||!Number.isFinite(Date.parse(reference)))return '';
    const formatter=new Intl.DateTimeFormat('en-GB',{timeZone:timezone||'Asia/Shanghai',year:'numeric',month:'2-digit',day:'2-digit'});
    const parts=date=>Object.fromEntries(formatter.formatToParts(new Date(date)).map(part=>[part.type,part.value]));
    const at=parts(value),now=parts(reference);
    return (at.year===now.year?'':at.year.slice(-2)+'/')+at.month+'/'+at.day;
  }
  const pill = (status, text) => '<span class="product-state" data-state="' + esc(status || 'unknown') + '">' + esc(text || stateText(status)) + '</span>';

  let api = null, context = null, mounted = false, unsubscribe = null;
  let analysisTab = 'current';
  const periodOrder = ['1w', '1d', '60m', '30m'];
  let selectedTopic = 'inclusion', learningQuery = '', learningWarning = '';
  const learningDrafts = new Map();
  let learning = {completed: {}, notes: {}};
  function readLearning() {
    try {
      const saved = JSON.parse(localStorage.getItem(learningStorageKey()) || 'null');
      if (saved && typeof saved === 'object') {
        if (saved.completed && typeof saved.completed === 'object' && !Array.isArray(saved.completed)) learning.completed = saved.completed;
        if (saved.notes && typeof saved.notes === 'object' && !Array.isArray(saved.notes)) learning.notes = saved.notes;
      }
    } catch { learningWarning = '浏览器中的学习记录暂时无法读取。'; }
  }
  if (!accountMode) readLearning();

  const topics = [
    {id: 'inclusion', title: '包含关系与K线整理', intro: '先统一观察对象，再讨论结构。', paragraphs: ['当相邻K线的高低范围相互包含时，直接在原始高低点上找分型容易产生重复拐点。包含处理按已确定方向合并价格边界，为后续结构提供一致输入。', '合并K线仍应能回到原始K线范围。遇到结构疑问，先检查来源、时间和包含处理，再判断形态。'], checks: ['区分原始K线和处理后的K线。', '确认当前观察时点内哪些K线已经收盘。', '通过结构证据查看对应的原始范围。']},
    {id: 'fractal', title: '顶底分型', intro: '分型描述局部拐点，不等于一次交易信号。', paragraphs: ['完成包含处理后，三根相邻K线的高低关系可形成顶分型或底分型。分型需要其右侧条件出现后才具备相应证据。', '回放时要区分分型所在K线与它变得可知的时刻。图中出现的位置，并不意味着当时已经能够确认。'], checks: ['查看组成分型的K线。', '区分发生时间和确认时间。', '不要把单个分型直接当成买卖点。']},
    {id: 'stroke', title: '笔与确认', intro: '用相邻有效顶底连接一段有方向的结构。', paragraphs: ['笔由符合本引擎规则的顶底分型连接。端点、间隔和确认条件共同决定一笔是否完成，不能仅凭肉眼连起两个价格极值。', '最后一笔可能继续变化。形成中的结构应与已完成结构分开阅读，历史回放也只使用当时可知的信息。'], checks: ['点选笔，核对两个端点与时间范围。', '观察实线、虚线及状态文字。', '用逐步回放查看端点怎样得到确认。']},
    {id: 'segment', title: '线段与组成', intro: '线段将多笔组织为更大一段结构。', paragraphs: ['线段建立在笔的基础上，判断依赖组成关系和特征序列等规则。不同实现可能有不同确认口径，阅读时应以当前引擎版本及证据为准。', '检查一条线段时，先核对组成笔和原始范围，再查看完成状态。正在延伸的线段不应画成已经终结。'], checks: ['在线段证据中核对组成。', '检查起止笔和来源区间。', '保留形成中与未确定的状态。']},
    {id: 'center', title: '中枢及价格边界', intro: '把共同重叠的价格范围作为观察参照。', paragraphs: ['中枢描述相应级别走势之间的重叠区域。中枢上沿、下沿划定共同重叠区间；外围高点、低点取自构成中枢的同向走势，两组价格的含义不同。', '价格处于中枢内、离开中枢或回到中枢，是观察关系。中枢是否延伸、扩展或完成，还需要后续结构证据。'], checks: ['核对构成中枢的真实结构。', '分别查看中枢上沿、下沿与外围高点、低点。', '不把价格越界单独当成新走势成立。']},
    {id: 'timeframe', title: '周期、级别与区间套', intro: 'K线周期与结构递归级别分开使用。', paragraphs: ['30分钟、60分钟、日线、周线是数据的时间周期。L0、L1等是本引擎的结构递归层次，不能把它们直接互换。', '区间套用于在同一实际时间段查看更细周期的结构。下钻需要相容的数据来源与复权口径；缺少数据时应保留缺口。'], checks: ['先看周期，再看当前L级别。', '下钻时核对时间区间和数据来源。', '用返回链恢复上一层观察位置。']},
    {id: 'divergence', title: '力度与背驰观察', intro: '先看结构，再比力度，最后核对内部。', paragraphs: ['趋势背驰先核对两个独立同级中枢、末段次级走势与新极值；盘整背驰比较同一中枢的同向波动，不能直接当一类点。', '均线与MACD只作辅助，意见不同就保留分歧。区间均线面积不等于原著完整缠绕面积；进入背驰段后，走势延伸仍可能否定原判断。', '原著15、24、25、37、43、44、61讲：内部减弱不自动证明大级别转折；小转大只核必要条件。'], checks: ['打开“背驰”查看历史比较。', '点开一组，核对前后段与所属中枢。', '展开内部依据，检查缺项并定位来源。']},
    {id: 'signals', title: '一二三类点与状态', intro: '读懂信号成立所依赖的结构和时序。', paragraphs: ['一、二、三类点对应不同结构关系。信号标记需要连同依据、所处级别、发生时间、可知时间以及后续有效性一起阅读。', '候选、已确认、已失效是不同状态。历史回放中的一个候选，不能因为未来曾经确认，就在较早时点被写成已确认。'], checks: ['查看信号状态与成立理由。', '分别核对发生和可知时刻。', '观察失效条件，不将条件分支当成预测。']},
    {id: 'replay', title: '历史回放与观察笔记', intro: '在当时可知的信息里检验自己的判断。', paragraphs: ['已完成K线回放在每个观察时点只使用此前已经完整的数据。向前一步后出现的新结构，是信息增加后的结果。', '记录笔记时写下当时看到的结构、证据和待观察条件。回头复盘时先核对当时的信息范围，再判断观察是否合理。'], checks: ['逐根推进，检查结构变化。', '记录观察条件与当前时点。', '回到最新后核对笔记锚点。']}
  ];
  const glossary = {
    inclusion: ['包含关系', '相邻K线的高低区间存在包含，需要按统一规则处理。'],
    fractal: ['分型', '处理包含后的局部顶底结构。'],
    stroke: ['笔', '按规则连接的一段顶底结构。'],
    segment: ['线段', '由多笔组成的更大结构。'],
    center: ['中枢', '相应级别走势共同重叠的价格区域。'],
    timeframe: ['周期与级别', 'K线时间周期与结构递归层级分别表达。'],
    divergence: ['背驰', '趋势背驰须先有同级趋势；盘整背驰另列。指标减弱只是辅助证据。'],
    confirmation: ['确认与形成中', '确认条件已满足与仍需后续证据的两种状态。'],
    replay: ['历史回放', '沿实际可知时序重新查看结构的变化。']
  };

  function notify(message) {
    if (api && typeof api.toast === 'function') api.toast(message);
    else if ($('productConnectionStatus')) $('productConnectionStatus').textContent = message;
  }
  async function invoke(name, ...args) {
    if (!api || typeof api[name] !== 'function') { notify('应用仍在准备，请稍后重试。'); return; }
    try { return await api[name](...args); }
    catch (error) { window.ChanTelemetry?.report(error,{module:window.ChanTelemetry.methodModule(name)});notify(error && error.message || '操作未完成，请重试。'); }
  }
  function link(route, label, cls = '') {
    return '<a class="' + cls + '" href="#' + (route === 'learn' ? 'settings/learn' : route) + '" data-product-route="' + route + '">' + label + '</a>';
  }
  function routeMarkup() {
    return routes.map(([route, label]) => '<a href="#' + (route==='learn'?'settings/learn':route) + '" data-route="' + route + '" data-product-route="' + route + '">' + icon(route) + '<span>' + label + '</span></a>').join('');
  }
  function syncRoute() {
    const route = location.hash.slice(1).split('?')[0] || context?.route || 'workbench';
    const active = ['learn','settings/learn'].includes(route)?'learn':['import','project'].includes(route)?'settings':route;
    const account = $('productAccountMenu'); if (account) account.classList.toggle('active', active === 'settings');
    document.querySelectorAll('[data-product-route][data-route]').forEach(node => {
      const selected = node.dataset.route === active;
      node.classList.toggle('active', selected);
      if (selected) node.setAttribute('aria-current', 'page'); else node.removeAttribute('aria-current');
    });
  }

  function mount() {
    if (mounted || !$('appMain') || !document.querySelector('.workspace-heading')) return;
    mounted = true;
    document.body.classList.add('chan-product-mode');
    const nav = document.querySelector('.main-nav');
    if (nav) nav.innerHTML = routeMarkup();
    const bottom = document.querySelector('.mobile-bottom-nav');
    if (bottom) { bottom.innerHTML = routeMarkup(); bottom.setAttribute('aria-label', '产品导航'); }
    const search = $('openStockSearch');
    if (search) {
      search.setAttribute('aria-label', '搜索证券或本机数据');
      const desktop = search.querySelector('.search-label-desktop'), mobile = search.querySelector('.search-label-mobile');
      if (desktop) desktop.textContent = '搜索证券或本机数据';
      if (mobile) mobile.textContent = '搜索';
    }
    const themeOption = document.querySelector('[data-theme-select] option[value="cyan"]');
    if (themeOption) themeOption.textContent = '宣纸';
    createAccountMenu();
    createViews();
    createAnalysis();
    arrangeToolbar();
    arrangeDataManagement();
    createIndicatorDialog();
    bindEvents();
    if (accountMode && !window.ChanLearning && window.ChanAccount) {
      void window.ChanAccount.ready.then(() => { readLearning(); renderLearning(); }).catch(() => {});
    }
    renderLearning();
    render(null);
    syncRoute();
    connect();
  }

  function createAccountMenu() {
    const header = document.querySelector('.app-header'); if (!header) return;
    const menu = document.createElement('details'); menu.id = 'productAccountMenu'; menu.className = 'product-account-menu';
    menu.innerHTML = '<summary aria-label="个人设置">' + icon('settings') + '<span>个人设置</span></summary><nav aria-label="个人设置选项"><strong>个人中心</strong><p id="productAccountStatus"></p>' + link('settings', '设置与配置') + link('learn', '学习') + link('project', '数据与备份') + '</nav>';
    header.append(menu);
    const account = $('accountButton'); if (account) menu.querySelector('nav').append(account);
    const session = window.Site && window.Site.session;
    $('productAccountStatus').textContent = !session || session.auth_mode === 'none' ? '当前浏览器 · 本机工作区' : session && session.user ? session.user.username || '已登录' : '未登录';
    document.addEventListener('click', event => { if (!menu.contains(event.target) || event.target.closest('[data-product-route]')) menu.open = false; });
    menu.addEventListener('keydown', event => { if (event.key === 'Escape') { menu.open = false; menu.querySelector('summary').focus(); } });
  }

  function createViews() {
    const fragment = document.createDocumentFragment();
    const sections = {
      watch: '<div class="product-page-heading"><div><p class="product-eyebrow">我的观察范围</p><h1>自选</h1><p>保存常看的证券，再进入对应周期分析。</p></div><button class="button primary" data-product-action="search">＋ 添加自选</button></div><section class="product-panel"><div class="product-section-heading"><h2>自选证券</h2><span id="productWatchCount" class="product-muted"></span></div><div id="productWatchRows"></div><p class="product-footnote">移出自选只改变这份清单，已有数据和观察笔记继续保留。</p></section>',
      learn: link('settings', '← 个人设置', 'product-back-link') + '<div class="product-page-heading"><div><p class="product-eyebrow">概念 · 图上练习 · 复盘</p><h1>学习</h1><p>先理解结构与证据，再用回放检验自己的观察。</p></div><span id="productLearningProgress" class="product-state"></span></div><label class="product-learning-search"><span>查找主题或术语</span><input id="productLearningQuery" type="search" placeholder="例如：中枢、背驰、确认时间"></label><div class="product-learning-layout"><aside class="product-panel product-topic-nav" aria-label="学习主题"><h2>九个主题</h2><div id="productTopicList"></div></aside><article class="product-panel product-lesson" id="productLesson"></article></div><section class="product-panel product-glossary"><div class="product-section-heading"><h2>术语速查</h2><span class="product-muted">与图上解释保持一致</span></div><div id="productGlossary"></div></section>',
      settings: '<div class="product-page-heading"><div><p class="product-eyebrow">设置与资料</p><h1>个人设置</h1><p>管理显示、数据与备份。</p></div></div><div class="product-settings-grid"><section class="product-panel"><h2>显示设置</h2><p class="product-muted">切换全站主题。</p><div class="product-theme-options"><button class="button" data-product-theme="dark">石墨蓝</button><button class="button" data-product-theme="ink">墨金</button><button class="button" data-product-theme="cyan">宣纸</button></div><button class="product-setting-row" data-product-action="indicators"><span><strong>指标参数</strong><small>MA、EMA、BOLL、MACD</small></span><span aria-hidden="true">›</span></button></section><section class="product-panel"><h2>观察与学习</h2><button class="product-setting-row" data-product-action="notes"><span><strong>当前观察笔记</strong><small>关联当前图表与时间</small></span><span aria-hidden="true">›</span></button>' + link('learn', '<span><strong>学习记录</strong><small>9个主题的进度与笔记</small></span><span aria-hidden="true">›</span>', 'product-setting-row') + '<p class="product-footnote">保存在当前浏览器，学习与图表笔记分开。</p></section><section class="product-panel product-data-management" id="productDataManagement"><div class="product-section-heading"><h2>数据管理</h2><span id="productDataCount" class="product-muted"></span></div><p id="productDataSource" class="product-muted"></p><div class="product-data-actions" id="productDataActions">' + link('project', '数据清单与恢复', 'button') + '<button class="button" data-product-action="exportProject">下载项目备份</button></div><div id="productDataExports" class="product-data-actions"></div><div id="productDatasetSettings"></div><p class="product-footnote">备份含数据、图表笔记与看图位置；导入/替换保留校验与恢复副本。</p></section><section class="product-panel"><h2>行情与计算</h2><dl id="productRuntimeInfo" class="product-info-list"></dl><p id="productConnectionStatus" class="product-muted" role="status">正在连接分析工作台…</p><div class="product-help-links"><a href="docs/help.html">使用说明 ↗</a><a href="docs/engine.html">引擎与口径 ↗</a><a href="docs/privacy.html">隐私与本机数据 ↗</a></div></section></div>'
    };
    Object.entries(sections).forEach(([route, html]) => {
      const section = document.createElement('section');
      section.id = 'view-' + route; section.className = 'view product-view'; section.setAttribute('aria-label', routes.find(item => item[0] === route)?.[1] || {learn: '学习', settings: '个人设置'}[route]);
      section.innerHTML = html; fragment.append(section);
    });
    $('appMain').insertBefore(fragment, $('view-import'));
    ['view-import', 'view-project'].forEach(id => {
      const section = $(id);
      if (!section) return;
      const back = document.createElement('a'); back.href = '#settings'; back.dataset.productRoute = 'settings'; back.className = 'product-back-link'; back.textContent = '‹ 返回数据管理'; section.prepend(back);
    });
  }

  function createAnalysis() {
    const heading = document.querySelector('.workspace-heading');
    const overview = document.createElement('section'); overview.id = 'productOverview'; overview.className = 'product-overview'; overview.setAttribute('aria-label', '当前结构与周期总览');
    overview.innerHTML = '<div class="product-ladder-heading"><strong>多级联动</strong></div><div class="product-overview-main"><span class="product-eyebrow">整体走势</span><div id="productOverallStatus"></div><p id="productObservationClock" class="product-muted"></p></div><div id="productPeriodCards" class="product-period-cards" role="group" aria-label="K线周期"></div>';
    heading.after(overview);
    const actions = heading.querySelector('.workspace-actions');
    if (actions) actions.insertAdjacentHTML('beforeend', '<button class="button product-watch-button" id="productWatchCurrent" data-product-action="watchCurrent" aria-pressed="false">' + icon('watch') + '<span>加自选</span></button><button class="button" data-product-action="notes" aria-label="当前观察笔记">' + icon('notes') + '<span class="product-action-label">笔记</span></button><button class="button" data-product-action="share">' + icon('share') + '<span class="product-action-label">分享</span></button>');
    actions?.querySelector('[data-product-action=share]')?.setAttribute('aria-label', '分享图表');
    const chartPanel = document.querySelector('.workspace > .chart-panel');
    if (chartPanel) {
      const analysis = document.createElement('details'); analysis.className = 'product-analysis'; analysis.id = 'productAnalysis'; analysis.open = true; analysis.setAttribute('aria-label', '走势分析与下一步观察');
      analysis.innerHTML = '<summary class="product-analysis-disclosure">结构解读</summary><div class="product-analysis-tabs" role="tablist" aria-label="分析内容"><button id="productCurrentTab" role="tab" aria-controls="productCurrentAnalysis" aria-selected="true" data-product-analysis-tab="current">走势分析</button><button id="productNextTab" role="tab" aria-controls="productNextAnalysis" aria-selected="false" tabindex="-1" data-product-analysis-tab="next">下一步观察</button></div><div id="productCurrentAnalysis" class="product-analysis-body" role="tabpanel" aria-labelledby="productCurrentTab"></div><div id="productNextAnalysis" class="product-analysis-body" role="tabpanel" aria-labelledby="productNextTab" hidden></div>';
      chartPanel.after(analysis);
      const signalStatus=document.createElement('div');signalStatus.id='productSignalStatus';signalStatus.className='product-signal-status';signalStatus.setAttribute('aria-label','主图买卖点状态');chartPanel.querySelector('.chart-heading').after(signalStatus);
      const model=document.createElement('div');model.id='productOperationControl';model.className='product-operation-control';model.innerHTML='<label>观察模型 <select id="productStructureScope" aria-label="观察模型"><option value="primary_model">本图基准模型</option><option value="base30m">共同30分钟细化结构</option></select></label><small id="productModelDescription"></small><p id="productMarketFreshness" class="product-market-freshness" role="status"></p>';signalStatus.before(model);
      matchMedia('(max-width:760px)').addEventListener('change',()=>setAnalysisTab(analysisTab));
      const warnings = document.createElement('div'); warnings.id = 'productSourceWarnings'; warnings.hidden = true; analysis.before(warnings);
    }
  }

  function arrangeToolbar() {
    const toolbar = document.querySelector('.workspace > .toolbar');
    if (!toolbar) return;
    const navigation=document.createElement('div');navigation.className='product-chart-navigation';navigation.setAttribute('role','group');navigation.setAttribute('aria-label','图表缩放与视图');
    navigation.innerHTML='<div class="product-chart-buttons"><button data-product-action="zoomOut" aria-label="缩小K线图">− 缩小</button><button data-product-action="zoomIn" aria-label="放大K线图">＋ 放大</button><button data-product-action="resetChartView" aria-label="恢复最近K线与自动价格范围">复位</button><button data-product-action="fullscreen">'+icon('fullscreen')+'<span>全屏</span></button></div><p class="product-gesture-hint">单指横拖看历史 · 双指缩放 · 长按查价</p>';
    $('chartStage')?.before(navigation);
    const layerBar = document.createElement('div'); layerBar.className = 'product-primary-layers'; layerBar.setAttribute('aria-label', '主要分析图层');
    layerBar.innerHTML = '<span class="product-control-label">主图</span><button data-product-layer="stroke" aria-pressed="false">笔</button><button data-product-layer="center" aria-pressed="false">中枢</button><button data-product-visual="divergence" aria-pressed="false">背驰观察</button><button data-product-visual="moves" aria-pressed="false">走势</button><button data-product-visual="signals" aria-pressed="false">买卖点</button><details class="tool-menu product-layer-more"><summary>更多图层</summary><div class="tool-popover"><button data-product-layer="fractal" aria-pressed="false">分型</button><button data-product-layer="segment" aria-pressed="false">线段</button><button data-product-visual="pivotLevels" aria-pressed="false">中枢延长线</button><button data-product-visual="volume" aria-pressed="false">成交量</button><button data-product-visual="macd" aria-pressed="false">MACD辅助图</button><label class="product-level-select">结构级别<select id="productCenterLevel" aria-label="结构递归级别">' + Array.from({length: 9}, (_, index) => '<option value="' + index + '">L' + index + '</option>').join('') + '</select></label><p class="product-footnote">L表示结构递归级别，与K线周期分开。</p></div></details>';
    const centerViewNote=layerBar.querySelector('.product-footnote');
    if(centerViewNote)centerViewNote.textContent='自然中枢延伸保留原上下沿；升阶另标上级中枢。L为结构级别，与K线周期分开。';
    toolbar.append(layerBar);
    const utility = document.createElement('div'); utility.className = 'product-chart-utilities';
    const viewActions = toolbar.querySelector('.view-actions');
    if (viewActions) {
      const replay = $('replayToggle'); if (replay) replay.hidden = true;
      const refresh = $('refreshChart') || $('refreshMarket'); if (refresh) { refresh.textContent = '刷新'; refresh.className = 'text-button'; viewActions.prepend(refresh); }
      const menu = document.createElement('details'); menu.id = 'productViewMenu'; menu.className = 'product-view-menu';
      menu.innerHTML = '<summary>视图设置 <span aria-hidden="true">⌄</span></summary>'; menu.append(viewActions); utility.append(menu);
      const narrow = matchMedia('(max-width: 760px)'); menu.open = !narrow.matches;
      narrow.addEventListener('change', event => { menu.open = !document.body.classList.contains('chan-reference-layout') && !event.matches; });
    }
    const indicators = document.createElement('div'); indicators.className = 'product-indicator-shortcuts'; indicators.setAttribute('aria-label', '显示技术指标');
    indicators.innerHTML = '<span class="product-control-label">指标</span>' + ['ma', 'ema', 'boll', 'macd'].map(kind => '<button data-product-indicator-toggle="' + kind + '" aria-pressed="false">' + kind.toUpperCase() + '</button>').join('');
    utility.prepend(indicators);
    toolbar.append(utility);
    const judgments = document.createElement('div'); judgments.id = 'productJudgments'; judgments.className = 'product-judgments'; judgments.setAttribute('aria-label', '结构判断依据'); $('productAnalysis')?.querySelector('.product-analysis-tabs')?.after(judgments);
    $('periodControls').hidden = true;
    if (viewActions) {
      viewActions.insertAdjacentHTML('beforeend', '<button class="text-button" data-product-action="indicators">指标参数</button><button class="text-button" data-product-action="fullscreen">' + icon('fullscreen') + '<span>全屏</span></button>');
      const evidence = $('structureTool'); if (evidence) evidence.textContent = '结构证据';
      const more = $('chartMenu') && $('chartMenu').querySelector('summary'); if (more) more.textContent = '视图';
      const linked = $('linkedToggle'); if (linked) linked.textContent = '多周期';
    }
    const linkedHeading=$('linkedPanel')?.querySelector('.linked-heading'),linkedHelp=$('linkedPanel')?.querySelector('.linked-help');
    if(linkedHeading)linkedHeading.insertAdjacentHTML('beforeend','<button class="text-button" data-product-judgment="nesting" aria-haspopup="dialog" aria-controls="termPopover">级别与嵌套 ↗</button>');
    if(linkedHelp)linkedHelp.textContent='缩放或平移任意图，同步时间范围。各周期按明示基准观察，上下级关系另核；点选标记看依据。';
    const toolFeedback = document.createElement('section'); toolFeedback.id = 'productToolFeedback'; toolFeedback.className = 'product-tool-feedback'; toolFeedback.hidden = true; toolFeedback.setAttribute('aria-label', '当前图表工具'); toolbar.after(toolFeedback);
  }

  function arrangeDataManagement() {
    const actions = $('productDataActions'), exports = $('productDataExports');
    const library = $('openLibrary'); if (library && actions) { library.textContent = '本机数据'; actions.prepend(library); }
    const snapshots=document.querySelector('#libraryPanel > .snapshot-section');if(snapshots){snapshots.id='productLoadedData';snapshots.open=false;$('productDataManagement').append(snapshots);}
    const chartMenu = $('chartMenu');
    const importButton = chartMenu && chartMenu.querySelector('[data-go="import"]');
    if (importButton && actions) { importButton.className = 'button'; importButton.textContent = '导入 CSV'; actions.append(importButton); }
    ['exportSnapshot', 'exportSessionLedger'].forEach(id => {
      const node = $(id); if (node && exports) { node.className = 'button'; exports.append(node); }
    });
    if (exports) exports.insertAdjacentHTML('beforeend', '<button class="button" id="productExportComparison" data-product-action="exportComparison" disabled>导出两笔比较依据</button>');
    const oldBackup = chartMenu && chartMenu.querySelector('a[href="#project"]'); if (oldBackup) oldBackup.remove();
    const datasetSettings = document.querySelector('.data-info-content > .dataset-settings');
    if (datasetSettings) {
      const summary = datasetSettings.querySelector('summary'); if (summary) summary.textContent = '行情设置与 CSV 导出';
      $('productDatasetSettings').append(datasetSettings);
    }
  }

  function createIndicatorDialog() {
    const dialog = document.createElement('dialog'); dialog.id = 'productIndicatorDialog'; dialog.className = 'product-indicator-dialog'; dialog.setAttribute('aria-labelledby', 'productIndicatorTitle');
    dialog.innerHTML = '<form id="productIndicatorForm"><div class="product-dialog-heading"><div><p class="product-eyebrow">作用于当前可见数据</p><h2 id="productIndicatorTitle">指标参数</h2></div><button type="button" class="icon-button" data-product-close-indicators aria-label="关闭指标参数">×</button></div><div id="productIndicatorFields"></div><p id="productIndicatorError" class="product-error" role="alert" hidden></p><div class="product-dialog-actions"><button type="button" class="button" data-product-reset-indicators>恢复默认</button><button type="submit" class="button primary">保存参数</button></div></form>';
    document.body.append(dialog);
    dialog.querySelector('[data-product-close-indicators]').addEventListener('click', () => dialog.close());
    dialog.querySelector('[data-product-reset-indicators]').addEventListener('click', () => renderIndicatorFields(window.ChanTools && window.ChanTools.DEFAULT_SETTINGS));
    dialog.querySelector('form').addEventListener('submit', async event => {
      event.preventDefault();
      const errorNode = $('productIndicatorError'); errorNode.hidden = true;
      const get = name => dialog.querySelector('[name="' + name + '"]');
      const input = {
        ma: Array.from(dialog.querySelectorAll('[data-product-indicator-line="ma"]'), row => ({period: Number(row.querySelector('input[type="number"]').value), enabled: row.querySelector('input[type="checkbox"]').checked})),
        ema: Array.from(dialog.querySelectorAll('[data-product-indicator-line="ema"]'), row => ({period: Number(row.querySelector('input[type="number"]').value), enabled: row.querySelector('input[type="checkbox"]').checked})),
        boll: {period: Number(get('bollPeriod').value), mult: Number(get('bollMult').value), enabled: get('bollEnabled').checked},
        macd: {fast: Number(get('macdFast').value), slow: Number(get('macdSlow').value), signal: Number(get('macdSignal').value), enabled: get('macdEnabled').checked}
      };
      const submit = dialog.querySelector('[type="submit"]'); submit.disabled = true;
      try {
        if (!api || typeof api.setIndicators !== 'function') throw new Error('工作台尚未准备好，请稍后再试。');
        await api.setIndicators(window.ChanTools ? window.ChanTools.normalizeSettings(input) : input);
        dialog.close(); notify('指标参数已保存。');
      } catch (error) { errorNode.textContent = error && error.message || '参数未保存，请检查输入。'; errorNode.hidden = false; }
      finally { submit.disabled = false; }
    });
  }

  function indicatorLine(kind, line, index) {
    return '<div class="product-indicator-line" data-product-indicator-line="' + kind + '"><label><input type="checkbox" ' + (line.enabled ? 'checked' : '') + '>显示</label><label><span class="sr-only">' + kind.toUpperCase() + '第' + (index + 1) + '条周期</span><input type="number" min="1" max="1000" step="1" value="' + esc(line.period) + '" required></label><span>周期</span><button type="button" class="text-button" data-product-remove-indicator>移除</button></div>';
  }
  function renderIndicatorFields(input) {
    if (!input) { $('productIndicatorFields').innerHTML = '<p>指标设置尚未准备好，请关闭后重试。</p>'; return; }
    $('productIndicatorError').hidden = true;
    $('productIndicatorFields').innerHTML = ['ma', 'ema'].map(kind => '<fieldset class="product-indicator-group"><legend>' + kind.toUpperCase() + '</legend><div data-product-indicator-lines="' + kind + '">' + (input[kind] || []).map((line, index) => indicatorLine(kind, line, index)).join('') + '</div><button type="button" class="text-button" data-product-add-indicator="' + kind + '">＋ 添加均线</button></fieldset>').join('') + '<fieldset class="product-indicator-group"><legend>BOLL</legend><label class="product-check-label"><input name="bollEnabled" type="checkbox" ' + (input.boll.enabled ? 'checked' : '') + '>显示布林带</label><div class="product-field-row"><label>周期<input name="bollPeriod" type="number" min="1" max="1000" value="' + esc(input.boll.period) + '" required></label><label>标准差倍数<input name="bollMult" type="number" min="0.1" max="10" step="0.1" value="' + esc(input.boll.mult) + '" required></label></div></fieldset><fieldset class="product-indicator-group"><legend>MACD</legend><label class="product-check-label"><input name="macdEnabled" type="checkbox" ' + (input.macd.enabled ? 'checked' : '') + '>显示MACD</label><div class="product-field-row"><label>快线周期<input name="macdFast" type="number" min="1" max="1000" value="' + esc(input.macd.fast) + '" required></label><label>慢线周期<input name="macdSlow" type="number" min="1" max="1000" value="' + esc(input.macd.slow) + '" required></label><label>信号周期<input name="macdSignal" type="number" min="1" max="1000" value="' + esc(input.macd.signal) + '" required></label></div><p class="product-footnote">更改显示参数不会改变结构引擎的背驰判定口径。</p></fieldset>';
  }
  function openIndicators() {
    renderIndicatorFields(context && context.indicators || window.ChanTools && window.ChanTools.DEFAULT_SETTINGS);
    const dialog = $('productIndicatorDialog');
    if (typeof dialog.showModal === 'function') dialog.showModal(); else dialog.setAttribute('open', '');
  }

  function bindEvents() {
    document.addEventListener('click', event => {
      const target = event.target instanceof Element ? event.target : null;
      if (!target) return;
      const route = target.closest('[data-product-route]');
      if (route && !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey) { event.preventDefault(); invoke('navigate', route.dataset.productRoute); return; }
      const layer = target.closest('[data-product-layer]');
      if (layer && context) { const current = Array.isArray(context.layers) ? context.layers : []; invoke('setLayers', current.includes(layer.dataset.productLayer) ? current.filter(key => key !== layer.dataset.productLayer) : [...current, layer.dataset.productLayer]); return; }
      const visual = target.closest('[data-product-visual]');
      if (visual && context) { invoke('setVisualLayers', {[visual.dataset.productVisual]: !context.visual || !context.visual[visual.dataset.productVisual]}); return; }
      const tool = target.closest('[data-product-tool]');
      if (tool) { invoke('startTool', context && context.tool === tool.dataset.productTool ? 'none' : tool.dataset.productTool); return; }
      const tab = target.closest('[data-product-analysis-tab]');
      if (tab) { setAnalysisTab(tab.dataset.productAnalysisTab); return; }
      const inspect = target.closest('[data-product-inspect-kind]');
      if (inspect) { invoke('inspect', inspect.dataset.productInspectKind, inspect.dataset.productInspectId); return; }
      const period = target.closest('[data-product-period]');
      if (period) { invoke('selectPeriod', period.dataset.productPeriod); return; }
      const open = target.closest('[data-product-open-watch]');
      if (open) { openWatch(open.dataset.productOpenWatch); return; }
      const remove = target.closest('[data-product-remove-watch]');
      if (remove) { invoke('removeWatch', remove.dataset.productRemoveWatch); return; }
      const comparisonPart = target.closest('[data-product-focus-comparison]');
      if (comparisonPart) { invoke('focusComparison', comparisonPart.dataset.productFocusComparison); return; }
      const judgment = target.closest('[data-product-judgment]');
      if (judgment) { const key=judgment.dataset.productJudgment,options={level:context?.centerLevel,chartTimeframe:context?.dataset.timeframe,timeZone:context?.dataset.timezone};const info=key==='nesting'?window.ChanSignalExplanation?.nestingOverview(context?.snapshot,options):window.ChanSignalExplanation?.coverage(context?.snapshot,options)?.[key];window.ChanTerms?.showEvidence(info,{trigger:judgment,sourceSnapshot:context?.snapshot,chartTimeframe:context?.dataset.timeframe,timeZone:context?.dataset.timezone});return; }
      const signalLevel=target.closest('[data-product-signal-level]');
      if(signalLevel){invoke('setCenterLevel',Number(signalLevel.dataset.productSignalLevel));return;}
      const scopeChoice=target.closest('[data-product-structure-scope]');
      if(scopeChoice){invoke('setStructureScope',scopeChoice.dataset.productStructureScope);return;}
      if(target.closest('[data-product-refresh-cache]')){invoke('refreshMarketData');return;}
      const signal=target.closest('[data-product-show-signal],[data-product-locate-signal]');
      if(signal){const id=signal.dataset.productShowSignal||signal.dataset.productLocateSignal,row=context?.snapshot?.pattern_analysis?.patterns?.find(value=>value.id===id);if(row){if(signal.hasAttribute('data-product-locate-signal'))invoke('focusSignal',id);else window.ChanTerms?.showSignal(row,context.snapshot,{trigger:signal,chartTimeframe:context.dataset.timeframe});}return;}
      const divergencePart = target.closest('[data-product-focus-divergence]');
      if (divergencePart) { invoke('focusDivergence', divergencePart.dataset.productFocusDivergence, divergencePart.dataset.productDivergencePart); return; }
      const indicator = target.closest('[data-product-indicator-toggle]');
      if (indicator) { toggleIndicator(indicator.dataset.productIndicatorToggle); return; }
      const topic = target.closest('[data-product-topic]');
      if (topic) { selectedTopic = topic.dataset.productTopic; renderLearning(); return; }
      const theme = target.closest('[data-product-theme]');
      if (theme && window.ChanTheme) { window.ChanTheme.set(theme.dataset.productTheme); renderTheme(); return; }
      const addIndicator = target.closest('[data-product-add-indicator]');
      if (addIndicator) {
        const kind = addIndicator.dataset.productAddIndicator, holder = document.querySelector('[data-product-indicator-lines="' + kind + '"]');
        const rows = holder.querySelectorAll('[data-product-indicator-line]');
        if (rows.length >= 8) { notify('每类最多设置8条均线。'); return; }
        holder.insertAdjacentHTML('beforeend', indicatorLine(kind, {period: '', enabled: true}, rows.length)); holder.lastElementChild.querySelector('input[type="number"]').focus(); return;
      }
      const removeIndicator = target.closest('[data-product-remove-indicator]');
      if (removeIndicator) { removeIndicator.closest('[data-product-indicator-line]').remove(); return; }
      const action = target.closest('[data-product-action]');
      if (!action) return;
      const name = action.dataset.productAction;
      if (name === 'search') invoke('openSearch');
      else if (name === 'watchCurrent' && context && context.dataset) invoke('toggleWatch', {symbol: context.dataset.instrument_id, name: context.dataset.display_name, dataset_id: context.dataset.id});
      else if (name === 'share') invoke('share');
      else if (name === 'notes') { invoke('navigate', 'workbench').then(() => invoke('openNotes')); }
      else if (name === 'indicators') openIndicators();
      else if (name === 'fullscreen') invoke('fullscreen').then(renderFullscreen);
      else if (name === 'zoomIn') invoke('zoom',.75);
      else if (name === 'zoomOut') invoke('zoom',1/.75);
      else if (name === 'resetChartView') invoke('resetChartView');
      else if (name === 'clearTool') invoke('clearTool');
      else if (name === 'exportProject') invoke('exportProject');
      else if (name === 'exportComparison') invoke('exportComparison');
      else if (name === 'practice') invoke('navigate', 'workbench');
      else if (name === 'saveLearning') saveLearningNote();
    });
    $('productCenterLevel').addEventListener('change', event => invoke('setCenterLevel', Number(event.target.value)));
    $('productStructureScope').addEventListener('change',event=>invoke('setStructureScope',event.target.value));
    $('productLearningQuery').addEventListener('input', event => { learningQuery = event.target.value.trim().toLowerCase(); renderLearning(); });
    document.querySelector('.product-analysis-tabs').addEventListener('keydown', event => {
      if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
      event.preventDefault(); setAnalysisTab(event.key === 'Home' ? 'current' : event.key === 'End' ? 'next' : analysisTab === 'current' ? 'next' : 'current');
      $(analysisTab === 'current' ? 'productCurrentTab' : 'productNextTab').focus();
    });
    window.addEventListener('hashchange', syncRoute);
    window.addEventListener('chan-theme-change', renderTheme);
    document.addEventListener('fullscreenchange', renderFullscreen);
  }

  function connect(attempt = 0) {
    if (api) return;
    if (window.ChanApp && typeof window.ChanApp.context === 'function') {
      api = window.ChanApp;
      context = api.context(); render(context);
      if (typeof api.subscribe === 'function') unsubscribe = api.subscribe(value => { context = value; render(value); });
      if (context && typeof api.navigate === 'function') api.navigate(location.hash.slice(1) || 'workbench');
    } else if (attempt < 100) setTimeout(() => connect(attempt + 1), 100);
    else if ($('productConnectionStatus')) $('productConnectionStatus').textContent = '分析工作台尚未连接，数据管理与学习内容仍可查看。';
  }

  function render(value) {
    if (!mounted) return;
    context = value;
    renderOverview(); renderAnalysis(); renderTool(); renderWatch(); renderSettings(); renderTheme(); renderFullscreen();
    document.querySelectorAll('[data-product-layer]').forEach(button => button.setAttribute('aria-pressed', String(!!context && Array.isArray(context.layers) && context.layers.includes(button.dataset.productLayer))));
    document.querySelectorAll('[data-product-visual]').forEach(button => button.setAttribute('aria-pressed', String(!!context && !!context.visual && !!context.visual[button.dataset.productVisual])));
    document.querySelectorAll('[data-product-tool]').forEach(button => { button.setAttribute('aria-pressed', String(!!context && context.tool === button.dataset.productTool)); button.disabled = !context || !context.dataset; });
    document.querySelectorAll('[data-product-indicator-toggle]').forEach(button => { button.setAttribute('aria-pressed', String(indicatorEnabled(button.dataset.productIndicatorToggle))); button.disabled = !context || !context.indicators; });
    $('productCenterLevel').value = context && Number.isInteger(context.centerLevel) ? context.centerLevel : 0;
    renderOperationControl();
    const currentWatch = $('productWatchCurrent'), dataset = context && context.dataset;
    const watched = !!dataset && Array.isArray(context.watchlist) && context.watchlist.some(item => String(item.symbol).toLowerCase() === String(dataset.instrument_id).toLowerCase());
    currentWatch.disabled = !dataset || !!dataset.synthetic; currentWatch.setAttribute('aria-pressed', String(watched)); currentWatch.title = dataset && dataset.synthetic ? '合成案例不加入证券自选' : '';
    currentWatch.querySelector('span').textContent = watched ? '已自选' : '加自选';
    currentWatch.setAttribute('aria-label', watched ? '取消自选' : '添加自选');
    $('productExportComparison').disabled = !context || !context.comparison;
  }

  function operationLabel(level=context?.centerLevel??0){
    if(context?.snapshot?.recursive_structure?.scope_identity)return window.ChanSignalExplanation.scopeLabel(context.snapshot,level);
    const basis=context?.structureScope==='primary_model'?context?.dataset?.timeframe:'30m';
    return (periods[basis]||'当前图表')+'基准'+(level?'以上'+level+'层':'');
  }
  function renderOperationControl(){
    const d=context?.dataset,select=$('productStructureScope'),description=$('productModelDescription'),freshness=$('productMarketFreshness');
    if(!select||!description||!freshness)return;
    select.value=context?.structureScope||'base30m';select.disabled=!d;
    select.querySelector('[value="primary_model"]').textContent=(periods[d?.timeframe]||'本图')+'基准模型';
    description.textContent=!d?'选择证券后核对观察模型。':select.value==='primary_model'?'以'+periods[d.timeframe]+'已闭合K线为最低观察起点；递归上层单列。':'沿用共同30分钟细化结构；切换本图基准可按当前周期分析。';
    const graph=context?.snapshot?.recursive_structure;
    const linkedHelp=$('linkedPanel')?.querySelector('.linked-help');if(linkedHelp)linkedHelp.textContent=select.value==='primary_model'?'各图采用各自周期基准；来源对齐与结构包含分别核验。':'共同30分钟结构投影，不能把四张图当作四次独立确认。';
    const caution=$('productModelCaution'),notices=[];
    if(graph?.status==='calendar_unverified')notices.push('交易日历未核验，暂不判断本模型买卖点。');
    if(graph?.source?.excluded_primary_indices?.length)notices.push('首个未证完整的周不参与基准识别。');
    if(caution){caution.textContent=notices.join(' ');caution.hidden=!notices.length;}
    for(const option of ($('productCenterLevel').options||[])){option.textContent=operationLabel(Number(option.value));option.title='技术编号 L'+option.value;}
    if(!d){freshness.textContent='';return;}
    const market=context.market,loaded=window.ChanCore.lastClosedAt(d);
    const online=Date.parse(market?.status?.last_closed_at?.[d.timeframe]);
    const newer=online>loaded,notice=market?.freshness;
    const time=value=>window.ChanCore.formatTime(value,{timeZone:d.timezone});
    const source=d.synthetic?'教学数据':'已载入'+periods[d.timeframe]+'数据';
    freshness.dataset.state=notice?.state==='ready'&&newer?'stale':notice?.state||'ready';
    const action=newer?' <span>在线已到 '+esc(time(online))+'</span> '+(market?.reading
      ?'<span>正在载入</span>':'<button class="text-button" data-product-refresh-cache>载入新缓存</button>'):'';
    const content=esc(source+'截至 '+time(loaded)+(notice?.text?' · '+notice.text:''))+action;
    if(freshness.innerHTML!==content)freshness.innerHTML=content;
  }

  function renderOverview() {
    const d = context && context.dataset, section = context && context.summary && context.summary.sections && context.summary.sections.current;
    $('productOverallStatus').innerHTML = section ? '<strong>' + esc(directionNames[section.type] || section.title || '当前走势') + '</strong>' + (section.status || section.completion ? pill(section.status || section.completion) : '') : '<strong>' + (context && context.loading ? '正在计算' : d ? '等待结构摘要' : '选择证券开始分析') + '</strong>' + (context && context.error ? '<span class="product-error">' + esc(context.error) + '</span>' : '');
    const eyebrow=document.querySelector('.product-overview-main .product-eyebrow');
    if(eyebrow)eyebrow.textContent=operationLabel();
    $('productObservationClock').textContent = d ? '历史观察 · '+operationLabel()+' · 截至 ' + stamp(context.step && context.step.as_of || context.clock) : '尚未选择数据';
    $('productObservationClock').hidden = !context?.clock;
    const rows = context && Array.isArray(context.periodSummaries) ? context.periodSummaries : [];
    $('productPeriodCards').setAttribute('aria-busy', String(rows.some(row => row.loading)));
    $('productPeriodCards').innerHTML = periodOrder.map(period => {
      const row = rows.find(row => row.period === period), active = !!d && d.timeframe === period;
      const unavailable = !!row && !row.available && !row.canLoad, summary = row?.summary;
      const headline = summary ? ({uptrend:'上涨走势',downtrend:'下跌走势',consolidation:'盘整',active_tail:'走势形成中'}[summary.direction] || '走势待核') : row?.error ? '暂不可用' : unavailable ? '无数据' : '正在计算';
      const modelText=row?.structure_scope==='primary_model'?(row.center_level?'基准上'+row.center_level+'层':'基准'):'共同30分结构';
      const annotation = !summary ? row?.error ? '读取未完成' : unavailable ? '尚未载入' : '核对结构中' : summary.sourceStatus !== 'ready' ? '来源待核' : !summary.range ? '中枢待形成' : !summary.centerStateKnown ? '延伸/结束待核' : summary.centerExtending ? '中枢延伸' : ({center_closed:'中枢已结束',center_promoted:'中枢已升阶',departure_pending:'离枢待核',boundary_touch:'触及中枢',inside_position:'中枢震荡'}[summary.stage] || '中枢已形成');
      const signal = summary?.sourceStatus==='ready' ? row?.latestSignal : null;
      const date = signal ? signalDate(signal.known_at,row.as_of||context?.step?.as_of,d?.timezone) : '';
      const signalText = signal ? (signal.name||signal.code) + (signal.status === 'confirmed' ? '' : '?') + (date ? ' · 依据 '+date : '') : '';
      const hint = row?.error ? row.message : unavailable ? '缺少同口径数据' : active ? '当前主图周期' : '切换主图周期';
      return '<button class="product-period-card' + (active ? ' active' : '') + '" data-product-period="' + period + '" aria-pressed="' + active + '" title="' + esc(hint) + '" ' + ((!row || unavailable || context?.loading) ? 'disabled' : '') + '><span class="product-period-name">' + periods[period] + '</span><strong class="product-period-trend">' + headline + '</strong><span class="product-period-note">' + esc(modelText+' · '+annotation) + '</span>' + (signalText ? '<span class="product-period-signal" data-side="' + esc(signal?.side || 'none') + '" title="' + esc(signal ? stateText(signal.status)+' · 结构依据 '+stamp(signal.known_at) : summary ? '当前观察时点、本级别的信号记录' : '') + '">' + esc(signalText) + '</span>' : '') + '</button>';
    }).join('');
  }

  function evidenceLinks(ids) {
    if (!Array.isArray(ids) || !ids.length || !context || !context.groups) return '';
    const items = Object.values(context.groups).flat().filter(Boolean);
    const nodes = context.snapshot && context.snapshot.recursive_structure && context.snapshot.recursive_structure.evidence && context.snapshot.recursive_structure.evidence.dag_nodes || {};
    const found = [...new Set(ids)].map(id => { const drawn = items.find(item => item.id === id); return drawn ? {item: drawn, kind: drawn.kind} : nodes[id] ? {item: nodes[id], kind: 'source'} : null; }).filter(Boolean);
    const names = {...kindNames, ...directionNames, primitive_segment: '来源线段'};
    return found.length ? '<div class="product-evidence-links"><span>依据</span>' + found.map(({item, kind}) => '<button data-product-inspect-kind="' + esc(kind) + '" data-product-inspect-id="' + esc(item.id) + '">' + (Number.isInteger(item.level) ? 'L' + item.level + ' ' : '') + esc(names[item.kind] || '结构') + ' ' + (Number.isInteger(item.index) ? item.index + 1 : '') + ' ↗</button>').join('') + '</div>' : '<p class="product-footnote">依据暂不能定位到当前图表。</p>';
  }
  function summaryBlock(section, fallback, key='') {
    if (!section) return '<section class="product-summary-section" data-summary-section="' + key + '"><h3>' + fallback + '</h3><p class="product-muted">等待计算或补齐数据。</p></section>';
    const stage = typeof section.stage === 'string' ? section.stage : '';
    const areas = section.metrics?.length ? '<dl class="product-force-values">'+section.metrics.map(m=>'<div><dt>'+esc(m.label)+'</dt><dd>'+m.areas.map(number).join(' → ')+' · '+(!m.comparable?'不可比':m.weakening?'减弱':'未减弱')+'</dd></div>').join('')+'</dl><p class="product-footnote">按同一结构区间比较；均线区间观测不代替完整缠绕面积。</p>' : Array.isArray(section.areas) && section.areas.length === 2 ? '<dl class="product-force-values"><div><dt>前段面积</dt><dd>' + number(section.areas[0]) + '</dd></div><div><dt>后段面积</dt><dd>' + number(section.areas[1]) + '</dd></div></dl><p class="product-footnote">' + (section.measurement === 'MACD_auxiliary' ? 'MACD同向柱面积。' : section.measurement === 'MA_closed_subset' ? '本次测量范围的闭合均线面积。' : '测量范围见结构依据。') + '</p>' : '';
    const focus = section.divergenceId ? '<div class="product-evidence-links"><span>定位</span>' + [['second', '② 后段'], ['center', 'B 中枢'], ['first', '① 前段']].map(([part, label]) => '<button data-product-focus-divergence="' + esc(section.divergenceId) + '" data-product-divergence-part="' + part + '">' + label + ' ↗</button>').join('') + '</div>' : '';
    const detail=areas+focus+evidenceLinks(section.nodeIds),forceOpen=$('productForceDetails')?.open;
    return '<section class="product-summary-section" data-summary-section="' + key + '"><div class="product-section-heading"><h3>' + esc(section.title || fallback) + '</h3>' + (section.status || section.completion ? pill(section.status || section.completion) : '') + '</div><p>' + esc(section.text) + '</p>' + (stage ? '<p class="product-stage-label"><span>阶段</span><strong>' + esc(stageText(stage)) + '</strong></p>' : '') + (key==='force'&&detail?'<details id="productForceDetails" class="product-analysis-detail"'+(forceOpen?' open':'')+'><summary>测量数据与定位</summary>'+detail+'</details>':detail) + '</section>';
  }
  let windowRecords=[],windowFrame=0;
  function renderSignalWindow(){
    const target=$('productWindowSignals'),view=window.ChanWorkbench?.viewport?.();if(!target)return;
    const matching=context?.dataset?.id===view?.dataset_id&&context?.step?.as_of===view?.as_of&&context?.centerLevel===view?.centerLevel&&context?.structureScope===view?.structureScope;
    const value=matching?window.ChanSignalExplanation.windowCoverage(windowRecords,context.snapshot,view.range,context.step.count):null;
    const text=value?(context?.visual?.signals===false?'标记已隐藏 · ':'')+'当前图窗：'+value.formed+'条已形成记录'+(value.forming?' · '+value.forming+'条形成中':''):'当前图窗范围待核';
    if(target.textContent!==text)target.textContent=text;
    target.dataset.formed=value?String(value.formed):'';
  }
  window.addEventListener('chan-chart-window',()=>{if(!windowFrame)windowFrame=requestAnimationFrame(()=>{windowFrame=0;renderSignalWindow();});});
  function renderSignals(signals) {
    const level=context?.centerLevel??0,status=$('productSignalStatus');
    if(!signals){status.textContent=operationLabel(level)+' · 买卖点依据待核';return '<section class="product-summary-section" data-summary-section="signals"><h3>买卖点</h3><p>当前来源或计算尚未核对，暂不能判断信号。</p></section>';}
    const records=signals.records||[];windowRecords=records;const formed=records.filter(row=>row.formed),active=records.filter(row=>!row.failed),failed=records.filter(row=>row.failed);
    const levels=signals.levels.filter(row=>row.level!==level&&(row.formed||row.forming)).map(row=>'<button class="text-button" data-product-signal-level="'+row.level+'">查看 '+esc(operationLabel(row.level))+' · '+(row.formed?'已形成 '+row.formed:'形成中 '+row.forming)+'</button>').join('');
    const layerOff=context?.visual?.signals===false;
    const date=value=>Number.isFinite(Date.parse(value))?new Intl.DateTimeFormat('zh-CN',{timeZone:context?.dataset?.timezone||'Asia/Shanghai',year:'numeric',month:'2-digit',day:'2-digit'}).format(new Date(value)):'待核';
    const all=signals.allRecords||records,allFormed=all.filter(row=>row.formed),visible=allFormed.filter(row=>row.localizable);
    const shortcuts=['buy','sell'].map(side=>visible.find(row=>row.side===side&&row.level===level)||visible.find(row=>row.side===side)).filter(Boolean);
    const nearest=visible.find(row=>row.level===level)||visible[0];
    const locate=nearest?'<button class="text-button" data-product-locate-signal="'+esc(nearest.id)+'">定位最近买卖点 ↗</button>':'';
    const shortcutsOpen=$('productSignalShortcuts')?.open;
    const firstClock=row=>{
      if(!row.formed)return '判断依据 '+stamp(row.knownAt);
      const first=window.ChanTerms?.firstVisibility(context?.snapshot,row.id)?.first_same_point?.as_of;
      return first?'回放首见 '+stamp(first):row.localizable?'首见待核 · 查看依据':'此图无法定位';
    };
    const graph=context?.snapshot?.recursive_structure,axis=graph?.base_raw_timestamps;
    const coverage=axis?.length?'本次结构使用 '+axis.length+' 根K线（'+date(axis[0])+' 至 '+date(axis.at(-1))+'），确认 '+(graph.evidence?.base_primitives?.length||0)+' 条基准线段。':'';
    const emptyReason=(!records.length&&context?.summary?.sections.center?.readiness?context.summary.sections.center.text:coverage+' 当前级别未检出满足条件的图上买卖点。').trim();
    const fine=context?.snapshot?.recursive_structure?.refinement_structure;
    const fineReady=fine?.minimum_resolution==='30m'&&['source_reconciled','base_context_incomplete'].includes(fine.status)&&
      fine.source?.instrument_id===context?.dataset?.instrument_id&&fine.source?.matches?.some(row=>row.ohlc_match===true&&row.period_complete===true&&!row.partial_initial_week);
    const scopeLink=context?.dataset?.timeframe!=='30m'&&context?.structureScope==='primary_model'&&!formed.length&&fineReady?
      '<button class="text-button" data-product-structure-scope="base30m">查看30分钟细化结构</button><small>细化点保留30分钟基准标识，不等同于本周期买卖点。</small>':
      context?.dataset?.timeframe!=='30m'&&context?.structureScope==='base30m'?'<button class="text-button" data-product-structure-scope="primary_model">切回'+esc(periods[context.dataset.timeframe]||'本图')+'基准</button>':'';
    status.innerHTML='<div class="product-signal-overview"><span>'+esc(operationLabel(level))+' · 历史已形成 '+formed.length+'条</span><span id="productWindowSignals"></span></div><div class="product-signal-actions">'+(layerOff?'<button class="text-button" data-product-visual="signals">显示买卖点</button>':'')+(nearest?'<button class="text-button" data-product-locate-signal="'+esc(nearest.id)+'">'+(nearest.level===level?'定位最近点':'定位其他层级点')+' ↗</button>':'')+'<button class="text-button" data-product-judgment="signals">全部依据</button></div>'+(shortcuts.length?'<details id="productSignalShortcuts" class="product-signal-shortcuts"'+(shortcutsOpen?' open':'')+'><summary>历史点位与其他层级 · 买 '+allFormed.filter(row=>row.side==='buy').length+' / 卖 '+allFormed.filter(row=>row.side==='sell').length+'</summary>'+shortcuts.map(row=>'<div class="product-signal-shortcut" data-side="'+esc(row.side)+'"><strong>'+esc(row.code+(row.formed?'':'?')+' · '+(row.scopeLabel||operationLabel(row.level))+' '+row.label+' · '+(row.displayState||row.state)+' · '+price(row.price))+'</strong><small title="'+esc('点位 '+stamp(row.pointTime)+' · '+(row.formed?'形成依据':'判断依据')+' '+stamp(row.knownAt))+'">点位 '+esc(date(row.pointTime))+' · '+esc(firstClock(row))+(row.priceState?' · '+esc(row.priceState):'')+'</small><button class="text-button" data-product-locate-signal="'+esc(row.id)+'">定位图上 ↗</button><button class="text-button" data-product-show-signal="'+esc(row.id)+'">依据</button></div>').join('')+'<small>同一点的多条依据会合并标注；历史点位可位于当前图窗之外。</small></details>':'<small>'+esc(emptyReason)+'</small>');
    if(scopeLink)status.insertAdjacentHTML('beforeend','<div class="product-signal-actions">'+scopeLink+'</div>');
    renderSignalWindow();
    const rowMarkup=row=>'<article class="product-signal-record" data-signal-state="'+esc(row.state)+'"><div class="product-section-heading"><h4>'+esc(row.code+' · '+row.label)+'</h4><span>'+esc(row.displayState||row.state)+(row.price==null?'':' · '+price(row.price))+'</span></div><p>'+esc(row.reason)+'</p><small>'+esc(firstClock(row))+'</small><div class="product-evidence-links"><button data-product-show-signal="'+esc(row.id)+'">查看依据 ↗</button>'+(row.formed&&row.localizable?'<button data-product-locate-signal="'+esc(row.id)+'">定位K线 ↗</button>':'')+'</div></article>';
    const historyOpen=$('productSignalHistory')?.open,detailsOpen=$('productSignalDetails')?.open;
    return '<section class="product-summary-section product-signal-section" data-summary-section="signals"><h3>买卖点 · '+esc(operationLabel(level))+'</h3><p>'+esc(signals.caption)+'</p>'+((levels||locate)?'<div class="product-evidence-links">'+locate+levels+'</div>':'')+'<details id="productSignalDetails" class="product-analysis-detail"'+(detailsOpen?' open':'')+'><summary>六类点明细与历史核验</summary><dl class="product-signal-coverage">'+signals.evidence.map(row=>'<div><dt>'+esc(row.label)+'</dt><dd>'+esc(row.text)+'</dd></div>').join('')+'</dl>'+(active.length?active.map(rowMarkup).join(''):'<p>当前级别没有已形成或形成中的可用点位。未形成记录保留其缺失条件，不画成 B/S。</p>')+(failed.length?'<details id="productSignalHistory"'+(historyOpen?' open':'')+'><summary>未形成或已失效的历史核验 · '+failed.length+'</summary>'+failed.map(rowMarkup).join('')+'</details>':'')+'<p class="product-footnote">已形成、形成中与未形成分开显示。历史记录可能在当前视窗之外，点“定位K线”查看。各观察基准独立初始化；上下级对应须有真实归属证据。</p></details></section>';
  }
  function renderAnalysis() {
    const summary = context && context.summary, sections = summary && summary.sections || {};
    const coverage = window.ChanSignalExplanation?.coverage(context?.snapshot, {level: context?.centerLevel,timeZone:context?.dataset.timezone});
    const center = sections.center;
    $('productJudgments').innerHTML = ['divergence', 'signals'].map(key => '<button data-product-judgment="' + key + '" aria-haspopup="dialog" aria-controls="termPopover" title="' + esc(coverage?.[key].caption || '待核') + '"' + (coverage ? '' : ' disabled') + '><strong>' + (key === 'divergence' ? '背驰依据' : '买卖点依据') + '</strong><span aria-hidden="true">↗</span></button>').join('');
    const observations = context && context.observations || {};
    const scope = summary && summary.level ? '<p class="product-summary-scope">' + esc(summary.level.label) + ' <span>主图 ' + esc(periods[summary.level.chartTimeframe] || summary.level.chartTimeframe || '未知周期') + '</span></p>' : '';
    const warnings = summary && summary.source && Array.isArray(summary.source.warnings) ? summary.source.warnings : [];
    const warningMarkup = warnings.length ? '<div class="product-source-warnings"><strong>数据范围</strong><ul>' + warnings.map(warning => '<li>' + esc(warning) + '</li>').join('') + '</ul></div>' : '';
    $('productSourceWarnings').innerHTML = warningMarkup; $('productSourceWarnings').hidden = !warnings.length;
    $('productCurrentAnalysis').innerHTML = scope + '<div class="product-current-grid">' + summaryBlock(sections.current && {...sections.current,title:'当前走势'}, '当前走势', 'current') + summaryBlock(sections.center && {...sections.center,title:'中枢位置'}, '中枢位置', 'center') + summaryBlock(sections.force && {...sections.force, title: '背驰与力度', text: sections.force.text}, '背驰与力度', 'force') + '</div>' + renderPhases(observations.phaseSteps) + renderSignals(coverage?.signals) + (context && context.error ? '<p class="product-error">' + esc(context.error) + '</p>' : '');
    const levels = observations.levels;
    const levelMarkup = levels ? '<section class="product-observation-levels"><h3>中枢价格参照</h3><dl>' + [['zg', '中枢上沿'], ['zd', '中枢下沿'], ['gg', '外围高点'], ['dd', '外围低点']].map(([key, label]) => '<div><dt>' + label + '</dt><dd>' + price(levels[key]) + '</dd></div>').join('') + '</dl><p class="product-muted">上沿、下沿划定共同重叠区间；外围高点、低点取自构成中枢的同向走势。</p></section>' : '';
    const branches = Array.isArray(observations.branches) ? observations.branches : [];
    $('productNextAnalysis').innerHTML = summaryBlock(sections.next, '下一步观察') + levelMarkup + '<section class="product-observation-branches"><div class="product-section-heading"><h3>条件分支</h3><span class="product-muted">观察条件，不表示未来必然发生</span></div>' + (branches.length ? branches.map(branch => '<article class="product-branch" data-active="' + (branch.active === true ? 'true' : branch.active === false ? 'false' : 'unknown') + '"><div class="product-section-heading"><h4>' + esc(branch.label) + '</h4>' + pill(branch.active === true ? 'current' : branch.active === false ? 'pending' : 'unknown', branch.active === true ? '当前位置' : branch.active === false ? '备选观察' : '待定') + '</div><p><span class="product-inline-label">条件</span>' + esc(branch.condition) + '</p><p><span class="product-inline-label">观察含义</span>' + esc(branch.meaning) + '</p>' + evidenceLinks(branch.evidenceIds) + '</article>').join('') : '<p class="product-muted">' + esc(observations.message || '当前结构或数据不足，暂不列出条件分支。可查看已有结构证据，或推进回放后再观察。') + '</p>') + '</section>';
    setAnalysisTab(analysisTab);
  }
  function renderPhases(rows) {
    if (typeof window==='object'&&window.ChanNativeStage) return window.ChanNativeStage.render(context);
    if (!Array.isArray(rows) || !rows.length) return '';
    return '<section class="product-phase-section"><div class="product-section-heading"><h3>结构阶段</h3><span class="product-muted">点选查看当前依据</span></div><ol class="product-phase-flow">'+rows.map((row,index)=>'<li data-state="'+esc(row.state||'unknown')+'"><button class="experience-phase-button" data-experience-phase="'+index+'" aria-haspopup="dialog"><strong>'+esc(row.label)+'</strong><span>'+esc(({known:'已有依据',current:'当前观察',pending:'等待条件',unknown:'尚未核实'})[row.state]||'尚未核实')+' ↗</span></button></li>').join('')+'</ol></section>';
  }

  function setAnalysisTab(tab) {
    analysisTab = tab === 'next' ? 'next' : 'current';
    const continuous=matchMedia('(max-width:760px)').matches;
    if(continuous)$('productAnalysis').open=true;
    [['current', 'productCurrentTab', 'productCurrentAnalysis'], ['next', 'productNextTab', 'productNextAnalysis']].forEach(([value, tabId, panelId]) => {
      const selected = value === analysisTab; $(tabId).setAttribute('aria-selected', String(selected)); $(tabId).tabIndex = selected ? 0 : -1; $(panelId).hidden = !continuous&&!selected;
    });
  }

  function renderTool() {
    const holder = $('productToolFeedback'), mode = context && context.tool || 'none';
    holder.hidden = mode === 'none'; if (holder.hidden) return;
    const help = {measure: ['两点测量', '在图上依次点选两个位置，查看真实区间的价差、时间与K线数。'], interval: ['区间套', '在图上选择起止位置，再进入有相容数据的下级周期。'], compare: ['比力度', '在图上点选两条已完成的同向笔；可比性和结论由引擎检查。']}[mode] || ['图表工具', '请按图表中的提示选择结构。'];
    const measurement = context.measurement;
    const details = mode === 'measure' && measurement ? '<dl class="product-measurement"><div><dt>起点 → 终点</dt><dd>' + price(measurement.start_price) + ' → ' + price(measurement.end_price) + '</dd></div><div><dt>价差 / 幅度</dt><dd>' + price(measurement.price_change) + ' / ' + number(measurement.pct_change) + (measurement.pct_change == null ? '' : '%') + '</dd></div><div><dt>K线 / 间隔</dt><dd>' + number(measurement.bar_count) + ' / ' + number(measurement.interval_count) + '</dd></div><div><dt>起止时间</dt><dd>' + esc(window.ChanCore.formatRange(measurement.start_time,measurement.end_time,{reference:context?.step?.as_of})) + '</dd></div><div><dt>时间跨度</dt><dd>' + duration(measurement.elapsed_ms) + '</dd></div><div><dt>最高 / 最低</dt><dd>' + price(measurement.high) + ' / ' + price(measurement.low) + '</dd></div><div><dt>成交量</dt><dd>' + number(measurement.volume) + '</dd></div></dl>' : '';
    const comparison = mode === 'compare' && context.comparison;
    const selection = mode === 'compare' ? '<p class="product-compare-progress" role="status">' + (context.compareBusy ? '正在比较两笔的真实区间…' : '已选 ' + (Array.isArray(context.compareIds) ? context.compareIds.length : 0) + ' / 2 条笔') + '</p>' : '';
    holder.innerHTML = '<div class="product-section-heading"><h3>' + help[0] + '</h3><button class="text-button" data-product-action="clearTool">结束工具</button></div><p>' + help[1] + '</p>' + selection + (context.toolError ? '<p class="product-error">' + esc(context.toolError) + '</p>' : '') + details + (comparison ? '<div class="product-comparison-output" id="productComparisonOutput"></div>' : '');
    if (comparison) renderComparison(comparison);
  }
  function renderComparison(value) {
    const holder = $('productComparisonOutput'); if (!holder) return;
    if (typeof value === 'string') { holder.textContent = value; return; }
    const verdicts = {no_new_endpoint_extreme: '后段端点未创新极值，不能据此确认力度背离。', area_unavailable: '前段MACD面积不可作为比值基准，力度比值保留未知。', weaker_only: '后段MACD同向柱面积较小，仅作辅助力度减弱观察。', not_weaker: '后段MACD同向柱面积未减小。'};
    const first = value.first, second = value.second;
    if (!first || !second) { holder.textContent = value.message || value.reason || '比较结果尚未齐备。'; return; }
    const rows = [['MACD同向柱面积', 'macd_area'], ['价格幅度', 'price_move'], ['价格变化 %', 'percent_move'], ['区间K线数', 'bars'], ['成交量', 'volume']];
    holder.innerHTML = '<p class="product-comparison-verdict">' + esc(verdicts[value.verdict] || value.message || value.reason || '比较状态待核。') + '</p><p class="product-footnote">MACD辅助比较，不作背驰确认。固定12/26/9；区间不含共享起点。</p><div class="product-comparison-table-wrap"><table class="product-comparison-table"><thead><tr><th>比较项</th><th>前段<button data-product-focus-comparison="first">定位 ↗</button></th><th>后段<button data-product-focus-comparison="second">定位 ↗</button></th></tr></thead><tbody>' + rows.map(([label, key]) => '<tr><th>' + label + '</th><td>' + (key === 'price_move' ? price : number)(first[key]) + '</td><td>' + (key === 'price_move' ? price : number)(second[key]) + '</td></tr>').join('') + '<tr><th>开始时间</th><td>' + esc(stamp(first.start_time)) + '</td><td>' + esc(stamp(second.start_time)) + '</td></tr><tr><th>结束时间</th><td>' + esc(stamp(first.end_time)) + '</td><td>' + esc(stamp(second.end_time)) + '</td></tr></tbody></table></div><p class="product-area-ratio">后段 / 前段面积比 <strong>' + number(value.area_ratio) + '</strong></p>';
  }

  function openStockRow(row) {
    if (row.dataset_id && context && Array.isArray(context.datasets) && context.datasets.some(dataset => dataset.id === row.dataset_id)) invoke('selectDataset', row.dataset_id);
    else invoke('loadStock', {symbol: row.symbol, name: row.name}, row.period || '30m');
  }
  function openWatch(symbol) {
    const row = context && Array.isArray(context.watchlist) && context.watchlist.find(item => item.symbol === symbol);
    if (row) openStockRow(row);
  }
  function renderWatch() {
    if(window.ChanWorkspace?.renderWatch(context))return;
    const rows = context && Array.isArray(context.watchlist) ? context.watchlist : [];
    $('productWatchCount').textContent = rows.length + ' 只';
    $('productWatchRows').innerHTML = rows.length ? '<div class="product-watch-list">' + rows.map(row => {
      const loaded = context && Array.isArray(context.datasets) ? context.datasets.filter(dataset => dataset.instrument_id === row.symbol) : [];
      const loadedPeriods = [...new Set(loaded.map(dataset => periods[dataset.timeframe]).filter(Boolean))];
      return '<article class="product-watch-row"><button class="product-watch-open" data-product-open-watch="' + esc(row.symbol) + '"><strong>' + esc(row.name || row.symbol) + '</strong><span>' + esc(row.symbol) + '</span><small>' + esc(loadedPeriods.length ? '已加载 ' + loadedPeriods.join('、') : '打开后读取现有缓存') + '</small></button><button class="product-watch-remove" data-product-remove-watch="' + esc(row.symbol) + '" aria-label="移出自选 ' + esc(row.name || row.symbol) + '">移出自选</button><button class="button" data-product-open-watch="' + esc(row.symbol) + '">分析 →</button></article>';
    }).join('') + '</div>' : '<div class="product-empty"><div class="product-empty-icon">' + icon('watch') + '</div><h3>' + (context ? '还没有自选证券' : '正在连接自选清单') + '</h3><p>搜索证券后加入自选，也可以在分析页使用“加自选”。</p><button class="button primary" data-product-action="search">添加证券</button></div>';
  }

  function persistLearning() {
    try { localStorage.setItem(learningStorageKey(), JSON.stringify(learning)); learningWarning = ''; return true; }
    catch { learningWarning = '浏览器未允许保存，当前记录仅保留在本页。'; return false; }
  }
  function saveLearningNote() {
    const input = $('productLearningNote'); if (!input) return;
    learning.notes[selectedTopic] = {text: input.value, updated_at: new Date().toISOString()}; learningDrafts.delete(selectedTopic);
    const saved = persistLearning(); renderLearning();
    const status = $('productLearningSaveStatus'); if (status) status.textContent = saved ? '学习记录已保存在当前浏览器。' : learningWarning;
  }
  function renderLearning() {
    if(window.ChanLearning)return;
    const matched = topics.filter(topic => !learningQuery || [topic.title, topic.intro, ...topic.paragraphs, ...topic.checks].join(' ').toLowerCase().includes(learningQuery));
    if (!topics.some(topic => topic.id === selectedTopic)) selectedTopic = topics[0].id;
    if (matched.length && !matched.some(topic => topic.id === selectedTopic)) selectedTopic = matched[0].id;
    $('productLearningProgress').textContent = '已学 ' + topics.filter(topic => learning.completed[topic.id]).length + ' / ' + topics.length;
    $('productTopicList').innerHTML = matched.length ? matched.map(topic => '<button data-product-topic="' + topic.id + '" class="' + (selectedTopic === topic.id ? 'active' : '') + '" ' + (selectedTopic === topic.id ? 'aria-current="true"' : '') + '><span>' + (learning.completed[topic.id] ? '✓' : String(topics.indexOf(topic) + 1).padStart(2, '0')) + '</span><strong>' + topic.title + '</strong></button>').join('') : '<p class="product-muted">没有匹配主题，可调整搜索词。</p>';
    const topic = topics.find(item => item.id === selectedTopic), note = learning.notes[selectedTopic], savedText = typeof note === 'string' ? note : note && note.text || '';
    const text = learningDrafts.has(selectedTopic) ? learningDrafts.get(selectedTopic) : savedText;
    $('productLesson').innerHTML = '<p class="product-eyebrow">主题 ' + String(topics.indexOf(topic) + 1).padStart(2, '0') + ' / 09</p><h2>' + topic.title + '</h2><p class="product-lesson-intro">' + topic.intro + '</p>' + topic.paragraphs.map(paragraph => '<p>' + paragraph + '</p>').join('') + '<h3>图上练习</h3><ul>' + topic.checks.map(check => '<li>' + check + '</li>').join('') + '</ul><button class="button" data-product-action="practice">打开分析页练习 →</button><div class="product-learning-record"><div class="product-section-heading"><h3>我的学习记录</h3><label class="product-check-label"><input id="productTopicCompleted" type="checkbox" ' + (learning.completed[selectedTopic] ? 'checked' : '') + '>已学此主题</label></div><label class="product-note-label" for="productLearningNote">学习笔记</label><textarea id="productLearningNote" rows="5" maxlength="4000" placeholder="写下自己的理解。">' + esc(text) + '</textarea><div class="product-learning-save-row"><button class="button primary" data-product-action="saveLearning">保存学习记录</button><span id="productLearningSaveStatus" class="product-muted" role="status">' + esc(learningWarning || (learningDrafts.has(selectedTopic) ? '未保存' : note && note.updated_at ? '保存于 ' + stamp(note.updated_at, null) : '暂无学习记录')) + '</span></div></div>';
    $('productLearningNote').addEventListener('input', event => { learningDrafts.set(selectedTopic, event.target.value); $('productLearningSaveStatus').textContent = '未保存'; });
    $('productTopicCompleted').addEventListener('change', event => { if (event.target.checked) learning.completed[selectedTopic] = new Date().toISOString(); else delete learning.completed[selectedTopic]; persistLearning(); renderLearning(); });
    const entries = Object.entries(glossary).map(([key, fallback]) => {
      const existing = window.ChanTerms && window.ChanTerms.get(key);
      return {key, title: existing && existing.title || fallback[0], summary: existing && existing.summary || fallback[1], reading: existing && existing.reading || ''};
    }).filter(term => !learningQuery || [term.title, term.summary, term.reading].join(' ').toLowerCase().includes(learningQuery));
    $('productGlossary').innerHTML = entries.length ? entries.map(term => '<details><summary>' + esc(term.title) + '</summary><p>' + esc(term.summary) + '</p>' + (term.reading ? '<p class="product-muted">' + esc(term.reading) + '</p>' : '') + '</details>').join('') : '<p class="product-muted">没有匹配术语。</p>';
  }

  function renderSettings() {
    const d = context && context.dataset;
    $('productDataCount').textContent = context ? (context.datasets || []).length + ' 份已加载数据' : '等待连接';
    $('productDataSource').textContent = d ? '当前：' + d.display_name + ' · ' + (periods[d.timeframe] || d.timeframe) + ' · ' + (d.synthetic ? '教学示例' : d.source || '来源未说明') : '导入、打开或备份数据。';
    $('productRuntimeInfo').innerHTML = d ? [['证券', d.display_name + ' · ' + d.instrument_id], ['K线周期', periods[d.timeframe] || d.timeframe], ['观察结构',operationLabel()], ['截至', stamp(context.step && context.step.as_of || context.clock)], ['数据来源', d.synthetic ? '教学示例' : d.source || '来源未说明'], ['已完成K线', context.step && Number.isInteger(context.step.count) ? context.step.count + ' 根K线' : '未知']].map(([label, value]) => '<dt>' + esc(label) + '</dt><dd>' + esc(value) + '</dd>').join('') : '<dt>工作台</dt><dd>正在准备</dd>';
    $('productConnectionStatus').textContent = context ? context.error ? '当前计算有缺口：' + context.error : context.loading ? '当前结构正在计算。' : '结构与条件均以行情、引擎版本和可知时点为准。' : '正在连接分析工作台…';
  }
  function renderTheme() {
    document.querySelectorAll('[data-product-theme]').forEach(button => button.setAttribute('aria-pressed', String(document.documentElement.dataset.theme === button.dataset.productTheme)));
  }
  function indicatorEnabled(kind) {
    const settings = context && context.indicators;
    if (!settings) return false;
    return ['ma', 'ema'].includes(kind) ? (settings[kind] || []).some(line => line.enabled) : !!settings[kind] && settings[kind].enabled && (kind !== 'macd' || !context.visual || context.visual.macd !== false);
  }
  async function toggleIndicator(kind) {
    if (!context || !context.indicators) return;
    const input = JSON.parse(JSON.stringify(context.indicators)), enabled = !indicatorEnabled(kind);
    if (['ma', 'ema'].includes(kind)) {
      const defaults = window.ChanTools && window.ChanTools.DEFAULT_SETTINGS[kind] || [];
      input[kind] = (input[kind].length ? input[kind] : defaults).map(line => ({...line, enabled}));
    } else input[kind].enabled = enabled;
    await invoke('setIndicators', input);
    if (kind === 'macd') await invoke('setVisualLayers', {macd: enabled});
  }
  function renderFullscreen() {
    const active = !!document.fullscreenElement || document.body.classList.contains('product-fullscreen');
    document.querySelectorAll('[data-product-action="fullscreen"]').forEach(button => { const span = button.querySelector('span'); if (span) span.textContent = active ? (button.closest('.product-chart-buttons') ? '退出' : '退出全屏') : '全屏'; button.setAttribute('aria-pressed', String(active));button.setAttribute('aria-label',active?'退出全屏':'全屏显示图表'); });
  }

  window.ChanProductUI = {mount, render: value => { if (!mounted) mount(); render(value); }, connect, disconnect: () => { if (typeof unsubscribe === 'function') unsubscribe(); unsubscribe = null; api = null; }};
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', mount, {once: true}); else mount();
})();

;
/* app/chan-mobile-ui.js */
(function(){
 'use strict';
 const $=id=>document.getElementById(id),narrow=matchMedia('(max-width:760px)');
 const placements=[];
 let workspace=null,mobile=false;
 function rememberPlacement(node,target){
  if(!node||!target)return;
  const marker=document.createComment('mobile module position');node.before(marker);placements.push({node,target,marker});
 }
 function breakpoint(){
  mobile=narrow.matches;
  for(const {node,target,marker}of placements){if(mobile)target.append(node);else marker.after(node);}
  document.body.classList.toggle('mobile-chart-workspace',mobile);
  if(mobile)$('productViewMenu').open=true;
  // Both reading sections stay visible on phones; desktop keeps its own tabs.
  $('productCurrentTab').click();
 }
 function init(){
  workspace=document.querySelector('#view-workbench .workspace');if(!workspace||!$('productOverview'))return;
  const chartControls=document.createElement('section');chartControls.id='mobileChartControls';chartControls.className='product-mobile-chart-controls';chartControls.setAttribute('aria-label','周期与结构图层');workspace.querySelector('.chart-panel').before(chartControls);
  const analysis=document.createElement('section');analysis.id='mobileAnalysisPanel';analysis.className='product-mobile-panel';analysis.setAttribute('aria-label','完整结构解读');analysis.innerHTML='<h2 class="product-mobile-heading">结构解读</h2>';workspace.append(analysis);
  const comparison=document.createElement('section');comparison.id='mobileComparisonPanel';comparison.className='product-mobile-panel';comparison.setAttribute('aria-label','多周期联动');workspace.append(comparison);
  const indicators=document.createElement('details');indicators.id='mobileIndicatorsPanel';indicators.className='product-mobile-panel';indicators.innerHTML='<summary>技术指标</summary><p>选择叠加指标，或调整计算周期。</p><button class="button" data-product-action="indicators">调整指标参数</button>';workspace.append(indicators);
  const tools=document.createElement('details');tools.id='mobileToolsPanel';tools.className='product-mobile-panel';tools.innerHTML='<summary>图表工具与数据</summary>';workspace.append(tools);
  rememberPlacement($('productOverview'),chartControls);rememberPlacement(workspace.querySelector('.product-primary-layers'),chartControls);
  rememberPlacement($('productSourceWarnings'),analysis);rememberPlacement($('productAnalysis'),analysis);
  rememberPlacement($('linkedPanel'),comparison);
  rememberPlacement(workspace.querySelector('.toolbar'),tools);rememberPlacement(workspace.querySelector('.chart-guide'),tools);rememberPlacement(workspace.querySelector('.workspace-bottom'),tools);
  rememberPlacement(workspace.querySelector('.product-indicator-shortcuts'),indicators);
  workspace.querySelector('.chart-panel').id='mobileChartPanel';
  document.addEventListener('click',event=>{
   if(!mobile||!(event.target instanceof Element))return;
   const target=event.target.closest('[data-mobile-target]');
   if(target){const panel=$(target.dataset.mobileTarget==='tools'?'mobileToolsPanel':'mobileIndicatorsPanel');panel.open=true;panel.scrollIntoView({block:'start',behavior:'instant'});return;}
   if(event.target.closest('[data-product-tool],[data-product-inspect-kind],[data-product-focus-divergence],[data-product-focus-comparison],[data-product-locate-signal]'))requestAnimationFrame(()=>$('mobileChartPanel').scrollIntoView({block:'start',behavior:'instant'}));
  },true);
  narrow.addEventListener('change',breakpoint);breakpoint();
 }
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',init,{once:true});else init();
})();

;
/* app/chan-layout.js */
(function () {
  'use strict';
  const $ = id => document.getElementById(id);
  const paths = {
    back:'<path d="m15 5-7 7 7 7"/>',
    search:'<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5"/>',
    tools:'<path d="M4 6h16M4 12h16M4 18h16"/><circle cx="8" cy="6" r="2"/><circle cx="16" cy="12" r="2"/><circle cx="10" cy="18" r="2"/>',
    reset:'<path d="M4 8a8 8 0 1 1 0 8M4 3v5h5"/>'
  };
  const icon = key => '<svg viewBox="0 0 24 24" aria-hidden="true">'+paths[key]+'</svg>';
  let api, searchCore, searchDialog, searchBox, searchHome, searchSymbol, searchReturnFocus, searchFrame = 0, closingSearch = false;
  function fitSearch() {
    const viewport = window.visualViewport, width = viewport?.width || innerWidth, height = viewport?.height || innerHeight;
    const gap = width <= 760 ? 12 : Math.min(64, height * .1);
    searchDialog.style.setProperty('--search-top', ((viewport?.offsetTop || 0) + gap) + 'px');
    searchDialog.style.setProperty('--search-center', ((viewport?.offsetLeft || 0) + width / 2) + 'px');
    searchDialog.style.setProperty('--search-width', Math.max(0, width - 24) + 'px');
    searchDialog.style.setProperty('--search-height', Math.max(0, height - gap - 12) + 'px');
  }
  function queueSearchFit() {
    if (!searchDialog?.open || searchFrame) return;
    searchFrame = requestAnimationFrame(() => { searchFrame = 0; if (searchDialog.open) fitSearch(); });
  }
  function closeSearch() {
    if (!searchDialog?.open) return;
    closingSearch = true;
    searchDialog.close();
    cancelAnimationFrame(searchFrame); searchFrame = 0;
    if (searchBox && searchHome?.parentNode) searchHome.after(searchBox);
    document.body.classList.remove('compact-search-open');
    const targets = [searchReturnFocus?.matches('button,a,summary,[tabindex]') ? searchReturnFocus : null, $('productCompactSearch'), document.querySelector('.view.active [data-product-action="search"]'), document.querySelector('#productAccountMenu>summary')];
    targets.find(node => node?.getClientRects().length)?.focus({preventScroll:true});
    queueMicrotask(() => { closingSearch = false; });
  }
  function openSearch() {
    if (closingSearch) return;
    if (searchDialog?.open) { searchCore(); return; }
    searchBox=$('productSearchInput')?.closest('.product-search');
    if (!api || !searchBox) return;
    searchReturnFocus = document.activeElement;
    window.ChanTerms?.close();
    if (!searchDialog) {
      searchDialog=document.createElement('dialog');searchDialog.id='productCompactSearchDialog';searchDialog.className='product-compact-search';searchDialog.setAttribute('aria-label','搜索证券');
      searchDialog.innerHTML='<div class="product-compact-search-heading"><strong>搜索证券</strong><button class="text-button" aria-label="关闭搜索">完成</button></div><div data-search-body></div>';
      document.body.append(searchDialog);
      window.visualViewport?.addEventListener('resize', queueSearchFit);
      window.visualViewport?.addEventListener('scroll', queueSearchFit);
      window.addEventListener('resize', queueSearchFit);
      searchDialog.querySelector('button').onclick=closeSearch;
      searchDialog.addEventListener('cancel',event=>{event.preventDefault();closeSearch();});
      searchDialog.addEventListener('keydown',event=>{if(event.key==='Escape'){event.preventDefault();event.stopImmediatePropagation();closeSearch();}},true);
      searchDialog.addEventListener('click',event=>{if(event.target===searchDialog||event.target.closest('#productSearchResults [role=option]'))closeSearch();});
    }
    if (!searchHome) {searchHome=document.createComment('inline stock search');searchBox.before(searchHome);}
    searchSymbol=api.context()?.dataset.id;
    searchDialog.querySelector('[data-search-body]').append(searchBox);document.body.classList.add('compact-search-open');fitSearch();searchDialog.showModal();searchCore();queueSearchFit();
  }
  function render(context) {
    const d=context?.dataset;
    $('productSecurityTitle').textContent=d?(d.synthetic?'教学示例':d.instrument_id.replace(/\.(SH|SZ|BJ)$/,'')):'选择证券';
    $('productSecurityTitle').title=d?.instrument_id||'';
    const level=document.querySelector('.product-overview-main .product-eyebrow');if(level)level.textContent=window.ChanSignalExplanation.scopeLabel(context?.snapshot||{recursive_structure:{minimum_resolution:context?.structureScope==='primary_model'?d?.timeframe:'30m'}},context?.centerLevel??0);
    if(searchDialog?.open&&((searchSymbol!==undefined&&d?.id!==searchSymbol)||$('productSearchPanel')?.hidden))closeSearch();
  }
  function mount() {
    const heading=document.querySelector('.workspace-heading');
    if(!heading||!$('productOverview')||!window.ChanApp)return;
    api=window.ChanApp;searchCore=api.openSearch;api.openSearch=openSearch;document.body.classList.add('chan-reference-layout');
    const title=document.createElement('div');title.id='productSecurityTitle';title.className='product-security-title';$('datasetName').after(title);
    const left=document.createElement('div');left.className='product-security-navigation';left.innerHTML='<button class="button" data-layout-back aria-label="返回自选">'+icon('back')+'</button><button class="button" id="productCompactSearch" aria-label="搜索证券" aria-haspopup="dialog" aria-controls="productCompactSearchDialog">'+icon('search')+'</button>';heading.prepend(left);
    left.querySelector('[data-layout-back]').onclick=()=>api.navigate('watch');$('productCompactSearch').onclick=openSearch;
    const actions=heading.querySelector('.workspace-actions'),share=actions.querySelector('[data-product-action=share]');actions.prepend(share);
    const notes=actions.querySelector('[data-product-action=notes]');$('productViewMenu').querySelector('.view-actions').append(notes);
    const overview=$('productOverview'),lead=document.createElement('div');lead.className='product-ladder-lead';lead.append($('productOverallStatus'),overview.querySelector('.product-overview-main'));
    const ladderHeading=overview.querySelector('.product-ladder-heading');ladderHeading.querySelector('strong').replaceWith(lead);
    const layers=document.querySelector('.product-primary-layers'),more=layers.querySelector('.product-layer-more');more.querySelector('summary').textContent='更多';more.querySelector('summary').setAttribute('aria-label','更多图层');
    more.querySelector('.tool-popover').prepend(layers.querySelector('[data-product-visual=divergence]'));
    const signal=layers.querySelector('[data-product-visual=signals]');signal.textContent='信号';signal.setAttribute('aria-label','显示买卖点');
    const tools=document.createElement('button');tools.className='product-quick-tools';tools.dataset.mobileTarget='tools';tools.setAttribute('aria-label','图表工具');tools.innerHTML=icon('tools');layers.append(tools);
    tools.onclick=()=>{if(innerWidth>760){$('productViewMenu').open=!$('productViewMenu').open;if($('productViewMenu').open)$('productViewMenu').querySelector('button')?.focus();}};
    const chartPanel=document.querySelector('.workspace .chart-panel'),footer=document.createElement('div');footer.className='product-chart-footer';
    const row=document.createElement('div');row.className='product-chart-footer-controls';row.append(chartPanel.querySelector('.product-chart-buttons'));
    const buttons=row.querySelectorAll('.product-chart-buttons>button');buttons[0].textContent='−';buttons[1].textContent='+';buttons[2].innerHTML=icon('reset');buttons.forEach(button=>button.title=button.getAttribute('aria-label')||'全屏');
    chartPanel.querySelector('.product-chart-navigation').remove();
    footer.append(row,$('datasetKicker'));
    $('chartReadout').after(footer);chartPanel.querySelector('.chart-heading').prepend($('chartPrice'));
    const readout=$('chartReadout'),observeReadout=()=>{readout.hidden=!readout.textContent||readout.textContent.startsWith('截至 ');};new MutationObserver(observeReadout).observe(readout,{childList:true,subtree:true,characterData:true});observeReadout();
    document.addEventListener('keydown',event=>{if(innerWidth<=760&&$('view-workbench').classList.contains('active')&&(event.metaKey||event.ctrlKey)&&event.key.toLowerCase()==='k'){event.preventDefault();event.stopImmediatePropagation();openSearch();}},true);
    window.addEventListener('hashchange',closeSearch);api.subscribe(render);
  }
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',mount,{once:true});else mount();
})();

;
/* app/chan-workspace-core.js */
(function () {
  'use strict';
  const browser = typeof window === 'undefined' ? null : window;
  const tools = () => browser?.ChanTools || (typeof require === 'function' ? require('./chan-tools-core.js') : null);
  const core = () => browser?.ChanCore || (typeof require === 'function' ? require('./workspace-core.js') : null);
  const DEFAULT_GROUP = 'default', KEY = 'product-workspace-v2';
  const VISUAL = Object.freeze({moves: true, signals: true, divergence: true, pivotLevels: false, volume: true, macd: true});
  const DISPLAY = Object.freeze({precision: 'auto', detail: 'professional', paneRatios: Object.freeze({price: 0.68, volume: 0.12, macd: 0.20})});
  const LIMITS = Object.freeze({watchlist: 300, groups: 30, presets: 20, label: 40, name: 100});
  const clone = value => typeof structuredClone === 'function' ? structuredClone(value) : JSON.parse(JSON.stringify(value));
  const own = (value, key, fallback) => Object.hasOwn(value, key) ? value[key] : fallback;
  function object(value, fields, label) {
    if (!value || typeof value !== 'object' || Array.isArray(value) || Object.keys(value).some(key => !fields.includes(key))) throw new TypeError(label + '格式或字段无效。');
    return value;
  }
  function label(value, max = LIMITS.label, name = '名称') {
    if (typeof value !== 'string' || !value.trim() || value.length > max || /[<>\x00-\x1f\x7f-\x9f\u202a-\u202e\u2066-\u2069]/.test(value)) throw new TypeError(name + '须为1—' + max + '字的普通文本。');
    return value.trim();
  }
  function id(value, name) {
    if (typeof value !== 'string' || !/^[\w-]{1,64}$/.test(value) || ['__proto__', 'constructor', 'prototype'].includes(value)) throw new TypeError(name + '标识无效。');
    return value;
  }
  function stock(value, legacy = false) {
    if (legacy) {
      if (!value || typeof value !== 'object' || Array.isArray(value)) throw new TypeError('自选记录格式无效。');
    } else object(value, ['symbol', 'name', 'dataset_id', 'group_id', 'pinned', 'order'], '自选记录');
    const symbol = label(own(value, 'symbol', legacy ? value.instrument_id : ''), 64, '证券代码');
    const result = {symbol, name: label(own(value, 'name', legacy ? value.display_name || symbol : symbol), LIMITS.name, '证券名称')};
    const datasetId = value.dataset_id ?? (legacy ? value.id : undefined);
    if (datasetId !== undefined && datasetId !== '') {
      // IDs are opaque source identities. Dots, colons and Unicode are valid
      // historical values; never reinterpret them as paths or CSS selectors.
      if (typeof datasetId !== 'string' || !datasetId.trim() || datasetId.length > 90 || /[<>\x00-\x1f\x7f-\x9f\u202a-\u202e\u2066-\u2069]/.test(datasetId)) throw new TypeError('自选数据集标识须为1—90字的安全文本。');
      result.dataset_id = datasetId;
    }
    return result;
  }
  function normalizeGroups(value = [{id: DEFAULT_GROUP, name: '未分组'}]) {
    if (!Array.isArray(value) || value.length > LIMITS.groups) throw new TypeError('分组最多30个。');
    const seen = new Set(), names = new Set(), result = value.map(row => {
      object(row, ['id', 'name'], '分组');
      const result = {id: id(row.id, '分组'), name: label(row.name, LIMITS.label, '分组名称')};
      if (seen.has(result.id) || names.has(result.name)) throw new TypeError('分组标识或名称不能重复。');
      seen.add(result.id); names.add(result.name); return result;
    });
    if (!seen.has(DEFAULT_GROUP)) {
      if (result.length === LIMITS.groups || names.has('未分组')) throw new TypeError('分组须保留“未分组”的默认分组。');
      result.unshift({id: DEFAULT_GROUP, name: '未分组'});
    }
    return result;
  }
  function normalizeWatchlist(value = [], groups = normalizeGroups(), options = {}) {
    if (!Array.isArray(value) || value.length > LIMITS.watchlist) throw new TypeError('自选清单最多300条。');
    const seen = new Set(), positions = new Set(), groupIds = new Set(groups.map(group => group.id)), result = [];
    value.forEach((row, index) => {
      const base = stock(row, options.legacy === true);
      if (seen.has(base.symbol)) {
        if (options.legacy === true) return;
        throw new TypeError('自选证券代码不能重复。');
      }
      seen.add(base.symbol);
      const groupId = options.legacy ? DEFAULT_GROUP : own(row, 'group_id', DEFAULT_GROUP), pinned = options.legacy ? false : own(row, 'pinned', false), order = options.legacy ? index : own(row, 'order', index);
      if (!groupIds.has(groupId)) throw new TypeError('自选证券的分组不存在。');
      if (typeof pinned !== 'boolean') throw new TypeError('置顶设置须为布尔值。');
      if (!Number.isInteger(order) || order < 0 || order >= LIMITS.watchlist || positions.has(order)) throw new TypeError('自选顺序须为0—299且不重复的整数。');
      positions.add(order); result.push({...base, group_id: groupId, pinned, order});
    });
    return result.sort((a, b) => a.order - b.order).map((row, index) => ({...row, order: index}));
  }
  function normalizeDisplay(value = {}) {
    object(value, ['precision', 'detail', 'paneRatios'], '图表显示');
    if (browser?.ChanDisplay?.normalize) return browser.ChanDisplay.normalize(value);
    const precision = own(value, 'precision', DISPLAY.precision), detail = own(value, 'detail', DISPLAY.detail);
    if (precision !== 'auto' && (!Number.isInteger(precision) || precision < 0 || precision > 8)) throw new TypeError('价格精度须为自动或0—8位。');
    if (!['simple', 'professional'].includes(detail)) throw new TypeError('详情模式须为简明或专业。');
    const ratio = own(value, 'paneRatios', DISPLAY.paneRatios); object(ratio, ['price', 'volume', 'macd'], '面板比例');
    const values = ['price', 'volume', 'macd'].map(key => own(ratio, key, DISPLAY.paneRatios[key]));
    if (values.some(value => typeof value !== 'number' || !Number.isFinite(value) || value <= 0 || value > 1e6)) throw new TypeError('面板比例须为大于0的有限数值。');
    const sum = values.reduce((a, b) => a + b, 0);
    return {precision, detail, paneRatios: Object.fromEntries(['price', 'volume', 'macd'].map((key, index) => [key, values[index] / sum]))};
  }
  function normalizePreferences(value = {}) {
    object(value, ['visual', 'indicators', 'display'], '偏好');
    const source = own(value, 'visual', {}); object(source, Object.keys(VISUAL), '图层');
    const visual = {...VISUAL};
    for (const key of Object.keys(source)) {
      if (typeof source[key] !== 'boolean') throw new TypeError('图层开关须为布尔值。');
      visual[key] = source[key];
    }
    const defaults = {ema: [{period: 12, enabled: false}, {period: 26, enabled: false}], boll: {enabled: false}};
    if (!tools()?.normalizeSettings) throw new Error('指标设置校验组件尚未就绪。');
    return {visual, indicators: tools().normalizeSettings(own(value, 'indicators', defaults)), display: normalizeDisplay(own(value, 'display', {}))};
  }
  function normalizePresets(value = []) {
    if (!Array.isArray(value) || value.length > LIMITS.presets) throw new TypeError('最多保存20个显示方案。');
    const seen = new Set(), names = new Set();
    return value.map(row => {
      object(row, ['id', 'name', 'preferences'], '显示方案');
      if (!Object.hasOwn(row, 'preferences')) throw new TypeError('显示方案缺少偏好内容。');
      const result = {id: id(row.id, '方案'), name: label(row.name, LIMITS.label, '方案名称'), preferences: normalizePreferences(row.preferences)};
      if (seen.has(result.id) || names.has(result.name)) throw new TypeError('方案标识或名称不能重复。');
      seen.add(result.id); names.add(result.name); return result;
    });
  }
  function normalizeWorkspace(value = {}, options = {}) {
    object(value, ['watchlist', 'groups', 'preferences', 'presets', 'learning'], '工作区');
    const groups = normalizeGroups(own(value, 'groups', undefined));
    const learning = own(value, 'learning', null);
    if (learning !== null && typeof options.validateLearning !== 'function') throw new TypeError('学习记录校验组件尚未就绪。');
    return {watchlist: normalizeWatchlist(own(value, 'watchlist', []), groups), groups,
      preferences: normalizePreferences(own(value, 'preferences', {})), presets: normalizePresets(own(value, 'presets', [])),
      learning: learning === null ? null : clone(options.validateLearning(learning))};
  }
  function migrate(watchlist, settings, options = {}) {
    const groups = normalizeGroups(), value = settings == null ? {} : object(settings, ['visual', 'indicators', 'display'], '旧偏好');
    return normalizeWorkspace({watchlist: normalizeWatchlist(watchlist == null ? [] : watchlist, groups, {legacy: true}), groups, preferences: value}, options);
  }
  function baseWatchlist(value) { return value.map(row => stock(row)); }
  function sortedWatchlist(value, groupId = null) {
    return value.filter(row => !groupId || row.group_id === groupId).slice().sort((a, b) => Number(b.pinned) - Number(a.pinned) || a.order - b.order);
  }
  function mergeWatchlist(value, incoming, groups = normalizeGroups()) {
    const rows = normalizeWatchlist(incoming, normalizeGroups(), {legacy: true}), known = new Map(value.map(row => [row.symbol, row]));
    const existing = value.filter(row => rows.some(item => item.symbol === row.symbol)).sort((a, b) => a.order - b.order);
    const order = new Map(existing.map((row, index) => [row.symbol, index]));
    return normalizeWatchlist(rows.map(row => ({...row, group_id: known.get(row.symbol)?.group_id || DEFAULT_GROUP,
      pinned: known.get(row.symbol)?.pinned || false, order: order.has(row.symbol) ? order.get(row.symbol) : order.size + rows.filter(item => !known.has(item.symbol)).findIndex(item => item.symbol === row.symbol)})), groups);
  }
  function adjacent(value, symbol, delta, options = {}) {
    if (![-1, 1].includes(delta)) throw new TypeError('相邻方向须为-1或1。');
    const rows = sortedWatchlist(value, options.group_id || null), index = rows.findIndex(row => row.symbol === symbol);
    if (!rows.length || rows.length < 2 || index < 0) return null;
    const next = index + delta;
    if (options.wrap === false && (next < 0 || next >= rows.length)) return null;
    return clone(rows[(next + rows.length) % rows.length]);
  }
  function assertSize(value, max = core()?.MAX_FILE || 20 * 1024 * 1024) {
    let text;
    try { text = JSON.stringify(value); } catch { throw new TypeError('备份包含无法序列化的内容。'); }
    if (typeof text !== 'string' || new TextEncoder().encode(text).length > max) throw new RangeError('完整工作区超过20MB导入上限，请先分开备份数据。');
    return value;
  }
  function exportMetadata(value) {
    const result = {};
    if (Object.hasOwn(value, 'required_features')) {
      const features=value.required_features;
      if(!Array.isArray(features)||features.some(name=>!['local_note_anchors_v1','observation_scopes_v1'].includes(name))||new Set(features).size!==features.length)throw new TypeError('此备份需要当前工作台尚未支持的功能，原工作区未修改。');
      result.required_features=features.slice();
    }
    if (Object.hasOwn(value, 'product_version')) {
      const text = value.product_version;
      const version = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-((?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*))?(?:\+([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$/;
      if (typeof text !== 'string' || text.length > 100 || !version.test(text)) throw new TypeError('备份产品版本须为有效的SemVer文本。');
      result.product_version = text;
    }
    if (Object.hasOwn(value, 'exported_at')) {
      const text = value.exported_at, match = typeof text === 'string' && /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d{1,6})?(Z|[+-]\d{2}:\d{2})$/.exec(text);
      if (!match) throw new TypeError('备份导出时间须为含时区的有效ISO日期时间。');
      const [year, month, day, hour, minute, second] = match.slice(1, 7).map(Number), calendar = new Date(0);
      calendar.setUTCFullYear(year, month - 1, day); calendar.setUTCHours(0, 0, 0, 0);
      const zone = match[7];
      if (year < 1 || calendar.getUTCFullYear() !== year || calendar.getUTCMonth() !== month - 1 || calendar.getUTCDate() !== day || hour > 23 || minute > 59 || second > 59 || zone !== 'Z' && (Number(zone.slice(1, 3)) > 23 || Number(zone.slice(4)) > 59) || !Number.isFinite(Date.parse(text))) throw new TypeError('备份导出时间包含无效日期、时间或时区。');
      result.exported_at = text;
    }
    return result;
  }
  function prepareImport(value, options = {}) {
    assertSize(value); const C = options.core || core();
    if (!C?.sanitizeProject) throw new Error('项目校验组件尚未就绪。');
    if (value && Object.hasOwn(value, 'format')) {
      object(value, ['format', 'version', 'project', 'workspace', 'product_version', 'exported_at', 'required_features'], '工作区备份');
      if (value.format !== 'chanlun.workspace' || value.version !== 2) throw new TypeError('不支持此工作区备份格式或版本。原工作区未修改。');
      const metadata = exportMetadata(value);
      const workspace = normalizeWorkspace(value.workspace, options);
      return {legacy: false, project: C.sanitizeProject(value.project), workspace, ...metadata,
        scope: '数据、图表笔记与看图位置、自选分组和顺序、显示及指标偏好、显示方案' + (workspace.learning === null ? '；此文件未包含学习记录，保留当前学习记录' : '、学习进度与笔记')};
    }
    return {legacy: true, project: C.sanitizeProject(value), workspace: null, scope: '旧项目：数据、图表笔记与看图位置；自选、偏好和学习记录保留当前值'};
  }
  function createEnvelope(project, workspace, options = {}) {
    const prepared = prepareImport({format: 'chanlun.workspace', version: 2, project, workspace}, options);
    return assertSize({format: 'chanlun.workspace', version: 2, project: prepared.project, workspace: prepared.workspace,
      ...((prepared.project.notes.some(note=>note.anchor)||prepared.project.view.structure_scope==='primary_model')?{required_features:[...(prepared.project.notes.some(note=>note.anchor)?['local_note_anchors_v1']:[]),...(prepared.project.view.structure_scope==='primary_model'?['observation_scopes_v1']:[])]}:{})});
  }
  const API = {KEY, DEFAULT_GROUP, VISUAL, DISPLAY, LIMITS, clone, label, stock, normalizeGroups, normalizeWatchlist, normalizeDisplay, normalizePreferences, normalizePresets, normalizeWorkspace,
    migrate, baseWatchlist, sortedWatchlist, mergeWatchlist, adjacent, assertSize, exportMetadata, prepareImport, createEnvelope};
  if (typeof module !== 'undefined' && module.exports) module.exports = API;
  if (browser) browser.ChanWorkspaceCore = API;
})();

;
/* app/chan-workspace-experience.js */
(function () {
  'use strict';
  const host = typeof window === 'undefined' ? null : window;
  const Core = host?.ChanWorkspaceCore || (typeof require === 'function' ? require('./chan-workspace-core.js') : null);
  const LEGACY_WATCH = 'product-watchlist-v1', LEGACY_SETTINGS = 'product-settings-v1';
  const esc = value => String(value ?? '').replace(/[&<>"']/g, ch => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'}[ch]));
  const signature = value => JSON.stringify(value);
  function createController(options) {
    const W = options.workbench, A = options.app, L = options.learning, doc = options.document ?? host?.document, win = options.window ?? host;
    const C = options.core || win?.ChanCore || (typeof require === 'function' ? require('./workspace-core.js') : null);
    if (!W?.readLocal || !W?.writeLocal || !A) throw new Error('工作区尚未连接。');
    const validateLearning = value => { if (!L?.validateState) throw new Error('学习记录组件尚未就绪。'); return L.validateState(value); };
    const validation = {core: C, validateLearning};
    let state = Core.normalizeWorkspace(), initialized = false, busy = false, context = null, queue = Promise.resolve();
    let expectedWatch = null, expectedSettings = null, settingsBaseline = null, filterGroup = '', filterText = '', watchStatus = '', destroyed = false;
    const cleanWatch = value => Core.baseWatchlist(Core.normalizeWatchlist(value || [], Core.normalizeGroups(), {legacy: true}));
    const watchSignature = value => signature(cleanWatch(value).sort((a, b) => a.symbol.localeCompare(b.symbol)));
    const readSettings = value => Core.normalizePreferences({visual: value?.visual || state.preferences.visual, indicators: value?.indicators || state.preferences.indicators,
      display: A.getDisplaySettings?.() || W.getDisplaySettings?.() || state.preferences.display});
    const notify = message => (A.toast || W.toast)?.(message);
    function enqueue(task) {
      const next = queue.then(() => ready).then(task); queue = next.catch(() => {}); return next;
    }
    function exportState() {
      if (!initialized) throw new Error('工作区偏好正在读取，请稍后重试。');
      return Core.normalizeWorkspace({...state, learning: L?.exportState ? L.exportState() : state.learning}, validation);
    }
    function getPresets() {
      const base = Core.normalizePreferences(), clean = Core.normalizePreferences({...base, display: {precision: 'auto', detail: 'simple', paneRatios: {price: 0.76, volume: 0.10, macd: 0.14}},
        visual: {...base.visual, moves: false, divergence: false, pivotLevels: false}});
      const structure = Core.normalizePreferences({...base, visual: {...base.visual, pivotLevels: true}, display: {precision: 'auto', detail: 'professional', paneRatios: {price: 0.68, volume: 0.12, macd: 0.20}}});
      return [{id: 'builtin-simple', name: '简明看图', preferences: clean, builtin: true},
        {id: 'builtin-structure', name: '结构与依据', preferences: structure, builtin: true},
        {id: 'builtin-price', name: '主图优先', preferences: Core.normalizePreferences({...base, display: {precision: 'auto', detail: 'professional', paneRatios: {price: 0.82, volume: 0.08, macd: 0.10}}}), builtin: true},
        ...Core.clone(state.presets).map(row => ({...row, builtin: false}))];
    }
    async function applyRuntime(value) {
      const records = Core.baseWatchlist(Core.sortedWatchlist(value.watchlist));
      expectedWatch = watchSignature(records); expectedSettings = signature(value.preferences);
      if (A.replaceWatchlist) await A.replaceWatchlist(records);
      await A.setVisualLayers?.(value.preferences.visual);
      await A.setIndicators?.(value.preferences.indicators);
      if (A.setDisplaySettings) await A.setDisplaySettings(value.preferences.display);
      else await W.setDisplaySettings?.(value.preferences.display);
      settingsBaseline = signature(value.preferences);
    }
    async function commit(next, hooks = {}) {
      const normalized = Core.normalizeWorkspace(next, validation), previous = exportState();
      if (hooks.applyProject && typeof hooks.rollbackProject !== 'function') throw new Error('项目导入必须提供恢复旧项目的接口。');
      const project = hooks.applyProject ? C.sanitizeProject(hooks.project) : null;
      const keys = [Core.KEY, LEGACY_WATCH, LEGACY_SETTINGS], originals = await Promise.all(keys.map(key => W.readLocal(key)));
      const learningBefore = L?.exportState ? L.exportState() : null;
      let projectAttempted = false, learningAttempted = false;
      busy = true;
      try {
        await W.writeLocal(Core.KEY, normalized);
        await W.writeLocal(LEGACY_WATCH, Core.baseWatchlist(Core.sortedWatchlist(normalized.watchlist)));
        await W.writeLocal(LEGACY_SETTINGS, normalized.preferences);
        if (hooks.applyProject) { projectAttempted = true; await hooks.applyProject(project); }
        if (normalized.learning !== null && L?.importState && hooks.includeLearning) { learningAttempted = true; await L.importState(normalized.learning); }
        await applyRuntime(normalized);
        state = normalized; watchStatus = ''; return exportState();
      } catch (error) {
        const recovery = [];
        if (projectAttempted) try { await hooks.rollbackProject(); } catch (failure) { recovery.push('项目：' + failure.message); }
        if (learningAttempted && learningBefore !== null) try { await L.importState(learningBefore); } catch (failure) { recovery.push('学习记录：' + failure.message); }
        try { await applyRuntime(previous); } catch (failure) { recovery.push('显示/自选：' + failure.message); }
        for (let i = 0; i < keys.length; i++) try { await W.writeLocal(keys[i], originals[i]); } catch (failure) { recovery.push('本机保存：' + failure.message); }
        state = previous;
        throw new Error(error.message + (recovery.length ? ' 部分恢复未完成，请保留原备份并重试：' + recovery.join('；') : ' 已恢复导入前的工作区。'));
      } finally { busy = false; renderAll(); }
    }
    function changed(next) { return commit({...next, learning: L?.exportState ? L.exportState() : next.learning}); }
    async function hydrate() {
      await A.preferencesReady;
      const [saved, legacyWatch, legacySettings] = await Promise.all([W.readLocal(Core.KEY), W.readLocal(LEGACY_WATCH), W.readLocal(LEGACY_SETTINGS)]);
      if (saved != null) {
        state = Core.normalizeWorkspace(saved, validation);
        if (Array.isArray(legacyWatch)) state.watchlist = Core.mergeWatchlist(state.watchlist, legacyWatch, state.groups);
        if (legacySettings) state.preferences = Core.normalizePreferences({...state.preferences, ...legacySettings});
      } else state = Core.migrate(legacyWatch, legacySettings, validation);
      if (L?.exportState) state.learning = L.exportState();
      // Persisted records are authoritative during startup. The product runtime
      // publishes an empty list before its own asynchronous restore completes.
      busy = true;
      try { await applyRuntime(state); } finally { busy = false; }
      initialized = true; context = A.context?.() || W.context?.() || context; renderAll(); return exportState();
    }
    const ready = hydrate().catch(error => { watchStatus = '本机工作区读取未完成：' + error.message; renderAll(); throw error; });
    // Keep rejection visible to callers without producing an unhandled promise
    // while the application's own startup is still pending.
    ready.catch(error => notify(error.message));
    function synchronize(value) {
      context = value || context;
      if (!initialized || busy || !value || destroyed) return;
      let next = state, update = false;
      try {
        const source = watchSignature(value.watchlist);
        if (expectedWatch !== null) { if (source === expectedWatch) expectedWatch = null; }
        else {
          const merged = Core.mergeWatchlist(state.watchlist, value.watchlist || [], state.groups);
          if (signature(merged) !== signature(state.watchlist)) { next = {...next, watchlist: merged}; update = true; }
        }
        const settings = readSettings(value), sig = signature(settings);
        if (expectedSettings !== null) { if (sig === expectedSettings) { expectedSettings = null; settingsBaseline = sig; } }
        else if (sig !== settingsBaseline) { next = {...next, preferences: settings}; settingsBaseline = sig; update = true; }
        if (update) {
          state = next; const snapshot = exportState();
          queue = queue.then(() => W.writeLocal(Core.KEY, snapshot)).catch(error => { watchStatus = '偏好保存未完成：' + error.message; notify(watchStatus); });
        }
      } catch (error) { watchStatus = error.message; }
    }
    function setWatch(symbol, partial) {
      return enqueue(async () => {
        if (!partial || typeof partial !== 'object' || Object.keys(partial).some(key => !['group_id', 'pinned'].includes(key))) throw new Error('自选组织设置无效。');
        const rows = state.watchlist.map(row => row.symbol === symbol ? {...row, ...partial} : row);
        if (!rows.some(row => row.symbol === symbol)) throw new Error('该证券已不在自选清单。');
        return changed({...state, watchlist: rows});
      });
    }
    function moveWatch(symbol, delta) {
      return enqueue(async () => {
        if (![-1, 1].includes(delta)) throw new Error('顺序方向无效。');
        const target = state.watchlist.find(row => row.symbol === symbol);
        if (!target) throw new Error('该证券已不在自选清单。');
        const visible = Core.sortedWatchlist(state.watchlist, target.group_id).filter(row => row.pinned === target.pinned), at = visible.findIndex(row => row.symbol === symbol), adjacent = visible[at + delta];
        if (!adjacent) return exportState();
        return changed({...state, watchlist: state.watchlist.map(row => row.symbol === symbol ? {...row, order: adjacent.order} : row.symbol === adjacent.symbol ? {...row, order: target.order} : row)});
      });
    }
    function addGroup(name) {
      return enqueue(async () => {
        const id = 'group-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 7), group = {id, name: Core.label(name)};
        const result = await changed({...state, groups: [...state.groups, group]}); return {group, state: result};
      });
    }
    function renameGroup(groupId, name) { return enqueue(() => { if (!state.groups.some(group => group.id === groupId)) throw new Error('分组已不存在。'); return changed({...state, groups: state.groups.map(group => group.id === groupId ? {...group, name: Core.label(name)} : group)}); }); }
    function deleteGroup(groupId) {
      return enqueue(() => {
        if (groupId === Core.DEFAULT_GROUP) throw new Error('默认分组需要保留。');
        if (!state.groups.some(group => group.id === groupId)) throw new Error('分组已不存在。');
        return changed({...state, groups: state.groups.filter(group => group.id !== groupId), watchlist: state.watchlist.map(row => row.group_id === groupId ? {...row, group_id: Core.DEFAULT_GROUP} : row)});
      });
    }
    function adjacentWatch(delta, options = {}) {
      const active = A.context?.() || W.context?.() || context;
      return Core.adjacent(state.watchlist, active?.dataset?.instrument_id, delta, {group_id: options.group_id || filterGroup || null, wrap: false});
    }
    async function openWatch(symbol) {
      await ready; const row = state.watchlist.find(row => row.symbol === symbol);
      if (!row) throw new Error('该证券已不在自选清单。');
      const active = A.context?.() || W.context?.() || context, period = active?.dataset?.timeframe || '30m';
      if (!['30m', '60m', '1d', '1w'].includes(period)) throw new Error('当前周期不支持连续浏览，请先选择30分钟、60分钟、日线或周线。');
      return A.loadStock(Core.stock(row), period);
    }
    function navigateAdjacent(delta, options) { const row = adjacentWatch(delta, options); return row ? openWatch(row.symbol) : Promise.resolve(null); }
    function savePreset(name) {
      return enqueue(async () => {
        const cleanName = Core.label(name, Core.LIMITS.label, '方案名称'), old = state.presets.find(preset => preset.name === cleanName);
        const active = A.context?.() || context, preferences = readSettings(active), preset = {id: old?.id || 'preset-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 7), name: cleanName, preferences};
        await changed({...state, preferences, presets: old ? state.presets.map(row => row.id === old.id ? preset : row) : [...state.presets, preset]});
        return Core.clone(preset);
      });
    }
    function applyPreset(presetId) { return enqueue(() => { const preset = getPresets().find(row => row.id === presetId); if (!preset) throw new Error('显示方案不存在。'); return changed({...state, preferences: preset.preferences}); }); }
    function deletePreset(presetId) { return enqueue(() => { if (!state.presets.some(row => row.id === presetId)) throw new Error('该显示方案不可删除或已不存在。'); return changed({...state, presets: state.presets.filter(row => row.id !== presetId)}); }); }
    function importState(value, hooks = {}) {
      return enqueue(() => {
        const prepared = value?.format ? Core.prepareImport(value, validation) : value?.project && typeof value.legacy === 'boolean'
          ? Core.prepareImport(value.legacy ? value.project : {format: 'chanlun.workspace', version: 2, project: value.project, workspace: value.workspace, ...Core.exportMetadata(value)}, validation) : null;
        if (prepared?.legacy) {
          if (!hooks.applyProject || !hooks.rollbackProject) throw new Error('旧项目导入需要项目写入和恢复接口。');
          return commit(exportState(), {...hooks, project: prepared.project});
        }
        const normalized = Core.normalizeWorkspace(prepared ? prepared.workspace : value, validation);
        return commit(normalized, {...hooks, project: prepared?.project || hooks.project, includeLearning: true});
      });
    }
    function loadedSummary(row, value = context) {
      const period = value?.dataset?.timeframe || '30m', cutoff = value?.step?.as_of;
      const candidates = (value?.datasets || []).filter(dataset => dataset.instrument_id === row.symbol && dataset.timeframe === period);
      let chosen = null, step = null, blocked = '';
      for (const dataset of candidates) {
        try {
          const plan = C.observationPlan(dataset);
          if (plan.blocked) { blocked ||= plan.blocked; continue; }
          const available = cutoff ? plan.steps.filter(item => Date.parse(item.as_of) <= Date.parse(cutoff)) : plan.steps;
          const currentStep = available.at(-1);
          if (!currentStep?.count) continue;
          if (!step || Date.parse(currentStep.as_of) > Date.parse(step.as_of) || currentStep.as_of === step.as_of && currentStep.count > step.count) { chosen = dataset; step = currentStep; }
        } catch { blocked ||= '已载入数据尚未通过完整K线校验'; }
      }
      if (!chosen) return {period, available: false, dataset: null, as_of: null, price: null, points: [], message: blocked || (candidates.length ? '当前观察时点缺少可用的完整K线' : '该周期尚未载入数据')};
      const bars = chosen.bars.slice(0, step.count), last = bars.at(-1);
      return {period, available: true, dataset: chosen, as_of: step.as_of, price: last.close, points: bars.slice(-32).map(bar => bar.close),
        price_spec: win?.ChanDisplay?.priceSpec ? win.ChanDisplay.priceSpec(bars, state.preferences.display, chosen) : null,
        message: chosen.synthetic ? '合成教学示例' : '已载入历史数据'};
    }
    function sparkline(points) {
      if (points.length < 2) return '<span class="workspace-spark-empty">走势样本不足</span>';
      const min = Math.min(...points), max = Math.max(...points), width = 104, height = 30;
      const line = points.map((value, index) => (index / (points.length - 1) * width).toFixed(2) + ',' + (max === min ? height / 2 : height - (value - min) / (max - min) * (height - 4) - 2).toFixed(2)).join(' ');
      return '<svg class="workspace-spark" viewBox="0 0 104 30" width="104" height="30" role="img" aria-label="最近' + points.length + '根完整K线收盘走势"><polyline points="' + line + '" fill="none" stroke="currentColor" stroke-width="1.7"/></svg>';
    }
    const formatPrice = (value, summary) => win?.ChanDisplay?.formatPrice ? win.ChanDisplay.formatPrice(value, summary?.price_spec || [], state.preferences.display) : Number(value).toLocaleString('zh-CN', {maximumFractionDigits: 8});
    const periodName = value => ({'30m': '30分钟', '60m': '60分钟', '1d': '日线', '1w': '周线'})[value] || value;
    function renderWatch(value) {
      if (value) synchronize(value);
      if (!doc) return false;
      const rows = doc.getElementById('productWatchRows'), count = doc.getElementById('productWatchCount');
      if (!rows || !initialized) return false;
      let controls = doc.getElementById('workspaceWatchControls');
      if (!controls) {
        controls = doc.createElement('div'); controls.id = 'workspaceWatchControls'; controls.className = 'workspace-watch-controls';
        controls.innerHTML = '<label>分组<select data-workspace-group aria-label="自选分组"></select></label><label class="workspace-watch-search">查找自选<input data-workspace-filter type="search" placeholder="名称或代码" autocomplete="off" aria-label="查找自选"></label><button class="button" data-workspace-new-group>新建分组</button><button class="button" data-workspace-edit-group>管理当前分组</button>';
        rows.before(controls);
        controls.addEventListener('change', event => { if (event.target.matches('[data-workspace-group]')) { filterGroup = event.target.value; renderWatch(); renderNavigation(); } });
        controls.querySelector('input').addEventListener('input', event => { filterText = event.target.value; renderWatch(); });
        controls.querySelector('[data-workspace-new-group]').onclick = () => openGroupDialog();
        controls.querySelector('[data-workspace-edit-group]').onclick = () => openGroupDialog(filterGroup);
        rows.addEventListener('click', watchClick); rows.addEventListener('change', watchChange);
      }
      const groupSelect = controls.querySelector('select'), groupOptions = '<option value="">全部分组</option>' + state.groups.map(group => '<option value="' + esc(group.id) + '">' + esc(group.name) + '</option>').join('');
      if (groupSelect.innerHTML !== groupOptions) groupSelect.innerHTML = groupOptions;
      if (filterGroup && !state.groups.some(group => group.id === filterGroup)) filterGroup = '';
      groupSelect.value = filterGroup; controls.querySelector('[data-workspace-edit-group]').disabled = !filterGroup;
      const query = filterText.trim().toLowerCase(), listed = Core.sortedWatchlist(state.watchlist, filterGroup || null).filter(row => !query || (row.name + ' ' + row.symbol).toLowerCase().includes(query));
      if (count) count.textContent = listed.length === state.watchlist.length ? listed.length + ' 只' : listed.length + ' / ' + state.watchlist.length + ' 只';
      rows.classList.add('workspace-watch');
      const clock = context?.step?.as_of ? '走势与价格仅使用当前观察时点前已载入的完整K线；结构结论需打开图表核对。' : '走势与价格仅使用已载入的完整K线；结构结论需打开图表核对。';
      rows.innerHTML = '<p class="product-footnote workspace-watch-scope">' + clock + '</p><p class="workspace-status" role="status">' + esc(watchStatus) + '</p>' + (listed.length ? listed.map(row => {
        const summary = loadedSummary(row), group = state.groups.find(group => group.id === row.group_id), peers = Core.sortedWatchlist(state.watchlist, row.group_id).filter(item => item.pinned === row.pinned), index = peers.findIndex(item => item.symbol === row.symbol);
        const stamp = summary.as_of ? C.formatTime(summary.as_of, {year: 'always'}) : '数据截至时间未知';
        const status = summary.dataset?.id === context?.dataset?.id && context?.snapshot?.as_of === context?.step?.as_of && context?.summary?.sections?.current?.text ? context.summary.sections.current.text : '结构待打开核对';
        return '<article class="workspace-watch-row" data-workspace-symbol="' + esc(row.symbol) + '"><button class="workspace-watch-open" data-workspace-open="' + esc(row.symbol) + '"><strong>' + (row.pinned ? '<span class="workspace-pinned">置顶</span>' : '') + esc(row.name) + '</strong><span>' + esc(row.symbol) + ' · ' + esc(group?.name) + '</span><small>' + esc(status) + '</small></button><div class="workspace-watch-quote">' + (summary.available ? '<strong>' + esc(formatPrice(summary.price, summary)) + '</strong>' + sparkline(summary.points) : '<span class="product-muted">价格未知</span><span class="workspace-spark-empty">暂无走势</span>') + '<small>' + esc(periodName(summary.period) + ' · ' + summary.message) + '</small><small>' + esc(stamp) + '</small></div><div class="workspace-watch-tools"><label><span class="sr-only">' + esc(row.name) + '的分组</span><select data-workspace-assign="' + esc(row.symbol) + '" aria-label="' + esc(row.name) + '的分组">' + state.groups.map(group => '<option value="' + esc(group.id) + '"' + (group.id === row.group_id ? ' selected' : '') + '>' + esc(group.name) + '</option>').join('') + '</select></label><button class="button" data-workspace-pin="' + esc(row.symbol) + '" aria-pressed="' + row.pinned + '">' + (row.pinned ? '取消置顶' : '置顶') + '</button><button class="button" data-workspace-move="-1" data-symbol="' + esc(row.symbol) + '" aria-label="上移 ' + esc(row.name) + '"' + (index <= 0 ? ' disabled' : '') + '>↑</button><button class="button" data-workspace-move="1" data-symbol="' + esc(row.symbol) + '" aria-label="下移 ' + esc(row.name) + '"' + (index >= peers.length - 1 ? ' disabled' : '') + '>↓</button><button class="button" data-workspace-open="' + esc(row.symbol) + '">分析 →</button><button class="button" data-workspace-remove="' + esc(row.symbol) + '">移出自选</button></div></article>';
      }).join('') : '<div class="product-empty"><h3>' + (state.watchlist.length ? '没有符合条件的自选' : '还没有自选证券') + '</h3><p>' + (state.watchlist.length ? '调整分组或搜索词查看其他自选。' : '搜索证券后加入自选，也可以在分析页使用“加自选”。') + '</p><button class="button" data-workspace-search>添加证券</button></div>');
      return true;
    }
    function handle(task) { Promise.resolve().then(task).catch(error => { watchStatus = error.message; notify(error.message); renderAll(); }); }
    function watchClick(event) {
      const target = event.target.closest('button'); if (!target) return;
      if (target.hasAttribute('data-workspace-open')) handle(() => openWatch(target.dataset.workspaceOpen));
      else if (target.hasAttribute('data-workspace-pin')) { const row = state.watchlist.find(row => row.symbol === target.dataset.workspacePin); if (row) handle(() => setWatch(row.symbol, {pinned: !row.pinned})); }
      else if (target.hasAttribute('data-workspace-move')) handle(() => moveWatch(target.dataset.symbol, Number(target.dataset.workspaceMove)));
      else if (target.hasAttribute('data-workspace-remove')) handle(async () => { await A.removeWatch(target.dataset.workspaceRemove); synchronize(A.context?.()); renderAll(); });
      else if (target.hasAttribute('data-workspace-search')) A.openSearch?.();
    }
    function watchChange(event) { if (event.target.matches('[data-workspace-assign]')) handle(() => setWatch(event.target.dataset.workspaceAssign, {group_id: event.target.value})); }
    function openGroupDialog(groupId) {
      const group = state.groups.find(group => group.id === groupId);
      const dialog = doc.createElement('dialog'); dialog.className = 'workspace-group-dialog'; dialog.setAttribute('aria-labelledby', 'workspaceGroupTitle');
      dialog.innerHTML = '<form><h2 id="workspaceGroupTitle">' + (group ? '管理分组' : '新建分组') + '</h2><label>分组名称<input name="groupName" maxlength="40" required value="' + esc(group?.name || '') + '"></label><p class="workspace-status" role="status"></p><div class="workspace-dialog-actions"><button type="button" class="button" data-cancel>取消</button>' + (group && group.id !== Core.DEFAULT_GROUP ? '<button type="button" class="button" data-delete>删除分组</button>' : '') + '<button class="button primary" type="submit">保存</button></div>' + (group && group.id !== Core.DEFAULT_GROUP ? '<p class="product-footnote">删除分组后，该组自选移入“未分组”。已有数据和笔记保留。</p>' : '') + '</form>';
      const opener = doc.activeElement; doc.body.append(dialog);
      dialog.querySelector('[data-cancel]').onclick = () => dialog.close();
      dialog.querySelector('[data-delete]')?.addEventListener('click', () => handle(async () => { await deleteGroup(group.id); filterGroup = ''; dialog.close(); }));
      dialog.querySelector('form').onsubmit = async event => { event.preventDefault(); const submit = dialog.querySelector('[type=submit]'); submit.disabled = true;
        try { if (group) await renameGroup(group.id, dialog.querySelector('input').value); else { const created = await addGroup(dialog.querySelector('input').value); filterGroup = created.group.id; } dialog.close(); renderAll(); }
        catch (error) { dialog.querySelector('[role=status]').textContent = error.message; } finally { submit.disabled = false; }
      };
      dialog.addEventListener('close', () => { dialog.remove(); opener?.focus(); }, {once: true}); dialog.showModal(); dialog.querySelector('input').focus();
    }
    function renderNavigation() {
      if (!doc || !initialized) return;
      const parent = doc.querySelector('#experienceChartToolbar .experience-chart-actions') || doc.querySelector('.workspace-heading .workspace-actions'); if (!parent) return;
      let holder = doc.getElementById('workspaceAdjacent');
      if (!holder) {
        holder = doc.createElement('div'); holder.id = 'workspaceAdjacent'; holder.className = 'workspace-adjacent'; holder.setAttribute('role', 'group'); holder.setAttribute('aria-label', '连续浏览自选');
        holder.innerHTML = '<button class="button" data-workspace-previous aria-label="上一只自选">‹ 上一只</button><button class="button" data-workspace-next aria-label="下一只自选">下一只 ›</button>';
        holder.querySelector('[data-workspace-previous]').onclick = () => handle(() => navigateAdjacent(-1)); holder.querySelector('[data-workspace-next]').onclick = () => handle(() => navigateAdjacent(1)); parent.append(holder);
      }
      const previous = adjacentWatch(-1), next = adjacentWatch(1);
      holder.hidden = !previous && !next;
      holder.querySelector('[data-workspace-previous]').disabled = !previous; holder.querySelector('[data-workspace-next]').disabled = !next;
      holder.querySelector('[data-workspace-previous]').title = previous ? previous.name + ' · 保留当前周期' : '已到自选开头，或当前证券不在此分组';
      holder.querySelector('[data-workspace-next]').title = next ? next.name + ' · 保留当前周期' : '已到自选末尾，或当前证券不在此分组';
    }
    function renderSettings() {
      if (!doc || !initialized) return;
      const grid = doc.querySelector('#view-settings .product-settings-grid'); if (!grid) return;
      let panel = doc.getElementById('workspacePresetSettings');
      if (!panel) {
        panel = doc.createElement('section'); panel.id = 'workspacePresetSettings'; panel.className = 'product-panel workspace-presets';
        panel.innerHTML = '<h2>已保存显示方案</h2><p class="product-muted">方案包含主图、成交量和MACD比例、价格精度、详情模式、图层与指标参数。</p><form class="workspace-preset-form"><label>方案名称<input name="presetName" maxlength="40" required placeholder="例如：日线复盘"></label><button type="submit" class="button">保存当前方案</button></form><p class="workspace-status" role="status"></p><div data-workspace-presets></div><p class="product-footnote">同名保存会更新现有方案。内置方案与命名方案均可从图表显示入口应用。</p>';
        panel.querySelector('form').onsubmit = async event => { event.preventDefault(); const submit = panel.querySelector('[type=submit]'); submit.disabled = true;
          try { await savePreset(panel.querySelector('input').value); panel.querySelector('input').value = ''; panel.querySelector('[role=status]').textContent = '方案已保存在此浏览器。'; }
          catch (error) { panel.querySelector('[role=status]').textContent = error.message; } finally { submit.disabled = false; }
        };
        panel.addEventListener('click', event => { const button = event.target.closest('[data-workspace-apply-preset],[data-workspace-delete-preset]'); if (button) handle(() => button.hasAttribute('data-workspace-apply-preset') ? applyPreset(button.dataset.workspaceApplyPreset) : deletePreset(button.dataset.workspaceDeletePreset)); });
        grid.append(panel);
      }
      panel.querySelector('[data-workspace-presets]').innerHTML = state.presets.length ? state.presets.map(preset => '<div class="workspace-preset-row"><strong>' + esc(preset.name) + '</strong><button class="button" data-workspace-apply-preset="' + esc(preset.id) + '">应用</button><button class="button" data-workspace-delete-preset="' + esc(preset.id) + '" aria-label="删除方案 ' + esc(preset.name) + '">删除</button></div>').join('') : '<p class="product-muted">还没有保存命名方案。</p>';
      const data = doc.getElementById('productDataManagement');
      if (data && !doc.getElementById('workspaceBackupScope')) {
        const scope = doc.createElement('p'); scope.id = 'workspaceBackupScope'; scope.className = 'product-footnote'; scope.textContent = '完整工作区备份包含数据、图表笔记与位置、自选分组及顺序、显示与指标偏好、命名方案、学习进度与笔记。导入完整备份会覆盖这些本机资料；旧项目仅替换项目数据与图表笔记。账号、凭据和访问记录不在备份范围内。'; data.append(scope);
      }
    }
    function renderAll() { if (!destroyed) { renderWatch(); renderNavigation(); renderSettings(); } }
    const unsubscribe = A.subscribe?.(value => { synchronize(value); renderAll(); });
    const displayChanged = event => {
      if (!initialized || busy || !event?.detail?.settings) return;
      handle(() => enqueue(() => changed({...state, preferences: {...state.preferences, display: Core.normalizeDisplay(event.detail.settings)}})));
    };
    win?.addEventListener?.('chan-chart-display-change', displayChanged);
    return {ready, exportState, getState: exportState, validateState: value => Core.normalizeWorkspace(value, validation),
      prepareImport: value => Core.prepareImport(value, validation), createEnvelope: project => Core.createEnvelope(project, exportState(), validation), importState,
      getPresets, applyPreset, savePreset, deletePreset, setWatch, moveWatch, addGroup, renameGroup, deleteGroup, openWatch, adjacentWatch, navigateAdjacent,
      renderWatch, renderNavigation, renderSettings, loadedSummary, destroy() { destroyed = true; unsubscribe?.(); win?.removeEventListener?.('chan-chart-display-change', displayChanged); }};
  }
  let controller = null;
  const singleton = {mount(options) { if (!controller) controller = createController(options); return controller.ready; },
    createController, renderWatch(value) { return controller?.renderWatch(value) || false; }};
  for (const name of ['exportState', 'getState', 'validateState', 'prepareImport', 'createEnvelope', 'importState', 'getPresets', 'applyPreset', 'savePreset', 'deletePreset', 'setWatch', 'moveWatch', 'addGroup', 'renameGroup', 'deleteGroup', 'openWatch', 'adjacentWatch', 'navigateAdjacent', 'renderNavigation', 'renderSettings', 'loadedSummary']) {
    singleton[name] = (...args) => { if (!controller) throw new Error('工作区尚未连接。'); return controller[name](...args); };
  }
  if (typeof module !== 'undefined' && module.exports) module.exports = singleton;
  if (host) host.ChanWorkspace = singleton;
})();

;
/* app/chan-experience.js */
(function () {
  'use strict';
  const $ = id => document.getElementById(id);
  const esc = value => String(value ?? '').replace(/[&<>"']/g, char => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[char]));
  const periods = {'30m':'30分钟','60m':'60分钟','1d':'日线','1w':'周线'};
  const stateNames = {known:'已有依据',current:'当前观察',pending:'等待依据',unknown:'尚未核实'};
  let api, workbench, context, mounted = false, conditionsOpen = false, focusedBeforeInspector = null;
  let displayDialog, status, paneInputs, presetSelect;
  let resolveConnected, workspaceLoad, learningLoad;
  const connected = new Promise(resolve => { resolveConnected = resolve; });

  function run(action) {
    return Promise.resolve().then(action).catch(error => {
      window.ChanTelemetry?.report(error, {module:'chart'});
      api?.toast(error.message || '操作未完成，请重试。');
    });
  }
  function price(value) {
    return window.ChanDisplay ? window.ChanDisplay.formatPrice(value, workbench.getPriceSpec()) : String(value ?? '未知');
  }
  function learning(topic, extra = {}) {
    window.ChanTerms?.close();
    return run(async () => {
      const feature = await loadLearning();
      feature.open(topic, extra);
    });
  }
  function mount() {
    if (mounted || !window.ChanApp || !document.body.classList.contains('chan-reference-layout')) return;
    mounted = true; api = window.ChanApp; workbench = window.ChanWorkbench;
    document.body.classList.add('chan-experience');
    const panel = document.querySelector('.workspace .chart-panel'), workspace = panel?.closest('.workspace');
    if (!panel || !workspace) return;
    const toolbar = document.createElement('div'); toolbar.id = 'experienceChartToolbar'; toolbar.className = 'experience-chart-toolbar';
    toolbar.innerHTML = '<div class="experience-focus-heading"><strong id="experienceFocusTitle"></strong><span id="experienceFocusClock"></span></div><div class="experience-chart-actions" role="group" aria-label="看图工具"><button data-experience="focus" aria-pressed="false">专注看图</button><button data-experience="replay" aria-expanded="false" aria-controls="replayPanel">回放</button><button data-experience="conditions" aria-expanded="false" aria-controls="experienceConditions">条件观察</button><button data-experience="measure">测量</button><button data-experience="interval">区间套</button><button data-experience="compare">比力度</button><button data-experience="display">显示方案</button><button data-experience="notes">笔记</button><button data-experience="noteMarkers" aria-pressed="true">笔记标记</button><button data-experience="feedback">反馈</button></div>';
    panel.before(toolbar);
    const chartArea = document.createElement('div'); chartArea.className = 'experience-chart-area';
    const stage = $('chartStage'); stage.before(chartArea); chartArea.append(stage);
    const conditions = document.createElement('aside'); conditions.id = 'experienceConditions'; conditions.hidden = true;
    conditions.className = 'experience-conditions'; conditions.setAttribute('aria-label','当前位置的条件观察'); chartArea.append(conditions);
    panel.append($('replayPanel'));
    toolbar.addEventListener('click', event => {
      const action = event.target.closest('[data-experience]')?.dataset.experience;
      if (!action) return;
      run(async () => {
        if (action === 'focus') await api.fullscreen();
        if (action === 'replay') workbench.toggleReplay();
        if (action === 'conditions') { conditionsOpen = !conditionsOpen; renderConditions(); }
        if (['measure','interval','compare'].includes(action)) api.startTool(action);
        if (action === 'display') openDisplay();
        if (action === 'notes') api.openNotes();
        if (action === 'noteMarkers') api.setNoteMarkers(workbench.context().noteMarkers===false);
        if (action === 'feedback') { const trigger = document.querySelector('.experience-widget .experience-trigger'); if (trigger) trigger.click(); else api.toast('当前独立版未连接线上反馈服务。'); }
        sync();
      });
    });
    conditions.addEventListener('click', event => {
      const button = event.target.closest('[data-condition-index]');
      if (button) openPhase(context?.observations?.branches?.[Number(button.dataset.conditionIndex)], true);
    });
    document.addEventListener('click', event => {
      const phase = event.target.closest('[data-experience-phase]');
      if (phase) openPhase(context?.observations?.phaseSteps?.[Number(phase.dataset.experiencePhase)]);
      const term = event.target.closest('[data-experience-learn]');
      if (term) { event.preventDefault(); learning(term.dataset.experienceLearn, {kind:context?.selected?.kind,id:context?.selected?.id}); }
    });
    createDisplayDialog();
    const sidebar = $('rightSidebar');
    new MutationObserver(syncInspector).observe(document.body, {attributes:true,attributeFilter:['class']});
    new MutationObserver(enrichInspector).observe($('rulesPanel'), {childList:true});
    sidebar.addEventListener('keydown', event => {
      if (event.key !== 'Tab' || innerWidth > 760) return;
      const items = [...sidebar.querySelectorAll('button,a[href],input,textarea,select,summary,[tabindex="0"]')].filter(el => !el.disabled && el.getClientRects().length);
      const first = items[0], last = items.at(-1);
      if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus(); }
      if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus(); }
    });
    document.addEventListener('fullscreenchange', sync);
    for (const event of ['hashchange','chan-chart-display-change']) window.addEventListener(event, sync);
    window.addEventListener('resize', sync);
    api.subscribe(value => { context = value; sync(); renderConditions(); enrichInspector(); });
    window.addEventListener('chan-learning-return', event => {
      const value = event.detail, base = workbench.context();
      if (!value || value.datasetId!==base?.dataset.id || value.asOf!==base.step.as_of || value.inputSha!==base.snapshot?.input_sha256) return;
      const object=value.object;
      if(object?.kind==='signal'){const row=base.snapshot.pattern_analysis?.patterns?.find(row=>row.id===object.id);if(row)window.ChanTerms.showSignal(row,base.snapshot,{chartTimeframe:base.dataset.timeframe});}
      if(object?.kind==='divergence'){const row=base.snapshot.pattern_analysis?.divergences?.find(row=>row.id===object.id);if(row)window.ChanTerms.showEvidence(window.ChanSignalExplanation.divergence(row,base.snapshot,{timeZone:base.dataset.timezone}),{sourceSnapshot:base.snapshot,chartTimeframe:base.dataset.timeframe});}
    });
    resolveConnected();
    window.addEventListener('hashchange', loadRouteFeatures);
    loadRouteFeatures();
    sync();
  }

  function loadLearning() {
    if (!learningLoad) {
      learningLoad = connected.then(async () => {
        await window.ChanAccount?.ready;
        const feature = window.ChanLearning || await window.ChanDeferredAssets.learning();
        if (!feature.mount({api})) throw new Error('学习工作区暂未连接，请重试。');
        return feature;
      }).catch(error => { learningLoad = null; throw error; });
    }
    return learningLoad;
  }

  function waitForWorkspace() {
    if (workbench.context()?.dataset) return Promise.resolve();
    return new Promise((resolve, reject) => {
      const remove = () => window.removeEventListener('chan-workbench-context', notify);
      const notify = () => {
        if (!workbench.context()?.dataset) return;
        clearTimeout(timeout);
        remove();
        resolve();
      };
      const timeout = setTimeout(() => { remove(); reject(new Error('本机工作区尚未准备完成，请重试。')); }, 60000);
      window.addEventListener('chan-workbench-context', notify);
    });
  }

  function workspaceReady() {
    if (!workspaceLoad) {
      workspaceLoad = connected.then(async () => {
        const [feature] = await Promise.all([loadLearning(), waitForWorkspace()]);
        await window.ChanWorkspace.mount({workbench, app: api, learning: feature});
        workbench.notify();
        return true;
      }).catch(error => { workspaceLoad = null; throw error; });
    }
    return workspaceLoad;
  }

  function loadRouteFeatures() {
    const route = location.hash.slice(1).split('?')[0];
    if (route === 'learn' || route === 'settings/learn') {
      const view = $('view-learn');
      if (!view || window.ChanLearning) return;
      const message = document.createElement('p');
      message.className = 'product-muted';
      message.setAttribute('role', 'status');
      message.textContent = '正在载入学习内容…';
      view.replaceChildren(message);
      void loadLearning().catch(() => {
        if (!message.isConnected) return;
        message.textContent = '学习内容暂时无法载入。';
        const retry = document.createElement('button');
        retry.type = 'button'; retry.className = 'button'; retry.textContent = '重试';
        retry.onclick = loadRouteFeatures;
        message.after(retry);
      });
    } else if (['watch', 'settings', 'project', 'import'].includes(route)) {
      void run(workspaceReady);
    }
  }
  function sync() {
    if (!mounted) return;
    const focus = document.body.classList.contains('product-fullscreen') || !!document.fullscreenElement?.contains($('chart'));
    document.body.classList.toggle('experience-focus-mode', focus);
    document.body.classList.toggle('experience-replay-open', !$('replayPanel').hidden);
    const settings = api.getDisplaySettings?.() || {};
    document.body.dataset.detailMode = settings.detail || 'simple';
    const toolbar = $('experienceChartToolbar');
    toolbar.querySelector('[data-experience="focus"]').textContent = focus ? '退出专注' : '专注看图';
    toolbar.querySelector('[data-experience="focus"]').setAttribute('aria-pressed', String(focus));
    toolbar.querySelector('[data-experience="replay"]').setAttribute('aria-expanded', String(!$('replayPanel').hidden));
    toolbar.querySelector('[data-experience="conditions"]').setAttribute('aria-expanded', String(conditionsOpen));
    for (const button of toolbar.querySelectorAll('[data-experience="measure"],[data-experience="interval"],[data-experience="compare"]')) button.setAttribute('aria-pressed', String(context?.tool === button.dataset.experience));
    toolbar.querySelector('[data-experience="noteMarkers"]').setAttribute('aria-pressed',String(workbench.context()?.noteMarkers!==false));
    $('experienceFocusTitle').textContent = context ? context.dataset.display_name + ' · ' + (periods[context.dataset.timeframe] || context.dataset.timeframe) + ' · L' + context.centerLevel : '图表';
    $('experienceFocusClock').textContent = context ? '截至 ' + window.ChanCore.formatTime(context.step.as_of) : '';
    syncInspector();
  }
  function syncInspector() {
    const sidebar = $('rightSidebar'); if (!sidebar) return;
    const open = document.body.classList.contains('product-inspector-open');
    if (open && !sidebar.hasAttribute('data-experience-open')) {
      focusedBeforeInspector = document.activeElement; sidebar.dataset.experienceOpen = 'true';
      sidebar.setAttribute('role', 'dialog'); sidebar.setAttribute('aria-modal', String(innerWidth <= 760));
      if (innerWidth <= 760) requestAnimationFrame(() => $('closeInspector')?.focus({preventScroll:true}));
    } else if (!open && sidebar.hasAttribute('data-experience-open')) {
      sidebar.removeAttribute('data-experience-open'); sidebar.removeAttribute('role'); sidebar.removeAttribute('aria-modal');
      if (sidebar.contains(document.activeElement) && focusedBeforeInspector?.isConnected) focusedBeforeInspector.focus({preventScroll:true});
    }
    if (open) sidebar.setAttribute('aria-modal', String(innerWidth <= 760));
  }
  function enrichInspector() {
    const selected = workbench?.context()?.selected, detail = $('rulesPanel')?.querySelector('.evidence-detail');
    if (!detail || !selected || detail.querySelector('.experience-object-actions')) return;
    const heading = document.createElement('p'); heading.className = 'experience-detail-scope';
    heading.textContent = context?.dataset.display_name + ' · ' + (periods[context?.dataset.timeframe] || '') + ' · L' + (context?.centerLevel ?? 0); detail.prepend(heading);
    const actions = document.createElement('div'); actions.className = 'experience-object-actions';
    actions.innerHTML = '<button class="text-button" data-experience-learn="' + esc(selected.kind) + '">对应学习 ↗</button><button class="text-button" data-object-return>返回原图</button>';
    actions.querySelector('[data-object-return]').onclick = () => { $('closeInspector').click(); $('chart').scrollIntoView({block:'center',behavior:'instant'}); $('chart').focus({preventScroll:true}); };
    detail.append(actions);
  }
  function renderConditions() {
    const node = $('experienceConditions'); if (!node) return;
    node.hidden = !conditionsOpen; node.parentElement.classList.toggle('has-conditions', conditionsOpen);
    const rows = context?.observations?.branches || [], levels = context?.observations?.levels;
    const key = JSON.stringify([context?.snapshot?.input_sha256,context?.centerLevel,rows,levels]);
    if (node.dataset.renderKey === key) return; node.dataset.renderKey = key;
    node.innerHTML = '<div class="experience-panel-heading"><strong>条件观察</strong><span>按当前依据</span></div>' + (levels ? '<dl class="experience-boundaries"><div><dt>中枢上沿</dt><dd>'+price(levels.zg)+'</dd></div><div><dt>中枢下沿</dt><dd>'+price(levels.zd)+'</dd></div></dl>' : '') + (rows.length ? rows.map((row,index) => '<button data-condition-index="'+index+'" data-active="'+String(row.active === true)+'"><strong>'+esc(row.label)+'</strong><span>'+esc(row.condition)+'</span><small>'+(row.active ? '当前位置 · 查看依据' : '备选条件 · 查看依据')+'</small></button>').join('') : '<p>'+esc(context?.observations?.message || '当前结构依据不足。')+'</p>') + '<p class="experience-boundary-note">条件示意，不表示未来必然发生。</p>';
  }
  function openPhase(row, branch = false) {
    if (!row || !context?.snapshot) return;
    const evidenceIds = row.evidenceIds || [];
    const info = {
      id:'phase:'+(row.id || 'current'),title:row.label,scope:'L'+context.centerLevel+' · '+(periods[context.dataset.timeframe] || context.dataset.timeframe),
      summary:branch ? row.condition : row.detail,evidence:[{label:branch?'位置':'依据状态',text:branch?(row.active?'当前所在分支':'备选观察条件'):(stateNames[row.state] || '尚未核实')}],
      pending:row.state === 'pending' || row.state === 'unknown' ? ['等待当前完整前缀提供所需依据。'] : [],
      next:branch ? row.meaning : '点开组成依据定位；需要解释时可进入对应学习。',point:'所有内容来自当前自有引擎输出，条件分支不代表预测。',clock:'截至 '+window.ChanCore.formatTime(context.step.as_of),
      nesting:{groups:evidenceIds.length?[{title:'组成依据',items:[{title:row.label,text:row.detail || row.condition,nodeIds:evidenceIds}]}]:[],pending:[],scope:'当前观察时点',summary:evidenceIds.length?'可定位组成保留在当前图表。':'当前没有可精确定位的组成。'}
    };
    window.ChanTerms.showEvidence(info, {sourceSnapshot:context.snapshot,chartTimeframe:context.dataset.timeframe,learningTopic:row.id === 'force' ? 'divergence' : 'center'});
  }
  function createDisplayDialog() {
    displayDialog = document.createElement('dialog'); displayDialog.id = 'experienceDisplayDialog'; displayDialog.className = 'experience-display-dialog'; displayDialog.setAttribute('aria-labelledby','experienceDisplayTitle');
    displayDialog.innerHTML = '<div class="experience-panel-heading"><h2 id="experienceDisplayTitle">显示方案</h2><button class="text-button" data-display-close>完成</button></div><p>调整图表的呈现，计算规则和原始精度保留。</p><label>阅读层级<select id="experienceReadingMode" aria-label="阅读层级"><option value="simple">简明 · 完整条件，按需展开数值</option><option value="professional">专业 · 同时展开辅助数值</option></select></label><label>价格小数位<select id="experiencePrecision" aria-label="价格小数位"><option value="auto">默认 · 1位小数</option>'+Array.from({length:9},(_,n)=>'<option value="'+n+'">'+n+' 位</option>').join('')+'</select></label><fieldset><legend>子图比例</legend><label>价格<input data-pane="price" type="range" min="35" max="85" step="1"></label><label>成交量<input data-pane="volume" type="range" min="5" max="35" step="1"></label><label>MACD<input data-pane="macd" type="range" min="5" max="40" step="1"></label><p class="product-muted">按所设权重分配可用高度；也可在桌面拖动子图分隔线。</p></fieldset><label>应用显示方案<select id="experiencePreset" aria-label="应用显示方案"><option value="">当前自定义</option></select></label><div class="experience-preset-save"><label>方案名称<input aria-label="方案名称" id="experiencePresetName" maxlength="40" placeholder="例如：日线结构观察"></label><button class="button" data-save-display>保存当前方案</button></div><p id="experienceDisplayStatus" role="status" aria-live="polite"></p>';
    document.body.append(displayDialog); status = $('experienceDisplayStatus'); paneInputs = [...displayDialog.querySelectorAll('[data-pane]')]; presetSelect = $('experiencePreset');
    displayDialog.querySelector('[data-display-close]').onclick = () => displayDialog.close();
    displayDialog.addEventListener('click', event => { if (event.target === displayDialog) displayDialog.close(); });
    displayDialog.addEventListener('change', event => run(async () => {
      if (event.target === presetSelect && presetSelect.value) { await window.ChanWorkspace.applyPreset(presetSelect.value); fillDisplay(); status.textContent = '显示方案已应用并保存在本机。'; return; }
      const partial = event.target.dataset.pane ? {paneRatios:Object.fromEntries(paneInputs.map(input => [input.dataset.pane, Number(input.value)]))}
        : event.target.id === 'experienceReadingMode' ? {detail:event.target.value}
        : event.target.id === 'experiencePrecision' ? {precision:event.target.value === 'auto' ? 'auto' : Number(event.target.value)} : null;
      if (!partial) return;
      await api.setDisplaySettings(partial);
      presetSelect.value = ''; status.textContent = '显示设置已保存在当前浏览器。'; sync(); renderConditions();
    }));
    displayDialog.querySelector('[data-save-display]').onclick = () => run(async () => {
      const name = $('experiencePresetName').value.trim(); if (!name) { status.textContent = '请先为方案命名。'; $('experiencePresetName').focus(); return; }
      await window.ChanWorkspace.savePreset(name); $('experiencePresetName').value = ''; fillDisplay(); status.textContent = '显示方案已保存，可随完整工作区备份迁移。';
    });
    displayDialog.addEventListener('close', () => $('experienceChartToolbar').querySelector('[data-experience="display"]').focus({preventScroll:true}));
  }
  function fillDisplay() {
    const settings = api.getDisplaySettings(); $('experienceReadingMode').value = settings.detail; $('experiencePrecision').value = String(settings.precision);
    for (const input of paneInputs) input.value = Math.round(settings.paneRatios[input.dataset.pane] * 100);
    const rows = window.ChanWorkspace?.getPresets?.() || [];
    presetSelect.innerHTML = '<option value="">当前自定义</option>' + rows.map(row => '<option value="'+esc(row.id)+'">'+esc(row.name)+(row.builtin?' · 内置':'')+'</option>').join('');
  }
  function openDisplay() {
    return run(async () => {
      await workspaceReady();
      fillDisplay(); status.textContent = ''; displayDialog.showModal(); $('experienceReadingMode').focus();
    });
  }
  window.ChanExperience = {mount, uiReady:connected, get ready() { return workspaceReady(); }, openDisplay, openPhase, openLearning:learning};
  function connect(attempt = 0) { if (window.ChanApp && document.body.classList.contains('chan-reference-layout')) mount(); else if (attempt < 100) setTimeout(() => connect(attempt+1), 100); }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => connect(), {once:true}); else connect();
})();

;
/* app/chan-native-stage.js */
(function (root, factory) {
  'use strict';
  const api = factory();
  if (typeof module === 'object' && module.exports) module.exports = api;
  else root.ChanNativeStage = api;
})(typeof window === 'object' ? window : globalThis, function () {
  'use strict';
  const periods = {'1w': '周线', '1d': '日线', '60m': '60分钟', '30m': '30分钟', '5m': '5分钟'};
  const slots = [
    {id: 'center', title: '中枢形成', next: '延伸'},
    {id: 'extension', title: '中枢震荡', next: '突破'},
    {id: 'departure', title: '离开中枢', next: '比较力度'},
    {id: 'force', title: '背驰观察', next: null}
  ];
  const states = new Set(['known', 'current', 'pending', 'unknown']);
  const esc = value => String(value ?? '').replace(/[&<>"']/g, char => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'}[char]));
  const boundary = '箭头与虚线表示理论观察条件，不表示未来必经路径；当前强调仅对应已有观察项。';

  // Read presentation evidence only. No stage is inferred from prices, indicators
  // or a neighboring slot: the source row keeps its original array index.
  function model(context) {
    const rows = Array.isArray(context?.observations?.phaseSteps) ? context.observations.phaseSteps : [];
    const timeframe = context?.dataset?.timeframe || context?.summary?.level?.chartTimeframe || null;
    const rawLevel = context?.centerLevel ?? context?.summary?.level?.theory;
    const level = Number.isInteger(rawLevel) && rawLevel >= 0 ? rawLevel : null;
    const periodLabel = periods[timeframe] || (typeof timeframe === 'string' && timeframe ? timeframe : '周期待核');
    const nodes = slots.map(slot => {
      const index = rows.findIndex(row => row && row.id === slot.id);
      const row = index >= 0 ? rows[index] : null;
      const state = states.has(row?.state) ? row.state : 'unknown';
      const available = row !== null;
      let status = {known: '已有依据', current: '当前观察', pending: '等待条件', unknown: '尚未核实'}[state];
      let subtitle = '完整结构待核';
      if (slot.id === 'center') subtitle = state === 'known' || state === 'current' ? '中枢依据可查' : '中枢结构待核';
      if (slot.id === 'extension') subtitle = state === 'current' ? '价格在枢内 · 延伸待核' : '重叠与延伸条件待核';
      if (slot.id === 'departure') {
        status = state === 'current' ? '当前位置观察' : state === 'known' ? '价格位置依据' : status;
        subtitle = '仅价格位置 · 完整次级待核';
      }
      if (row?.evidenceScope === 'center_closed' && state === 'known') {
        if (slot.id === 'extension') { status = '历史范围已保留'; subtitle = '原中枢延伸已结束'; }
        if (slot.id === 'departure') { status = '结束依据已齐'; subtitle = '完整离开与首次不返回'; }
      }
      if (row?.evidenceScope === 'center_promoted') {
        if (slot.id === 'extension' && state === 'known') { status = '原中枢已升阶'; subtitle = '升阶前范围保留'; }
        if (slot.id === 'departure') { status = '上级结构待核'; subtitle = '切换上级核对后续结构'; }
      }
      if (slot.id === 'force') {
        status = state === 'known' || state === 'current' ? '力度依据可查' : status;
        subtitle = '力度核对 · 严格背驰待核';
      }
      if (!available) status = '尚无观察依据';
      return {
        id: slot.id, title: slot.title, next: slot.next, index: available ? index : null,
        available, state, current: state === 'current', status, subtitle,
        detail: typeof row?.detail === 'string' ? row.detail : '',
        evidenceIds: Array.isArray(row?.evidenceIds) ? row.evidenceIds.slice() : []
      };
    });
    const root=context?.snapshot?.recursive_structure?.scope_identity;
    const structure=root?(periods[root.basis_timeframe]||root.basis_timeframe)+'基准'+(level?'以上'+level+'层':''):(level===null?'L待核':'L'+level);
    return {
      title: '阶段流程 · ' + periodLabel + ' / ' + structure,
      timeframe, periodLabel, level, nodes, boundary,
      scope:root?'已声明观察起点和递归层；点击节点查看当前前缀依据。':'图表周期与理论 L 级别分别声明；点击节点查看当前前缀依据。'
    };
  }

  function render(context) {
    const view = model(context);
    const nodeMarkup = view.nodes.map(node => {
      const action = node.available ? ' data-experience-phase="' + node.index + '" aria-haspopup="dialog"' : ' disabled aria-disabled="true"';
      const current = node.current ? ' aria-current="step"' : '';
      const label = node.title + '，' + node.status + '，' + node.subtitle + (node.available ? '，查看当前依据' : '');
      return '<li class="native-stage-item" data-native-stage="' + node.id + '" data-state="' + node.state + '">' +
        '<button type="button" class="native-stage-node"' + action + current + ' aria-label="' + esc(label) + '">' +
        '<span class="native-stage-title">' + node.title + '</span>' +
        '<span class="native-stage-subtitle">' + node.subtitle + '</span>' +
        '<span class="native-stage-status">' + node.status + (node.available ? '<span aria-hidden="true"> ›</span>' : '') + '</span></button>' +
        (node.next ? '<span class="native-stage-connector" aria-hidden="true"><span>' + node.next + '</span><i></i></span>' : '') + '</li>';
    }).join('');
    return '<section class="chan-native-stage" aria-label="' + esc(view.title) + '">' +
      '<div class="native-stage-heading"><h3>' + esc(view.title) + '</h3><span>点选查看依据</span></div>' +
      '<div class="native-stage-diagram">' +
      '<svg class="native-stage-branches" viewBox="0 0 360 468" preserveAspectRatio="none" aria-hidden="true" focusable="false">' +
      '<path d="M 124 423 H 48 Q 24 423 24 399 V 69 Q 24 45 48 45 H 124"/><path class="native-stage-arrow" d="M 119 40 L 124 45 L 119 50"/>' +
      '<path d="M 236 297 H 324 Q 348 297 348 273 V 195 Q 348 171 324 171 H 236"/><path class="native-stage-arrow" d="M 241 166 L 236 171 L 241 176"/>' +
      '<path d="M 236 423 H 300 Q 324 423 324 399 V 321 Q 324 297 300 297 H 236"/><path class="native-stage-arrow" d="M 241 292 L 236 297 L 241 302"/>' +
      '</svg><span class="native-stage-branch-label native-stage-branch-new" aria-hidden="true">中枢新生</span>' +
      '<span class="native-stage-branch-label native-stage-branch-return" aria-hidden="true">回到中枢</span>' +
      '<span class="native-stage-branch-label native-stage-branch-turn" aria-hidden="true">转折观察</span>' +
      '<ol class="native-stage-nodes">' + nodeMarkup + '</ol></div>' +
      '<details class="native-stage-notes"><summary>流程说明</summary><p class="native-stage-boundary">' + view.boundary + '</p>' +
      '<p class="native-stage-scope">' + view.scope + '</p></details></section>';
  }
  return Object.freeze({model, render});
});

;
/* app/chan-native-fidelity.js */
(function () {
  'use strict';
  const $ = id => document.getElementById(id);
  const esc = value => String(value ?? '').replace(/[&<>"']/g, char => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[char]));
  const periods = {'1w':'周线','1d':'日线','60m':'60分钟','30m':'30分钟'};
  let api, workbench, context, mounted = false, frame = 0;
  let previousRoute = '', returnRoute = 'analysis';
  let workspace, panel, toolbar, tools, toolsPopover, microbar;
  const schedule = () => { if (!frame) frame = requestAnimationFrame(() => { frame = 0; arrange(); sync(); }); };
  const put = (node, target) => { if (node && target && node.parentElement !== target) target.append(node); };
  function closeTools() { if (toolsPopover) toolsPopover.hidden = true; tools?.setAttribute('aria-expanded','false'); }
  function leaveChartFocus() {
    if (document.fullscreenElement === workspace) document.exitFullscreen().catch(error => api.toast(error.message));
    document.body.classList.remove('product-fullscreen','experience-focus-mode');
  }
  function arrange() {
    if (!mounted) return;
    const focused=document.body.classList.contains('experience-focus-mode');
    if (focused) {
      if(toolbar.parentElement!==workspace) panel.before(toolbar);
      closeTools();
    } else put(toolbar,toolsPopover);
    put(document.querySelector('.product-chart-utilities'),toolsPopover);
    $('productViewMenu').open=true;
    const replay=$('replayPanel'),chartArea=panel.querySelector('.experience-chart-area');
    if(focused){if(replay!==panel.lastElementChild)panel.append(replay);}
    else if(chartArea&&replay.nextElementSibling!==chartArea)chartArea.before(replay);
    put(document.querySelector('.product-indicator-shortcuts'),microbar);
    const operation=$('productOperationControl'),navigation=$('nativeSignalNavigation'),freshness=$('productMarketFreshness');
    put(operation,toolsPopover);
    if(freshness&&navigation&&navigation.firstElementChild!==freshness)navigation.prepend(freshness);
    put($('productSignalStatus'),$('nativeSignalNavigation'));
    put($('chartPrice'),$('nativeChartQuote'));
    const search=$('productCompactSearch');
    if(search) { put(search,workspace.querySelector('.product-security-navigation')); search.classList.remove('native-search-shortcut'); }
    put($('nativeReplayShortcut'),microbar);
    const analysis=$('productAnalysis'),linked=$('linkedPanel');
    if(innerWidth>760){if(linked&&analysis&&analysis.nextElementSibling!==linked)analysis.after(linked);}
    else put(linked,$('mobileComparisonPanel'));
    put(panel.querySelector('.product-focus-return'),$('nativeChartContext'));
    const header=document.querySelector('.app-header');
    workspace.style.setProperty('--chart-context-top',(header?.getClientRects().length?header.getBoundingClientRect().height:0)+'px');
    const detail=document.querySelector('.product-primary-layers [data-product-visual="signals"]');
    if(detail&&detail.textContent!=='买卖点')detail.textContent='买卖点';
  }
  function sync() {
    if (!context) return;
    const d=context.dataset;
    $('nativeReplayShortcut').setAttribute('aria-expanded',String(context.replayOpen===true));
    const replayText=context.clock?'回放中':context.replayOpen?'收起回放':'回放';if($('nativeReplayShortcut').textContent!==replayText)$('nativeReplayShortcut').textContent=replayText;
    $('nativeReplayShortcut').setAttribute('aria-label',context.replayOpen?'收起历史回放':'历史回放');
    $('nativeReplayShortcut').classList.toggle('active',!!context.clock||context.replayOpen);
    const basis=window.ChanSignalExplanation.scopeLabel(context.snapshot||{recursive_structure:{minimum_resolution:context.structureScope==='primary_model'?d.timeframe:'30m'}},context.centerLevel||0);
    const scope=context.structureScope==='primary_model'&&!context.centerLevel?basis:(periods[d.timeframe]||d.timeframe)+' / '+basis;
    const label=(context.focusReturn?'历史定位 · ':'')+(d.display_name||d.instrument_id)+' · '+scope+(context.clock?' · 回放':'')+' · 截至 '+window.ChanCore.formatTime(context.step.as_of,{timeZone:d.timezone});
    if($('nativeChartContextLabel').textContent!==label)$('nativeChartContextLabel').textContent=label;
    const completeAt=window.ChanNotes.closeAt(d,d.bars[context.step.count-1]),scopeText=(d.synthetic?'合成示例':'历史行情')+' · '+(periods[d.timeframe]||d.timeframe)+' / '+window.ChanSignalExplanation.scopeLabel(context.snapshot||{recursive_structure:{minimum_resolution:context.structureScope==='primary_model'?d.timeframe:'30m'}},context.centerLevel)+' · 本图完整K线截至 '+window.ChanCore.formatTime(completeAt,{timeZone:d.timezone})+(Date.parse(context.step.as_of)!==completeAt?' · 观察截止 '+window.ChanCore.formatTime(context.step.as_of,{timeZone:d.timezone}):'');if($('nativeChartScope').textContent!==scopeText)$('nativeChartScope').textContent=scopeText;
  }
  function mount() {
    if(mounted)return;
    api=window.ChanApp;workbench=window.ChanWorkbench;workspace=document.querySelector('#view-workbench>.workspace');panel=workspace?.querySelector('.chart-panel');toolbar=$('experienceChartToolbar');
    if(!workspace||!panel||!toolbar||!api)return;
    mounted=true;document.body.classList.add('chan-native-fidelity');
    tools=document.querySelector('.product-primary-layers .product-quick-tools');
    tools.removeAttribute('data-mobile-target');tools.innerHTML='工具 <span aria-hidden="true">⌄</span>';tools.setAttribute('aria-label','图表工具');tools.setAttribute('aria-expanded','false');tools.setAttribute('aria-controls','nativeToolsPopover');
    toolsPopover=document.createElement('div');toolsPopover.id='nativeToolsPopover';toolsPopover.className='native-tools-popover';toolsPopover.hidden=true;toolsPopover.innerHTML='<div class="native-tools-heading"><strong>看图工具</strong><button class="text-button" data-native-tools-close>完成</button></div><div id="nativeSearchSlot"></div>';
    document.querySelector('.product-primary-layers').append(toolsPopover);
    tools.onclick=()=>{const show=toolsPopover.hidden;toolsPopover.hidden=!show;tools.setAttribute('aria-expanded',String(show));};
    toolsPopover.querySelector('[data-native-tools-close]').onclick=()=>{closeTools();tools.focus();};
    toolbar.addEventListener('click',event=>{if(event.target.closest('[data-experience]'))closeTools();});
    toolsPopover.addEventListener('click',event=>{if(event.target.closest('.native-search-shortcut,.product-chart-utilities button'))closeTools();});
    document.addEventListener('pointerdown',event=>{if(!toolsPopover.contains(event.target)&&!tools.contains(event.target))closeTools();});
    document.addEventListener('keydown',event=>{if(event.key==='Escape')closeTools();});
    microbar=document.createElement('div');microbar.className='native-chart-microbar';microbar.innerHTML='<button class="native-chart-preferences" type="button" data-product-action="indicators" aria-label="指标设置">☷</button>';panel.before(microbar);
    const more=document.querySelector('.product-layer-more'),replayButton=document.createElement('button');replayButton.id='nativeReplayShortcut';replayButton.type='button';replayButton.textContent='历史回放';replayButton.setAttribute('aria-controls','replayPanel');replayButton.setAttribute('aria-expanded','false');more.querySelector('.tool-popover').append(replayButton);
    replayButton.onclick=()=>{try{workbench.toggleReplay();more.open=false;if(workbench.context()?.replayOpen){$('replayPanel').scrollIntoView({block:'start'});$('replayPlay').focus({preventScroll:true});}}catch(error){api.toast(error.message);}};
    const replayClose=document.createElement('button');replayClose.id='nativeReplayClose';replayClose.className='text-button';replayClose.textContent='结束回放';replayClose.setAttribute('aria-label','结束回放并回到最新');$('replayPanel').querySelector('.replay-heading').append(replayClose);
    replayClose.onclick=()=>{try{workbench.restoreObservation(null,workbench.replayBounds().last,false);workbench.notify();replayButton.focus({preventScroll:true});}catch(error){api.toast(error.message);}};
    const replayDetails=document.createElement('details');replayDetails.className='native-replay-details';replayDetails.innerHTML='<summary>回放说明与结构变化</summary>';replayDetails.append($('replayChanges'),$('replayBasis'));$('replayPanel').append(replayDetails);
    const signalNavigation=document.createElement('div');signalNavigation.id='nativeSignalNavigation';signalNavigation.className='native-signal-navigation';(panel.querySelector('.experience-chart-area')||panel.querySelector('#chartStage')).before(signalNavigation);
    const caution=document.createElement('p');caution.id='productModelCaution';caution.className='product-model-caution';caution.hidden=true;signalNavigation.append(caution);
    const chartContext=document.createElement('div');chartContext.id='nativeChartContext';chartContext.className='native-chart-context';chartContext.innerHTML='<span id="nativeChartContextLabel"></span>';signalNavigation.after(chartContext);
    const legend=document.createElement('div');legend.id='nativeSignalLegend';legend.className='native-signal-legend';legend.innerHTML='<div class="native-signal-key"><span><i class="native-confirmed-dot"></i>已形成买卖点</span><span><i class="native-pending-dot"></i>形成中，仍待核</span></div>';
    const footer=panel.querySelector('.product-chart-footer');
    for(const [action,label] of [['zoomOut','缩小'],['zoomIn','放大'],['resetChartView','重置'],['fullscreen','全屏']]){
      const button=footer.querySelector('[data-product-action="'+action+'"]');
      if(action==='zoomOut'||action==='zoomIn')button.innerHTML='<span aria-hidden="true">'+(action==='zoomOut'?'−':'+')+'</span>';
      let text=button.querySelector('span:not([aria-hidden])');if(!text){text=document.createElement('span');button.append(text);}text.textContent=label;
    }
    const facts=document.createElement('details');facts.id='nativeChartFacts';facts.className='native-chart-facts';facts.innerHTML='<summary>图表说明</summary><div class="native-chart-details"><p id="nativeChartScope"></p><div id="nativeChartQuote"></div></div>';facts.querySelector('.native-chart-details').append(legend);footer.append(facts);
    const reading=document.createElement('nav');reading.className='native-reading-links';reading.setAttribute('aria-label','图表解读导航');reading.innerHTML='<button class="text-button" data-native-section="analysis">结构解读 ↓</button><button class="text-button" data-native-section="comparison">多周期对照 ↓</button>';footer.append(reading);
    for(const heading of [document.querySelector('.product-analysis-tabs'),$('linkedPanel')?.querySelector('.linked-heading')]){
      if(!heading)continue;const button=document.createElement('button');button.className='text-button native-return-chart';button.dataset.nativeSection='chart';button.textContent='回主图 ↑';heading.append(button);
    }
    workspace.addEventListener('click',event=>{const button=event.target.closest('[data-native-section]');if(!button)return;const target=$({analysis:'productAnalysis',comparison:'linkedPanel',chart:'nativeChartContext'}[button.dataset.nativeSection]);if(target){if(target.tagName==='DETAILS')target.open=true;if(button.dataset.nativeSection==='comparison'&&target.hidden)workbench.toggleLinked();requestAnimationFrame(()=>target.scrollIntoView({block:'start',behavior:'instant'}));}});
    const topTabs=document.querySelector('.product-analysis-tabs');topTabs.addEventListener('click',event=>{const button=event.target.closest('[data-product-analysis-tab]');if(button&&innerWidth<=760)requestAnimationFrame(()=>$(button.dataset.productAnalysisTab==='next'?'productNextAnalysis':'productCurrentAnalysis').scrollIntoView({block:'start',behavior:'smooth'}));});
    $('experienceDisplayDialog').addEventListener('close',()=>{if(!document.body.classList.contains('experience-focus-mode'))tools.focus({preventScroll:true});});
    new MutationObserver(schedule).observe(document.body,{attributes:true,attributeFilter:['class']});
    const back=document.querySelector('[data-layout-back]');back.onclick=()=>api.navigate(returnRoute);
    const syncBack=()=>back.setAttribute('aria-label','返回'+({analysis:'分析入口',watch:'自选'}[returnRoute]||'分析入口'));
    window.addEventListener('resize',schedule);window.addEventListener('hashchange',()=>{const route=location.hash.slice(1).split('?')[0];if(route==='workbench'&&['analysis','watch'].includes(previousRoute))returnRoute=previousRoute;if(route!=='workbench')leaveChartFocus();previousRoute=route;syncBack();closeTools();});
    if (new URLSearchParams(location.hash.split('?')[1]).has('surface')) history.replaceState(history.state,'','#workbench');
    syncBack();
    api.subscribe(value=>{context=value;schedule();});arrange();sync();
  }
  window.ChanNativeFidelity={mount};
  function connect(){if(window.ChanExperience?.uiReady)window.ChanExperience.uiReady.then(mount).catch(()=>{});else setTimeout(connect,100);}
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',connect,{once:true});else connect();
})();

;
/* app/chan-native-navigation.js */
/* Native-style product organization over the existing workbench APIs. */
(function (root, factory) {
  'use strict';
  const exported = factory();
  if (typeof module === 'object' && module.exports) module.exports = exported;
  if (root && root.document) {
    root.ChanNativeNavigation = exported;
    const connect = attempt => {
      if (root.ChanApp) {
        Promise.resolve(root.ChanAccount?.ready).then(() => {
          const controller = exported.mount({window: root});
          if (controller && root.ChanAccount) root.ChanTelemetry?.performance?.('workbench_usable', {
            durationMs: root.performance.now(), outcome: 'success',
          });
        }).catch(() => {});
      } else if (attempt < 100) root.setTimeout(() => connect(attempt + 1), 100);
    };
    connect(0);
  }
})(typeof window === 'object' ? window : null, function () {
  'use strict';
  const routes = Object.freeze([
    Object.freeze({route: 'watch', label: '自选', href: '#watch'}),
    Object.freeze({route: 'analysis', label: '分析', href: '#analysis'}),
    Object.freeze({route: 'learn', label: '学习', href: '#settings/learn'}),
    Object.freeze({route: 'settings', label: '我的', href: '#settings'})
  ]);
  const icons = {
    watch: '<path d="m12 3 2.8 5.8 6.4.9-4.6 4.5 1.1 6.3L12 17.5l-5.7 3 1.1-6.3L2.8 9.7l6.4-.9Z"/>',
    analysis: '<path d="M5 4v16h15M8 14l4-5 3 3 5-7"/>',
    learn: '<path d="M12 6v14M3 4h5a4 4 0 0 1 4 3 4 4 0 0 1 4-3h5v14h-5a4 4 0 0 0-4 2 4 4 0 0 0-4-2H3Z"/>',
    settings: '<circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2"/>',
    display: '<rect x="3" y="4" width="18" height="13" rx="3"/><path d="M8 21h8m-4-4v4"/>',
    notes: '<path d="M14 3H4v18h16V9M14 3v6h6M8 13h8M8 17h6"/>',
    data: '<ellipse cx="12" cy="5" rx="8" ry="3"/><path d="M4 5v14c0 4 16 4 16 0V5M4 12c0 4 16 4 16 0"/>',
    runtime: '<path d="M5 4h14v16H5zM8 8h8M8 12h3m2 0h3M8 16h3m2 0h3"/>',
    schemes: '<path d="m12 3 9 5-9 5-9-5 9-5Zm-9 9 9 5 9-5M3 16l9 5 9-5"/>',
    calendar: '<rect x="3" y="5" width="18" height="16" rx="3"/><path d="M7 3v4m10-4v4M3 10h18"/>'
  };
  const periods = {'30m': '30分钟', '60m': '60分钟', '1d': '日线', '1w': '周线'};
  const escape = value => String(value ?? '').replace(/[&<>"']/g, char => ({'&':'&amp;', '<':'&lt;', '>':'&gt;', '"':'&quot;', "'":'&#39;'}[char]));
  const icon = name => '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">' + (icons[name] || icons.settings) + '</svg>';
  const finiteCount = value => Number.isInteger(value) && value >= 0 ? value : null;
  const countText = value => value === null ? '—' : String(value);
  function activeRoute(hash, fallback = 'workbench') {
    const value = String(hash || '').replace(/^#/, '').split('?')[0] || fallback;
    if (['learn', 'settings/learn'].includes(value)) return 'learn';
    if (['workbench', 'analysis'].includes(value)) return 'analysis';
    if (['project', 'import', 'settings'].includes(value)) return 'settings';
    return routes.some(item => item.route === value) ? value : 'analysis';
  }
  function navigationMarkup() {
    return routes.map(item => '<a href="' + item.href + '" data-route="' + item.route + '" data-product-route="' + item.route + '">' + icon(item.route) + '<span>' + item.label + '</span></a>').join('');
  }
  function reconcileNavigation(node, active) {
    if (!node) return false;
    const links = [...node.querySelectorAll('a[data-product-route]')];
    const current = links.length === routes.length && routes.every((item, index) => links[index].getAttribute('href') === item.href && links[index].dataset.route === item.route && links[index].querySelector('span')?.textContent === item.label);
    let changed = !current;
    if (!current) node.innerHTML = navigationMarkup();
    node.classList.add('native-product-nav');
    if (node.getAttribute('aria-label') !== '缠论导航') node.setAttribute('aria-label', '缠论导航');
    for (const link of node.querySelectorAll('a[data-product-route]')) {
      const selected = link.dataset.route === active;
      if (link.classList.contains('active') !== selected) { link.classList.toggle('active', selected); changed = true; }
      if (selected && link.getAttribute('aria-current') !== 'page') { link.setAttribute('aria-current', 'page'); changed = true; }
      if (!selected && link.hasAttribute('aria-current')) { link.removeAttribute('aria-current'); changed = true; }
    }
    return changed;
  }
  function profileSummary(context, workspace, learning, session) {
    const saved = workspace && typeof workspace === 'object' ? workspace : {};
    const notes = learning?.notes && typeof learning.notes === 'object' && !Array.isArray(learning.notes) ? learning.notes : {};
    const account = session?.auth_mode && session.auth_mode !== 'none';
    const username = typeof session?.user?.username === 'string' && session.user.username.trim() ? session.user.username.trim().slice(0, 60) : '';
    return {title: account ? username || (session.user ? '已登录账号' : '尚未登录') : '本机工作区',
      subtitle: account ? '工作区资料保存在当前浏览器' : '当前浏览器 · 资料保存在此设备', badge: account ? (session.user ? '账号模式' : '待登录') : '本机模式',
      watches: Array.isArray(saved.watchlist) ? saved.watchlist.length : finiteCount(context?.watchlist?.length),
      datasets: Array.isArray(context?.datasets) ? context.datasets.length : null,
      learningNotes: learning ? Object.values(notes).filter(value => typeof value === 'string' ? value.trim() : typeof value?.text === 'string' && value.text.trim()).length : null};
  }
  function loadedStocks(context) {
    return [...new Map((Array.isArray(context?.datasets) ? context.datasets : []).filter(row => row && typeof row.instrument_id === 'string').map(row => [row.instrument_id, {symbol: row.instrument_id, name: row.display_name || row.instrument_id, dataset_id: row.id}])).values()];
  }
  function createController(options = {}) {
    const win = options.window || (typeof window === 'object' ? window : null), doc = options.document || win?.document;
    const app = options.app || win?.ChanApp, workspace = options.workspace || win?.ChanWorkspace;
    if (!doc || !app) return null;
    let context = app.context?.() || null, destroyed = false, queued = false, observer, unsubscribe;
    let analysisStock = null, analysisStocks = [], searchController = null, searchTimer, searchGeneration = 0, analysisBusy = false;
    const expandedWatches = new Set();
    const byId = id => doc.getElementById(id);
    const text = (node, value) => { if (node && node.textContent !== String(value)) node.textContent = String(value); };
    const attr = (node, name, value) => { if (node && node.getAttribute(name) !== String(value)) node.setAttribute(name, String(value)); };
    const html = (node, value) => { if (node && node.innerHTML !== value) node.innerHTML = value; };
    const request = win.requestAnimationFrame?.bind(win) || (callback => win.setTimeout(callback, 0));
    function queue() { if (!destroyed && !queued) { queued = true; request(() => { queued = false; refresh(); }); } }
    function formatTime(value) {
      if (!value || !Number.isFinite(Date.parse(value))) return '尚未确定';
      return win.ChanCore?.formatTime ? win.ChanCore.formatTime(value, {year: 'always'}) : value;
    }
    function enhanceSettings() {
      const view = byId('view-settings'), grid = view?.querySelector('.product-settings-grid'); if (!grid) return;
      text(view.querySelector('.product-page-heading h1'), '我的'); attr(view, 'aria-label', '我的');
      let card = byId('nativeProfileCard');
      if (!card) {
        card = doc.createElement('section'); card.id = 'nativeProfileCard'; card.className = 'native-profile-card'; card.setAttribute('aria-label', '当前工作区');
        card.innerHTML = '<div class="native-profile-heading"><span class="native-profile-avatar">' + icon('settings') + '</span><div><h2 data-native-profile-title></h2><p data-native-profile-subtitle></p></div><span class="native-profile-badge" data-native-profile-badge></span></div><dl class="native-profile-stats"><div><dd data-native-profile-watches></dd><dt>自选证券</dt></div><div><dd data-native-profile-datasets></dd><dt>已载入数据</dt></div><div><dd data-native-profile-notes></dd><dt>学习笔记</dt></div></dl>';
        grid.before(card);
      }
      let saved, learning;
      try { saved = workspace?.getState?.(); } catch {}
      try { learning = win.ChanLearning?.exportState?.(); } catch {}
      const profile = profileSummary(context, saved, learning, win.Site?.session);
      const account = win.ChanAccount;
      if (account?.displayName) {
        profile.title = account.displayName;
        profile.subtitle = '工作区资料保存在当前浏览器';
        profile.badge = '已登录';
        account.mountProfile?.(card);
      }
      for (const [key, value] of Object.entries({title:profile.title, subtitle:profile.subtitle, badge:profile.badge, watches:countText(profile.watches), datasets:countText(profile.datasets), notes:countText(profile.learningNotes)})) text(card.querySelector('[data-native-profile-' + key + ']'), value);
      const descriptors = [
        ['显示设置', '外观与指标参数', 'display'], ['观察与学习', '图表笔记与学习记录', 'notes'],
        ['数据管理', '导入、备份与恢复', 'data'], ['行情与计算', '数据来源与当前口径', 'runtime'], ['已保存显示方案', '命名方案与图表偏好', 'schemes']
      ];
      for (const panel of [...grid.children].filter(node => node.matches('section.product-panel'))) {
        const title = panel.querySelector('h2')?.textContent || '工作区设置', descriptor = descriptors.find(item => item[0] === title) || [title, '当前浏览器的工作区资料', 'settings'];
        const section = doc.createElement('details'); section.className = 'native-setting-section';
        section.innerHTML = '<summary>' + icon(descriptor[2]) + '<span><strong>' + escape(title) + '</strong><small>' + escape(descriptor[1]) + '</small></span><span class="native-row-chevron" aria-hidden="true">›</span></summary><div class="native-setting-body"></div>';
        panel.before(section); section.querySelector('.native-setting-body').append(panel); panel.classList.add('native-setting-panel');
      }
    }
    function enhanceWatch() {
      const view = byId('view-watch'), controls = byId('workspaceWatchControls'), rows = byId('productWatchRows'); if (!view || !rows) return;
      const add = view.querySelector('.product-page-heading [data-product-action="search"]');
      if (add) { attr(add, 'aria-label', '添加自选'); attr(add, 'title', '添加自选'); text(add, '＋'); add.classList.add('native-watch-add'); }
      if (controls) {
        const select = controls.querySelector('[data-workspace-group]');
        let tabs = byId('nativeWatchGroups');
        if (select && !tabs) { tabs = doc.createElement('div'); tabs.id = 'nativeWatchGroups'; tabs.className = 'native-watch-groups'; tabs.setAttribute('aria-label', '自选分组'); controls.before(tabs); }
        if (select && tabs) {
          const choices = [...select.options].map(option => ({id: option.value, label: option.value ? option.textContent : '全部'}));
          const markup = choices.map(choice => '<button type="button" data-native-group="' + escape(choice.id) + '">' + escape(choice.label) + '</button>').join('');
          if (tabs.dataset.nativeChoices !== markup) { tabs.innerHTML = markup; tabs.dataset.nativeChoices = markup; }
          for (const button of tabs.querySelectorAll('button')) attr(button, 'aria-pressed', button.dataset.nativeGroup === select.value);
          select.closest('label')?.classList.add('native-group-select');
        }
      }
      for (const row of rows.querySelectorAll('.workspace-watch-row')) {
        const tools = row.querySelector('.workspace-watch-tools'), symbol = row.dataset.workspaceSymbol;
        const existing = row.querySelector('.native-watch-management');
        if (existing) { if (existing.open !== expandedWatches.has(symbol)) existing.open = expandedWatches.has(symbol); continue; }
        if (!tools) continue;
        const detail = doc.createElement('details'); detail.className = 'native-watch-management';
        detail.innerHTML = '<summary aria-label="管理此自选">···</summary><div class="native-watch-management-body"></div>';
        // The workspace republishes rows when context or a watch changes. Keep
        // the user's expansion by symbol before those asynchronous replacements.
        detail.querySelector('summary').addEventListener('click', event => {
          event.preventDefault(); const open = !detail.open;
          if (open) expandedWatches.add(symbol); else expandedWatches.delete(symbol);
          detail.open = open;
        });
        detail.open = expandedWatches.has(symbol);
        tools.before(detail); detail.querySelector('div').append(tools);
        const evidence = row.querySelector('.workspace-watch-open > small');
        if (evidence) { evidence.classList.add('native-watch-observation'); detail.querySelector('div').append(evidence); }
      }
    }
    function analysisStatus(message, error = false) { const status = byId('nativeAnalysisStatus'); text(status, message); if (status) status.classList.toggle('product-error', error); }
    function selectAnalysisStock(stock) {
      analysisStock = {...stock}; const input = byId('nativeAnalysisQuery'); if (input) input.value = stock.name + ' · ' + stock.symbol;
      const results = byId('nativeAnalysisResults'); if (results) results.hidden = true;
      attr(input, 'aria-expanded', false); analysisStatus('已选择 ' + stock.name + '，选择周期后开始分析。'); refreshAnalysisRange();
    }
    function clearAnalysisResults() {
      analysisStocks = [];
      const results = byId('nativeAnalysisResults');
      if (results) { results.hidden = true; html(results, ''); }
      attr(byId('nativeAnalysisQuery'), 'aria-expanded', false);
    }
    async function searchAnalysis() {
      const input = byId('nativeAnalysisQuery'); if (!input || analysisBusy) return;
      if (!input.value.trim()) { cancelAnalysisSearch(); analysisStatus('输入代码或名称，也可选择已载入证券。'); return; }
      searchController?.abort(); const generation = ++searchGeneration; searchController = new AbortController();
      clearAnalysisResults();
      const results = byId('nativeAnalysisResults'); analysisStatus('正在搜索…'); byId('nativeAnalysisCancelSearch').hidden = false;
      try {
        const response = await app.searchStocks(input.value.trim(), {signal: searchController.signal});
        if (generation !== searchGeneration || destroyed) return;
        analysisStocks = Array.isArray(response?.stocks) ? response.stocks : [];
        html(results, analysisStocks.map((stock,index) => '<button type="button" role="option" data-native-analysis-result="' + index + '" aria-selected="false"><strong>' + escape(stock.name || stock.symbol) + '</strong><span>' + escape(stock.symbol) + '</span></button>').join(''));
        results.hidden = !analysisStocks.length; attr(input, 'aria-expanded', analysisStocks.length > 0);
        analysisStatus(analysisStocks.length ? response.message || '选择证券后开始分析。' : '没有找到匹配证券，可调整代码或名称重试。');
      } catch (error) { if (generation === searchGeneration && error.name !== 'AbortError') { if (results) results.hidden = true; attr(input, 'aria-expanded', false); analysisStatus(error.message || '搜索未完成，请重试。', true); } }
      finally { if (generation === searchGeneration) { byId('nativeAnalysisCancelSearch').hidden = true; searchController = null; } }
    }
    function cancelAnalysisSearch() {
      win.clearTimeout(searchTimer); searchGeneration++; searchController?.abort(); searchController = null;
      clearAnalysisResults();
      const button = byId('nativeAnalysisCancelSearch'); if (button) button.hidden = true;
      analysisStatus('搜索已取消，可继续输入或选择已载入证券。');
    }
    function refreshAnalysisRange() {
      const form = byId('nativeAnalysisForm'); if (!form) return;
      const period = form.querySelector('input[name="nativePeriod"]:checked')?.value || '1d';
      const dataset = (context?.datasets || []).filter(row => row.instrument_id === analysisStock?.symbol && row.timeframe === period).slice().sort((left, right) => (Date.parse(right.bars?.at(-1)?.timestamp) || 0) - (Date.parse(left.bars?.at(-1)?.timestamp) || 0))[0];
      const bars = dataset?.bars || [];
      text(byId('nativeAnalysisRange'), bars.length ? formatTime(bars[0].timestamp) + ' — ' + formatTime(bars.at(-1).timestamp) : '载入所选证券与周期后显示');
      text(byId('nativeAnalysisCutoff'), dataset?.id === context?.dataset?.id ? formatTime(context?.step?.as_of) : bars.length ? '载入后按完整K线确定' : '尚未载入');
      const quick = byId('nativeAnalysisLoaded'), stocks = loadedStocks(context);
      const markup = stocks.slice(0, 12).map(stock => '<button type="button" data-native-analysis-loaded="' + escape(stock.symbol) + '">' + escape(stock.name) + '<small>' + escape(stock.symbol) + '</small></button>').join('');
      html(quick, markup || '<p class="product-muted">尚无已载入证券，可先搜索或导入数据。</p>');
    }
    function enhanceAnalysis() {
      const view = byId('view-analysis'); if (!view) return;
      if (!byId('nativeAnalysisForm')) {
        view.classList.add('product-view', 'native-analysis-view'); attr(view, 'aria-label', '缠论分析');
        view.innerHTML = '<div class="product-page-heading"><div><h1>缠论分析</h1></div></div><form id="nativeAnalysisForm" class="native-analysis-form"><label class="native-analysis-field"><span>市场</span><select aria-label="分析市场" disabled><option>A股与指数</option></select></label><label class="native-analysis-field"><span>股票代码 / 名称</span><input id="nativeAnalysisQuery" type="search" role="combobox" aria-autocomplete="list" aria-controls="nativeAnalysisResults" aria-expanded="false" autocomplete="off" placeholder="搜索代码或名称"></label><div class="native-analysis-search-actions"><button type="button" data-native-analysis-search>搜索证券</button><button type="button" id="nativeAnalysisCancelSearch" hidden>取消搜索</button></div><div id="nativeAnalysisResults" class="native-analysis-results" role="listbox" aria-label="选择分析证券" hidden></div><fieldset class="native-analysis-period"><legend>K线周期</legend><div>' + Object.entries(periods).map(([value,label]) => '<label><input type="radio" name="nativePeriod" value="' + value + '"' + (value === '1d' ? ' checked' : '') + '><span>' + label + '</span></label>').join('') + '</div></fieldset><dl class="native-analysis-range"><div><dt>已载入数据范围</dt><dd id="nativeAnalysisRange"></dd></div><div><dt>当前观察截止</dt><dd id="nativeAnalysisCutoff"></dd></div></dl><p id="nativeAnalysisStatus" class="native-analysis-status" role="status" aria-live="polite">选择证券与周期，使用完整历史前缀计算。</p><button type="submit" id="nativeAnalysisSubmit" class="button primary">开始分析</button></form><section class="native-analysis-explanation"><h2>信号是结构观察的起点</h2><p>结合走势、中枢、力度与可知时间核对。形成中、已形成及后续失效分别保留，分析结果可在图表中逐项查看。</p></section><section class="native-analysis-loaded"><h2>已载入证券</h2><div id="nativeAnalysisLoaded"></div></section>';
        const form = byId('nativeAnalysisForm'), input = byId('nativeAnalysisQuery');
        input.addEventListener('input', () => { analysisStock = null; cancelAnalysisSearch(); analysisStatus(input.value.trim() ? '正在查找新的证券…' : '输入代码或名称搜索证券。'); if(input.value.trim())searchTimer = win.setTimeout(searchAnalysis, 280); refreshAnalysisRange(); });
        input.addEventListener('keydown', event => { if (event.isComposing) return; if (['ArrowDown','ArrowUp'].includes(event.key) && !byId('nativeAnalysisResults').hidden) { event.preventDefault(); const options = byId('nativeAnalysisResults').querySelectorAll('button'); options[event.key === 'ArrowDown' ? 0 : options.length - 1]?.focus(); } else if (event.key === 'Escape') { cancelAnalysisSearch(); byId('nativeAnalysisResults').hidden = true; attr(input, 'aria-expanded', false); } else if (event.key === 'Enter' && !analysisStock) { event.preventDefault(); win.clearTimeout(searchTimer); searchAnalysis(); } });
        form.addEventListener('change', refreshAnalysisRange);
        form.addEventListener('submit', async event => {
          event.preventDefault(); if (analysisBusy) return;
          if (!analysisStock) { analysisStatus('请先从搜索结果或已载入证券中选择证券。', true); input.focus(); return; }
          cancelAnalysisSearch(); analysisBusy = true; const submit = byId('nativeAnalysisSubmit'), stock = {...analysisStock};
          for (const control of form.querySelectorAll('input,button')) control.disabled = true;
          text(submit, '正在载入…'); analysisStatus('正在读取 ' + stock.name + ' 的完整可用数据…');
          try {
            const dataset = await app.loadStock(stock, form.querySelector('input[name="nativePeriod"]:checked').value);
            if (!dataset) analysisStatus('本次载入已被新的证券选择替代。'); else analysisStatus('已载入 ' + (dataset.display_name || stock.name) + '，正在图表中计算。');
          } catch (error) { analysisStatus(error.message || '载入未完成，请重试。', true); }
          finally { analysisBusy = false; for (const control of form.querySelectorAll('input,button')) control.disabled = false; text(submit, '开始分析'); }
        });
        if (context?.dataset) selectAnalysisStock({symbol:context.dataset.instrument_id,name:context.dataset.display_name,dataset_id:context.dataset.id});
      }
      refreshAnalysisRange();
    }
    function click(event) {
      const button = event.target.closest('button'); if (!button) return;
      if (button.hasAttribute('data-native-group')) {
        const select = byId('workspaceWatchControls')?.querySelector('[data-workspace-group]');
        if (select && select.value !== button.dataset.nativeGroup) { select.value = button.dataset.nativeGroup; select.dispatchEvent(new win.Event('change', {bubbles:true})); } queue();
      }
      if (button.hasAttribute('data-native-analysis-search')) { win.clearTimeout(searchTimer); searchAnalysis(); }
      if (button.id === 'nativeAnalysisCancelSearch') cancelAnalysisSearch();
      if (button.hasAttribute('data-native-analysis-result')) { const stock = analysisStocks[Number(button.dataset.nativeAnalysisResult)]; if (stock) { cancelAnalysisSearch(); selectAnalysisStock(stock); } }
      if (button.hasAttribute('data-native-analysis-loaded')) { const stock = loadedStocks(context).find(row => row.symbol === button.dataset.nativeAnalysisLoaded); if (stock) { cancelAnalysisSearch(); selectAnalysisStock(stock); byId('nativeAnalysisQuery').focus(); } }
    }
    function keydown(event) {
      const option = event.target.closest('#nativeAnalysisResults [role="option"]');
      if (option && ['ArrowDown','ArrowUp','Escape'].includes(event.key)) {
        event.preventDefault(); const input = byId('nativeAnalysisQuery'), results = byId('nativeAnalysisResults');
        if (event.key === 'Escape') { cancelAnalysisSearch(); input.focus(); }
        else { const items = [...results.querySelectorAll('button')], index = items.indexOf(option); items[(index + (event.key === 'ArrowDown' ? 1 : items.length - 1)) % items.length]?.focus(); }
        return;
      }
    }
    function refresh(value) {
      if (destroyed) return;
      if (value) context = value;
      const active = activeRoute(win.location?.hash, context?.route);
      for (const nav of doc.querySelectorAll('.main-nav,.mobile-bottom-nav')) reconcileNavigation(nav, active);
      enhanceSettings(); enhanceWatch(); enhanceAnalysis();
    }
    doc.body.classList.add('chan-native-navigation');
    doc.addEventListener('click', click); doc.addEventListener('keydown', keydown); win.addEventListener('hashchange', queue);
    refresh();
    if (win.MutationObserver) {
      observer = new win.MutationObserver(queue);
      for (const node of doc.querySelectorAll('.main-nav,.mobile-bottom-nav,#view-settings,#view-watch')) observer.observe(node, {childList:true, subtree:true});
    }
    unsubscribe = app.subscribe?.(value => { context = value; queue(); });
    return {refresh, destroy() { destroyed = true; observer?.disconnect(); unsubscribe?.(); searchController?.abort(); win.clearTimeout(searchTimer); doc.removeEventListener('click', click); doc.removeEventListener('keydown', keydown); win.removeEventListener('hashchange', queue); }};
  }
  let controller;
  return {routes, activeRoute, navigationMarkup, reconcileNavigation, profileSummary, loadedStocks, createController,
    mount(options) { if (!controller) controller = createController(options); return controller; }, refresh(value) { controller?.refresh(value); }};
});
