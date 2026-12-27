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
