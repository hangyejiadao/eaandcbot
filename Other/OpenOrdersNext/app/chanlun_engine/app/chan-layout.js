(function () {
  'use strict';
  const $ = id => document.getElementById(id);
  const paths = {
    back:'<path d="m15 5-7 7 7 7"/>',
    search:'<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5"/>',
    tools:'<path d="M4 6h16M4 12h16M4 18h16"/><circle cx="8" cy="6" r="2"/><circle cx="16" cy="12" r="2"/><circle cx="10" cy="18" r="2"/>',
    reset:'<path d="M4 8a8 8 0 1 1 0 8M4 3v5h5"/>'
  };
  const icon = key => '<svg viewBox="0 0 24 24" aria-hidden="true">'+paths[key]+'</svg>';
  let api, searchCore, searchDialog, searchBox, searchHome, searchSymbol, searchReturnFocus, searchFrame = 0, closingSearch = false;
  function fitSearch() {
    const viewport = window.visualViewport, width = viewport?.width || innerWidth, height = viewport?.height || innerHeight;
    const gap = width <= 760 ? 12 : Math.min(64, height * .1);
    searchDialog.style.setProperty('--search-top', ((viewport?.offsetTop || 0) + gap) + 'px');
    searchDialog.style.setProperty('--search-center', ((viewport?.offsetLeft || 0) + width / 2) + 'px');
    searchDialog.style.setProperty('--search-width', Math.max(0, width - 24) + 'px');
    searchDialog.style.setProperty('--search-height', Math.max(0, height - gap - 12) + 'px');
  }
  function queueSearchFit() {
    if (!searchDialog?.open || searchFrame) return;
    searchFrame = requestAnimationFrame(() => { searchFrame = 0; if (searchDialog.open) fitSearch(); });
  }
  function closeSearch() {
    if (!searchDialog?.open) return;
    closingSearch = true;
    searchDialog.close();
    cancelAnimationFrame(searchFrame); searchFrame = 0;
    if (searchBox && searchHome?.parentNode) searchHome.after(searchBox);
    document.body.classList.remove('compact-search-open');
    const targets = [searchReturnFocus?.matches('button,a,summary,[tabindex]') ? searchReturnFocus : null, $('productCompactSearch'), document.querySelector('.view.active [data-product-action="search"]'), document.querySelector('#productAccountMenu>summary')];
    targets.find(node => node?.getClientRects().length)?.focus({preventScroll:true});
    queueMicrotask(() => { closingSearch = false; });
  }
  function openSearch() {
    if (closingSearch) return;
    if (searchDialog?.open) { searchCore(); return; }
    searchBox=$('productSearchInput')?.closest('.product-search');
    if (!api || !searchBox) return;
    searchReturnFocus = document.activeElement;
    window.ChanTerms?.close();
    if (!searchDialog) {
      searchDialog=document.createElement('dialog');searchDialog.id='productCompactSearchDialog';searchDialog.className='product-compact-search';searchDialog.setAttribute('aria-label','搜索证券');
      searchDialog.innerHTML='<div class="product-compact-search-heading"><strong>搜索证券</strong><button class="text-button" aria-label="关闭搜索">完成</button></div><div data-search-body></div>';
      document.body.append(searchDialog);
      window.visualViewport?.addEventListener('resize', queueSearchFit);
      window.visualViewport?.addEventListener('scroll', queueSearchFit);
      window.addEventListener('resize', queueSearchFit);
      searchDialog.querySelector('button').onclick=closeSearch;
      searchDialog.addEventListener('cancel',event=>{event.preventDefault();closeSearch();});
      searchDialog.addEventListener('keydown',event=>{if(event.key==='Escape'){event.preventDefault();event.stopImmediatePropagation();closeSearch();}},true);
      searchDialog.addEventListener('click',event=>{if(event.target===searchDialog||event.target.closest('#productSearchResults [role=option]'))closeSearch();});
    }
    if (!searchHome) {searchHome=document.createComment('inline stock search');searchBox.before(searchHome);}
    searchSymbol=api.context()?.dataset.id;
    searchDialog.querySelector('[data-search-body]').append(searchBox);document.body.classList.add('compact-search-open');fitSearch();searchDialog.showModal();searchCore();queueSearchFit();
  }
  function render(context) {
    const d=context?.dataset;
    $('productSecurityTitle').textContent=d?(d.synthetic?'教学示例':d.instrument_id.replace(/\.(SH|SZ|BJ)$/,'')):'选择证券';
    $('productSecurityTitle').title=d?.instrument_id||'';
    const level=document.querySelector('.product-overview-main .product-eyebrow');if(level)level.textContent=window.ChanSignalExplanation.scopeLabel(context?.snapshot||{recursive_structure:{minimum_resolution:context?.structureScope==='primary_model'?d?.timeframe:'30m'}},context?.centerLevel??0);
    if(searchDialog?.open&&((searchSymbol!==undefined&&d?.id!==searchSymbol)||$('productSearchPanel')?.hidden))closeSearch();
  }
  function mount() {
    const heading=document.querySelector('.workspace-heading');
    if(!heading||!$('productOverview')||!window.ChanApp)return;
    api=window.ChanApp;searchCore=api.openSearch;api.openSearch=openSearch;document.body.classList.add('chan-reference-layout');
    const title=document.createElement('div');title.id='productSecurityTitle';title.className='product-security-title';$('datasetName').after(title);
    const left=document.createElement('div');left.className='product-security-navigation';left.innerHTML='<button class="button" data-layout-back aria-label="返回自选">'+icon('back')+'</button><button class="button" id="productCompactSearch" aria-label="搜索证券" aria-haspopup="dialog" aria-controls="productCompactSearchDialog">'+icon('search')+'</button>';heading.prepend(left);
    left.querySelector('[data-layout-back]').onclick=()=>api.navigate('watch');$('productCompactSearch').onclick=openSearch;
    const actions=heading.querySelector('.workspace-actions'),share=actions.querySelector('[data-product-action=share]');actions.prepend(share);
    const notes=actions.querySelector('[data-product-action=notes]');$('productViewMenu').querySelector('.view-actions').append(notes);
    const overview=$('productOverview'),lead=document.createElement('div');lead.className='product-ladder-lead';lead.append($('productOverallStatus'),overview.querySelector('.product-overview-main'));
    const ladderHeading=overview.querySelector('.product-ladder-heading');ladderHeading.querySelector('strong').replaceWith(lead);
    const layers=document.querySelector('.product-primary-layers'),more=layers.querySelector('.product-layer-more');more.querySelector('summary').textContent='更多';more.querySelector('summary').setAttribute('aria-label','更多图层');
    more.querySelector('.tool-popover').prepend(layers.querySelector('[data-product-visual=divergence]'));
    const signal=layers.querySelector('[data-product-visual=signals]');signal.textContent='信号';signal.setAttribute('aria-label','显示买卖点');
    const tools=document.createElement('button');tools.className='product-quick-tools';tools.dataset.mobileTarget='tools';tools.setAttribute('aria-label','图表工具');tools.innerHTML=icon('tools');layers.append(tools);
    tools.onclick=()=>{if(innerWidth>760){$('productViewMenu').open=!$('productViewMenu').open;if($('productViewMenu').open)$('productViewMenu').querySelector('button')?.focus();}};
    const chartPanel=document.querySelector('.workspace .chart-panel'),footer=document.createElement('div');footer.className='product-chart-footer';
    const row=document.createElement('div');row.className='product-chart-footer-controls';row.append(chartPanel.querySelector('.product-chart-buttons'));
    const buttons=row.querySelectorAll('.product-chart-buttons>button');buttons[0].textContent='−';buttons[1].textContent='+';buttons[2].innerHTML=icon('reset');buttons.forEach(button=>button.title=button.getAttribute('aria-label')||'全屏');
    chartPanel.querySelector('.product-chart-navigation').remove();
    footer.append(row,$('datasetKicker'));
    $('chartReadout').after(footer);chartPanel.querySelector('.chart-heading').prepend($('chartPrice'));
    const readout=$('chartReadout'),observeReadout=()=>{readout.hidden=!readout.textContent||readout.textContent.startsWith('截至 ');};new MutationObserver(observeReadout).observe(readout,{childList:true,subtree:true,characterData:true});observeReadout();
    document.addEventListener('keydown',event=>{if(innerWidth<=760&&$('view-workbench').classList.contains('active')&&(event.metaKey||event.ctrlKey)&&event.key.toLowerCase()==='k'){event.preventDefault();event.stopImmediatePropagation();openSearch();}},true);
    window.addEventListener('hashchange',closeSearch);api.subscribe(render);
  }
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',mount,{once:true});else mount();
})();
