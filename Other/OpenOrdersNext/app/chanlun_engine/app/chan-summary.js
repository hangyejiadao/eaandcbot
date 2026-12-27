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
