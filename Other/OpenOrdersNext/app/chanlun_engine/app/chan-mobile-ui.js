(function(){
 'use strict';
 const $=id=>document.getElementById(id),narrow=matchMedia('(max-width:760px)');
 const placements=[];
 let workspace=null,mobile=false;
 function rememberPlacement(node,target){
  if(!node||!target)return;
  const marker=document.createComment('mobile module position');node.before(marker);placements.push({node,target,marker});
 }
 function breakpoint(){
  mobile=narrow.matches;
  for(const {node,target,marker}of placements){if(mobile)target.append(node);else marker.after(node);}
  document.body.classList.toggle('mobile-chart-workspace',mobile);
  if(mobile)$('productViewMenu').open=true;
  // Both reading sections stay visible on phones; desktop keeps its own tabs.
  $('productCurrentTab').click();
 }
 function init(){
  workspace=document.querySelector('#view-workbench .workspace');if(!workspace||!$('productOverview'))return;
  const chartControls=document.createElement('section');chartControls.id='mobileChartControls';chartControls.className='product-mobile-chart-controls';chartControls.setAttribute('aria-label','周期与结构图层');workspace.querySelector('.chart-panel').before(chartControls);
  const analysis=document.createElement('section');analysis.id='mobileAnalysisPanel';analysis.className='product-mobile-panel';analysis.setAttribute('aria-label','完整结构解读');analysis.innerHTML='<h2 class="product-mobile-heading">结构解读</h2>';workspace.append(analysis);
  const comparison=document.createElement('section');comparison.id='mobileComparisonPanel';comparison.className='product-mobile-panel';comparison.setAttribute('aria-label','多周期联动');workspace.append(comparison);
  const indicators=document.createElement('details');indicators.id='mobileIndicatorsPanel';indicators.className='product-mobile-panel';indicators.innerHTML='<summary>技术指标</summary><p>选择叠加指标，或调整计算周期。</p><button class="button" data-product-action="indicators">调整指标参数</button>';workspace.append(indicators);
  const tools=document.createElement('details');tools.id='mobileToolsPanel';tools.className='product-mobile-panel';tools.innerHTML='<summary>图表工具与数据</summary>';workspace.append(tools);
  rememberPlacement($('productOverview'),chartControls);rememberPlacement(workspace.querySelector('.product-primary-layers'),chartControls);
  rememberPlacement($('productSourceWarnings'),analysis);rememberPlacement($('productAnalysis'),analysis);
  rememberPlacement($('linkedPanel'),comparison);
  rememberPlacement(workspace.querySelector('.toolbar'),tools);rememberPlacement(workspace.querySelector('.chart-guide'),tools);rememberPlacement(workspace.querySelector('.workspace-bottom'),tools);
  rememberPlacement(workspace.querySelector('.product-indicator-shortcuts'),indicators);
  workspace.querySelector('.chart-panel').id='mobileChartPanel';
  document.addEventListener('click',event=>{
   if(!mobile||!(event.target instanceof Element))return;
   const target=event.target.closest('[data-mobile-target]');
   if(target){const panel=$(target.dataset.mobileTarget==='tools'?'mobileToolsPanel':'mobileIndicatorsPanel');panel.open=true;panel.scrollIntoView({block:'start',behavior:'instant'});return;}
   if(event.target.closest('[data-product-tool],[data-product-inspect-kind],[data-product-focus-divergence],[data-product-focus-comparison],[data-product-locate-signal]'))requestAnimationFrame(()=>$('mobileChartPanel').scrollIntoView({block:'start',behavior:'instant'}));
  },true);
  narrow.addEventListener('change',breakpoint);breakpoint();
 }
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',init,{once:true});else init();
})();
