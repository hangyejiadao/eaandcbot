(function () {
  'use strict';
  const C = typeof module !== 'undefined' && module.exports ? require('./core.js') : window.ChanCore;
  const PERIODS = Object.freeze(['30m', '60m', '1d', '1w']);
  const barsIdentity = new WeakMap();
  const clock = value => typeof value === 'number' ? value : Date.parse(value);
  const finiteClock = value => value != null && Number.isFinite(clock(value));
  const canonical = value => {
    if (value === undefined) return 'null';
    if (value === null || typeof value !== 'object') return JSON.stringify(value);
    if (Array.isArray(value)) return '[' + value.map(canonical).join(',') + ']';
    return '{' + Object.keys(value).sort().filter(key => value[key] !== undefined).map(key => JSON.stringify(key) + ':' + canonical(value[key])).join(',') + '}';
  };
  // A bounded synchronous content fingerprint for cache addressing, not a
  // cryptographic source receipt. The engine retains its independent SHA256.
  function fingerprint(text) {
    let a = 0x811c9dc5, b = 0x9e3779b9, c = 0x85ebca6b, d = 0xc2b2ae35;
    for (let i = 0; i < text.length; i++) {
      const n = text.charCodeAt(i);
      a = Math.imul(a ^ n, 0x01000193); b = Math.imul(b ^ n, 0x85ebca6b);
      c = Math.imul(c ^ n, 0xc2b2ae35); d = Math.imul(d ^ n, 0x27d4eb2f);
    }
    return text.length + ':' + [a, b, c, d].map(n => (n >>> 0).toString(16).padStart(8, '0')).join('');
  }
  function stepAt(plan, cutoff) {
    const empty = {count: 0, as_of: cutoff, base_count: 0};
    if (plan?.blocked || !finiteClock(cutoff)) return empty;
    let last = null;
    for (const step of plan?.steps || []) {
      if (Number.isInteger(step.count) && step.count >= 0 && finiteClock(step.as_of) && clock(step.as_of) <= clock(cutoff)) last = step;
    }
    return last ? {...last} : empty;
  }
  function stepPosition(plan, count, asOf) {
    if (plan?.blocked || !Number.isInteger(count) || count < 0 || asOf != null && !finiteClock(asOf)) return -1;
    const cutoff = asOf == null ? Infinity : clock(asOf);
    let found = -1;
    (plan?.steps || []).forEach((step, index) => {
      if (Number.isInteger(step.count) && step.count <= count && finiteClock(step.as_of) && clock(step.as_of) <= cutoff) found = index;
    });
    return found;
  }
  function metadata(dataset) {
    try { return C.sourceContextMetadata(dataset); } catch { return null; }
  }
  function sourceIdentity(dataset) {
    const source = String(dataset.source || '').trim();
    if (dataset.synthetic === true) return source ? ['synthetic', source] : null;
    // An unnamed CSV is not evidence that independently imported periods came
    // from one source. Declared non-generic sources must match verbatim.
    if (!source || /^(?:未说明|未知|用户导入(?:（来源未说明）)?|unknown|unspecified|imported)$/i.test(source)) return null;
    return ['declared', source];
  }
  function compatible(a, b) {
    if (!a || !b || !a.instrument_id || a.instrument_id !== b.instrument_id || !a.timezone || a.timezone !== b.timezone ||
        !['none', 'forward', 'backward'].includes(a.adjustment) || a.adjustment !== b.adjustment ||
        (a.synthetic === true) !== (b.synthetic === true)) return false;
    const left = metadata(a), right = metadata(b), sa = sourceIdentity(a), sb = sourceIdentity(b);
    if (!left || !right || !sa || !sb || canonical(sa) !== canonical(sb)) return false;
    if (!C.priceBasisCompatible(a, b)) return false;
    if (a.adjustment !== 'none' && (!left.adjustment_method || left.adjustment_method !== right.adjustment_method)) return false;
    for (const key of ['adjustment_method']) if ((left[key] || null) !== (right[key] || null)) return false;
    for (const key of ['factor_sha256', 'adjustment_anchor']) {
      if ((left.source_evidence?.[key] || null) !== (right.source_evidence?.[key] || null)) return false;
    }
    return true;
  }
  function formingWeekCompatible(weekly, source) {
    if (compatible(weekly, source)) return true;
    const left = metadata(weekly), right = metadata(source);
    const a = left?.source_evidence, b = right?.source_evidence;
    const authority = sourceIdentity(weekly);
    // A new day can advance the date of the forward-adjustment anchor without
    // changing any factor. Permit this for the display candle only. The last
    // closed price is still verified against the overlapping 30m data below.
    return !!weekly.instrument_id && weekly.instrument_id === source.instrument_id && weekly.timezone === source.timezone &&
      weekly.synthetic === false && source.synthetic === false &&
      weekly.adjustment === 'forward' && source.adjustment === 'forward' &&
      weekly.market?.cache_status === 'last_verified' && source.market?.cache_status === 'last_verified' &&
      !!weekly.market.provider && weekly.market.provider === source.market.provider &&
      !!authority && canonical(authority) === canonical(sourceIdentity(source)) &&
      !!left?.adjustment_method && left.adjustment_method === right?.adjustment_method &&
      !!a?.factor_sha256 && a.factor_sha256 === b?.factor_sha256 &&
      !!a.adjustment_anchor && b.adjustment_anchor > a.adjustment_anchor;
  }
  // This candle is only a chart preview. Do not add it to any dataset.
  function formingWeek(weekly, source, now = Date.now()) {
    if (weekly?.timeframe !== '1w' || source?.timeframe !== '30m' ||
        weekly.timezone !== 'Asia/Shanghai' || !formingWeekCompatible(weekly, source) ||
        !['bar_open', 'bar_close'].includes(source.timestamp_semantics)) return null;

    const dayMs = 86400000, halfHourMs = 1800000;
    const shanghaiDay = ms => new Date(ms + 8 * 3600000).toISOString().slice(0, 10);
    const today = new Date(shanghaiDay(now) + 'T00:00:00Z');
    const monday = new Date(+today - ((today.getUTCDay() + 6) % 7) * dayMs);
    const firstDate = monday.toISOString().slice(0, 10);
    const friday = new Date(+monday + 4 * dayMs).toISOString().slice(0, 10);
    const startAt = Date.parse(firstDate + 'T00:00:00+08:00');
    const lastWeekAt = C.lastClosedAt(weekly), asOf = C.lastClosedAt(source);
    if (!Number.isFinite(lastWeekAt) || lastWeekAt >= startAt || !Number.isFinite(asOf) ||
        asOf < startAt || asOf > now) return null;

    const {trading_dates: dates, calendar_coverage: coverage} = C.calendarMetadata(source);
    const through = shanghaiDay(asOf);
    if (!coverage || coverage.start > firstDate || coverage.end < through) return null;
    const tradingWeek = dates.filter(date => date >= firstDate && date <= friday);
    const finalDay = coverage.end >= friday ? tradingWeek.at(-1) : friday;
    const expiresAt = Date.parse(finalDay + 'T15:00:00+08:00');
    if (!Number.isFinite(expiresAt) || now >= expiresAt) return null;

    const closes = ['10:00', '10:30', '11:00', '11:30', '13:30', '14:00', '14:30', '15:00'];
    const expected = tradingWeek.filter(date => date <= through).flatMap(date =>
      closes.map(time => Date.parse(date + 'T' + time + ':00+08:00'))).filter(time => time <= asOf);
    if (expected.at(-1) !== asOf) return null;

    const weeklyClose = weekly.bars.find(bar => clock(bar.timestamp) === lastWeekAt)?.close;
    const offset = source.timestamp_semantics === 'bar_open' ? halfHourMs : 0;
    let overlap, next = 0, open, high = -Infinity, low = Infinity, close;
    for (const bar of source.bars) {
      const end = clock(bar.timestamp) + offset;
      if (end === lastWeekAt) overlap = bar.close;
      if (end < startAt || end > asOf) continue;
      if (end !== expected[next] || bar.complete === false || bar.gap_before === true) return null;
      if (next === 0) open = bar.open;
      high = Math.max(high, bar.high);
      low = Math.min(low, bar.low);
      close = bar.close;
      next++;
    }
    // The cache may have rebased its adjusted prices since the weekly chart
    // was loaded. Require the two sources to agree at the last weekly close.
    if (next !== expected.length || ![open, high, low, close, overlap, weeklyClose].every(Number.isFinite) ||
        Math.abs(overlap - weeklyClose) > Math.max(1, Math.abs(weeklyClose)) * 1e-8) return null;
    return {timestamp: new Date(expected[0]).toISOString(), asOf, expiresAt, open, high, low, close};
  }
  function relatedDatasets(current, datasets) {
    const result = {};
    const score = dataset => {
      let end = -Infinity;
      try { end = C.lastClosedAt(dataset); } catch {}
      const observed = clock(dataset.source_evidence?.observed_at);
      return [Number.isFinite(observed) ? observed : -Infinity, end, dataset.bars?.length || 0];
    };
    const newer = (a, b) => {
      const aa = score(a), bb = score(b);
      for (let i = 0; i < aa.length; i++) if (aa[i] !== bb[i]) return aa[i] > bb[i];
      return String(a.id).localeCompare(String(b.id)) > 0;
    };
    for (const dataset of datasets || []) {
      if (!PERIODS.includes(dataset.timeframe) || !compatible(current, dataset)) continue;
      if (!result[dataset.timeframe] || newer(dataset, result[dataset.timeframe])) result[dataset.timeframe] = dataset;
    }
    // The displayed snapshot is the explicit choice for its own period.
    if (PERIODS.includes(current?.timeframe) && compatible(current, current)) result[current.timeframe] = current;
    return result;
  }
  function spanFor(dataset, startTimestamp, endTimestamp, count) {
    const start = clock(startTimestamp), end = clock(endTimestamp);
    if (!Number.isFinite(start) || !Number.isFinite(end) || end < start || !Number.isInteger(count) || count < 1 ||
        !PERIODS.includes(dataset?.timeframe) || !['bar_open', 'bar_close'].includes(dataset.timestamp_semantics) ||
        ['1d', '1w'].includes(dataset.timeframe) && dataset.timestamp_semantics !== 'bar_close') return null;
    const duration = ({'30m': 30, '60m': 60}[dataset.timeframe] || 0) * 60000;
    const limit = Math.min(count, dataset.bars?.length || 0);
    let first = null, last = null;
    for (let i = 0; i < limit; i++) {
      const bar = dataset.bars[i];
      if (bar.complete === false || bar.gap_before === true) break;
      const stamp = clock(bar.timestamp), close = stamp + (dataset.timestamp_semantics === 'bar_open' ? duration : 0);
      if (!Number.isFinite(stamp)) return null;
      // Day/week opens are not supplied by this DTO. Use declared close points
      // rather than inventing an overnight or holiday-spanning bar interval.
      const open = duration ? close - duration : close;
      const hit = duration ? (start === end ? open < start && close >= end : close > start && open < end) : close >= start && close <= end;
      if (hit) { if (first === null) first = i; last = i; }
    }
    return first === null ? null : {start: first, end: last};
  }
  // These calendar buckets describe display coverage only. They are never
  // evidence of a trading-session open, a completed pattern or a future bar.
  const viewportIntervals = new WeakMap();
  function wallParts(at, zone) {
    const parts = new Intl.DateTimeFormat('en-GB', {timeZone: zone, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23'}).formatToParts(new Date(at));
    return Object.fromEntries(parts.filter(part => part.type !== 'literal').map(part => [part.type, Number(part.value)]));
  }
  function localMidnight(day, zone) {
    let at = day;
    for (let i = 0; i < 3; i++) {
      const p = wallParts(at, zone), wall = Date.UTC(p.year, p.month - 1, p.day, p.hour, p.minute, p.second);
      const delta = day - wall;
      if (!delta) return at;
      at += delta;
    }
    return null;
  }
  function viewportInterval(dataset, index) {
    const bar = dataset?.bars?.[index];
    if (!bar || bar.complete === false || !PERIODS.includes(dataset.timeframe) || !['bar_open', 'bar_close'].includes(dataset.timestamp_semantics)) return null;
    const key = [dataset.timeframe, dataset.timestamp_semantics, dataset.timezone].join('|');
    let cached = viewportIntervals.get(dataset);
    if (!cached || cached.bars !== dataset.bars || cached.key !== key) {
      cached = {bars: dataset.bars, key, rows: []}; viewportIntervals.set(dataset, cached);
    }
    const saved = cached.rows[index];
    if (saved?.timestamp === bar.timestamp) return saved.interval;
    const stamp = clock(bar.timestamp);
    if (!Number.isFinite(stamp)) return null;
    const duration = ({'30m': 30, '60m': 60}[dataset.timeframe] || 0) * 60000;
    let from, to;
    if (duration) {
      to = stamp + (dataset.timestamp_semantics === 'bar_open' ? duration : 0); from = to - duration;
    } else {
      if (dataset.timestamp_semantics !== 'bar_close' || !dataset.timezone) return null;
      try {
        const p = wallParts(stamp - 1, dataset.timezone);
        let day = Date.UTC(p.year, p.month - 1, p.day);
        if (dataset.timeframe === '1w') day -= ((new Date(day).getUTCDay() + 6) % 7) * 86400000;
        from = localMidnight(day, dataset.timezone); to = stamp;
      } catch { return null; }
    }
    if (!Number.isFinite(from) || !Number.isFinite(to) || to <= from) return null;
    const interval = {from, to}; cached.rows[index] = {timestamp: bar.timestamp, interval}; return interval;
  }
  function timeWindowForRange(dataset, range, count) {
    const n = Math.min(count, dataset?.bars?.length || 0);
    if (!Number.isInteger(n) || n < 1 || !range || ![range.start, range.end].every(Number.isFinite) || range.end < range.start) return null;
    const from = range.start / 100 * n, to = range.end / 100 * n;
    if (to < -.49 || from > n - .51) return null;
    // Normalize to complete candle slots. Panning a fractional bar must not
    // change the number of candles; the gesture-end fit removes edge fragments.
    const take = Math.max(1, Math.round(to - from + 1));
    const requested = Math.round(from), first = Math.max(0, requested), last = Math.min(n - 1, requested + take - 1);
    if (first > last) return null;
    const a = viewportInterval(dataset, first), b = viewportInterval(dataset, last);
    return a && b && b.to > a.from ? {from: new Date(a.from).toISOString(), to: new Date(b.to).toISOString()} : null;
  }
  function rangeForTimeWindow(dataset, window, count) {
    const n = Math.min(count, dataset?.bars?.length || 0), from = clock(window?.from), to = clock(window?.to);
    if (!Number.isInteger(n) || n < 1 || !Number.isFinite(from) || !Number.isFinite(to) || to <= from) return null;
    let first = -1, last = -1, initial = null, final = null, gap = false;
    for (let i = 0; i < n; i++) {
      const interval = viewportInterval(dataset, i);
      if (!interval) break;
      initial ||= interval; final = interval;
      if (interval.to > from && interval.from < to) { if (first < 0) first = i; last = i; if (dataset.bars[i].gap_before === true) gap = true; }
    }
    if (first < 0) return {count: 0, range: null, logical: null, partial: false, limited: true};
    const a = viewportInterval(dataset, first), b = viewportInterval(dataset, last);
    // The chart range includes both endpoints: N candles span N-1 intervals.
    return {count: last - first + 1, range: {start: first / n * 100, end: last / n * 100},
      logical: {from: first, to: last}, partial: a.from < from || b.to > to,
      limited: gap || initial.from > from || final.to < to};
  }
  const valueOf = item => item?.value ?? item ?? {};
  const geometryOf = item => item?.geometry || valueOf(item).preview_geometry || valueOf(item).geometry || valueOf(item).segment;
  function anchor(item) {
    const v = valueOf(item), g = geometryOf(item), kind = item.kind || v.kind;
    if (!['stroke', 'segment'].includes(kind) || !Array.isArray(g) || g.length !== 5) return null;
    const first = item.start?.timestamp || (item.start?.index ?? g[0]);
    return canonical([kind, first, g[1], g[4], v.level ?? null]);
  }
  function identities(item) {
    const v = valueOf(item), kind = item.kind || v.kind || '';
    return [item.id != null ? 'id:' + kind + ':' + item.id : null,
      v.lineage_id ? 'lineage:' + kind + ':' + v.lineage_id : null,
      v.structural_key ? 'structural:' + kind + ':' + v.structural_key : null,
      v.geometry_key ? 'geometry:' + kind + ':' + v.geometry_key : null,
      anchor(item) ? 'anchor:' + anchor(item) : null].filter(Boolean);
  }
  function stateOf(item) {
    const {id, index, ...standalone} = item;
    return canonical({kind: item.kind, status: item.status, geometry: geometryOf(item), value: item.value ?? standalone});
  }
  function extended(before, after) {
    if (before.kind !== after.kind) return false;
    const a = valueOf(before), b = valueOf(after), ga = geometryOf(before), gb = geometryOf(after);
    if (before.kind === 'center') {
      if (!a.geometry_key || a.geometry_key !== b.geometry_key || a.structural_key && b.structural_key && a.structural_key !== b.structural_key ||
          a.start_i !== b.start_i || a.zd !== b.zd || a.zg !== b.zg || b.end_i <= a.end_i) return false;
      return Array.isArray(a.child_ids) && Array.isArray(b.child_ids) && a.child_ids.every((id, i) => b.child_ids[i] === id);
    }
    if (!['stroke', 'segment'].includes(before.kind) || anchor(before) !== anchor(after) || !Array.isArray(ga) || !Array.isArray(gb)) return false;
    const ai = before.end?.index ?? ga[2], bi = after.end?.index ?? gb[2];
    return bi > ai && (ga[4] === 'up' ? gb[3] >= ga[3] : gb[3] <= ga[3]);
  }
  function diffElements(previousElements, currentElements) {
    const previous = Array.isArray(previousElements) ? previousElements : Object.values(previousElements || {}).flat();
    const current = Array.isArray(currentElements) ? currentElements : Object.values(currentElements || {}).flat();
    const unusedBefore = new Set(previous), unusedAfter = new Set(current), pairs = [];
    for (let priority = 0; priority < 5; priority++) {
      const left = new Map(), right = new Map();
      for (const [items, map] of [[unusedBefore, left], [unusedAfter, right]]) for (const item of items) {
        const key = identities(item).find(id => id.startsWith(['id:', 'lineage:', 'structural:', 'geometry:', 'anchor:'][priority]));
        if (key) map.set(key, (map.get(key) || []).concat(item));
      }
      for (const [key, rows] of left) if (rows.length === 1 && right.get(key)?.length === 1) {
        const before = rows[0], after = right.get(key)[0];
        pairs.push({before, after, basis: key.slice(0, key.indexOf(':'))}); unusedBefore.delete(before); unusedAfter.delete(after);
      }
    }
    const events = [], byId = Object.create(null), counts = {new: 0, extended: 0, withdrawn: 0, revised: 0};
    const add = event => {
      events.push(event); counts[event.type]++;
      if (event.before?.id != null) byId[event.before.id] = event.type;
      if (event.after?.id != null) byId[event.after.id] = event.type;
    };
    for (const pair of pairs) if (stateOf(pair.before) !== stateOf(pair.after)) add({...pair, type: extended(pair.before, pair.after) ? 'extended' : 'revised'});
    for (const before of unusedBefore) add({type: 'withdrawn', before, after: null, basis: 'absent_from_current_view', invalidationProven: false});
    for (const after of unusedAfter) add({type: 'new', before: null, after, basis: 'first_in_compared_view'});
    return {events, byId, counts};
  }
  function relationships(item, groups, snapshot) {
    const rows = Array.isArray(groups) ? groups : Object.values(groups || {}).flat();
    const result = {relatedIds: [], items: [], evidence: [], edges: [], missingIds: [], rawSpans: []};
    if (!item || !snapshot) return result;
    const seenRows = new Set(), seenNodes = new Set(), seenSpans = new Set(), recursive = snapshot.recursive_structure || {};
    const proof = recursive.evidence || recursive;
    const dag = new Map(Object.entries(proof.dag_nodes || {}));
    for (const node of proof.base_primitives || []) if (node?.id) dag.set(node.id, node);
    for (const [id, node] of Object.entries(proof.source_strokes || {})) dag.set(node.id || id, node);
    const aliases = new Map();
    for (const row of rows) for (const id of [row.id, valueOf(row).id, valueOf(row).center_id, valueOf(row).primitive_id,
      ...(valueOf(row).partition_center_ids||[])].filter(Boolean)) aliases.set(id, (aliases.get(id) || new Set()).add(row));
    const valueRows = new Map(), geometryRows = new Map();
    const indexRow = (map, key, row) => map.set(key, (map.get(key) || []).concat(row));
    for (const row of rows) {
      indexRow(valueRows, row.kind + ':' + canonical(valueOf(row)), row);
      indexRow(geometryRows, row.kind + ':' + canonical(geometryOf(row)), row);
    }
    const addRow = (row, reason) => {
      if (!row || seenRows.has(row)) return;
      seenRows.add(row); result.relatedIds.push(row.id); result.items.push(row);
      result.evidence.push({kind: 'chart_element', id: row.id, relation: reason, row});
    };
    const addSpan = (start, end, basis, source = 'chart') => {
      const limit = source === 'chart' ? snapshot.closed_bar_count : recursive.source?.base_closed_count;
      if (!Number.isInteger(start) || !Number.isInteger(end) || start < 0 || end < start || !Number.isInteger(limit) || end >= limit) return;
      const key = canonical([source, start, end, basis]);
      if (!seenSpans.has(key)) { seenSpans.add(key); result.rawSpans.push({start, end, source, basis}); }
    };
    const mapped = id => aliases.get(id)?.size === 1 ? [...aliases.get(id)][0] : null;
    const directLinks = (row, reason) => {
      if (seenRows.has(row)) return;
      addRow(row, reason);
      const v = valueOf(row), g = geometryOf(row);
      if (row.kind === 'segment' && Number.isInteger(v.start_bi) && Number.isInteger(v.end_bi) && v.end_bi >= v.start_bi) {
        const records = snapshot.stroke_records || [];
        if (v.start_bi >= 0 && v.end_bi < records.length) for (let i = v.start_bi; i <= v.end_bi; i++) {
          const matches = valueRows.get('stroke:' + canonical(records[i])) || [];
          if (matches.length === 1) { result.edges.push({from: row.id, to: matches[0].id, basis: 'segment_record_owned_stroke_indices'}); directLinks(matches[0], 'constituent_stroke'); }
        }
      }
      if (row.kind === 'stroke') for (const field of ['start_fractal', 'end_fractal']) {
        const f = v[field]; if (!f) continue;
        const matches = geometryRows.get('fractal:' + canonical([f.i, f.kind, f.price])) || [];
        if (matches.length === 1) { result.edges.push({from: row.id, to: matches[0].id, basis: field}); addRow(matches[0], 'endpoint_fractal'); }
      }
      if (v.actual_range && Number.isInteger(v.actual_range.raw_start_i)) addSpan(v.actual_range.raw_start_i, v.actual_range.raw_end_i, 'actual_range_from_engine');
      else if (row.kind !== 'center' && Array.isArray(g)) {
        const a = snapshot.merged?.[g[0]], b = snapshot.merged?.[row.kind === 'fractal' ? g[0] : g[2]];
        if (a && b) addSpan(a.ri0, b.ri1, 'merged_ownership_from_engine');
      }
    };
    const sameIndexBasis = recursive.source?.matches?.length > 0 && recursive.source.matches.every(m => m.ohlc_match === true && m.primary_index === m.base_raw_start && m.base_raw_start === m.base_raw_end);
    const visit = (id, parent, basis) => {
      if (parent) result.edges.push({from: parent, to: id, basis});
      if (seenNodes.has(id)) return; seenNodes.add(id);
      const node = dag.get(id);
      if (!node) { result.missingIds.push(id); return; }
      const known = node.availability?.observed_at;
      if (known && finiteClock(snapshot.as_of) && (!finiteClock(known) || clock(known) > clock(snapshot.as_of))) { result.missingIds.push(id); return; }
      result.evidence.push({kind: 'proof_node', id, relation: basis, node});
      const row = mapped(id); if (row) directLinks(row, valueOf(row).partition_center_ids?.includes(id) ? 'partition_member_in_natural_view' : basis);
      if (Array.isArray(node.source_raw_span)) addSpan(node.source_raw_span[0], node.source_raw_span[1], 'proof_node_source_raw_span', '30m');
      if (sameIndexBasis) {
        const g = node.source_segment_record?.segment || node.geometry;
        const kind = node.kind === 'primitive_segment' ? 'segment' : node.id?.startsWith('stroke83:') ? 'stroke' : null;
        const matches = kind ? geometryRows.get(kind + ':' + canonical(g)) || [] : [];
        if (matches.length === 1) directLinks(matches[0], 'exact_same_source_geometry');
      }
      for (const field of ['child_ids', 'seed_child_ids', 'source_stroke_ids', 'owned_center_ids']) for (const child of node[field] || []) if (typeof child === 'string') visit(child, id, field);
    };
    directLinks(item, 'selected');
    const root = valueOf(item), rootId = root.center_id || root.primitive_id || root.id;
    if (rootId && dag.has(rootId)) visit(rootId, null, 'selected_proof');
    else for (const field of ['child_ids', 'source_stroke_ids']) for (const id of root[field] || []) if (typeof id === 'string') visit(id, item.id, field);
    return result;
  }
  function divergencePart(row, snapshot, part) {
    if (!row || !snapshot || !finiteClock(snapshot.as_of)) return null;
    const known = row.known_at?.observed_at;
    if (!finiteClock(known) || clock(known) > clock(snapshot.as_of)) return null;
    const id = part === 'center' ? row.center_id : row.compared_movement_ids?.[part === 'first' ? 0 : 1];
    if (!['center', 'first', 'second'].includes(part) || typeof id !== 'string') return null;
    const recursive = snapshot.recursive_structure || {}, proof = recursive.evidence || recursive;
    const node = proof.dag_nodes?.[id], span = node?.source_raw_span;
    if (!Number.isInteger(recursive.source?.base_closed_count) || !node || !Array.isArray(span) || span.length !== 2 || !span.every(Number.isInteger)
        || span[0] < 0 || span[1] < span[0] || span[1] >= recursive.source?.base_closed_count
        || !finiteClock(node.availability?.observed_at) || clock(node.availability.observed_at) > clock(snapshot.as_of)) return null;
    const matches = (recursive.source?.matches || []).filter(m => m.ohlc_match === true
      && m.period_complete === true && m.partial_initial_week !== true
      && Number.isInteger(m.primary_index) && m.primary_index >= 0 && m.primary_index < snapshot.closed_bar_count
      && Number.isInteger(m.base_raw_start) && Number.isInteger(m.base_raw_end)
      && m.base_raw_start <= m.base_raw_end).sort((a, b) => a.base_raw_start - b.base_raw_start);
    let cursor = span[0], first = null, last = null;
    for (const match of matches) {
      if (match.base_raw_end < cursor) continue;
      if (match.base_raw_start > cursor || last && (match.primary_index !== last.primary_index + 1
          || match.base_raw_start !== last.base_raw_end + 1)) return null;
      if (!finiteClock(match.available_at) || clock(match.available_at) > clock(snapshot.as_of)) return null;
      first ||= match; last = match; cursor = match.base_raw_end + 1;
      if (cursor > span[1]) break;
    }
    if (!first || cursor <= span[1]) return null;
    return {id, node, rawStart: span[0], rawEnd: span[1], start: first.primary_index, end: last.primary_index,
      label: part === 'center' ? '所依中枢' : part === 'first' ? '比较段①' : '比较段②'};
  }
  function invalidateDataset(dataset) { if (dataset?.bars) barsIdentity.delete(dataset.bars); }
  function stableKey(dataset, step, engineIdentity, options = {}) {
    if (!dataset || !Array.isArray(dataset.bars)) throw new TypeError('Dataset bars are required.');
    // Treat bars as immutable snapshots. Replace the array after corrections,
    // or increment options.revision / call invalidateDataset for in-place edits.
    let content = barsIdentity.get(dataset.bars);
    if (!content) { content = fingerprint(canonical(dataset.bars)); barsIdentity.set(dataset.bars, content); }
    const {bars, ...meta} = dataset;
    return 'chan-research:v1:' + canonical({dataset: meta, content, step, engine: engineIdentity, options});
  }
  class ResearchCache {
    constructor(options = {}) {
      if (typeof options === 'number') options = {maxEntries: options};
      this.maxEntries = options.maxEntries ?? 32; this.ttlMs = options.ttlMs ?? Infinity; this.now = options.now || Date.now;
      if (!Number.isInteger(this.maxEntries) || this.maxEntries < 1 || !Number.isFinite(this.ttlMs) && this.ttlMs !== Infinity || this.ttlMs < 0) throw new RangeError('Invalid cache bounds.');
      this.entries = new Map(); this.pending = new Map(); this.generation = 0;
    }
    get size() { return this.entries.size; }
    has(key) {
      const entry = this.entries.get(key);
      if (entry && this.now() - entry.at >= this.ttlMs) this.entries.delete(key);
      return this.entries.has(key);
    }
    get(key) {
      if (!this.has(key)) return undefined;
      const entry = this.entries.get(key); this.entries.delete(key); this.entries.set(key, entry); return entry.value;
    }
    set(key, value) {
      this.entries.delete(key); this.entries.set(key, {value, at: this.now()});
      while (this.entries.size > this.maxEntries) this.entries.delete(this.entries.keys().next().value);
      return value;
    }
    getOrCompute(key, loader) {
      if (this.has(key)) return Promise.resolve(this.get(key));
      if (this.pending.has(key)) return this.pending.get(key);
      const generation = this.generation;
      const task = Promise.resolve().then(loader).then(value => {
        if (this.generation === generation) this.set(key, value);
        return value;
      }).finally(() => { if (this.pending.get(key) === task) this.pending.delete(key); });
      this.pending.set(key, task); return task;
    }
    clear() { this.generation++; this.entries.clear(); this.pending.clear(); }
  }
  const API = {PERIODS, stepAt, stepPosition, compatible, formingWeek, relatedDatasets, spanFor, timeWindowForRange, rangeForTimeWindow, diffElements, relationships, divergencePart, stableKey, invalidateDataset, ResearchCache};
  if (typeof module !== 'undefined' && module.exports) module.exports = API;
  if (typeof window !== 'undefined') window.ChanResearch = API;
})();
