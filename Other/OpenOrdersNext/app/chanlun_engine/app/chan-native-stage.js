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
