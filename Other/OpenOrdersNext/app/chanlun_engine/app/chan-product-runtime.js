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
