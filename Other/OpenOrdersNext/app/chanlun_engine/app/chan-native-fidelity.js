(function () {
  'use strict';
  const $ = id => document.getElementById(id);
  const esc = value => String(value ?? '').replace(/[&<>"']/g, char => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[char]));
  const periods = {'1w':'周线','1d':'日线','60m':'60分钟','30m':'30分钟'};
  let api, workbench, context, mounted = false, frame = 0;
  let previousRoute = '', returnRoute = 'analysis';
  let workspace, panel, toolbar, tools, toolsPopover, microbar;
  const schedule = () => { if (!frame) frame = requestAnimationFrame(() => { frame = 0; arrange(); sync(); }); };
  const put = (node, target) => { if (node && target && node.parentElement !== target) target.append(node); };
  function closeTools() { if (toolsPopover) toolsPopover.hidden = true; tools?.setAttribute('aria-expanded','false'); }
  function leaveChartFocus() {
    if (document.fullscreenElement === workspace) document.exitFullscreen().catch(error => api.toast(error.message));
    document.body.classList.remove('product-fullscreen','experience-focus-mode');
  }
  function arrange() {
    if (!mounted) return;
    const focused=document.body.classList.contains('experience-focus-mode');
    if (focused) {
      if(toolbar.parentElement!==workspace) panel.before(toolbar);
      closeTools();
    } else put(toolbar,toolsPopover);
    put(document.querySelector('.product-chart-utilities'),toolsPopover);
    $('productViewMenu').open=true;
    const replay=$('replayPanel'),chartArea=panel.querySelector('.experience-chart-area');
    if(focused){if(replay!==panel.lastElementChild)panel.append(replay);}
    else if(chartArea&&replay.nextElementSibling!==chartArea)chartArea.before(replay);
    put(document.querySelector('.product-indicator-shortcuts'),microbar);
    const operation=$('productOperationControl'),navigation=$('nativeSignalNavigation'),freshness=$('productMarketFreshness');
    put(operation,toolsPopover);
    if(freshness&&navigation&&navigation.firstElementChild!==freshness)navigation.prepend(freshness);
    put($('productSignalStatus'),$('nativeSignalNavigation'));
    put($('chartPrice'),$('nativeChartQuote'));
    const search=$('productCompactSearch');
    if(search) { put(search,workspace.querySelector('.product-security-navigation')); search.classList.remove('native-search-shortcut'); }
    put($('nativeReplayShortcut'),microbar);
    const analysis=$('productAnalysis'),linked=$('linkedPanel');
    if(innerWidth>760){if(linked&&analysis&&analysis.nextElementSibling!==linked)analysis.after(linked);}
    else put(linked,$('mobileComparisonPanel'));
    put(panel.querySelector('.product-focus-return'),$('nativeChartContext'));
    const header=document.querySelector('.app-header');
    workspace.style.setProperty('--chart-context-top',(header?.getClientRects().length?header.getBoundingClientRect().height:0)+'px');
    const detail=document.querySelector('.product-primary-layers [data-product-visual="signals"]');
    if(detail&&detail.textContent!=='买卖点')detail.textContent='买卖点';
  }
  function sync() {
    if (!context) return;
    const d=context.dataset;
    $('nativeReplayShortcut').setAttribute('aria-expanded',String(context.replayOpen===true));
    const replayText=context.clock?'回放中':context.replayOpen?'收起回放':'回放';if($('nativeReplayShortcut').textContent!==replayText)$('nativeReplayShortcut').textContent=replayText;
    $('nativeReplayShortcut').setAttribute('aria-label',context.replayOpen?'收起历史回放':'历史回放');
    $('nativeReplayShortcut').classList.toggle('active',!!context.clock||context.replayOpen);
    const basis=window.ChanSignalExplanation.scopeLabel(context.snapshot||{recursive_structure:{minimum_resolution:context.structureScope==='primary_model'?d.timeframe:'30m'}},context.centerLevel||0);
    const scope=context.structureScope==='primary_model'&&!context.centerLevel?basis:(periods[d.timeframe]||d.timeframe)+' / '+basis;
    const label=(context.focusReturn?'历史定位 · ':'')+(d.display_name||d.instrument_id)+' · '+scope+(context.clock?' · 回放':'')+' · 截至 '+window.ChanCore.formatTime(context.step.as_of,{timeZone:d.timezone});
    if($('nativeChartContextLabel').textContent!==label)$('nativeChartContextLabel').textContent=label;
    const completeAt=window.ChanNotes.closeAt(d,d.bars[context.step.count-1]),scopeText=(d.synthetic?'合成示例':'历史行情')+' · '+(periods[d.timeframe]||d.timeframe)+' / '+window.ChanSignalExplanation.scopeLabel(context.snapshot||{recursive_structure:{minimum_resolution:context.structureScope==='primary_model'?d.timeframe:'30m'}},context.centerLevel)+' · 本图完整K线截至 '+window.ChanCore.formatTime(completeAt,{timeZone:d.timezone})+(Date.parse(context.step.as_of)!==completeAt?' · 观察截止 '+window.ChanCore.formatTime(context.step.as_of,{timeZone:d.timezone}):'');if($('nativeChartScope').textContent!==scopeText)$('nativeChartScope').textContent=scopeText;
  }
  function mount() {
    if(mounted)return;
    api=window.ChanApp;workbench=window.ChanWorkbench;workspace=document.querySelector('#view-workbench>.workspace');panel=workspace?.querySelector('.chart-panel');toolbar=$('experienceChartToolbar');
    if(!workspace||!panel||!toolbar||!api)return;
    mounted=true;document.body.classList.add('chan-native-fidelity');
    tools=document.querySelector('.product-primary-layers .product-quick-tools');
    tools.removeAttribute('data-mobile-target');tools.innerHTML='工具 <span aria-hidden="true">⌄</span>';tools.setAttribute('aria-label','图表工具');tools.setAttribute('aria-expanded','false');tools.setAttribute('aria-controls','nativeToolsPopover');
    toolsPopover=document.createElement('div');toolsPopover.id='nativeToolsPopover';toolsPopover.className='native-tools-popover';toolsPopover.hidden=true;toolsPopover.innerHTML='<div class="native-tools-heading"><strong>看图工具</strong><button class="text-button" data-native-tools-close>完成</button></div><div id="nativeSearchSlot"></div>';
    document.querySelector('.product-primary-layers').append(toolsPopover);
    tools.onclick=()=>{const show=toolsPopover.hidden;toolsPopover.hidden=!show;tools.setAttribute('aria-expanded',String(show));};
    toolsPopover.querySelector('[data-native-tools-close]').onclick=()=>{closeTools();tools.focus();};
    toolbar.addEventListener('click',event=>{if(event.target.closest('[data-experience]'))closeTools();});
    toolsPopover.addEventListener('click',event=>{if(event.target.closest('.native-search-shortcut,.product-chart-utilities button'))closeTools();});
    document.addEventListener('pointerdown',event=>{if(!toolsPopover.contains(event.target)&&!tools.contains(event.target))closeTools();});
    document.addEventListener('keydown',event=>{if(event.key==='Escape')closeTools();});
    microbar=document.createElement('div');microbar.className='native-chart-microbar';microbar.innerHTML='<button class="native-chart-preferences" type="button" data-product-action="indicators" aria-label="指标设置">☷</button>';panel.before(microbar);
    const more=document.querySelector('.product-layer-more'),replayButton=document.createElement('button');replayButton.id='nativeReplayShortcut';replayButton.type='button';replayButton.textContent='历史回放';replayButton.setAttribute('aria-controls','replayPanel');replayButton.setAttribute('aria-expanded','false');more.querySelector('.tool-popover').append(replayButton);
    replayButton.onclick=()=>{try{workbench.toggleReplay();more.open=false;if(workbench.context()?.replayOpen){$('replayPanel').scrollIntoView({block:'start'});$('replayPlay').focus({preventScroll:true});}}catch(error){api.toast(error.message);}};
    const replayClose=document.createElement('button');replayClose.id='nativeReplayClose';replayClose.className='text-button';replayClose.textContent='结束回放';replayClose.setAttribute('aria-label','结束回放并回到最新');$('replayPanel').querySelector('.replay-heading').append(replayClose);
    replayClose.onclick=()=>{try{workbench.restoreObservation(null,workbench.replayBounds().last,false);workbench.notify();replayButton.focus({preventScroll:true});}catch(error){api.toast(error.message);}};
    const replayDetails=document.createElement('details');replayDetails.className='native-replay-details';replayDetails.innerHTML='<summary>回放说明与结构变化</summary>';replayDetails.append($('replayChanges'),$('replayBasis'));$('replayPanel').append(replayDetails);
    const signalNavigation=document.createElement('div');signalNavigation.id='nativeSignalNavigation';signalNavigation.className='native-signal-navigation';(panel.querySelector('.experience-chart-area')||panel.querySelector('#chartStage')).before(signalNavigation);
    const caution=document.createElement('p');caution.id='productModelCaution';caution.className='product-model-caution';caution.hidden=true;signalNavigation.append(caution);
    const chartContext=document.createElement('div');chartContext.id='nativeChartContext';chartContext.className='native-chart-context';chartContext.innerHTML='<span id="nativeChartContextLabel"></span>';signalNavigation.after(chartContext);
    const legend=document.createElement('div');legend.id='nativeSignalLegend';legend.className='native-signal-legend';legend.innerHTML='<div class="native-signal-key"><span><i class="native-confirmed-dot"></i>已形成买卖点</span><span><i class="native-pending-dot"></i>形成中，仍待核</span></div>';
    const footer=panel.querySelector('.product-chart-footer');
    for(const [action,label] of [['zoomOut','缩小'],['zoomIn','放大'],['resetChartView','重置'],['fullscreen','全屏']]){
      const button=footer.querySelector('[data-product-action="'+action+'"]');
      if(action==='zoomOut'||action==='zoomIn')button.innerHTML='<span aria-hidden="true">'+(action==='zoomOut'?'−':'+')+'</span>';
      let text=button.querySelector('span:not([aria-hidden])');if(!text){text=document.createElement('span');button.append(text);}text.textContent=label;
    }
    const facts=document.createElement('details');facts.id='nativeChartFacts';facts.className='native-chart-facts';facts.innerHTML='<summary>图表说明</summary><div class="native-chart-details"><p id="nativeChartScope"></p><div id="nativeChartQuote"></div></div>';facts.querySelector('.native-chart-details').append(legend);footer.append(facts);
    const reading=document.createElement('nav');reading.className='native-reading-links';reading.setAttribute('aria-label','图表解读导航');reading.innerHTML='<button class="text-button" data-native-section="analysis">结构解读 ↓</button><button class="text-button" data-native-section="comparison">多周期对照 ↓</button>';footer.append(reading);
    for(const heading of [document.querySelector('.product-analysis-tabs'),$('linkedPanel')?.querySelector('.linked-heading')]){
      if(!heading)continue;const button=document.createElement('button');button.className='text-button native-return-chart';button.dataset.nativeSection='chart';button.textContent='回主图 ↑';heading.append(button);
    }
    workspace.addEventListener('click',event=>{const button=event.target.closest('[data-native-section]');if(!button)return;const target=$({analysis:'productAnalysis',comparison:'linkedPanel',chart:'nativeChartContext'}[button.dataset.nativeSection]);if(target){if(target.tagName==='DETAILS')target.open=true;if(button.dataset.nativeSection==='comparison'&&target.hidden)workbench.toggleLinked();requestAnimationFrame(()=>target.scrollIntoView({block:'start',behavior:'instant'}));}});
    const topTabs=document.querySelector('.product-analysis-tabs');topTabs.addEventListener('click',event=>{const button=event.target.closest('[data-product-analysis-tab]');if(button&&innerWidth<=760)requestAnimationFrame(()=>$(button.dataset.productAnalysisTab==='next'?'productNextAnalysis':'productCurrentAnalysis').scrollIntoView({block:'start',behavior:'smooth'}));});
    $('experienceDisplayDialog').addEventListener('close',()=>{if(!document.body.classList.contains('experience-focus-mode'))tools.focus({preventScroll:true});});
    new MutationObserver(schedule).observe(document.body,{attributes:true,attributeFilter:['class']});
    const back=document.querySelector('[data-layout-back]');back.onclick=()=>api.navigate(returnRoute);
    const syncBack=()=>back.setAttribute('aria-label','返回'+({analysis:'分析入口',watch:'自选'}[returnRoute]||'分析入口'));
    window.addEventListener('resize',schedule);window.addEventListener('hashchange',()=>{const route=location.hash.slice(1).split('?')[0];if(route==='workbench'&&['analysis','watch'].includes(previousRoute))returnRoute=previousRoute;if(route!=='workbench')leaveChartFocus();previousRoute=route;syncBack();closeTools();});
    if (new URLSearchParams(location.hash.split('?')[1]).has('surface')) history.replaceState(history.state,'','#workbench');
    syncBack();
    api.subscribe(value=>{context=value;schedule();});arrange();sync();
  }
  window.ChanNativeFidelity={mount};
  function connect(){if(window.ChanExperience?.uiReady)window.ChanExperience.uiReady.then(mount).catch(()=>{});else setTimeout(connect,100);}
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',connect,{once:true});else connect();
})();
