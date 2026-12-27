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
