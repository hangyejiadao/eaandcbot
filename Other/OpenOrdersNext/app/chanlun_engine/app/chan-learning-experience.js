(function () {
  'use strict';
  const Content = window.ChanLearningContent, Core = window.ChanLearningCore, Book = window.ChanBookIndex;
  const accountMode = !!document.querySelector?.('meta[name="chanlun-account-mode"]');
  function storageKey() {
    if (!accountMode) return Core.KEY;
    const workspace = window.ChanAccount?.workspaceName;
    if (!workspace) throw new Error('请先登录工作区。');
    return Core.KEY + ':' + workspace;
  }
  const esc = value => String(value ?? '').replace(/[&<>"']/g, ch => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'}[ch]));
  const sections = {guide: '新手入门', glossary: '名词小词典', courses: '缠论入门', book: '缠中说禅108课', reading: '阅读拓展', cases: '图上案例', themes: '进阶主题', evidence: '图表证据术语', records: '学习记录与备份'};
  const period = value => ({'30m': '30分钟', '60m': '60分钟', '1d': '日线', '1w': '周线'}[value] || value || '未知周期');
  const stamp = value => window.ChanCore?.formatTime ? window.ChanCore.formatTime(value, {empty: '未记录'}) : value || '未记录';
  let api = null, workbench = null, host = null, mounted = false, unsubscribe = null;
  let learning = Core?.emptyState(), section = 'home', topicId = 'inclusion', caseId = 'inclusion-fractal', chapterNumber = 62;
  let detailId = '', courseId = '', guideId = '', termId = '', tab = 'basic';
  let query = '', message = '', warning = '', origin = null, busy = false, previousRoute = '', lastLearningHash = '', saveTimer = null, availability = '';

  function notify(text) { message = text; if (api?.toast) api.toast(text); updateStatus(); }
  function updateStatus() {
    const node = host?.querySelector('#chanLearningStatus');
    if (node) { node.textContent = warning || message; node.classList.toggle('learning-warning', !!warning); }
  }
  function persist(next) {
    const clean = Core.validateState(next);
    try { localStorage.setItem(storageKey(), JSON.stringify(clean)); warning = ''; }
    catch { warning = '浏览器未允许保存，当前修改仅在本页。请先导出学习记录。'; }
    learning = clean; updateStatus(); return !warning;
  }
  function exportState() { return Core.validateState(learning || Core.emptyState()); }
  function importState(value) {
    const clean = Core.validateState(value), encoded = JSON.stringify(clean);
    try { localStorage.setItem(storageKey(), encoded); }
    catch { throw new Error('浏览器未允许保存，学习记录没有被替换。请先导出当前记录。'); }
    clearTimeout(saveTimer); learning = clean; warning = ''; message = '学习记录已恢复到当前浏览器。';
    if (mounted) render(); return exportState();
  }
  function readState() {
    try { const value = localStorage.getItem(storageKey()); learning = value ? Core.validateState(JSON.parse(value)) : Core.emptyState(); }
    catch { learning = Core.emptyState(); warning = '原有学习记录暂时无法读取，存储副本已保留。可导入有效备份或先导出当前记录。'; }
  }
  function rememberOrigin(sourceObject) {
    const ctx = workbench?.context?.();
    origin = Core.captureReturn(ctx, workbench?.viewport?.(), {scrollY: window.scrollY, object: sourceObject || ctx?.selected});
  }
  function open(topic, context) {
    if (!mounted && !mount({api: window.ChanApp})) return false;
    const route = location.hash.slice(1).split('?')[0];
    if (!['learn', 'settings/learn'].includes(route)) rememberOrigin(context);
    else if (context && !origin) rememberOrigin(context);
    go({topic: Core.topicFor(topic)}); return true;
  }
  function findTerm(id) { return Content.glossary.find(row => row.id === id) || Content.evidenceTerms.find(row => row.id === id); }
  function readHash() {
    const raw = location.hash.slice(1), route = raw.split('?')[0];
    if (!['settings/learn', 'learn'].includes(route)) { previousRoute = route; return; }
    if (!['settings/learn', 'learn'].includes(previousRoute) && !origin) rememberOrigin();
    if (raw !== lastLearningHash) message = '';
    lastLearningHash = raw;
    previousRoute = route;
    const params = new URLSearchParams(raw.includes('?') ? raw.slice(raw.indexOf('?') + 1) : '');
    section = Object.hasOwn(sections, params.get('section')) ? params.get('section') : 'home';
    tab = params.get('tab') === 'advanced' ? 'advanced' : 'basic';
    query = (params.get('q') || '').slice(0, 160); detailId = '';
    if (params.has('topic')) { topicId = Core.topicFor(params.get('topic')); section = 'themes'; detailId = topicId; }
    if (params.has('course') && Content.courses.some(row => row.id === params.get('course'))) { courseId = params.get('course'); section = 'courses'; detailId = courseId; }
    if (params.has('guide') && Content.guides.some(row => row.id === params.get('guide'))) { guideId = params.get('guide'); section = 'guide'; detailId = guideId; }
    if (params.has('case') && Content.cases.some(row => row.id === params.get('case'))) { caseId = params.get('case'); section = 'cases'; detailId = caseId; }
    if (params.has('term')) { const item = findTerm(params.get('term')); if (item) { termId = item.id; section = Content.glossary.includes(item) ? 'glossary' : 'evidence'; detailId = termId; } else { section = 'glossary'; message = '没有找到这个词条，可搜索词典或返回学习首页。'; } }
    if (params.has('lesson')) { const value = Number(params.get('lesson')); if (Number.isInteger(value) && value >= 1 && value <= 108) { chapterNumber = value; section = 'book'; detailId = String(value); } }
    render();
  }
  function go(params = {}, scroll = true) {
    flush(); const values = new URLSearchParams();
    if (tab === 'advanced' && params.tab === undefined) values.set('tab', 'advanced');
    for (const [key, value] of Object.entries(params)) if (value !== null && value !== undefined && value !== '') values.set(key, String(value));
    api.navigate('settings/learn' + (values.size ? '?' + values.toString() : ''));
    readHash(); if (scroll) window.scrollTo({top: 0, behavior: 'instant'});
  }
  function topicButton(id, label) { return '<button class="button" data-learning-topic="' + esc(id) + '">' + esc(label || Content.topics.find(row => row.id === id)?.title) + ' →</button>'; }
  function sourceMarkup(item) {
    const links = (item.sources || []).map(id => Content.sources[id]).filter(Boolean).map(row => '<a href="' + esc(row.href) + '" target="_blank" rel="noopener">' + esc(row.label) + '</a>');
    if (!links.length && !item.chapters?.length) return '';
    return '<details class="learning-sources"><summary>依据与解释范围</summary>' + (item.chapters?.length ? '<p>原著讲次 ' + item.chapters.map(number => '<button class="learning-inline-link" data-learning-chapter="' + number + '">' + number + '</button>').join('、') + '；2015整理本的作者正文与编者注解分开核对。</p>' : '') + (links.length ? '<p>' + links.join(' · ') + '</p>' : '') + '</details>';
  }
  function contextMarkup() {
    if (!origin) return '';
    const object = origin.object?.label || ({fractal: '分型', stroke: '笔', segment: '线段', center: '中枢', signal: '信号', divergence: '力度观察'}[origin.object?.kind]) || '';
    const basis=origin.structureScope==='primary_model'?origin.timeframe:'30m',model=period(basis)+'基准'+(origin.centerLevel?'以上'+origin.centerLevel+'层':'');
    return '<aside class="learning-context" aria-label="学习来源"><button class="learning-inline-link" data-learning-action="return" ' + (busy ? 'disabled' : '') + '>返回原图与位置 →</button><span>' + esc(origin.name || origin.instrument) + ' · ' + esc(model) + '</span><small>观察截至 ' + esc(stamp(origin.asOf)) + (object ? ' · 来源对象：' + esc(object) : '') + '</small></aside>';
  }
  function icon(name) {
    const paths = {guide: '<path d="M5 4h10l4 4v12H5zM15 4v5h4M8 12h8M8 16h6"/>', glossary: '<path d="M4 5h6c2 0 2 1 2 1s0-1 2-1h6v14h-6c-2 0-2 1-2 1s0-1-2-1H4zM12 6v14"/>', courses: '<path d="m3 8 9-4 9 4-9 4zM6 10v6c4 3 8 3 12 0v-6M21 8v8"/>', book: '<path d="M5 4h14v17H6a2 2 0 0 1 0-4h13M8 7h7M8 11h7"/>', reading: '<path d="M5 5h9v14H5zM14 8h5v13h-9M8 8h3M8 11h3"/>', cases: '<path d="M4 4v16h17M7 14l4-4 4 3 5-6M17 7h3v3"/>', records: '<path d="M7 4h10v17H5V4h2M8 2h8v5H8zM8 11h6M8 15h5"/>', themes: '<path d="m12 3 9 5-9 5-9-5zM3 12l9 5 9-5M3 16l9 5 9-5"/>', evidence: '<path d="M10 4h9v13h-9M5 8h9v13H5zM8 12h3M8 16h3"/>'};
    return '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">' + (paths[name] || paths.reading) + '</svg>';
  }
  function entry(id, title, description, count) {
    return '<button class="learning-entry" data-learning-section="' + id + '"><span class="learning-entry-icon">' + icon(id) + '</span><span class="learning-entry-copy"><strong>' + esc(title) + '</strong><span>' + esc(description) + '</span></span><span class="learning-entry-count">' + esc(count) + '</span><span class="learning-chevron" aria-hidden="true">›</span></button>';
  }
  function renderHome(body) {
    if (tab === 'advanced') {
      body.innerHTML = '<p class="learning-home-intro">按来源研读、在图上复核，保留自己的理解与疑问。</p><section class="learning-home-group"><h2>进一步理解</h2>' + entry('themes', '进阶主题', '把结构、时序、条件与复盘串起来', '9个主题') + entry('evidence', '图表证据术语', '读懂来源、形成状态与观察时点', Content.evidenceTerms.length + '个词') + '</section><section class="learning-home-group"><h2>研读与练习</h2>' + entry('reading', '原著与阅读路径', '区分作者正文、整理注解与工程选择', Content.readingPaths.length + '条路径') + entry('cases', '图上案例', '用明确标注的合成输入逐步核对', Content.cases.length + '组') + '</section><section class="learning-home-group"><h2>我的记录</h2>' + entry('records', '学习记录与备份', '进度、主题笔记和案例自评', '本机') + '</section>'; return;
    }
    body.innerHTML = '<p class="learning-home-intro">从认识工作台开始，逐步读懂市场与缠论。</p><section class="learning-home-group"><h2>认识工作台</h2>' + entry('guide', '新手入门', '先熟悉操作，再理解每一层证据', Content.guides.length + '篇') + entry('glossary', '名词小词典', '市场、财务与结构概念，随时查一查', Content.glossary.length + '个词') + '</section><section class="learning-home-group"><h2>学缠论</h2>' + entry('courses', '缠论入门', '从包含、分型到中枢与三类点', Content.courses.length + '篇') + entry('book', '缠中说禅108课', '真实讲次目录与逐讲独立导读', Book?.chapters.length ? Book.chapters.length + '课' : '待加载') + '</section><section class="learning-home-group"><h2>延伸阅读</h2>' + entry('reading', '缠论书籍与阅读路径', '带着问题研读，分清版本与解释边界', Content.readingPaths.length + '条路径') + entry('cases', '图上案例', '回到图里，用完整前缀观察结构', Content.cases.length + '组') + '</section><button class="learning-home-records" data-learning-section="records">学习记录与备份 <span aria-hidden="true">›</span></button>';
  }
  function currentItem() {
    if (!detailId) return null;
    if (section === 'themes') return Content.topics.find(row => row.id === topicId);
    if (section === 'courses') return Content.courses.find(row => row.id === courseId);
    if (section === 'guide') return Content.guides.find(row => row.id === guideId);
    if (section === 'glossary' || section === 'evidence') return findTerm(termId);
    if (section === 'cases') return Content.cases.find(row => row.id === caseId);
    return section === 'book' ? Book?.get(chapterNumber) : null;
  }
  function render() {
    if (!host) return;
    host.classList.add('chan-learning');
    const item = currentItem(), home = section === 'home', searchable = !home && !detailId && !['reading', 'records'].includes(section);
    const header = home ? '<header class="learning-page-heading"><h1>学习</h1></header><nav class="learning-level-tabs" aria-label="学习层次"><button data-learning-tab="basic" ' + (tab === 'basic' ? 'aria-current="page"' : '') + '>基础学习</button><button data-learning-tab="advanced" ' + (tab === 'advanced' ? 'aria-current="page"' : '') + '>进阶研读</button></nav>' : '<button class="learning-back" data-learning-action="' + (detailId ? 'directory' : 'home') + '">‹ ' + esc(detailId ? '返回' + sections[section] : '学习') + '</button><header class="learning-page-heading learning-subpage-heading"><h1' + (section === 'book' && detailId ? ' id="chanBookTitle"' : '') + ' tabindex="-1">' + esc(item?.title || sections[section]) + '</h1>' + (!detailId ? '<p>' + esc(section === 'glossary' ? '每个词都有定义、例子与解释边界。' : section === 'book' ? '按真实讲次研读；本站提供独立导读，不托管原书全文。' : section === 'evidence' ? '工作台原有专用词条，帮助核对图上的证据。' : '选择一项，继续阅读。') + '</p>' : '') + '</header>';
    host.innerHTML = header + (detailId ? contextMarkup() : '') + (searchable ? '<div class="learning-search-row"><label for="chanLearningQuery"><span class="learning-search-label">' + (section === 'book' ? '搜索讲次、标题或导读概念' : '搜索当前分组') + '</span><input id="chanLearningQuery" type="search" maxlength="160" placeholder="' + (section === 'book' ? '讲次、标题或概念' : section === 'glossary' ? '搜索名称、缩写或概念' : '搜索概念、问题或操作') + '" value="' + esc(query) + '"></label></div>' : '') + '<div id="chanLearningBody"></div><p id="chanLearningStatus" class="learning-status" role="status" aria-live="polite"></p><input id="chanLearningFile" type="file" accept=".json,application/json" hidden>';
    renderBody(); updateStatus();
  }
  function directoryRow(data, number, attribute, value, description) {
    return '<button class="learning-directory-row" ' + attribute + '="' + esc(value) + '">' + (number ? '<span class="learning-row-number">' + esc(number) + '</span>' : '') + '<span class="learning-row-copy"><strong>' + esc(data.title) + '</strong>' + (description ? '<span>' + esc(description) + '</span>' : '') + '</span><span class="learning-chevron" aria-hidden="true">›</span></button>';
  }
  function renderDirectory(body, rows) {
    if (!rows.length) { body.innerHTML = '<div class="product-empty"><h2>' + (section === 'book' ? '没有匹配的讲次' : '没有匹配内容') + '</h2><p>调整搜索词，或返回当前目录。</p><button class="button" data-learning-action="clearQuery">清空搜索</button></div>'; return; }
    if (section === 'glossary' || section === 'evidence') {
      const groups = [...new Set(rows.map(row => row.group))];
      body.innerHTML = '<p class="learning-result-count">' + rows.length + ' / ' + (section === 'glossary' ? Content.glossary.length : Content.evidenceTerms.length) + ' 个词</p><div class="learning-dictionary-list" id="chanLearningGlossary">' + groups.map(group => '<section class="learning-directory-group"><h2>' + esc(group) + '</h2><div class="learning-directory-card">' + rows.filter(row => row.group === group).map(row => directoryRow(row, '', 'data-learning-term', row.id, row.definition)).join('') + '</div></section>').join('') + '</div>'; return;
    }
    const all = section === 'book' ? Book?.chapters || [] : Core.search(section, '');
    const attr = {guide: 'data-learning-guide', courses: 'data-learning-course', themes: 'data-learning-topic', cases: 'data-learning-case', book: 'data-learning-chapter'}[section];
    body.innerHTML = '<p class="learning-result-count">' + rows.length + ' / ' + all.length + (section === 'book' ? ' 讲' : section === 'cases' ? ' 组' : ' 篇') + '</p>' + (section === 'book' ? '<p class="learning-catalogue-scope">' + esc(Book?.edition.title || '') + ' · 独立导读</p>' : '') + '<nav class="learning-directory-card" id="' + (section === 'book' ? 'chanBookChapterList' : 'chanLearningTopicList') + '" aria-label="' + esc(sections[section]) + '目录">' + rows.map(row => {
      const index = all.indexOf(row), done = section === 'themes' && learning.completed[row.id];
      return directoryRow(row, done ? '✓' : String(row.number || index + 1).padStart(2, '0'), attr, row.number || row.id, row.text || row.intro || row.goal || (section === 'book' ? '' : ''));
    }).join('') + '</nav>';
  }
  function renderBody() {
    const body = host.querySelector('#chanLearningBody'); if (!body) return;
    if (section === 'home') return renderHome(body);
    if (section === 'book' && !Book) return renderBook(body, null);
    if (section === 'records') return renderRecords(body);
    if (section === 'reading') { body.innerHTML = '<div class="learning-reading-paths">' + Content.readingPaths.map(row => '<article class="learning-reading-card"><h2>' + esc(row.title) + '</h2><p>' + esc(row.text) + '</p><button class="button" data-learning-section="' + row.section + '">' + esc(row.action) + ' →</button></article>').join('') + '</div><p class="learning-content-note">本站文字为独立组织的学习说明，未复制竞品课程正文或插图。阅读路径不包含付费课程、购买或荐股服务。</p>'; return; }
    if (!detailId) return renderDirectory(body, Core.search(section, query));
    const item = currentItem();
    if (!item) { body.innerHTML = '<div class="product-empty"><h2>内容暂不可用</h2><button class="button" data-learning-action="directory">返回目录</button></div>'; return; }
    if (section === 'guide') {
      body.innerHTML = '<article class="learning-article learning-guide-detail"><p class="learning-intro">' + esc(item.text) + '</p><h2>可以这样开始</h2><ol>' + item.steps.map(text => '<li>' + esc(text) + '</li>').join('') + '</ol><div class="learning-actions">' + topicButton(item.topic, '继续理解对应概念') + '</div>' + sourceMarkup(item) + '<p class="learning-content-note">操作说明以当前实际可用的入口与数据为准；没有接入的数据或功能保留缺口。</p></article>'; return;
    }
    if (section === 'themes' || section === 'courses') return renderTopic(body, item);
    if (section === 'glossary' || section === 'evidence') {
      body.innerHTML = '<article class="learning-article learning-term-detail" id="learning-term-' + esc(item.id) + '"><p class="learning-term-definition">' + esc(item.definition) + '</p><section class="learning-example"><h2>举个例子</h2><p>' + esc(item.example) + '</p></section><section class="learning-not-means"><h2>它不代表</h2><p>' + esc(item.boundary) + '</p></section>' + (item.topic ? '<div class="learning-actions">' + topicButton(item.topic, '学习对应主题') + '</div>' : '') + sourceMarkup(item) + '<p class="learning-content-note">这里只解释概念。示意例子不代表真实行情或公司的数据；收录术语不表示本站已接入相应指标、财务评分或第三方算法。</p></article>'; return;
    }
    if (section === 'cases') return renderCase(body, item);
    renderBook(body, item);
  }
  function recordMarkup(id) {
    const note = learning.notes[id];
    return '<section class="learning-record" aria-label="我的学习记录"><div class="learning-record-heading"><h2>我的学习记录</h2><label><input id="productTopicCompleted" data-record-topic="' + esc(id) + '" type="checkbox" ' + (learning.completed[id] ? 'checked' : '') + '> 已学此主题</label></div><label for="productLearningNote">概念理解与待核问题</label><textarea id="productLearningNote" rows="5" maxlength="4000" data-learning-note="' + esc(id) + '" placeholder="写下自己的理解、证据和疑问。">' + esc(note?.text || '') + '</textarea><p class="learning-note-status" id="productLearningSaveStatus">' + (note?.updated_at ? '最近保存 ' + esc(stamp(note.updated_at)) : '输入后自动保存在本浏览器。') + '</p><button class="learning-inline-link" data-learning-section="records">管理学习记录与备份 →</button></section>';
  }
  function renderTopic(body, item) {
    const id = item.recordTopic || item.id;
    body.innerHTML = '<article class="learning-article learning-lesson" id="productLesson"><p class="learning-intro">' + esc(item.intro) + '</p>' + item.paragraphs.map(text => '<p>' + esc(text) + '</p>').join('') + '<section class="learning-not-means"><h2>解释边界</h2><p>' + esc(item.boundary) + '</p></section><h2>图上观察清单</h2><ul>' + item.checks.map(text => '<li>' + esc(text) + '</li>').join('') + '</ul><div class="learning-actions">' + (origin ? '<button class="button" data-learning-action="return">在原图核对 →</button>' : '<button class="button" data-learning-action="current">到当前图核对 →</button>') + '<button class="button" data-learning-case="' + item.caseId + '">对应合成案例 →</button></div>' + sourceMarkup(item) + (item.id === 'macd' ? '<p class="learning-content-note">本篇与“力度与背驰观察”共用学习记录，已有主题笔记保留。</p>' : '') + recordMarkup(id) + '</article>';
  }
  function renderCase(body, item) {
    const review = learning.reviews[caseId] || {checks: [], text: ''};
    const loaded = !!workbench?.context?.()?.datasets?.some(row => row.id === item.datasetId && row.synthetic === true), ready = loaded || typeof workbench?.openTeachingCase === 'function';
    body.innerHTML = '<article class="learning-article learning-lesson"><span class="learning-data-badge">合成教学数据</span><p class="learning-intro">' + esc(item.goal) + '</p><p>打开后由当前自有引擎按实际完整前缀计算。没有预填的买卖点答案；未检出、未形成、不可比和缺口都保留。</p><div class="learning-actions"><button class="button primary" data-learning-action="loadCase" ' + (busy || !ready ? 'disabled' : '') + '>打开合成案例 →</button><button class="button" data-learning-action="replayCase" ' + (busy || !ready ? 'disabled' : '') + '>从较早前缀练习 →</button></div>' + (ready && !loaded ? '<p class="product-muted">将按需载入内置合成案例，已有证券和笔记保留。</p>' : '') + (!ready ? '<p class="learning-warning">案例数据尚未载入或已从工作区移除。可在数据管理中恢复内置示例；不会改用不明来源数据。</p><a class="button" href="#project">前往数据管理</a>' : '') + '<div class="learning-related">' + item.topics.map(id => topicButton(id)).join('') + '</div><section class="learning-record"><h2>个人观察清单</h2><p>勾选代表自己完成了核对，不是系统判分或算法认证。</p>' + item.checks.map((text, i) => '<label class="learning-review-check"><input type="checkbox" data-learning-review="' + i + '" ' + (review.checks.includes(i) ? 'checked' : '') + '> <span>' + esc(text) + '</span></label>').join('') + '<label for="chanLearningReview">观察与复盘笔记</label><textarea id="chanLearningReview" rows="5" maxlength="4000" data-learning-case-note="' + caseId + '" placeholder="记录观察时点、证据与尚缺条件。">' + esc(review.text) + '</textarea><p class="learning-note-status" id="productLearningSaveStatus">' + (review.updated_at ? '最近保存 ' + esc(stamp(review.updated_at)) : '输入后自动保存在本浏览器。') + '</p><button class="learning-inline-link" data-learning-section="records">管理学习记录与备份 →</button></section></article>';
  }
  function renderBook(body, item) {
    if (!Book) { body.innerHTML = '<div class="product-empty"><h2>章节目录尚未加载</h2><p>请刷新页面后重试。没有加载的导读不以空白章节代替。</p></div>'; return; }
    const rows = Core.search('book', query), list = rows.some(row => row.number === item.number) ? rows : Book.chapters;
    const source = item.source, index = list.findIndex(row => row.number === item.number), previous = list[index - 1], next = list[index + 1];
    const linkedCases = Content.cases.filter(row => row.topics.some(id => item.topics.includes(id)));
    body.innerHTML = '<article class="learning-article learning-book-detail" aria-labelledby="chanBookTitle"><p class="learning-catalogue-scope">第 ' + item.number + ' 讲 · 整理本来源标题</p><p class="learning-book-attribution">独立导读 · 本站改写的阅读提示，非原著逐字正文</p><p class="learning-book-summary">' + esc(item.summary) + '</p><section class="learning-not-means"><h2>本讲边界与争议</h2><p>' + esc(item.boundary) + '</p></section>' + (item.topics.length ? '<h2>在图上继续核对</h2><p>以下练习使用本站合成数据，不是原著历史示例的精确转录。</p><div class="learning-related">' + item.topics.map(id => topicButton(id)).join('') + '</div><div class="learning-related">' + linkedCases.map(row => '<button class="button" data-learning-case="' + row.id + '">' + esc(row.title) + ' · 合成案例 →</button>').join('') + '</div>' : '<p class="learning-content-note">本讲侧重历史叙事或资源约束，当前不映射为计算算子或预设信号案例。可用观察笔记区分事实、自述与推断。</p>') + '<details class="learning-sources learning-book-source"><summary>本讲来源定位与解释范围</summary><dl><dt>版本与归属</dt><dd>' + esc(Book.edition.edition) + '；作者归属正文与编者补充分开记录。</dd><dt>章节</dt><dd>' + esc(source.section) + ' · ' + esc(source.heading) + '</dd><dt>正文定位</dt><dd>' + source.authorEvidence.map(row => esc(row.location) + ' · 字符 ' + row.start + '—' + row.end).join('<br>') + '</dd><dt>章节文本范围</dt><dd>校对登记文本字符 ' + source.textRange[0] + '—' + source.textRange[1] + '；这些是文本位置，不是书页。</dd><dt>原件 EPUB SHA-256</dt><dd>' + esc(Book.edition.originalEpubSha256) + '</dd><dt>登记文本 SHA-256</dt><dd>' + esc(Book.edition.registeredTextSha256) + '</dd><dt>本讲知识卡 SHA-256</dt><dd>' + esc(source.knowledgeCardSha256) + '</dd></dl><p>' + esc(Book.edition.sourceAttribution) + '</p><p>未认证原博客逐字一致，未附原书正文或图片；知识卡核对不表示完成任意行情的唯一划分或收益证明。</p></details><div class="learning-book-pagination"><button class="button" data-learning-chapter="' + (previous?.number || item.number) + '" ' + (!previous ? 'disabled' : '') + '>← 上一讲</button><button class="button" data-learning-chapter="' + (next?.number || item.number) + '" ' + (!next ? 'disabled' : '') + '>下一讲 →</button></div></article>';
  }
  function renderRecords(body) {
    const count = Content.topics.filter(row => learning.completed[row.id]).length;
    const notes = Content.topics.filter(row => learning.notes[row.id]?.text || learning.completed[row.id]);
    body.innerHTML = '<section class="learning-records-panel"><p class="learning-records-progress" id="productLearningProgress">主题已学 ' + count + ' / 9</p><p>主题笔记、学习进度与案例自评仅保存在当前浏览器。这里的单独备份不含行情、图表笔记、自选或显示偏好；完整工作区请到<a href="#project">数据与备份</a>。</p><div class="learning-backup-actions"><button class="button" data-learning-action="export">导出学习记录</button><button class="button" data-learning-action="import">恢复学习记录</button></div></section><section class="learning-directory-group"><h2>我的主题笔记</h2>' + (notes.length ? '<div class="learning-directory-card">' + notes.map(row => directoryRow(row, learning.completed[row.id] ? '✓' : '', 'data-learning-topic', row.id, learning.notes[row.id]?.text || '已标记学习，尚未填写笔记。')).join('') + '</div>' : '<div class="learning-empty-records"><p>还没有记录。打开一篇主题后，可以写下自己的理解和待核问题。</p><button class="button" data-learning-section="themes">打开主题目录 →</button></div>') + '</section><p class="learning-content-note">勾选进度是个人自评，不表示已通过原著理论、算法准确率或实盘表现认证。</p>';
  }
  function selectSection(value) { if (Object.hasOwn(sections, value)) go({section: value}); }
  function noteChanged(input) {
    const now = new Date().toISOString();
    if (input.dataset.learningNote) learning.notes[input.dataset.learningNote] = {text: input.value, updated_at: now};
    else if (input.dataset.learningCaseNote) { const id = input.dataset.learningCaseNote, prior = learning.reviews[id] || {checks: []}; learning.reviews[id] = {...prior, text: input.value, updated_at: now}; }
    const status = host.querySelector('#productLearningSaveStatus'); if (status) status.textContent = '正在保存…';
    clearTimeout(saveTimer); saveTimer = setTimeout(() => { saveTimer = null; const saved = persist(learning); if (status?.isConnected) status.textContent = saved ? '已保存在当前浏览器。' : warning; }, 300);
  }
  function flush() { clearTimeout(saveTimer); if (saveTimer) { saveTimer = null; persist(learning); } }
  function waitFor(predicate, timeout = 15000) {
    if (predicate()) return Promise.resolve();
    return new Promise((resolve, reject) => {
      const end = () => { clearTimeout(timer); window.removeEventListener('chan-workbench-context', check); };
      const check = () => { const context = workbench.context(); if (context?.error) { end(); reject(new Error('当前计算未完成：' + context.error)); } else if (predicate()) { end(); resolve(); } };
      const timer = setTimeout(() => { end(); reject(new Error('图表仍在准备。原图位置已保留，可稍后再返回。')); }, timeout);
      window.addEventListener('chan-workbench-context', check); check();
    });
  }
  async function returnToOrigin() {
    if (!origin) throw new Error('尚未保存来源图表，请从图上对象进入对应主题。');
    const saved = origin, context = workbench.context();
    if (!context?.datasets?.some(row => row.id === saved.datasetId)) throw new Error('原数据已移除，无法恢复其图表位置。');
    if (context.dataset.id !== saved.datasetId) workbench.selectDataset(saved.datasetId);
    if((workbench.context().structureScope||'base30m')!==(saved.structureScope||'base30m'))workbench.setStructureScope(saved.structureScope||'base30m');
    if(workbench.restoreObservation)workbench.restoreObservation(saved.clock,saved.asOf,saved.replayOpen);else if (workbench.context().step?.as_of !== saved.asOf) workbench.seekReplay(saved.asOf);
    if (workbench.context().centerLevel !== saved.centerLevel) workbench.setCenterLevel(saved.centerLevel);
    await waitFor(() => { const value = workbench.context(); return value?.dataset?.id === saved.datasetId && value.step?.as_of === saved.asOf && value.centerLevel === saved.centerLevel && !!value.snapshot && !value.loading; });
    if (!Core.returnMatches(saved, workbench.context())) throw new Error('原数据或计算输入已经变化，已停止恢复旧的选择与视窗。请重新核对当前图。');
    workbench.restoreViewport(saved.viewport); api.navigate('workbench');
    origin = null;
    requestAnimationFrame(() => requestAnimationFrame(() => {
      window.scrollTo({top: saved.scrollY, behavior: 'instant'});
      window.dispatchEvent(new CustomEvent('chan-learning-return', {detail: {object: saved.object, datasetId: saved.datasetId, asOf: saved.asOf, inputSha: saved.inputSha}}));
    }));
    notify('已恢复原证券、周期、观察时点与视窗。');
  }
  async function loadCase(replay) {
    const item = Content.cases.find(row => row.id === caseId), current = workbench.context();
    if(!origin)rememberOrigin();
    let dataset = current?.datasets?.find(row => row.id === item.datasetId && row.synthetic === true);
    if(!dataset&&workbench.openTeachingCase){await workbench.openTeachingCase(item.datasetId);dataset=workbench.context()?.datasets?.find(row=>row.id===item.datasetId&&row.synthetic===true);}
    if (!dataset) throw new Error('内置合成案例尚未载入，请在数据管理核对示例。');
    if (!origin && !['learn', 'settings/learn'].includes(location.hash.slice(1).split('?')[0])) rememberOrigin();
    workbench.selectDataset(dataset.id);
    if (replay) {
      // Choose a real closed observation from the existing plan, never an answer.
      const plan = window.ChanCore?.observationPlan?.(dataset);
      if (!plan || plan.blocked || !plan.steps?.length) throw new Error('该案例没有可用的完整前缀回放计划。');
      workbench.seekReplay(plan.steps[Math.min(plan.steps.length - 1, Math.max(0, Math.floor(plan.steps.length * 0.35)))].as_of);
    }
    api.navigate('workbench');
    notify('已打开合成教学案例' + (replay ? '的较早完整前缀。先记录，再逐步推进。' : '。请以实际计算证据核对。'));
  }
  function exportRecords() {
    flush();
    const value = {format: 'chanlun.learning', version: 2, learning: exportState()};
    const blob = new Blob([JSON.stringify(value, null, 2)], {type: 'application/json'}), url = URL.createObjectURL(blob), link = document.createElement('a');
    link.href = url; link.download = 'chanlun-learning-' + new Date().toISOString().slice(0, 10) + '.json'; document.body.append(link); link.click(); link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000); notify('学习记录下载已发起；范围为进度、笔记与案例自评。');
  }
  async function readFile(file) {
    if (!file) return;
    if (file.size > 300000) throw new Error('学习备份过大，请选择有效的学习记录文件。');
    let value; try { value = JSON.parse(await file.text()); } catch { throw new Error('文件不是有效JSON，原记录保持不变。'); }
    if (value?.format === 'chanlun.learning') {
      if (value.version !== 2 || Object.keys(value).some(key => !['format', 'version', 'learning'].includes(key))) throw new Error('学习备份版本或字段无效，原记录保持不变。');
      value = value.learning;
    }
    importState(value); notify('学习记录已校验并恢复。原图数据未改变。');
  }
  async function act(action) {
    flush();
    if (action === 'home') return go(tab === 'advanced' ? {tab: 'advanced'} : {});
    if (action === 'directory') return go({section, q: query});
    if (action === 'export') return exportRecords();
    if (action === 'import') return host.querySelector('#chanLearningFile').click();
    if (action === 'clearQuery') { query = ''; return render(); }
    if (action === 'current') return api.navigate('workbench');
    if (!['return', 'loadCase', 'replayCase'].includes(action)) return;
    busy = true; render();
    try { if (action === 'return') await returnToOrigin(); else await loadCase(action === 'replayCase'); }
    finally { busy = false; render(); }
  }
  function bind() {
    host.addEventListener('click', event => {
      const button = event.target.closest('[data-learning-section],[data-learning-topic],[data-learning-case],[data-learning-action],[data-learning-chapter],[data-learning-tab],[data-learning-guide],[data-learning-term],[data-learning-course]');
      if (!button || !host.contains(button) || button.disabled) return;
      flush();
      if (button.dataset.learningTab) return go({tab: button.dataset.learningTab});
      if (button.dataset.learningSection) return selectSection(button.dataset.learningSection);
      if (button.dataset.learningGuide) return go({guide: button.dataset.learningGuide, q: query});
      if (button.dataset.learningCourse) return go({course: button.dataset.learningCourse, q: query});
      if (button.dataset.learningTerm) return go({term: button.dataset.learningTerm, q: query});
      if (button.dataset.learningTopic) return go({topic: Core.topicFor(button.dataset.learningTopic), q: section === 'themes' ? query : ''});
      if (button.dataset.learningCase) return go({case: button.dataset.learningCase, q: section === 'cases' ? query : ''});
      if (button.dataset.learningChapter) { go({lesson: Number(button.dataset.learningChapter), q: section === 'book' ? query : ''}); setTimeout(() => host.querySelector('#chanBookTitle')?.focus({preventScroll: true}), 0); return; }
      act(button.dataset.learningAction).catch(error => { warning = ''; notify(error?.message || '操作未完成，请重试。'); });
    });
    host.addEventListener('input', event => {
      const input = event.target;
      if (input.id === 'chanLearningQuery') {
        query = input.value.slice(0, 160);
        // Replace the list's URL in place so native browser Back restores its
        // filter; typing must not add one history entry per character.
        if (window.history?.replaceState) {
          const raw = location.hash.slice(1), params = new URLSearchParams(raw.split('?')[1] || '');
          if (query) params.set('q', query); else params.delete('q');
          window.history.replaceState(null, '', '#' + raw.split('?')[0] + (params.size ? '?' + params.toString() : ''));
        }
        renderBody();
      }
      else if (input.matches('[data-learning-note],[data-learning-case-note]')) noteChanged(input);
    });
    host.addEventListener('change', event => {
      const input = event.target;
      if (input.id === 'productTopicCompleted') { const id = input.dataset.recordTopic || topicId; if (input.checked) learning.completed[id] = new Date().toISOString(); else delete learning.completed[id]; persist(learning); render(); }
      else if (input.hasAttribute('data-learning-review')) {
        const prior = learning.reviews[caseId] || {checks: [], text: ''}, index = Number(input.dataset.learningReview);
        const checks = new Set(prior.checks); if (input.checked) checks.add(index); else checks.delete(index);
        learning.reviews[caseId] = {...prior, checks: [...checks], updated_at: new Date().toISOString()}; persist(learning);
      } else if (input.id === 'chanLearningFile') readFile(input.files?.[0]).catch(error => notify(error.message)).finally(() => { input.value = ''; });
    });
    window.addEventListener('hashchange', () => { flush(); readHash(); });
    window.addEventListener('pagehide', flush);
    window.addEventListener('chan-account-locked', flush);
  }
  function mount(options = {}) {
    if (!Content || !Core) throw new Error('学习模块依赖尚未加载。');
    api = options.api || window.ChanApp; workbench = window.ChanWorkbench;
    host = document.getElementById('view-learn');
    if (!api?.navigate || !host || (accountMode && !window.ChanAccount?.workspaceName)) return false;
    if (mounted) return true;
    mounted = true; readState(); bind(); previousRoute = location.hash.slice(1).split('?')[0]; readHash(); render();
    if (api.subscribe) unsubscribe = api.subscribe(() => {
      const next = (workbench?.context?.()?.datasets || []).filter(row => row.synthetic === true).map(row => row.id).sort().join('|');
      if (next === availability) return;
      availability = next;
      if (!busy && section === 'cases' && host.classList.contains('active')) renderBody();
    });
    return true;
  }
  window.ChanLearning = Object.freeze({mount, open, exportState, validateState: value => Core.validateState(value), importState});
})();
