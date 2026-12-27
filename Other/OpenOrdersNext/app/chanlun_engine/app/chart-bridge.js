// Adapter only: the pre-existing research-chart SDK owns charting and drawing.
import {createResearchChart} from '../vendor/research-charts/src/index.js?v=0.30.4';
import {createDrawing} from '../vendor/research-charts/src/drawings.js';
import './chan-display-core.js';
import './chan-inspector-core.js';
window.ChanChart={
 async create(container,{onSelect,onCrosshair,onRange,onTimeRange,onHover,onToolComplete,onContextMenu,onSignal,onDivergence,onNote,displaySettings:initialDisplaySettings}={}){
  let palette=window.ChanTheme.chart,activeTheme='';
  const display=window.ChanDisplay;let displaySettings=display.normalize(initialDisplaySettings),priceSpecification=display.priceSpec([],displaySettings);
  const sdk=await createResearchChart(container,{meta:{symbol:'CHAN',timezone:'Asia/Shanghai',pricescale:priceSpecification.pricescale,minmov:priceSpecification.minmov},upColor:palette.upColor,downColor:palette.downColor,volumeUpColor:palette.volumeUpColor,volumeDownColor:palette.volumeDownColor,settings:{theme:palette.mode,gridVisible:true,volumeVisible:true}});
  let mapping=new Map(),drawingMeta=new Map(),painting=false,bars=[],barByTime=new Map(),settingCursor=false,destroyed=false;
  let rawBars=[],lastSet=null,sourceKey='',snapshot=null,toolMode='none',savedMagnet=null,indicatorSettings=null,indicatorKey='';
  let weeklyPreview=null,previewSeries=null,previewMarker=null,previewTime=null,paintedWeek=null;
  const structureLabel=level=>snapshot?.recursive_structure?.scope_identity&&window.ChanSignalExplanation?.scopeLabel?window.ChanSignalExplanation.scopeLabel(snapshot,level):'L'+level;
  let highlightedIds=new Set(),toolDrawings=new Map(),crosshairMagnet=false;
  let noteMarkers=[],noteMarkerKey='',noteDrawingMeta=new Map();
  const visual={moves:false,signals:false,divergence:false,pivotLevels:false,volume:true,macd:true};
  const studies={overlay:'custom.chan-visible-overlays.v1',macd:'custom.chan-visible-macd.v1'};
  let styledPriceSeries=null;const priceSeriesFormats=new WeakMap();
  let studiesRegistered=false,indicatorCache=null,visualPaintKey='',highlightKey='',paneLayoutKey='',projectionReport={drawn:{},skipped:{},warnings:[]};
  let priceLegendSeries=[],legendTime=null,legendMargin=null,legendMeasure=null;
  const isMainChart=container.id==='chart',originalMinHeight=container.style.minHeight,stageContainer=container.closest?.('.chart-stage'),originalStageMinHeight=stageContainer?.style.minHeight;
  const originalSdkMinHeight=sdk.container?.style.minHeight;
  let paneGesture=null,paneGestureFrame=null,paneLayoutFrame=null;
  const handlers=[];
  const listen=(name,fn,options)=>{container.addEventListener(name,fn,options);handlers.push(()=>container.removeEventListener(name,fn,options));};
  container.setAttribute('data-chart-detail',displaySettings.detail);
  let rangeFrame=null,rangeGeneration=0,pendingRange=null,rangeIntentUntil=0;
  const rangePointers=new Set();let pointerRangeChanged=false;
  function cancelRangeRestore(){
   rangeGeneration++;pendingRange=null;
   if(rangeFrame!==null){cancelAnimationFrame(rangeFrame);rangeFrame=null;}
  }
  function setViewport(range){
   cancelRangeRestore();if(!range)return;
   const generation=rangeGeneration;pendingRange=range;writeViewport(range);
   // A newly mounted/expanded chart measures its canvas asynchronously. Apply
   // the same range after that measurement; newer sets and user input cancel it.
   rangeFrame=requestAnimationFrame(()=>{rangeFrame=requestAnimationFrame(()=>{
    rangeFrame=null;if(destroyed||generation!==rangeGeneration)return;
    const wasPainting=painting;painting=true;
    try{writeViewport(range);pendingRange=null;}finally{painting=wasPainting;}
   });});
  }
  function writeViewport(range){
   if(previewTime!==null&&range.to>=bars.length-1-.05)range={...range,to:bars.length};
   // The underlying public chart API accepts equal endpoints for one candle;
   // the SDK convenience wrapper requires a positive span.
   if(range.from===range.to)sdk.engine.timeScale().setVisibleLogicalRange(range);
   else sdk.setVisibleLogicalRange(range);
  }
  function userRangeInput(){
   cancelRangeRestore();rangeIntentUntil=Date.now()+250;
  }
  listen('pointerdown',event=>{if(event.button===0||event.pointerType==='touch')rangePointers.add(event.pointerId);userRangeInput();},true);
  listen('pointermove',event=>{if(event.buttons)rangeIntentUntil=Date.now()+250;},true);
  const rangeOwner=container.ownerDocument;
  const continueRangeGesture=()=>{if(rangePointers.size)rangeIntentUntil=Date.now()+250;};
  const finishRangeGesture=event=>{
   rangePointers.delete(event.pointerId);
   if(rangePointers.size||!pointerRangeChanged)return;pointerRangeChanged=false;
   const range=sdk.engine.timeScale().getVisibleLogicalRange(),window=range&&windowTimeRange(range);
   if(window)onTimeRange?.(window,{dragging:false});
  };
  if(rangeOwner?.addEventListener){
   rangeOwner.addEventListener('pointermove',continueRangeGesture,true);rangeOwner.addEventListener('pointerup',finishRangeGesture,true);rangeOwner.addEventListener('pointercancel',finishRangeGesture,true);
   handlers.push(()=>{rangeOwner.removeEventListener('pointermove',continueRangeGesture,true);rangeOwner.removeEventListener('pointerup',finishRangeGesture,true);rangeOwner.removeEventListener('pointercancel',finishRangeGesture,true);});
  }
  const compactQuery=matchMedia('(max-width: 760px)'),touchQuery=matchMedia('(any-pointer: coarse)');
  let touchInput=touchQuery.matches,press=null,tap=null,lastTouch=0;
  const touchPointers=new Set();
  // Axis labels can briefly reduce plot width during a breakpoint font change.
  // Keep a small gutter so one candle cannot become wider than its plot.
  const maxLinkedBarSpacing=()=>Math.max(1,(sdk.engine.timeScale().width?.()||container.clientWidth||1)*.95);
  function configureInteraction(){
   legendMargin=null;
   const mobile=touchInput||compactQuery.matches;
   container.setAttribute('data-touch-chart',String(mobile));
   sdk.applyOptions({
    // The accessible About page carries the required TradingView link/notice.
    layout:{attributionLogo:false,fontSize:mobile?12:11,panes:{enableResize:!mobile}},
    rightPriceScale:{autoScale:true,minimumWidth:mobile?64:60,entireTextOnly:true,alignLabels:true,ticksVisible:true,scaleMargins:{top:.12,bottom:.08}},
    handleScroll:{mouseWheel:!mobile,pressedMouseMove:true,horzTouchDrag:true,vertTouchDrag:false},
    handleScale:{mouseWheel:!mobile,pinch:true,axisPressedMouseMove:mobile?{time:false,price:false}:true,axisDoubleClickReset:!mobile},
    kineticScroll:{mouse:false,touch:false},trackingMode:{exitMode:0},
    timeScale:{maxBarSpacing:onTimeRange?maxLinkedBarSpacing():mobile?32:0}
   });
  }
  const refreshInteraction=()=>{touchInput=touchQuery.matches;configureInteraction();};
  for(const query of [compactQuery,touchQuery]){query.addEventListener?.('change',refreshInteraction);handlers.push(()=>query.removeEventListener?.('change',refreshInteraction));}
  // Compact/coarse charts give the canvas every pointer so panning can begin on
  // a label. Resolve a completed single tap for touch, mouse and pen alike.
  function tappedDrawing(x,y){
   const pane=sdk.engine.panes()[0],rect=pane?.getHTMLElement()?.getBoundingClientRect();
   if(!rect||x<rect.left||x>rect.left+sdk.engine.timeScale().width()||y<rect.top||y>rect.top+pane.getHeight())return null;
   for(const group of [...container.querySelectorAll('g[data-drawing-id^="engine-"],g[data-drawing-id^="note-marker-"]')].reverse()){
    if(!mapping.has(group.getAttribute('data-drawing-id'))&&!noteDrawingMeta.has(group.getAttribute('data-drawing-id')))continue;
    for(const hit of group.querySelectorAll('[data-engine-hit-area],[data-signal-hit-area],[data-note-hit-area],text')){
     if(hit.tagName==='text'){const box=hit.getBoundingClientRect();if(x>=box.left&&x<=box.right&&y>=box.top&&y<=box.bottom)return group;continue;}
     const matrix=hit.getScreenCTM?.();if(!matrix)continue;
     const point=new DOMPoint(x,y).matrixTransform(matrix.inverse());
     if((hit.hasAttribute('data-signal-hit-area')||hit.hasAttribute('data-note-hit-area'))?hit.isPointInFill(point):hit.isPointInStroke(point))return group;
    }
   }
   return null;
  }
  listen('pointerdown',event=>{
   const touch=event.pointerType==='touch';
   if((!touch&&!compactQuery.matches&&!touchInput)||event.button!==0)return;
   const drawing=event.target?.closest?.('g[data-drawing-id]'),id=drawing?.getAttribute('data-drawing-id');
   if(toolMode!=='none'||id&&!mapping.has(id)&&!noteDrawingMeta.has(id))return;
   if(touch){lastTouch=Date.now();if(!touchInput){touchInput=true;configureInteraction();}}
   tap=null;
   touchPointers.add(event.pointerId);
   if(touchPointers.size===1)press={id:event.pointerId,x:event.clientX,y:event.clientY,at:Date.now(),cancelled:false};
   else if(press)press.cancelled=true;
  },true);
  const moveTap=event=>{if(press&&event.pointerId===press.id&&Math.hypot(event.clientX-press.x,event.clientY-press.y)>8)press.cancelled=true;};
  const finishTap=event=>{
   if(!touchPointers.has(event.pointerId))return;
   if(press&&event.pointerId===press.id&&!press.cancelled&&touchPointers.size===1&&Date.now()-press.at<350){
    const candidate={x:event.clientX,y:event.clientY};tap=candidate;
    // The chart cancels compatibility clicks. Wait for its touchend handler
    // before selection can repaint the canvas or open the details panel.
    setTimeout(()=>{if(tap===candidate&&!touchPointers.size){tap=null;activateTap(candidate);}},0);
   }
   touchPointers.delete(event.pointerId);if(!touchPointers.size)press=null;
  };
  const cancelTap=event=>{touchPointers.delete(event.pointerId);tap=null;if(press)press.cancelled=true;if(!touchPointers.size)press=null;};
  const clearTap=()=>{touchPointers.clear();rangePointers.clear();press=null;tap=null;pointerRangeChanged=false;};
  // A drag can finish outside the canvas. Clear its state there as well so the
  // next tap does not look like a second finger left over from that gesture.
  if(rangeOwner?.addEventListener){
   rangeOwner.addEventListener('pointermove',moveTap,true);rangeOwner.addEventListener('pointerup',finishTap,true);rangeOwner.addEventListener('pointercancel',cancelTap,true);
   handlers.push(()=>{rangeOwner.removeEventListener('pointermove',moveTap,true);rangeOwner.removeEventListener('pointerup',finishTap,true);rangeOwner.removeEventListener('pointercancel',cancelTap,true);});
   const hideTap=()=>{if(rangeOwner.hidden)clearTap();};rangeOwner.addEventListener('visibilitychange',hideTap);
   handlers.push(()=>rangeOwner.removeEventListener('visibilitychange',hideTap));
  }else{listen('pointermove',moveTap,true);listen('pointerup',finishTap,true);listen('pointercancel',cancelTap,true);}
  const view=rangeOwner?.defaultView||window;view.addEventListener?.('blur',clearTap);handlers.push(()=>view.removeEventListener?.('blur',clearTap));
  listen('touchmove',event=>{if(event.touches.length>1){tap=null;if(press)press.cancelled=true;event.preventDefault();}},{capture:true,passive:false});
  function activateTap(candidate){
   if(destroyed||painting||toolMode!=='none')return;
   const group=tappedDrawing(candidate.x,candidate.y),id=group?.getAttribute('data-drawing-id'),note=id&&noteDrawingMeta.get(id);if(note){onNote?.(note.noteIds.slice());return;}const item=id&&mapping.get(id);if(!item)return;
   if(['signal','divergence'].includes(item.kind)){group.focus?.({preventScroll:true});(item.kind==='signal'?onSignal:onDivergence)?.(item.id,{trigger:group,anchor:group.getBoundingClientRect()});}
   else onSelect?.(item);
  }
  const epoch=value=>typeof value==='number'?(Math.abs(value)>1e11?value/1000:value):typeof value==='string'?Date.parse(value)/1000:NaN;
  const finite=value=>typeof value==='number'&&Number.isFinite(value);
  const price=value=>display.formatPrice(value,priceSpecification);
  const integer=value=>Number.isInteger(value)&&value>=0;
  const clone=value=>structuredClone(value);
  function indicatorOutput(input,parameters,macdOnly){
   const key=JSON.stringify(parameters);
   // The SDK passes a clone of the exact displayed complete prefix. Cache both
   // studies together, retaining aligned nulls rather than extending the axis.
   if(!indicatorCache||indicatorCache.key!==key||indicatorCache.input.length!==input.length||
      input.some((bar,i)=>bar.time!==indicatorCache.input[i].time||bar.close!==indicatorCache.input[i].close)){
    indicatorCache={key,input:input.map(bar=>({time:bar.time,close:bar.close})),value:window.ChanTools.indicators(input,parameters)};
   }
   const value=indicatorCache.value,colors=palette.mode==='dark'?['#E9B96E','#85B8F5','#D3A6E8','#79CDBD','#E2A0AE','#B4C881','#E9A67A','#A7B9DC']:['#956118','#2364A4','#8858A5','#197F6C','#A54E66','#657B28','#A15F32','#5E6E89'];
   const values=(rows,colored=false)=>input.map((bar,i)=>({time:bar.time,value:rows[i],...(colored&&finite(rows[i])?{color:rows[i]>=0?palette.upColor:palette.downColor}:{})}));
   if(macdOnly)return {series:[{name:'MACD · 2×(DIF−DEA)',type:'histogram',values:values(value.macd.histogram,true)},
    {name:'DIF',type:'line',color:colors[0],values:values(value.macd.dif)},
    {name:'DEA',type:'line',color:colors[1],values:values(value.macd.dea)}]};
   const series=[];let color=0;
   for(const kind of ['ma','ema'])for(const [index,line]of value[kind].entries())if(parameters[kind][index].enabled)series.push({name:kind.toUpperCase()+line.period,type:'line',color:colors[color++%colors.length],values:values(line.values)});
   if(parameters.boll.enabled)for(const [index,name]of ['upper','middle','lower'].entries())series.push({name:'BOLL '+({upper:'上轨',middle:'中轨',lower:'下轨'}[name]),type:'line',color:colors[(index===1?1:3)%colors.length],values:values(value.boll[name])});
   priceLegendSeries=series;return {series};
  }
  function formatPriceLegend(){
   const title=container.querySelector('[data-study-title="chan-overlay"]');
   const pane=sdk.engine.panes()[0],setMargin=height=>{
    const margin=Math.max(.12,Math.min(.45,height/(pane?.getHeight?.()||350)));
    if(margin!==legendMargin){legendMargin=margin;pane?.getSeries()[0]?.priceScale?.().applyOptions({scaleMargins:{top:margin,bottom:.08}});sdk.refreshDrawings?.();}
   };
   if(!title){if(legendMargin!==null)setMargin(0);return;}
   const at=legendTime??bars.at(-1)?.time,values=priceLegendSeries.map(line=>({name:line.name,value:price(line.values.find(row=>row.time===at)?.value)}));
   const width=sdk.engine.timeScale().width?.();if(!finite(width)||width<=20)return;
   legendMeasure??=container.ownerDocument.createElement('canvas').getContext('2d');if(!legendMeasure)return;
   legendMeasure.font=getComputedStyle(title).font;
   const lines=[];let line='';
   for(const row of values){const token=row.name.replace('BOLL 上轨','BOLL上').replace('BOLL 中轨','BOLL中').replace('BOLL 下轨','BOLL下')+' '+row.value,next=line?line+' / '+token:token;
    if(line&&legendMeasure.measureText(next).width>width-20){lines.push(line);line=token;}else line=next;
   }
   if(line)lines.push(line);
   const detail=values.map(row=>row.name+' '+row.value).join(' · '),key=JSON.stringify([lines,width]),children=[...title.children],x=title.getAttribute('x')||'10';
   // The SDK can repaint this same title and preserve our cache attribute while
   // replacing its children with generic values. Verify the rendered nodes too;
   // after one repair the observer sees the exact result and performs no write.
   const rendered=children.length===lines.length+1&&lines.every((text,index)=>children[index].tagName==='tspan'&&children[index].textContent===text&&children[index].getAttribute('x')===x&&children[index].getAttribute('dy')===(index?'14':'0'))&&children.at(-1)?.tagName==='title'&&children.at(-1).textContent===detail;
   if(title.getAttribute('data-chan-legend')!==key||!rendered||title.getAttribute('aria-label')!=='主图指标：'+detail){
    const nodes=lines.map((text,index)=>{const span=container.ownerDocument.createElementNS('http://www.w3.org/2000/svg','tspan');span.setAttribute('x',title.getAttribute('x')||'10');span.setAttribute('dy',index?'14':'0');span.textContent=text;return span;});
    const hint=container.ownerDocument.createElementNS('http://www.w3.org/2000/svg','title');hint.textContent=detail;
    title.replaceChildren(...nodes,hint);title.setAttribute('data-chan-legend',key);title.setAttribute('aria-label','主图指标：'+detail);
   }
   setMargin(lines.length*14+8);
  }
  function syncIndicators(force=false){
   if(!indicatorSettings)return;
   if(!window.ChanTools)throw new Error('指标计算模块尚未就绪。');
   if(!studiesRegistered){
    sdk.registerIndicator({id:studies.overlay,name:'主图指标',overlay:true},(input,parameters)=>indicatorOutput(input,parameters,false));
    sdk.registerIndicator({id:studies.macd,name:'MACD · 2×(DIF−DEA)',overlay:false},(input,parameters)=>indicatorOutput(input,parameters,true));studiesRegistered=true;
   }
   const key=JSON.stringify([indicatorSettings,visual.macd,palette.mode]);if(!force&&key===indicatorKey)return;
   const current=sdk.createIndicatorTemplate().studies.filter(study=>!Object.values(studies).includes(study.id));
   if(indicatorSettings.ma.some(line=>line.enabled)||indicatorSettings.ema.some(line=>line.enabled)||indicatorSettings.boll.enabled)current.push({uid:'chan-overlay',id:studies.overlay,parameters:indicatorSettings});
   if(visual.macd&&indicatorSettings.macd.enabled)current.push({uid:'chan-macd',id:studies.macd,parameters:indicatorSettings});
   sdk.applyIndicatorTemplate({schema:'research-study-template.v1',studies:current});indicatorKey=key;layoutPanes(true);
  }
  function weeklyLabel(series){
   const renderer={draw(target){
    if(!weeklyPreview||previewTime===null)return;
    const scale=sdk.engine.timeScale();
    const x=scale.timeToCoordinate(previewTime),y=series.priceToCoordinate(weeklyPreview.high);
    if(!finite(x)||!finite(y)||x<0||x>scale.width())return;
    target.useMediaCoordinateSpace(({context,mediaSize})=>{
     const label='未收盘';
     context.save();
     context.font='11px system-ui, sans-serif';
     context.textAlign='right';
     const right=Math.min(mediaSize.width-4,Math.max(context.measureText(label).width+4,x-4));
     const top=Math.max(14,y-7);
     context.lineWidth=3;context.strokeStyle=palette.background;
     context.strokeText(label,right,top);
     context.fillStyle=palette.selected;context.fillText(label,right,top);
     context.restore();
    });
   }};
   const view={renderer:()=>renderer};
   return {paneViews:()=>[view]};
  }
  function paintWeeklyPreview(series=sdk.engine.panes()[0]?.getSeries()[0]){
   if(!weeklyPreview&&previewTime===null)return;
   if(series!==previewSeries){
    previewSeries=series;previewMarker=null;previewTime=null;paintedWeek=null;
   }
   if(!series||series.seriesType?.()!=='Candlestick'||paintedWeek===weeklyPreview)return;
   const time=weeklyPreview ? Math.floor(Date.parse(weeklyPreview.timestamp)/1000) : NaN;
   if(previewTime!==null && time!==previewTime){
    if(previewMarker)series.detachPrimitive(previewMarker);
    previewMarker=null;previewTime=null;paintedWeek=null;
    series.setData(bars);
   }
   if(lastSet?.dataset.timeframe!=='1w'||!(time>bars.at(-1)?.time))return;
   const {open,high,low,close}=weeklyPreview;
   const color=close>=open?palette.upColor:palette.downColor;
   // Only the price renderer receives this bar. The SDK's bars, studies,
   // drawing anchors and the workbench observation all remain closed-only.
   series.update({time,open,high,low,close,color:'transparent',borderColor:color,wickColor:color});
   previewTime=time;paintedWeek=weeklyPreview;
   if(!previewMarker){
    previewMarker=weeklyLabel(series);series.attachPrimitive(previewMarker);
   }
  }
  function layoutPanes(force=false){
   if(destroyed||!bars.length)return;
   const priceSeries=sdk.engine.panes()[0]?.getSeries()[0];
   if(priceSeries&&priceSeries!==styledPriceSeries){legendMargin=null;priceSeries.applyOptions?.({borderVisible:true,borderUpColor:palette.upColor,borderDownColor:palette.downColor,wickVisible:true});styledPriceSeries=priceSeries;}
   paintWeeklyPreview(priceSeries);
   const formatKey=JSON.stringify([priceSpecification.precision,priceSpecification.minMove]);
   // Overlay studies may be replaced while the main candle series stays alive.
   // Track each price-pane series independently; auxiliary panes retain their
   // own volume/indicator formats and unchanged price series need no rewrite.
   for(const series of sdk.engine.panes()[0]?.getSeries()||[])if(priceSeriesFormats.get(series)!==formatKey){series.applyOptions?.({priceFormat:{type:'price',precision:priceSpecification.precision,minMove:priceSpecification.minMove}});priceSeriesFormats.set(series,formatKey);}
   const panes=sdk.engine.panes(),mobile=touchInput||compactQuery.matches,normalMinimum=isMainChart?(mobile?200:350):(mobile?240:200);
   const volumeShown=visual.volume&&bars.some(bar=>bar.volume!==undefined),macdShown=!!indicatorSettings?.macd.enabled&&visual.macd;
   const heights=[];if(volumeShown)heights.push(isMainChart?(mobile?64:80):44);if(macdShown)heights.push(isMainChart?(mobile?70:130):70);
   while(heights.length<panes.length-1)heights.push(100);
   const document=container.ownerDocument,fullscreen=isMainChart&&(document?.fullscreenElement?.contains(container)||document?.body?.classList.contains('product-fullscreen'));
   const auxiliary=heights.reduce((sum,value)=>sum+value,0),stageHeight=fullscreen?Number(stageContainer?.clientHeight)||0:0;
   // The fullscreen toolbar already reserves its own space. Let short landscape
   // stages shrink below normal reading minima, including the SDK's inner 240px.
   const minimum=stageHeight>0?stageHeight:normalMinimum+auxiliary+34;
   const wanted=minimum+'px';if(container.style.minHeight!==wanted)container.style.minHeight=wanted;
   const stageMinimum=fullscreen?'0px':wanted;if(stageContainer&&stageContainer.style.minHeight!==stageMinimum)stageContainer.style.minHeight=stageMinimum;
   const sdkMinimum=fullscreen?'0px':originalSdkMinHeight;
   if(sdk.container&&sdk.container.style.minHeight!==sdkMinimum)sdk.container.style.minHeight=sdkMinimum;
   const roles=paneRoles(),weights=roles.map(role=>displaySettings.paneRatios[role]??.1),key=JSON.stringify([roles,weights]);
   // A ResizeObserver is a geometry observation, not permission to overwrite a
   // drag. SDK rebuilds explicitly force a restore; ordinary resizes use the
   // already installed stretch factors and never fight the separator gesture.
   if(paneGesture||!force&&key===paneLayoutKey)return;
   const total=weights.reduce((sum,value)=>sum+value,0);
   panes.forEach((pane,index)=>pane.setStretchFactor(weights[index]/total));paneLayoutKey=key;
  }
  function paneRoles(){
   const roles=['price'];
   if(visual.volume&&bars.some(bar=>bar.volume!==undefined))roles.push('volume');
   if(visual.macd&&indicatorSettings?.macd.enabled)roles.push('macd');
   return sdk.engine.panes().map((_,index)=>roles[index]||'other');
  }
  function notifyDisplay(source){
   container.dispatchEvent(new CustomEvent('chan-chart-display-change',{bubbles:true,detail:{settings:clone(displaySettings),source,chartId:container.id||null}}));
  }
  function readPaneWeights(){
   return sdk.engine.panes().map(pane=>pane.getStretchFactor?.()??pane.getHeight?.()).filter(value=>finite(value)&&value>0);
  }
  function capturePaneRatios(){
   const gesture=paneGesture;paneGesture=null;if(!gesture||destroyed)return;
   const roles=paneRoles(),weights=readPaneWeights();
   if(weights.length!==roles.length||JSON.stringify(roles)!==JSON.stringify(gesture.roles))return;
   const total=weights.reduce((sum,value)=>sum+value,0),oldTotal=gesture.weights.reduce((sum,value)=>sum+value,0);
   if(!oldTotal||!weights.some((weight,index)=>Math.abs(weight/total-gesture.weights[index]/oldTotal)>1e-6))return;
   const visibleRoles=roles.filter(role=>role in displaySettings.paneRatios),mass=visibleRoles.reduce((sum,role)=>sum+displaySettings.paneRatios[role],0),ratios={...displaySettings.paneRatios};
   for(const [index,role]of roles.entries())if(role in ratios)ratios[role]=weights[index]/total*mass;
   displaySettings=display.normalize({paneRatios:ratios},displaySettings);paneLayoutKey='';
   // The user has already positioned the panes. Save those weights now; the
   // next source/indicator rebuild will restore this same relative layout.
   notifyDisplay('pane_resize');
  }
  listen('pointerdown',event=>{
   if(destroyed||event.pointerType==='touch'||touchInput||compactQuery.matches||sdk.engine.panes().length<2)return;
   const panes=sdk.engine.panes(),weights=readPaneWeights();if(weights.length!==panes.length)return;
   let target=event.target,separator=false;
   while(target&&target!==container){if(target.style?.cursor==='row-resize'){separator=true;break;}target=target.parentElement;}
   if(!separator&&finite(event.clientY))separator=panes.slice(0,-1).some(pane=>{const box=pane.getHTMLElement?.()?.getBoundingClientRect?.();return box&&Math.abs(event.clientY-(box.top+pane.getHeight()))<=7;});
   if(separator)paneGesture={roles:paneRoles(),weights};
  },true);
  const finishPaneGesture=()=>{if(!paneGesture||paneGestureFrame!==null)return;paneGestureFrame=requestAnimationFrame(()=>{paneGestureFrame=null;capturePaneRatios();});};
  const gestureDocument=container.ownerDocument||container;
  for(const name of ['pointerup','pointercancel']){gestureDocument.addEventListener(name,finishPaneGesture);handlers.push(()=>gestureDocument.removeEventListener(name,finishPaneGesture));}
  // Layout changes chart and stage heights. Apply them outside the observer
  // delivery so the same resize does not invalidate another observed size.
  function schedulePaneLayout(){
   if(destroyed||paneLayoutFrame!==null)return;
   paneLayoutFrame=requestAnimationFrame(()=>{paneLayoutFrame=null;layoutPanes();});
  }
  const paneResizeObserver=new ResizeObserver(schedulePaneLayout);paneResizeObserver.observe(container);if(stageContainer&&stageContainer!==container)paneResizeObserver.observe(stageContainer);
  if(isMainChart&&container.ownerDocument){
   const document=container.ownerDocument,observer=new MutationObserver(schedulePaneLayout);
   document.addEventListener('fullscreenchange',schedulePaneLayout);observer.observe(document.body,{attributes:true,attributeFilter:['class']});
   handlers.push(()=>{document.removeEventListener('fullscreenchange',schedulePaneLayout);observer.disconnect();});
  }
  function stopTool(reason,notify=false,clear=true){
   const previous=toolMode,hadDrawings=toolDrawings.size>0,wasPainting=painting;painting=true;
   try{
    toolMode='none';sdk.setDrawingTool(null);
    container.removeAttribute('data-chart-tool');
    if(savedMagnet!==null){sdk.setDrawingMagnet(savedMagnet);savedMagnet=null;}
    if(clear){for(const id of toolDrawings.keys())sdk.removeDrawing(id);toolDrawings.clear();}
   }finally{painting=wasPainting;}
   if(notify&&(previous!=='none'||hadDrawings))onToolComplete?.({mode:'none',cancelled:true,reason});
  }
  function captureTool(id,mode){
   const drawing=sdk.listDrawings().find(item=>item.id===id),anchors=drawing?.anchors;
   if(!anchors||anchors.length!==2||!anchors.every(anchor=>finite(anchor.price)&&barByTime.has(anchor.time)))return null;
   const first=bars.findIndex(bar=>bar.time===anchors[0].time),last=bars.findIndex(bar=>bar.time===anchors[1].time);
   if(first<0||last<0)return null;
   return {mode,start_index:first,end_index:last,start_time:rawBars[first].timestamp,end_time:rawBars[last].timestamp,
    anchors:anchors.map((anchor,index)=>({...anchor,index:index?last:first,timestamp:rawBars[index?last:first].timestamp})),
    dataset_id:lastSet?.dataset.id,as_of:lastSet?.asOf};
  }
  sdk.on('drawing',event=>{
   if(painting||destroyed||event.action!=='create'||toolMode==='none')return;
    const mode=toolMode,value=captureTool(event.id,mode);toolMode='none';container.removeAttribute('data-chart-tool');
   if(savedMagnet!==null){sdk.setDrawingMagnet(savedMagnet);savedMagnet=null;}
   if(!value){painting=true;try{sdk.removeDrawing(event.id);}finally{painting=false;}onToolComplete?.({mode:'none',cancelled:true,reason:'outside_visible_source'});return;}
   toolDrawings.set(event.id,mode);painting=true;
   try{sdk.updateDrawing(event.id,{locked:true,style:{...sdk.listDrawings().find(item=>item.id===event.id).style,stroke:palette.selected,fill:mode==='interval'?palette.centerFill:'none'}});}finally{painting=false;}
   onToolComplete?.(value);
  });
  sdk.on('tool',value=>{if(value===null&&!painting&&toolMode!=='none')stopTool('escape',true,false);});
  const percentRange=()=>{
   const range=closedViewport(sdk.engine.timeScale().getVisibleLogicalRange());
   return range?{start:range.from/bars.length*100,end:range.to/bars.length*100}:null;
  };
  function closedViewport(range){
   const bounded=range&&previewTime!==null?{from:range.from,to:Math.min(range.to,bars.length-1)}:range;
   return window.ChanCore.chartLogicalRange(bounded,bars.length);
  }
  function applyTheme(value=window.ChanTheme.current){
   if(activeTheme===value)return;
   palette=window.ChanTheme.chartFor(value);const range=sdk.engine.timeScale().getVisibleLogicalRange(),wasPainting=painting;painting=true;
   try{
    sdk.setTheme(palette.mode);sdk.setColors({upColor:palette.upColor,downColor:palette.downColor,volumeUpColor:palette.volumeUpColor,volumeDownColor:palette.volumeDownColor,lineColor:palette.stroke});
    sdk.applyOptions({layout:{background:{type:'solid',color:palette.background},textColor:palette.text,fontSize:11},grid:{vertLines:{color:palette.grid,style:1},horzLines:{color:palette.grid,style:1}},rightPriceScale:{borderColor:palette.border},timeScale:{borderColor:palette.border,rightOffset:0,fixLeftEdge:true,fixRightEdge:true,lockVisibleTimeRangeOnResize:true,minBarSpacing:.001,barSpacing:7},crosshair:{vertLine:{color:palette.crosshair,labelBackgroundColor:palette.crosshairLabel},horzLine:{color:palette.crosshair,labelBackgroundColor:palette.crosshairLabel}}});
    configureInteraction();
    const bounded=closedViewport(range);
    if(bounded)sdk.setVisibleLogicalRange(bounded);activeTheme=value;syncIndicators(true);layoutPanes(true);
    if(bounded&&previewTime!==null)writeViewport(bounded);
   }finally{painting=wasPainting;}
  }
  function visualDrawings(){
   const output=[],counts={moves:0,signals:0,divergence:0,pivotLevels:0};
   projectionReport={drawn:{...counts},skipped:{...counts},warnings:[]};
   if(!lastSet||!Object.keys(counts).some(key=>visual[key]))return output;
   const recursive=snapshot?.recursive_structure,proof=recursive?.evidence,source=recursive?.source;
   const cutoff=epoch(lastSet.asOf),baseCount=source?.base_closed_count,nodes=proof?.dag_nodes||{},publications=proof?.selected_publications;
   const basis=snapshot?.structure_scope==='primary_model'?lastSet.dataset.timeframe:'30m';
   const skip=kind=>projectionReport.skipped[kind]++;
   if(!snapshot||!recursive||!proof||!source||source.instrument_id!==lastSet.dataset.instrument_id||source.adjustment!==lastSet.dataset.adjustment||
      !integer(baseCount)||!baseCount||epoch(snapshot.as_of)!==cutoff||snapshot.closed_bar_count!==bars.length||
      !['source_reconciled','base_context_incomplete'].includes(recursive.status)||source.base_timeframe!==basis||
      snapshot.structure_scope==='primary_model'&&(recursive.minimum_resolution!==basis||recursive.scope_identity?.basis_timeframe!==basis)){
    projectionReport.warnings.push('来源、完整前缀或观察时点尚未核对，额外结构图层未绘制。');return output;
   }
   const clockKnown=clock=>clock&&integer(clock.required_raw_i)&&integer(clock.complete_prefix_count)&&clock.complete_prefix_count>clock.required_raw_i&&clock.complete_prefix_count<=baseCount&&
    epoch(clock.observed_at)<=cutoff&&epoch(watermarks[clock.complete_prefix_count-1])<=epoch(clock.observed_at);
   const rawTimes=recursive.base_raw_timestamps,watermarks=proof.observation_clock?.watermarks;
   if(!Array.isArray(rawTimes)||rawTimes.length!==baseCount||!Array.isArray(watermarks)||watermarks.length!==baseCount){projectionReport.warnings.push('所选基准来源时间轴不足，额外结构图层未绘制。');return output;}
   const matches=(source.matches||[]).filter(match=>integer(match.primary_index)&&match.primary_index<bars.length&&
    match.ohlc_match===true&&match.partial_initial_week!==true&&match.period_complete===true&&integer(match.base_raw_start)&&integer(match.base_raw_end)&&
    match.base_raw_start<=match.base_raw_end&&match.base_raw_end<baseCount&&epoch(match.available_at)<=cutoff);
   const rawKnown=index=>integer(index)&&index<baseCount&&epoch(rawTimes[index])<=cutoff&&epoch(watermarks[index])<=cutoff;
   function project(index,price){
    if(!rawKnown(index)||!finite(price))return null;
    const found=matches.filter(match=>match.base_raw_start<=index&&index<=match.base_raw_end);
    if(found.length!==1)return null;const bar=bars[found[0].primary_index];
    if(price<bar.low||price>bar.high)return null;
    return {time:bar.time,price};
   }
   function projectSpan(start,end){
    if(!rawKnown(start)||!rawKnown(end))return null;
    const valid={recursive_structure:{source:{matches}}};
    return window.ChanCore.sourceChartSpan(valid,start,end,bars.length);
   }
   const knownMemo=new Map(),visiting=new Set(),types=['uptrend','downtrend','consolidation'];
   function seedKnown(node){
    if(node?.kind!=='center'||!finite(node.zd)||!finite(node.zg)||node.zd>node.zg||!clockKnown(node.formation_evidence?.availability)||
       publications?.[node.id]?.kind!=='center_seed'||!clockKnown(publications[node.id].availability)||
       !Array.isArray(node.seed_child_ids)||node.seed_child_ids.length!==3||new Set(node.seed_child_ids).size!==3)return false;
    const children=node.seed_child_ids.map(id=>nodes[id]);
    return children.every(child=>knownNode(child)&&child.level===node.level-1&&finite(child.actual_range?.low)&&finite(child.actual_range?.high))&&
     Math.max(...children.map(child=>child.actual_range.low))===node.zd&&Math.min(...children.map(child=>child.actual_range.high))===node.zg;
   }
   function knownNode(node,complete=true){
    if(!node||typeof node.id!=='string')return false;const key=node.id+':'+complete;
    if(knownMemo.has(key))return knownMemo.get(key);if(visiting.has(key))return false;visiting.add(key);
    let known=integer(node.start_i)&&integer(node.end_i)&&node.start_i<=node.end_i&&rawKnown(node.end_i)&&clockKnown(node.availability)&&(!complete||node.complete===true);
    if(known&&types.includes(node.kind)){
     known=Array.isArray(node.child_ids)&&node.child_ids.length>0&&node.child_ids.every(id=>knownNode(nodes[id]))&&
      Array.isArray(node.owned_center_ids)&&node.owned_center_ids.length>0&&node.owned_center_ids.every(id=>seedKnown(nodes[id]));
     if(known&&node.complete)known=publications?.[node.id]?.kind==='completed_movement'&&clockKnown(publications[node.id].availability)&&
      (!node.completion_evidence?.availability||clockKnown(node.completion_evidence.availability));
    }
    if(known&&node.kind==='primitive_segment')known=node.complete===true&&(proof.base_primitives||[]).some(primitive=>primitive.id===node.id);
    if(known&&node.kind==='active_tail')known=Array.isArray(node.child_ids)&&node.child_ids.every(id=>knownNode(nodes[id]));
    if(known&&node.kind==='center')known=seedKnown(node)&&Array.isArray(node.child_ids)&&node.child_ids.every(id=>knownNode(nodes[id]))&&clockKnown(node.extent_evidence?.availability)&&
     (!publications[node.id].state_availability||clockKnown(publications[node.id].state_availability));
    visiting.delete(key);knownMemo.set(key,!!known);return !!known;
   }
   const typeLabel={uptrend:'上涨走势',downtrend:'下跌走势',consolidation:'盘整走势'},level=recursive.center_level;
   if(visual.moves){
    const chosen=new Set(proof.selected_movement_ids||[]),layer=(recursive.levels||[]).find(value=>value.level===level);
    for(const alias of layer?.units||[]){
     if(alias.selected===false||!chosen.has(alias.id))continue;
     const node=nodes[alias.id];if(!node||!types.includes(node.kind)||!knownNode(node,node.complete===true)||!projectSpan(node.start_i,node.end_i)){skip('moves');continue;}
     const first=project(node.start_i,node.start_price),last=project(node.end_i,node.end_price);if(!first||!last){skip('moves');continue;}
     output.push(createDrawing('trend_line',[first,last],{id:'engine-visual-move-'+output.length,locked:true,label:structureLabel(node.level)+' '+typeLabel[node.kind]+(node.complete?' · 已完成':' · 形成中'),
      style:{stroke:highlightedIds.has(node.id)?palette.selected:palette.segment,lineWidth:highlightedIds.has(node.id)?3:2.2,lineStyle:node.complete?'solid':'dashed',fontSize:12},parameters:{showLabels:highlightedIds.has(node.id),extendLeft:false,extendRight:false}}));projectionReport.drawn.moves++;
    }
   }
   const signalGroups=new Map(),orderedSignals=(snapshot.pattern_analysis?.patterns||[]).slice().sort((a,b)=>epoch((b.formation?.known_at||b.known_at||b.availability)?.observed_at)-epoch((a.formation?.known_at||a.known_at||a.availability)?.observed_at));
   if(visual.signals)for(const pattern of orderedSignals){
    if(pattern.level!==level)continue;
    const verdict=window.ChanCore.patternFormation(pattern),validity=pattern.current_validity||{},known=pattern.formation?.known_at||pattern.known_at||pattern.availability,point=pattern.point;
    // An unfinished hypothesis stays in evidence and never becomes a B/S marker.
    if(!verdict?.formed||pattern.pattern==='third'&&pattern.price_condition!==true)continue;
    if(pattern.chart_scope?.point_in_verified_chart!==true||epoch(pattern.chart_scope.projection_available_at)>cutoff||!finite(epoch(pattern.chart_scope.projection_available_at))||
       !clockKnown(known)||point?.actual_wick_verified!==true||!['buy','sell'].includes(pattern.side)||
       validity.invalidated_at&&!clockKnown(validity.invalidated_at)||validity.known_at&&!clockKnown(validity.known_at)){skip('signals');continue;}
    const at=project(point.raw_i,point.price);if(!at){skip('signals');continue;}
    const status=pattern.formation?.evaluation_basis?.kind==='selected_minimum_segments'?'模型已形成':verdict.state;
    const name=({first:'一',second:'二',third:'三'}[pattern.pattern]||'结构')+(pattern.side==='buy'?'买':'卖');
    const signalId='engine-visual-signal-'+output.length;
    const code=window.ChanSignalExplanation.badge(pattern);
    const pointKey=JSON.stringify([pattern.scope_id||recursive.scope_identity?.id,pattern.level,pattern.pattern,pattern.side,point.raw_i,point.price]);
    const grouped=signalGroups.get(pointKey);
    if(grouped){grouped.patternIds.push(pattern.id);grouped.label=grouped.baseLabel+' · 同点'+grouped.patternIds.length+'项依据';continue;}
    const marker={id:pattern.id,kind:'signal',side:pattern.side,state:status,patternIds:[pattern.id],baseLabel:code+' · '+name+' · '+status,label:code+' · '+name+' · '+status};
    signalGroups.set(pointKey,marker);mapping.set(signalId,marker);
    output.push(createDrawing('text',[at],{id:signalId,locked:true,label:code,
     style:{stroke:'#ffffff',fontSize:12},parameters:{offsetY:pattern.side==='buy'?20:-20}}));projectionReport.drawn.signals++;
   }
   const latestComparisons=new Map();
   for(const row of snapshot.pattern_analysis?.divergences||[])if(row.level===level&&clockKnown(row.known_at)&&row.structural_comparison_complete===true){const key=row.kind+':'+row.direction,previous=latestComparisons.get(key);if(!previous||epoch(previous.known_at.observed_at)<epoch(row.known_at.observed_at))latestComparisons.set(key,row);}
   if(visual.divergence)for(const row of snapshot.pattern_analysis?.divergences||[]){
    if(row.level!==level)continue;
    const compared=(row.compared_movement_ids||[]).map(id=>nodes[id]);
    if(!clockKnown(row.known_at)||row.structural_comparison_complete!==true||compared.length!==2||!compared.every(node=>knownNode(node)&&projectSpan(node.start_i,node.end_i))){skip('divergence');continue;}
    const view=window.ChanForceEvidence.evaluate(row,snapshot),label=view.label;
    if(view.state==='pending'){skip('divergence');continue;}
    const points=compared.map(node=>project(node.end_i,node.end_price));if(points.some(point=>!point)){skip('divergence');continue;}
    const forceId='engine-visual-force-'+output.length;mapping.set(forceId,{id:row.id,kind:'divergence',label:(row.kind==='trend'?'趋势':'盘整')+'背驰观察 · '+label});
    output.push(createDrawing('trend_line',points,{id:forceId,locked:true,label:(row.kind==='trend'?'趋势':'盘整')+' · '+(label==='MACD辅助减弱'?'辅助减弱':label),
     style:{stroke:palette.center,lineWidth:1.5,lineStyle:'dotted',fontSize:12},parameters:{showLabels:latestComparisons.get(row.kind+':'+row.direction)===row,extendLeft:false,extendRight:false}}));projectionReport.drawn.divergence++;
   }
   if(visual.pivotLevels){
    const centers=(lastSet.elements.center||[]).filter(item=>item.value.level===level).sort((a,b)=>a.value.start_i-b.value.start_i||a.value.end_i-b.value.end_i),center=centers.at(-1),node=nodes[center?.value.id||center?.value.center_id];
    if(center&&node&&knownNode(node,false)&&center.value.source_link_verified===true&&projectSpan(node.start_i,node.end_i)){
     const span=projectSpan(node.start_i,node.end_i);
     for(const key of ['zd','zg'])output.push(createDrawing('trend_line',[{time:bars[span.start].time,price:node[key]},{time:bars.at(-1).time,price:node[key]}],{id:'engine-visual-level-'+key,locked:true,label:key.toUpperCase()+' '+price(node[key]),style:{stroke:palette.center,lineWidth:1,lineStyle:'dashed',fontSize:12},parameters:{showLabels:true,extendLeft:false,extendRight:false}}));projectionReport.drawn.pivotLevels=2;
    }else if(center)skip('pivotLevels');
   }
   const missed=Object.values(projectionReport.skipped).reduce((sum,count)=>sum+count,0);
   if(missed)projectionReport.warnings.push(missed+'项证据缺少当前图的准确投影或可知时钟，保留在结构下钻中。');
   return output;
  }
  // Keep thin structure lines readable while making their edges easier to click.
  // Leave rectangle interiors clear so dragging the chart still works there.
  const enhanceHitTargets=()=>{
   for(const group of container.querySelectorAll('g[data-drawing-id^="engine-"],g[data-drawing-id^="note-marker-"]')){
    const id=group.getAttribute('data-drawing-id');
    const note=noteDrawingMeta.get(id);
    if(note){
     group.setAttribute('data-note-marker','');group.setAttribute('role','button');group.setAttribute('tabindex','0');group.setAttribute('aria-label','笔记 · '+window.ChanCore.formatTime(note.time,{year:'always'})+' · '+note.count+'条');
     if(!group.hasAttribute('data-note-hit-target')){
      group.setAttribute('data-note-hit-target','');const label=group.querySelector('text');label?.setAttribute('font-weight','650');const box=label?.getBBox?.();
      if(box?.width>0){
       const pill=document.createElementNS('http://www.w3.org/2000/svg','rect');for(const [key,value]of Object.entries({x:box.x-8,y:box.y-5,width:box.width+16,height:box.height+10,rx:8,fill:palette.centerFill,stroke:palette.selected,'stroke-width':1}))pill.setAttribute(key,value);pill.setAttribute('data-note-pill','');pill.style.pointerEvents='none';group.insertBefore(pill,label);
       const hit=document.createElementNS('http://www.w3.org/2000/svg','rect');for(const [key,value]of Object.entries({x:box.x-10,y:box.y-8,width:Math.max(44,box.width+20),height:Math.max(44,box.height+16),fill:'transparent'}))hit.setAttribute(key,value);hit.setAttribute('data-note-hit-area','');hit.style.pointerEvents='all';group.insertBefore(hit,group.firstChild);
      }
      const activate=event=>{event.preventDefault();event.stopPropagation();group.focus?.({preventScroll:true});const current=noteDrawingMeta.get(id);if(current)onNote?.(current.noteIds.slice());};
      group.addEventListener('pointerdown',event=>{if(!painting&&toolMode==='none'&&event.button===0&&event.pointerType!=='touch')activate(event);},true);group.addEventListener('keydown',event=>{if(event.key==='Enter'||event.key===' ')activate(event);});
     }
     continue;
    }

    const item=mapping.get(id);
    if(item?.kind==='signal'||item?.kind==='divergence'){
     if(group.hasAttribute('data-signal-hit-target'))continue;
     group.setAttribute('data-signal-hit-target','');group.setAttribute(item.kind==='signal'?'data-engine-signal-id':'data-engine-divergence-id',item.id);
     group.setAttribute('role','button');group.setAttribute('tabindex','0');group.setAttribute('aria-label',item.label+'，查看依据');group.setAttribute('aria-haspopup','dialog');group.setAttribute('aria-controls',item.kind==='signal'?'signalDetailDialog':'termPopover');
     for(const text of group.querySelectorAll('text'))text.style.cursor='pointer';
     const box=group.querySelector?.('text')?.getBBox?.();
     if(box&&box.width>0){const hit=document.createElementNS('http://www.w3.org/2000/svg','rect'),height=Math.max(44,box.height+16);hit.setAttribute('data-signal-hit-area','');hit.setAttribute('x',box.x-6);hit.setAttribute('y',box.y-(height-box.height)/2);hit.setAttribute('width',Math.max(44,box.width+12));hit.setAttribute('height',height);hit.setAttribute('fill','transparent');hit.style.pointerEvents='all';group.insertBefore(hit,group.firstChild);}
     if(item.kind==='signal'&&box?.width>0){
      group.setAttribute('data-signal-side',item.side);group.setAttribute('data-signal-state',item.state);
      const pill=document.createElementNS('http://www.w3.org/2000/svg','rect'),width=Math.max(36,box.width+16);
      pill.setAttribute('data-signal-pill','');pill.setAttribute('x',box.x-(width-box.width)/2);pill.setAttribute('y',box.y-5);pill.setAttribute('width',width);pill.setAttribute('height',box.height+10);pill.setAttribute('rx','11');pill.setAttribute('fill',item.side==='buy'?'#ac3448':'#136e56');pill.style.pointerEvents='none';
      if(item.state!=='已形成'){pill.setAttribute('stroke','#ffffff');pill.setAttribute('stroke-dasharray','3 2');}
      group.insertBefore(pill,group.querySelector('text'));group.querySelector('text')?.setAttribute('font-weight','650');
     }
     const activate=event=>{event.preventDefault();event.stopPropagation();group.focus?.({preventScroll:true});const rect=group.getBoundingClientRect();(item.kind==='signal'?onSignal:onDivergence)?.(item.id,{trigger:group,anchor:rect});};
     group.addEventListener('pointerdown',event=>{if(!painting&&toolMode==='none'&&event.button===0)activate(event);},true);
     group.addEventListener('keydown',event=>{if(event.key==='Enter'||event.key===' ')activate(event);});
     continue;
    }
    const meta=drawingMeta.get(id);
    if(meta){group.setAttribute('data-engine-item-id',meta.item.id);group.setAttribute('data-engine-related',String(meta.related));group.setAttribute('data-engine-highlighted',String(highlightedIds.has(meta.item.id)));group.setAttribute('data-engine-change',meta.change||'');}
    if(group.hasAttribute('data-engine-hit-target')||!mapping.has(id))continue;
    group.setAttribute('data-engine-hit-target','');
    for(const part of [...group.children]){
     part.style.cursor='pointer';
     if(!['rect','polyline','polygon','path','ellipse'].includes(part.tagName))continue;
     const hit=part.cloneNode(true);
     hit.setAttribute('data-engine-hit-area','');hit.setAttribute('aria-hidden','true');
     hit.setAttribute('stroke','transparent');hit.setAttribute('fill','none');
     hit.setAttribute('stroke-width',matchMedia('(pointer:coarse)').matches?'22':'12');
     hit.removeAttribute('stroke-dasharray');hit.style.pointerEvents=toolMode==='none'?'stroke':'none';
     hit.addEventListener('pointerdown',event=>{if(painting||event.button!==0)return;event.preventDefault();event.stopPropagation();onSelect?.(mapping.get(id));});
     group.insertBefore(hit,group.firstChild);
    }
   }
  };
  function arrangeLabels(){
   const pane=sdk.engine.panes()[0],series=pane?.getSeries()[0],width=sdk.engine.timeScale().width?.(),height=pane?.getHeight?.();
   if(!finite(width)||!finite(height)||!series)return;
   const entries=[],drawings=new Map(sdk.listDrawings().map(row=>[row.id,row]));
   const overlaps=(a,b)=>a.x<b.x+b.width+4&&a.x+a.width+4>b.x&&a.y<b.y+b.height+3&&a.y+a.height+3>b.y;
   for(const label of container.querySelectorAll('g[data-drawing-id^="engine-"] text,g[data-note-marker] text')){
    const group=label.parentElement,isSignal=group.hasAttribute('data-engine-signal-id')||group.hasAttribute('data-engine-divergence-id')||group.hasAttribute('data-note-marker');
    if(isSignal){const note=noteDrawingMeta.get(group.getAttribute('data-drawing-id')),full=note?'笔记'+(note.count>1?' ×'+note.count:''):label.getAttribute('data-engine-full-label')||label.textContent;label.setAttribute('data-engine-full-label',full);const display=container.clientWidth<500?full.replace(/^[○▲▼]\s*/,'').replace(/\s*·\s*/,'·').replace('形成中','候选'):full;const span=label.querySelector('tspan');if(span&&span.textContent!==display)span.textContent=display;}
    label.removeAttribute('transform');const box=label.getBBox?.();if(!box||!box.width||box.x>width||box.x+box.width<0||box.y>height||box.y+box.height<0)continue;
    entries.push({label,group,isSignal,box,placed:null});
   }
   const reserve=(entry,at)=>{if(!entry.isSignal)return at;const width=Math.max(44,at.width+16),height=Math.max(44,at.height+16);return {x:at.x-(width-at.width)/2,y:at.y-(height-at.height)/2,width,height};};
   const occupied=[];let crowded=false;
   for(const entry of entries){
    const {box}=entry;let distance=Infinity;
    for(const dx of [0,-24,24,-48,48,-96,96,-144,144,-192,192,-240,240,-320,320])for(const dy of [0,-24,24,-48,48,-72,72,-96,96,-120,120,-144,144,-168,168]){
     const at={x:Math.max(8,Math.min(box.x+dx,width-box.width-8)),y:Math.max(10,Math.min(box.y+dy,height-box.height-10)),width:box.width,height:box.height},hit=reserve(entry,at),d=dx*dx+dy*dy;
     if(d<distance&&!occupied.some(other=>overlaps(hit,other))){entry.placed=at;distance=d;}
    }
    if(!entry.placed){crowded=true;break;}occupied.push(reserve(entry,entry.placed));
   }
   if(crowded){
    // Dense labels share fixed-height lanes so early choices cannot fragment
    // all the remaining space. Their leader lines retain the true price/time.
    occupied.length=0;const lane=Math.max(...entries.map(e=>reserve(e,{x:0,y:0,width:e.box.width,height:e.box.height}).height))+4;
    for(const entry of [...entries].sort((a,b)=>b.box.width-a.box.width)){
     entry.placed=null;let distance=Infinity;const {box}=entry;
     for(let y=18;y+box.height+8<=height-2;y+=lane)for(let x=8;x+box.width+8<=width;x+=8){
      const at={x,y,width:box.width,height:box.height},hit=reserve(entry,at),d=(x-box.x)**2+(y-box.y)**2;
      if(d<distance&&!occupied.some(other=>overlaps(hit,other))){entry.placed=at;distance=d;}
     }
     entry.placed??={x:Math.max(8,Math.min(box.x,width-box.width-8)),y:Math.max(10,Math.min(box.y,height-box.height-10)),width:box.width,height:box.height};occupied.push(reserve(entry,entry.placed));
    }
   }
   for(const {label,group,box,placed}of entries){
    if(!placed)continue;const dx=placed.x-box.x,dy=placed.y-box.y;label.setAttribute('transform','translate('+dx+' '+dy+')');label.style.paintOrder='stroke';label.style.stroke=palette.background;label.style.strokeWidth='2.5px';label.style.strokeLinejoin='round';
    const pill=group.querySelector('[data-signal-pill],[data-note-pill]');if(pill){const w=Math.max(36,placed.width+16);pill.setAttribute('x',placed.x-(w-placed.width)/2);pill.setAttribute('y',placed.y-5);pill.setAttribute('width',w);pill.setAttribute('height',placed.height+10);label.style.stroke='none';}
    const hit=group.querySelector('[data-signal-hit-area],[data-note-hit-area]');if(hit){const w=Math.max(44,placed.width+16),h=Math.max(44,placed.height+16);hit.setAttribute('x',placed.x-(w-placed.width)/2);hit.setAttribute('y',placed.y-(h-placed.height)/2);hit.setAttribute('width',w);hit.setAttribute('height',h);}
    let leader=group.querySelector('[data-engine-label-leader]');
    if(Math.abs(dx)+Math.abs(dy)>6){const anchor=drawings.get(group.getAttribute('data-drawing-id'))?.anchors?.at(-1),ax=anchor?sdk.engine.timeScale().timeToCoordinate(anchor.time):null,ay=anchor?series.priceToCoordinate(anchor.price):null;
     if(finite(ax)&&finite(ay)){if(!leader){leader=document.createElementNS('http://www.w3.org/2000/svg','line');leader.setAttribute('data-engine-label-leader','');leader.setAttribute('aria-hidden','true');leader.style.pointerEvents='none';group.insertBefore(leader,group.firstChild);}for(const [key,value]of Object.entries({x1:ax,y1:ay,x2:placed.x,y2:placed.y+placed.height/2,stroke:palette.text,'stroke-width':.6,'stroke-dasharray':'2 3',opacity:.45}))leader.setAttribute(key,value);leader.style.display='';}
    }else if(leader)leader.style.display='none';
   }
  }
  function formatToolLabels(){
   // The SDK owns measurement geometry, percentages and duration. Replace only
   // the price-difference token of our supported measure tool, never all numeric
   // labels (which would incorrectly round volume, percentages and bar counts).
   for(const drawing of sdk.listDrawings()){
    if(toolDrawings.get(drawing.id)!=='measure'||drawing.type!=='date_price_range')continue;
    const anchors=drawing.anchors;if(anchors?.length!==2||!anchors.every(anchor=>finite(anchor.price)))continue;
    const group=[...container.querySelectorAll('g[data-drawing-id]')].find(node=>node.getAttribute('data-drawing-id')===drawing.id),label=group?.querySelector('text tspan');
    if(!label)continue;
    const difference=anchors[1].price-anchors[0].price,token=(difference>=0?'+':'')+price(difference),next=label.textContent.replace(/^[+-]?\d+(?:\.\d+)?/,token);
    if(label.textContent!==next)label.textContent=next;
   }
  }
  const hitObserver=new MutationObserver(records=>{
   formatPriceLegend();
   // A crosshair updates indicator values only. Preserve drawing nodes/focus
   // and avoid measuring/rearranging every structure for a legend text change.
   if(records?.length&&records.every(record=>record.target.closest?.('[data-study-legends],[data-study-title]')))return;
   formatToolLabels();enhanceHitTargets();arrangeLabels();
  });
  hitObserver.observe(container,{subtree:true,childList:true});
  const drawingAt=target=>target instanceof Element?target.closest('g[data-drawing-id^="engine-"]'):null;
  listen('contextmenu',event=>{
   if(Date.now()-lastTouch<1000){event.preventDefault();return;}
   if(!onContextMenu||painting||destroyed)return;
   const pane=sdk.engine.panes()[0],rect=pane?.getHTMLElement()?.getBoundingClientRect(),series=pane?.getSeries()[0];
   if(!rect||!series)return;
   const x=event.clientX-rect.left,y=event.clientY-rect.top;
   if(x<0||x>sdk.engine.timeScale().width()||y<0||y>pane.getHeight())return;
   const bar=barByTime.get(sdk.engine.timeScale().coordinateToTime(x)),price=series.coordinateToPrice(y);
   if(!bar||!finite(price))return;
   event.preventDefault();onHover?.(null);onContextMenu({bar,price,x:event.clientX,y:event.clientY});
  });
  listen('pointerover',event=>{
   if(painting||toolMode!=='none'||event.buttons||event.pointerType!=='mouse')return;
   const group=drawingAt(event.target);if(!group||group===drawingAt(event.relatedTarget))return;
   const item=mapping.get(group.getAttribute('data-drawing-id'));if(item&&!['signal','divergence'].includes(item.kind))onHover?.(item,{x:event.clientX,y:event.clientY});
  });
  listen('pointerout',event=>{const group=drawingAt(event.target);if(group&&group!==drawingAt(event.relatedTarget))onHover?.(null);});
  // Own the wheel even when the SDK has reached a zoom limit or the pointer is
  // over its SVG drawing layer. Do not stop propagation or prevent touch pans.
  listen('wheel',event=>{
   if(event.cancelable)event.preventDefault();userRangeInput();onHover?.(null);
   const overlay=event.target?.closest?.('svg[aria-label="研究绘图图层"]');
   if(overlay?.tagName?.toLowerCase()==='svg'){
    const pane=sdk.engine.panes()[0]?.getHTMLElement();
    pane?.dispatchEvent(new WheelEvent('wheel',{bubbles:true,cancelable:true,clientX:event.clientX,clientY:event.clientY,deltaX:event.deltaX,deltaY:event.deltaY,deltaMode:event.deltaMode,ctrlKey:event.ctrlKey,metaKey:event.metaKey,shiftKey:event.shiftKey,altKey:event.altKey}));
   }
  },{capture:true,passive:false});
  sdk.on('selection',drawing=>{if(!painting&&drawing&&mapping.has(drawing.id)&&!['signal','divergence'].includes(mapping.get(drawing.id).kind))onSelect?.(mapping.get(drawing.id));});
  sdk.engine.timeScale().subscribeVisibleLogicalRangeChange(range=>{if(!painting&&!pendingRange&&range&&bars.length){if(rangePointers.size&&press)press.cancelled=true;const view=percentRange();if(view)onRange?.(view);if(onTimeRange&&Date.now()<=rangeIntentUntil){const window=windowTimeRange(range);if(window){if(rangePointers.size)pointerRangeChanged=true;onTimeRange(window,{dragging:rangePointers.size>0});}}}});
  function windowTimeRange(range){return window.ChanResearch?.timeWindowForRange(lastSet?.dataset,{start:range.from/bars.length*100,end:range.to/bars.length*100},bars.length);}
  listen('keydown',event=>{if((['Delete','Backspace'].includes(event.key)||(event.ctrlKey||event.metaKey)&&event.key.toLowerCase()==='z')&&!event.target.closest('input,textarea')){event.preventDefault();event.stopPropagation();}},true);
  sdk.on('crosshair',param=>{
   if(press&&Date.now()-press.at>=200)press.cancelled=true;
   legendTime=param.time;formatPriceLegend();
   if(painting||settingCursor||destroyed)return;const bar=barByTime.get(param.time);if(!bar)return;
   // Native magnet mode also snaps to MA/BOLL series. The workbench option
   // follows the main candle close and leaves indicator panes independent.
   if(crosshairMagnet&&param.paneIndex===0){
    const series=sdk.engine.panes()[0]?.getSeries()[0];
    if(series){settingCursor=true;try{sdk.engine.setCrosshairPosition(bar.close,bar.time,series);}finally{settingCursor=false;}}
   }
   onCrosshair?.(bar);
  });
  function paintDrawings(){
    if(destroyed||!lastSet)return;
    const {layers,elements,selected,relatedIds=[],changes={},highlightSpan=null}=lastSet,wasPainting=painting;painting=true;
    try{
     const drawings=[],related=relatedIds instanceof Set?relatedIds:new Set(relatedIds);mapping=new Map();drawingMeta=new Map();noteDrawingMeta=new Map();
     const point=(index,p,timestamp)=>({time:timestamp?Math.floor(Date.parse(timestamp)/1000):bars[index].time,price:p});
     if(highlightSpan){
      const start=epoch(highlightSpan.start),end=epoch(highlightSpan.end),span=bars.filter(bar=>bar.time>=start&&bar.time<=end);
      // Shade only the supplied interval's actual closed bars; no nearest-time
      // interpolation or data beyond the current observation prefix is used.
      if(span.length>1){let high=-Infinity,low=Infinity;for(const bar of span){high=Math.max(high,bar.high);low=Math.min(low,bar.low);}
       drawings.push(createDrawing('rectangle',[{time:span[0].time,price:high},{time:span.at(-1).time,price:low}],{id:'linked-interval',locked:true,label:'关联区间',style:{stroke:palette.selected,fill:palette.centerFill,lineWidth:1,lineStyle:'dotted',opacity:.7,fontSize:11},parameters:{showLabels:true}}));
      }
     }
     for(const kind of ['center','stroke','segment','fractal']){
      if(!layers.includes(kind))continue;
      for(const item of elements[kind]||[]){
       const id='engine-'+kind+'-'+item.index,chosen=selected?.id===item.id,isRelated=related.has(item.id),compared=highlightedIds.has(item.id),rawChange=changes instanceof Map?changes.get(item.id):changes[item.id],change=typeof rawChange==='string'?rawChange:rawChange?.type;
       const changeLabel={new:'新增',extended:'延伸',revised:'修订'}[change]||'',highlighted=chosen||isRelated||compared;
       mapping.set(id,item);drawingMeta.set(id,{item,related:isRelated,change:changeLabel?change:''});
       if(kind==='center')drawings.push(createDrawing('rectangle',[point(item.start.index,item.value.zg,item.start.timestamp),point(item.end.index,item.value.zd,item.end.timestamp)],{id,locked:true,label:structureLabel(item.value.level)+' 中枢核心'+(item.value.natural_status==='promoted'?' · 转入'+structureLabel(item.value.promotion.target_level):'')+(changeLabel?' · '+changeLabel:''),style:{stroke:highlighted?palette.selected:palette.center,fill:palette.centerFill,lineWidth:highlighted?2:1,lineStyle:'dashed',fontSize:11},parameters:{showLabels:highlighted||!!changeLabel||item.value.natural_status==='promoted'||item===(elements.center||[]).at(-1)}}));
       else if(kind==='fractal')drawings.push(createDrawing('text',[point(item.start.index,item.geometry[2])],{id,locked:true,label:(item.geometry[1]==='top'?'▼':'▲')+(changeLabel?' '+changeLabel:''),style:{stroke:highlighted?palette.selected:item.geometry[1]==='top'?palette.upColor:palette.downColor,fontSize:highlighted?13:11},parameters:{offsetY:item.geometry[1]==='top'?-12:12}}));
       else drawings.push(createDrawing('trend_line',[point(item.start.index,item.geometry[1]),point(item.end.index,item.geometry[3])],{id,locked:true,label:window.ChanInspector.title(item)+(item.status==='open'?' · 形成中':'')+(changeLabel?' · '+changeLabel:''),style:{stroke:highlighted?palette.selected:kind==='stroke'?palette.stroke:palette.segment,lineWidth:chosen||compared?3:isRelated?2.5:changeLabel?2.2:kind==='stroke'?1.3:2.2,lineStyle:item.status==='open'?'dashed':'solid',fontSize:11},parameters:{showLabels:highlighted||!!changeLabel,extendLeft:false,extendRight:false}}));
      }
     }
     for(const note of noteMarkers){
      const bar=barByTime.get(epoch(note.time));if(!bar||bar.high!==note.price)continue;
      noteDrawingMeta.set(note.id,note);drawings.push(createDrawing('text',[{time:bar.time,price:bar.high}],{id:note.id,locked:true,label:'笔记'+(note.count>1?' ×'+note.count:''),style:{stroke:palette.selected,fontSize:12},parameters:{offsetY:-28}}));
     }
     drawings.push(...visualDrawings(),...sdk.listDrawings().filter(drawing=>toolDrawings.has(drawing.id)));
     sdk.loadDrawings({version:1,drawings});
     enhanceHitTargets();
    }finally{painting=wasPainting;}
  }
  return {
   set(value){
    if(destroyed)return;
    const {dataset,visible,asOf,range}=value;
    const scaleIdentityChanged=lastSet&&['instrument_id','timeframe','source','source_version','adjustment','timestamp_semantics'].some(key=>lastSet.dataset[key]!==dataset[key]);
    const nextKey=JSON.stringify([dataset.id,dataset.instrument_id,dataset.timeframe,dataset.source,dataset.source_version,dataset.adjustment,dataset.timestamp_semantics,asOf,visible]);
    if(nextKey!==sourceKey){noteMarkers=[];noteMarkerKey='';noteDrawingMeta.clear();stopTool('source_changed',true);toolDrawings.clear();snapshot=null;indicatorCache=null;legendTime=null;highlightedIds.clear();highlightKey='';sourceKey=nextKey;}
    lastSet=value;rawBars=visible;weeklyPreview=window.ChanWorkbench?.weeklyPreviewFor?.(dataset)||null;visualPaintKey='';painting=true;
    try{
     applyTheme();
     bars=visible.map(b=>({time:Math.floor(Date.parse(b.timestamp)/1000),open:b.open,high:b.high,low:b.low,close:b.close,...(b.volume==null?{}:{volume:b.volume})}));
     barByTime=new Map(bars.map(bar=>[bar.time,bar]));
     priceSpecification=display.priceSpec(bars,displaySettings,dataset);
     sdk.setData(bars,{symbol:dataset.instrument_id+' · '+dataset.timeframe,interval:dataset.timeframe,timezone:dataset.timezone,source:dataset.source,dataMode:dataset.synthetic?'synthetic':'historical',asOf,pricescale:priceSpecification.pricescale,minmov:priceSpecification.minmov});layoutPanes(true);
     // Manual price-axis zoom belongs to its security/source. Keeping it after
     // switching instruments can put all new prices outside the visible pane.
     if(scaleIdentityChanged)sdk.applyOptions({rightPriceScale:{autoScale:true}});
     paintDrawings();
     const bounded=window.ChanCore.chartLogicalRange(range&&{from:range.start/100*bars.length,to:range.end/100*bars.length},bars.length);
     setViewport(bounded);
    }finally{painting=false;}
   },
   setWeeklyPreview(candle){
    if(destroyed||!lastSet||weeklyPreview===candle)return;
    const range=closedViewport(sdk.engine.timeScale().getVisibleLogicalRange()),wasPainting=painting;
    weeklyPreview=candle;painting=true;
    try{paintWeeklyPreview();if(range)writeViewport(range);}finally{painting=wasPainting;}
   },
   setNotes(markers=[]){
    if(destroyed)return 0;
    if(!Array.isArray(markers)||markers.length>1000||markers.some(row=>!row||Object.keys(row).some(key=>!['id','time','price','noteIds','count'].includes(key))||typeof row.id!=='string'||!row.id.startsWith('note-marker-')||!Number.isFinite(Date.parse(row.time))||!finite(row.price)||!Array.isArray(row.noteIds)||!row.noteIds.length||row.noteIds.some(id=>typeof id!=='string'||id.length>90)||row.count!==row.noteIds.length))throw new Error('笔记绘图锚点无效。');
    const key=JSON.stringify(markers);if(key!==noteMarkerKey){noteMarkerKey=key;noteMarkers=clone(markers);paintDrawings();}return noteMarkers.length;
   },
   setTool(mode='none'){
    if(destroyed)return false;
    if(!['none','measure','interval'].includes(mode))throw new Error('当前图表工具无效。');
    stopTool('cleared',false);if(mode==='none'){paintDrawings();return true;}
    if(bars.length<2)throw new Error('至少需要两根当前可见的完整K线。');
    savedMagnet=sdk.getSettings().drawingMagnet;toolMode=mode;sdk.setDrawingMagnet('strong');sdk.setStayInDrawingMode(false);
    container.setAttribute('data-chart-tool',mode);
    sdk.setDrawingTool(mode==='measure'?'date_price_range':'rectangle',{color:palette.selected,label:mode==='measure'?'区间测量':'区间套选区'});
    for(const hit of container.querySelectorAll('[data-engine-hit-area]'))hit.style.pointerEvents='none';
    onHover?.(null);return true;
   },
   setIndicators(settings){
    if(destroyed)return null;
    if(!window.ChanTools)throw new Error('指标计算模块尚未就绪。');
    indicatorSettings=window.ChanTools.normalizeSettings(settings);syncIndicators();return clone(indicatorSettings);
   },
   getDisplaySettings(){return clone(displaySettings);},
   getPriceSpec(){return clone(priceSpecification);},
   setDisplaySettings(partial={}, {userInitiated=false}={}){
    if(destroyed)return null;
    const next=display.normalize(partial,displaySettings);if(JSON.stringify(next)===JSON.stringify(displaySettings))return clone(displaySettings);
    displaySettings=next;priceSpecification=display.priceSpec(bars,displaySettings,lastSet?.dataset||{});
    container.setAttribute('data-chart-detail',displaySettings.detail);
    layoutPanes(true);formatPriceLegend();formatToolLabels();paintDrawings();
    if(userInitiated)notifyDisplay('control');
    return clone(displaySettings);
   },
   setVisual(partial={},nextSnapshot){
    if(destroyed)return {drawn:{},skipped:{},warnings:[]};
    if(!partial||typeof partial!=='object'||Array.isArray(partial)||Object.entries(partial).some(([key,value])=>!(key in visual)||typeof value!=='boolean'))throw new Error('图层开关格式无效。');
    Object.assign(visual,partial);if(nextSnapshot!==undefined)snapshot=nextSnapshot;
    const key=JSON.stringify([visual,snapshot?.input_sha256,snapshot?.engine_version,snapshot?.as_of,snapshot?.closed_bar_count]);
    if(key!==visualPaintKey){
     const wasPainting=painting;painting=true;
     try{if(sdk.getSettings().volumeVisible!==visual.volume){sdk.setVolumeVisible(visual.volume);layoutPanes(true);}syncIndicators();paintDrawings();visualPaintKey=key;}finally{painting=wasPainting;}
    }
    return clone(projectionReport);
   },
   highlight(ids=[]){
    if(destroyed)return 0;
    const next=new Set([...ids].filter(id=>typeof id==='string')),key=JSON.stringify([...next].sort());
    if(key!==highlightKey){highlightedIds=next;highlightKey=key;paintDrawings();}
    return [...mapping.values()].filter(item=>highlightedIds.has(item.id)).length;
   },
   getRange(){return destroyed?null:percentRange();},
   setTimeWindow(timeWindow){
    if(destroyed||!lastSet)return null;
    rangeIntentUntil=0;
    const projection=window.ChanResearch.rangeForTimeWindow(lastSet.dataset,timeWindow,bars.length);
    if(!projection?.logical)return projection;
    const wasPainting=painting;painting=true;
    try{sdk.applyOptions({timeScale:{fixLeftEdge:true,fixRightEdge:true,maxBarSpacing:maxLinkedBarSpacing()}});setViewport(projection.logical);}finally{painting=wasPainting;}
    return projection;
   },
   setCursor(timestampOrNull){
    if(destroyed)return false;
    // A chart hidden by a mobile tab has no price range for the SDK to use.
    if(container.getClientRects&&!container.getClientRects().length)return false;
    const bar=barByTime.get(epoch(timestampOrNull));
    settingCursor=true;
    try{
     if(!bar){sdk.engine.clearCrosshairPosition();return false;}
     const series=sdk.engine.panes()[0]?.getSeries()[0];
     if(!series)return false;
     // A newly visible pane can have DOM geometry before its scales are ready.
     if(typeof series.priceToCoordinate==='function'&&!finite(series.priceToCoordinate(bar.close)))return false;
     const scale=sdk.engine.timeScale();
     if(typeof scale.timeToCoordinate==='function'&&!finite(scale.timeToCoordinate(bar.time)))return false;
     sdk.engine.setCrosshairPosition(bar.close,bar.time,series);return true;
    }finally{settingCursor=false;}
   },
   resetPriceScale(){sdk.applyOptions({rightPriceScale:{autoScale:true}});},
   fit(){sdk.fitContent();},resize:schedulePaneLayout,async png(){const canvas=await sdk.screenshot();return canvas.toDataURL('image/png');},
   setCrosshairMagnet(value){crosshairMagnet=!!value;sdk.setCrosshairMagnet(false);if(!crosshairMagnet)sdk.engine.clearCrosshairPosition();return crosshairMagnet;},setTheme(value){const changed=activeTheme!==value;applyTheme(value);if(changed){visualPaintKey='';paintDrawings();}},destroy(){if(destroyed)return;destroyed=true;cancelRangeRestore();if(paneGestureFrame!==null)cancelAnimationFrame(paneGestureFrame);if(paneLayoutFrame!==null)cancelAnimationFrame(paneLayoutFrame);paneGesture=null;hitObserver.disconnect();paneResizeObserver.disconnect();if(isMainChart){container.style.minHeight=originalMinHeight;if(stageContainer)stageContainer.style.minHeight=originalStageMinHeight;}for(const remove of handlers)remove();mapping.clear();drawingMeta.clear();barByTime.clear();toolDrawings.clear();noteDrawingMeta.clear();noteMarkers=[];indicatorCache=null;lastSet=null;snapshot=null;sdk.destroy();}
  };
 }
};
window.dispatchEvent(new Event('chan-chart-ready'));
