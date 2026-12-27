/* Optional first-use tour. Progress belongs to the verified account on this device. */
(function () {
  'use strict';
  const VERSION = 1;
  let key, progress = null, tour, invite, launch, loading = false, locked = false;
  let library, originalHash, started = false;
  const opened = new Map();
  const narrow = matchMedia('(max-width: 760px)');
  const visible = selector => [...document.querySelectorAll(selector)].find(node => node.getClientRects().length && !node.closest('[hidden]'));
  const nextFrame = () => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
  const steps = [
    {route: 'workbench', target: '#productSearchInput, #openStockSearch, #nativeAnalysisQuery', title: '搜索并打开一只证券',
      description: '输入证券名称或代码，选择结果后看图。在“分析”页还可以指定周期，点“开始分析”打开图表。常看的证券可加自选，下次直接打开。'},
    {route: 'workbench', target: '#deskLadder, #productPeriodCards', title: '先看周期，再核对数据日期',
      description: '这里切换周线、日线、60分钟和30分钟。上方证券栏显示数据来源、复权方式和截至日期；有“来源待核”或数据缺口时，先查看提示。切换K线周期不等于结构自动升阶。'},
    {route: 'workbench', target: '#deskToolbar, .product-primary-layers', title: '看图层，也看判断依据',
      description: '用“笔、线段、中枢”等按钮调整图上内容，点图中结构查看依据。“研判”会说明走势状态与待观察条件；手机可展开底部研判面板。“形成中”不能当作已经形成。'},
    {route: 'workbench', target: '[data-desk-replay], [data-product-action="replay"]', title: '用历史回放检验自己的观察',
      description: '点“回放”后，用时间轴或前后一步查看结构变化，只使用当时可见的数据。在“笔记”中记录理由，复盘结束后点“回到最新”。指引只介绍入口，不会替你移动回放时点。'},
    {route: 'workbench', target: 'a[data-product-route="learn"]', title: '遇到术语，先去“学习”',
      description: '“学习”里有入门主题、术语和图上练习。可以从K线与分型开始，再学习笔、中枢和背驰；教学案例与真实行情会分别标明。'},
    {route: 'settings', target: '#productDataManagement', title: '在“我的”管理资料与备份',
      description: '页面上方可管理账号资料；这里下载项目备份，保留笔记和看图位置。工作区资料保存在当前浏览器，换设备前请先备份。新手指引也能随时从“我的”重新打开。'},
  ];

  function read() {
    try {
      const saved = JSON.parse(localStorage.getItem(key));
      if (saved?.version === VERSION && ['started', 'dismissed', 'done'].includes(saved.status) &&
          Number.isInteger(saved.step) && saved.step >= 0 && saved.step < steps.length) return saved;
    } catch { /* Missing, corrupt or unavailable storage never blocks the workbench. */ }
    return null;
  }

  function save(status, step = progress?.step || 0) {
    progress = {version: VERSION, status, step};
    try { localStorage.setItem(key, JSON.stringify(progress)); }
    catch { window.ChanWorkbench?.toast?.('本浏览器暂时无法记住指引进度，仍可继续使用。'); }
  }

  function assets() {
    if (!library) library = Promise.all([
      import(new URL('vendor/ui/driver/driver.mjs?v=1.14.0', document.baseURI).href),
      new Promise((resolve, reject) => {
        const node = document.createElement('link');
        node.rel = 'stylesheet'; node.href = 'vendor/ui/driver/driver.css?v=1.14.0';
        node.onload = resolve;
        node.onerror = () => { node.remove(); reject(new Error('指引样式未能载入')); };
        document.head.append(node);
      }),
    ]).then(([module]) => module).catch(error => { library = null; throw error; });
    return library;
  }

  async function prepare(index) {
    window.ChanApp.navigate(index === 0 && narrow.matches ? 'analysis' : steps[index].route);
    await nextFrame();
    if (index === steps.length - 1) {
      const section = document.getElementById('productDataManagement')?.closest('details');
      if (section) { if (!opened.has(section)) opened.set(section, section.open); section.open = true; }
    }
  }

  async function move(index) {
    const current = tour;
    await prepare(index);
    if (!locked && current && current === tour && current.isActive()) current.moveTo(index);
  }

  async function start(index = 0) {
    if (loading || tour || locked) return;
    loading = true; launch.disabled = true;
    if (invite) invite.querySelector('[data-onboarding-start]').disabled = true;
    try {
      const {driver} = await assets();
      if (locked) return;
      originalHash = location.hash;
      await prepare(index);
      if (locked) return;
      invite?.remove(); invite = null; started = true;
      tour = driver({
        animate: false, smoothScroll: false, overlayOpacity: 0.52,
        stagePadding: 6, stageRadius: 10, allowClose: true,
        overlayClickBehavior: 'none', disableActiveInteraction: true,
        showProgress: true, progressText: '{{current}} / {{total}}',
        nextBtnText: '下一步', prevBtnText: '上一步', doneBtnText: '开始查股', closeBtnLabel: '跳过指引',
        popoverClass: 'chan-onboarding-popover',
        steps: steps.map(step => ({element: () => visible(step.target),
          popover: {title: step.title, description: step.description, side: 'bottom', align: 'start'}})),
        onHighlighted(_element, _step, options) { save('started', options.state.activeIndex); },
        onNextClick(_element, _step, options) { void move(options.state.activeIndex + 1); },
        onPrevClick(_element, _step, options) { void move(options.state.activeIndex - 1); },
        onDoneClick() { save('done', steps.length - 1); tour.destroy(); },
        onDestroyed() {
          tour = null;
          for (const [node, open] of opened) if (node.isConnected) node.open = open;
          opened.clear();
          if (locked) return;
          if (progress?.status !== 'done') {
            save('dismissed'); location.hash = originalHash;
            void nextFrame().then(() => { if (launch.getClientRects().length) launch.focus(); });
          } else {
            window.ChanApp.navigate(narrow.matches ? 'analysis' : 'workbench');
            void nextFrame().then(() => {
              const search = narrow.matches ? visible('#nativeAnalysisQuery') : visible('#productSearchInput'); search?.focus();
            });
          }
        },
      });
      tour.drive(index);
    } catch {
      window.ChanWorkbench?.toast?.('新手指引暂未载入，请稍后从“我的”重试。');
    } finally {
      loading = false; launch.disabled = false;
      if (invite) invite.querySelector('[data-onboarding-start]').disabled = false;
    }
  }

  function showInvite() {
    if (invite || locked || started || document.hidden || document.querySelector('dialog[open]') ||
        document.activeElement?.matches('input,textarea,[contenteditable="true"]')) return;
    invite = document.createElement('aside'); invite.className = 'chan-onboarding-invite';
    invite.setAttribute('aria-label', '新手指引');
    const resume = progress?.status === 'started';
    invite.innerHTML = '<p class="chan-onboarding-eyebrow">第一次使用</p><h2>' + (resume ? '继续熟悉工作台' : '从第一只证券开始') +
      '</h2><p>跟着6步指引，认识查股、看图、回放和备份。也可以直接使用，稍后从“我的”打开。</p>' +
      '<div class="chan-onboarding-actions"><button type="button" class="button primary" data-onboarding-start>' +
      (resume ? '继续指引' : '开始指引') + '</button><button type="button" class="button" data-onboarding-skip>暂时跳过</button></div>';
    invite.querySelector('[data-onboarding-start]').onclick = () => { void start(resume ? progress.step : 0); };
    invite.querySelector('[data-onboarding-skip]').onclick = () => { save('dismissed'); invite.remove(); invite = null; started = true; };
    document.body.append(invite);
  }

  async function mount() {
    try { await window.ChanAccount?.ready; } catch { return; }
    // Never persist progress under a guessed or shared account identity.
    const accountKey = window.ChanAccount?.workspaceName;
    if (window.ChanAccount && !/^chanlun-engine-account-v1-[a-f0-9]{64}$/.test(accountKey || '')) return;
    key = 'chanlun-onboarding-v1:' + (accountKey || 'public-browser');
    progress = read();
    for (let attempt = 0; attempt < 100 && !locked; attempt++) {
      const heading = document.querySelector('#view-settings .product-page-heading');
      if (heading && window.ChanApp) {
        launch = document.createElement('button'); launch.type = 'button'; launch.className = 'button';
        launch.id = 'onboardingRestart'; launch.textContent = '新手指引';
        launch.onclick = () => { void start(); }; heading.append(launch);
        // The public offline edition keeps a manual entry; automatic invitation requires a verified login.
        if (accountKey && (!progress || progress.status === 'started')) {
          const offer = () => {
            if (window.ChanApp.context() && !locked && !started) showInvite();
          };
          window.ChanApp.subscribe(offer);
          document.addEventListener('focusout', () => { void nextFrame().then(offer); });
          document.addEventListener('visibilitychange', offer);
        }
        return;
      }
      await new Promise(resolve => setTimeout(resolve, 100));
    }
  }
  window.addEventListener('chan-account-locked', () => {
    locked = true; invite?.remove(); tour?.destroy(); if (launch) launch.disabled = true;
  });
  narrow.addEventListener('change', () => { if (tour?.getActiveIndex() === 0) void move(0); });
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => { void mount(); }, {once: true});
  else void mount();
})();
