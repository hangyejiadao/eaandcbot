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
