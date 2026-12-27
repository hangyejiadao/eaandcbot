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
