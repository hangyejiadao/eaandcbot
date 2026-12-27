import {validateBars,mergeBars,heikinAshi,barsToCSV,createTimeFormatter,priceFormatFor} from './data.js';
import {INDICATORS,calculateIndicator} from './indicators.js';
import {DRAWING_TOOLS,createDrawing,drawingGeometry,DrawingStore,ellipseAnchorEditPoints,ellipseControlEditPoints,disjointAnchorEditPoints,sectorCreationPoints,sectorControlEditPoints,captureBarsPattern,barsPatternPropertyPatch} from './drawings.js';
export {INDICATORS,DRAWING_TOOLS};
export {adaptAdvancedDatafeed,parseOHLCV,syntheticBars,validateBars,createTimeFormatter} from './data.js';
export const CHART_TYPES=[
 ['candles','K线'],['bars','OHLC柱'],['line','折线'],['area','面积'],
 ['heikin-ashi','Heikin Ashi'],['hollow-candles','空心K线'],['baseline','基线'],
 ['high-low','高低线'],['columns','价格柱'],['line-with-markers','点线'],
 ['step-line','阶梯线'],['hlc-area','HLC面积'],['volume-candles','量宽K线'],['hlc-bars','HLC柱']
].map(([id,name])=>({id,name}));
let vendorPromise;
function loadVendor(){
 if(window.LightweightCharts) return Promise.resolve(window.LightweightCharts);
 if(!vendorPromise)vendorPromise=new Promise((resolve,reject)=>{
  const s=document.createElement('script');s.src=new URL('../vendor/lightweight-charts-5.2.1.js',import.meta.url).href;
  s.onload=()=>resolve(window.LightweightCharts);s.onerror=()=>{vendorPromise=null;reject(new Error('图表引擎加载失败'));};
  document.head.append(s);
 });
 return vendorPromise;
}
const clone=x=>structuredClone(x);
const NS='http://www.w3.org/2000/svg';
function svgEl(name,attrs={}){const el=document.createElementNS(NS,name);for(const [key,value]of Object.entries(attrs))if(value!==undefined&&value!==null)el.setAttribute(key,String(value));return el;}
function validateSettings(value){
 if(!value||typeof value!=='object'||Array.isArray(value))throw new Error('设置格式无效');
 if(value.theme!==undefined&&!['light','dark'].includes(value.theme))throw new Error('主题无效');
 if(value.scaleMode!==undefined&&!['normal','log','percent','indexed'].includes(value.scaleMode))throw new Error('价格轴无效');
 if(value.drawingMagnet!==undefined&&!['off','weak','strong'].includes(value.drawingMagnet))throw new Error('绘图吸附模式无效');
 for(const key of ['gridVisible','crosshairMagnet','stayInDrawingMode','volumeVisible'])if(value[key]!==undefined&&typeof value[key]!=='boolean')throw new Error('设置 '+key+' 必须为boolean');
}
function validateCustomDefinition(definition,calculate){
 if(!definition||typeof definition.id!=='string'||!/^custom\.[\w.-]+$/.test(definition.id)||typeof definition.name!=='string'||!definition.name||typeof calculate!=='function')throw new Error('自定义指标需要唯一custom.* ID、名称和同步计算函数');
 return clone({...definition,overlay:!!definition.overlay,parameters:definition.parameters??[]});
}
class OHLCView{
 constructor(mode){this.mode=mode;this.data=null;this.options=null;}
 priceValueBuilder(row){return [row.low,row.high,row.close];}
 isWhitespace(row){return row.high===undefined||row.low===undefined;}
 update(data,options){this.data=data;this.options=options;}
 defaultOptions(){return {color:'#198778',upColor:'#198778',downColor:'#d45156',priceLineVisible:true,lastValueVisible:true};}
 renderer(){return this;}
 draw(target,priceConverter){
  const data=this.data;if(!data?.visibleRange)return;
  target.useBitmapCoordinateSpace(scope=>{
   const c=scope.context,h=scope.horizontalPixelRatio,v=scope.verticalPixelRatio;
   const visible=data.bars.slice(data.visibleRange.from,data.visibleRange.to);
   if(this.mode==='hlc-area'){
    for(const [upper,lower,color]of [['high','close','rgba(212,81,86,.22)'],['close','low','rgba(25,135,120,.22)']]){
     const top=visible.map(item=>({x:item.x*h,y:priceConverter(item.originalData[upper])})).filter(a=>a.y!==null);
     const bottom=visible.map(item=>({x:item.x*h,y:priceConverter(item.originalData[lower])})).filter(a=>a.y!==null).reverse();
     if(top.length&&bottom.length){c.beginPath();c.moveTo(top[0].x,top[0].y*v);for(const a of [...top,...bottom])c.lineTo(a.x,a.y*v);c.closePath();c.fillStyle=color;c.fill();}
    }
    for(const [key,color]of [['high','#d45156'],['close','#2668d9'],['low','#198778']]){
     c.beginPath();let first=true;for(const item of visible){const y=priceConverter(item.originalData[key]);if(y===null)continue;const x=item.x*h;first?c.moveTo(x,y*v):c.lineTo(x,y*v);first=false;}c.strokeStyle=color;c.lineWidth=Math.max(1,h);c.stroke();
    }
    return;
   }
   const maxVolume=Math.max(0,...visible.map(b=>b.originalData.volume??0));
   for(const item of visible){
    const b=item.originalData,x=item.x*h;
    const y=value=>{const n=priceConverter(value);return n===null?null:n*v;};
    const hi=y(b.high),lo=y(b.low),op=y(b.open),cl=y(b.close);if([hi,lo,op,cl].some(n=>n===null))continue;
    c.strokeStyle=b.close>=b.open?this.options.upColor:this.options.downColor;c.fillStyle=c.strokeStyle;c.lineWidth=Math.max(1,h);
    c.beginPath();c.moveTo(x,hi);c.lineTo(x,lo);c.stroke();
    if(this.mode==='hlc-bars'){c.beginPath();c.moveTo(x,cl);c.lineTo(x+data.barSpacing*h*.35,cl);c.stroke();}
    if(this.mode==='volume-candles'){
     const factor=b.volume===undefined?1:maxVolume>0?Math.max(.12,b.volume/maxVolume):.12;
     const width=Math.max(h,data.barSpacing*h*.78*factor);c.fillRect(x-width/2,Math.min(op,cl),width,Math.max(v,Math.abs(cl-op)));
    }
   }
  });
 }
}
class OffsetPlotView{
 constructor(offset,type,color){this.offset=offset;this.type=type;this.color=color;this.data=null;}
 priceValueBuilder(row){return [row.value];}
 isWhitespace(row){return !Number.isFinite(row.value);}
 defaultOptions(){return {color:this.color,priceLineVisible:false,lastValueVisible:false};}
 update(data,options){this.data=data;this.options=options;}
 renderer(){return this;}
 draw(target,priceConverter){
  const data=this.data;if(!data?.visibleRange)return;
  target.useBitmapCoordinateSpace(scope=>{
   const c=scope.context,h=scope.horizontalPixelRatio,v=scope.verticalPixelRatio;
   c.strokeStyle=this.color;c.fillStyle=this.color;c.lineWidth=Math.max(1,h);
   let started=false;c.beginPath();
   for(const item of data.bars){
    const x=(item.x+this.offset*data.barSpacing)*h;
    if(x < -data.barSpacing*h||x>scope.bitmapSize.width+data.barSpacing*h)continue;
    const y=priceConverter(item.originalData.value);if(y===null){started=false;continue;}
    if(this.type==='histogram'){const zero=priceConverter(0);if(zero!==null)c.fillRect(x-data.barSpacing*h*.35,Math.min(y,zero)*v,Math.max(1,data.barSpacing*h*.7),Math.max(v,Math.abs(y-zero)*v));}
    else{if(started)c.lineTo(x,y*v);else c.moveTo(x,y*v);started=true;}
   }
   if(this.type!=='histogram')c.stroke();
  });
 }
}
export async function createResearchChart(container,options={}){
 let priceColors={upColor:options.upColor??'#198778',downColor:options.downColor??'#d45156',lineColor:options.lineColor??'#2668d9',volumeUpColor:options.volumeUpColor??'rgba(25,135,120,.45)',volumeDownColor:options.volumeDownColor??'rgba(212,81,86,.45)'};
 const initialBars=validateBars(options.bars??[]),initialMeta={symbol:'UNNAMED',interval:'unknown',source:'未声明',dataMode:'unknown',asOf:null,warnings:[],...options.meta};
 createTimeFormatter({timezone:initialMeta.timezone,locale:options.locale??'zh-CN'});
 if(typeof initialMeta.symbol!=='string'||!initialMeta.symbol)throw new Error('标的必须有明确symbol');
 priceFormatFor(initialMeta);
 if(options.settings)validateSettings(options.settings);
 if(options.chartType&&!CHART_TYPES.some(item=>item.id===options.chartType))throw new Error('图型无效');
 if(options.chartType==='volume-candles'&&initialBars.some(bar=>bar.volume===undefined))throw new Error('量宽K线需要完整volume');
 const customIds=new Set();for(const custom of options.customIndicators??[]){validateCustomDefinition(custom.definition,custom.calculate);if(customIds.has(custom.definition.id))throw new Error('自定义指标ID重复');customIds.add(custom.definition.id);}
 const L=await loadVendor();
 const root=typeof container==='string'?document.querySelector(container):container;
 if(!root)throw new Error('图表容器不存在');
 const stage=document.createElement('div');stage.tabIndex=0;stage.style.cssText='position:relative;width:100%;height:100%;min-height:240px;overflow:hidden;outline:none';
 stage.addEventListener('pointerdown',event=>{if(!event.target.isContentEditable&&!event.target.closest?.('input,textarea,select'))stage.focus({preventScroll:true});});
 const canvasRoot=document.createElement('div');canvasRoot.style.cssText='position:absolute;inset:0';
 const overlay=svgEl('svg',{width:'100%',height:'100%','aria-label':'研究绘图图层'});
 overlay.style.cssText='position:absolute;inset:0;z-index:3;pointer-events:none;touch-action:none;overflow:hidden';
 stage.append(canvasRoot,overlay);root.replaceChildren(stage);
 const chart=L.createChart(canvasRoot,{autoSize:true,layout:{attributionLogo:true,background:{type:'solid',color:'#ffffff'},textColor:'#536274',fontSize:12},grid:{vertLines:{color:'#eef1f5'},horzLines:{color:'#eef1f5'}},rightPriceScale:{borderColor:'#e1e6ed'},timeScale:{borderColor:'#e1e6ed',timeVisible:true,secondsVisible:false},crosshair:{mode:L.CrosshairMode.Normal}});
 let bars=initialBars,meta=initialMeta;
 let chartType='candles',theme='light',mainSeries=null,renderSeries=[],studySpecs=[],compareSpecs=[],volumeVisible=true;
 let scaleMode='normal',gridVisible=true,crosshairMagnet=false;
 let tool=null,anchors=[],preview=null,selected=null,drag=null,painting=false,lastPaintPixel=null,drawingColor='#2668d9',drawingText='标注',drawingParameters={},destroyed=false,providerStop=null;
 let axisTimes=bars.map(b=>b.time),axisTimeSet=new Set(axisTimes),drawingMagnet='off',stayInDrawingMode=false;
 const customStudies=new Map();
 let visibleProfileFrame;
 let store=new DrawingStore();const symbolStores=new Map([[meta.symbol,store]]);const listeners=new Map();let drawFrame,providerGeneration=0,studyOverlays=[],autoSaveTimer,studyViews=new Map(),studyOutputs=new Map(),hoverTime=null;
 let legendFrame,drawingProjection=null,legendTime=null;
 const emit=(name,data)=>{
  for(const fn of listeners.get(name)??[])fn(data);
  if(name==='change'){clearTimeout(autoSaveTimer);autoSaveTimer=setTimeout(()=>{if(!destroyed)for(const fn of listeners.get('autoSaveNeeded')??[])fn({dirty:true});},500);}
 };
 function studyDefinition(id){return customStudies.get(id)?.definition??INDICATORS.find(item=>item.id===id||item.officialIds?.includes(id));}
 function visibleProfileParameters(input,parameters){
  if(!input.length)return parameters;
  const view=chart.timeScale().getVisibleRange(),first=input[0].time,last=input.at(-1).time;
  const overlaps=typeof view?.from==='number'&&typeof view?.to==='number'&&view.from<=last&&view.to>=first;
  return {...parameters,rangeFrom:overlaps?Math.max(first,view.from):first,rangeTo:overlaps?Math.min(last,view.to):last};
 }
 function calculateStudy(id,input,parameters={},studyMeta=meta){
  const custom=customStudies.get(id);
  const definition=studyDefinition(id),calendarStudy=['high_low_52_week','pivot_points'].includes(definition?.id);
  let effective=calendarStudy?{interval:studyMeta.interval??'unknown',timezone:studyMeta.timezone??'Etc/UTC',...(definition.id==='pivot_points'?{session:studyMeta.session??'unknown'}:{}),...parameters}:parameters;
  if(definition?.id?.startsWith('volume_profile_')&&effective.rangeEndMode==='chart_bar'&&definition.parameters?.some(p=>p.key==='chartInterval'))effective={chartInterval:studyMeta.interval??'unknown',...effective};
  if(definition?.id==='volume_profile_visible')effective=visibleProfileParameters(input,effective);
  const result=custom?custom.calculate(clone(input),clone(parameters)):calculateIndicator(id,input,effective);
  if(!result||!Array.isArray(result.series))throw new Error('指标输出必须包含series数组');
  if(custom){
   const times=new Set(input.map(bar=>bar.time));
   for(const output of result.series){
    if(!['line','histogram',undefined].includes(output.type)||!Array.isArray(output.values))throw new Error('自定义指标series格式无效');
    let previous=-Infinity;
    for(const row of output.values){if(!times.has(row.time)||row.time<=previous||(row.value!==null&&!Number.isFinite(row.value)))throw new Error('自定义指标不得增加来源之外的时间或无效数值');previous=row.time;}
    if(output.offset!==undefined&&!Number.isInteger(output.offset))throw new Error('自定义指标offset必须为整数bar');
   }
  }
  if(result.profile&&(!result.profile.rows?.length||!result.profile.rows.some(row=>row.volume>0)))throw new Error('成交量分布所选范围没有有效成交记录，原图保留');
  return result;
 }
 const prepareStudies=(input,specs=studySpecs,studyMeta=meta)=>new Map(specs.map(study=>[study.uid,calculateStudy(study.id,input,study.parameters,studyMeta)]));
 function configureTime(newMeta){
  const dateOnly=/^\d*[DWM]$/.test(newMeta.interval??'');const format=createTimeFormatter({timezone:newMeta.timezone,locale:options.locale??'zh-CN',dateOnly});
  chart.applyOptions({localization:{locale:options.locale??'zh-CN',timeFormatter:format.timeFormatter},timeScale:{tickMarkFormatter:format.tickMarkFormatter,timeVisible:!dateOnly}});
 }
 function switchDrawingSymbol(symbol){
  if(symbol===meta.symbol)return;
  store=symbolStores.get(symbol)??new DrawingStore();symbolStores.set(symbol,store);
  selected=null;tool=null;anchors=[];preview=null;drag=null;painting=false;overlay.style.pointerEvents='none';emit('tool',null);
 }
 const coordinate={
  get bars(){return bars;},
  timeToX(time){
   if(axisTimeSet.has(time))return chart.timeScale().timeToCoordinate(time);
   if(axisTimes.length<2)return null;
   let lo=0,hi=axisTimes.length;while(lo<hi){const mid=(lo+hi)>>>1;if(axisTimes[mid]<=time)lo=mid+1;else hi=mid;}
   let right=Math.max(1,Math.min(axisTimes.length-1,lo));
   const left=right-1,t0=axisTimes[left],t1=axisTimes[right];
   const x0=chart.timeScale().timeToCoordinate(t0),x1=chart.timeScale().timeToCoordinate(t1);
   return x0===null||x1===null?null:x0+(time-t0)/(t1-t0)*(x1-x0);
  },
  priceToY(price){return mainSeries?.priceToCoordinate(price)??null;}
 };
 function paneView(ownerStudyId){
  if(!ownerStudyId)return {series:mainSeries,pane:chart.panes()[0],top:0};
  const item=studyViews.get(ownerStudyId);if(!item)throw new Error('绘图所属指标没有可显示的价格轴');
  const pane=chart.panes()[item.paneIndex],element=pane?.getHTMLElement();
  const top=element?element.getBoundingClientRect().top-stage.getBoundingClientRect().top:0;
  return {series:item.series,pane,top};
 }
 function drawingCoordinate(drawing){const view=paneView(drawing.ownerStudyId);return {bars,timeToX:coordinate.timeToX,priceToY(value){return view.series.priceToCoordinate(value);}};}
 function validateOwners(collection,studies=studySpecs){
  const available=new Set(studies.map(study=>study.uid));
  for(const drawing of collection.drawings)if(drawing.ownerStudyId&&!available.has(drawing.ownerStudyId))throw new Error('绘图所属指标不存在 '+drawing.ownerStudyId);
  for(const group of collection.groups??[]){const owners=new Set(group.members.map(id=>collection.drawings.find(d=>d.id===id)?.ownerStudyId??null));if(owners.size>1)throw new Error('同一绘图组必须属于同一pane');}
 }
 function pointFromPixel(x,y,ownerStudyId,{snap=true}={}){
  const view=paneView(ownerStudyId);y-=view.top;
  let time=chart.timeScale().coordinateToTime(x);const price=view.series?.coordinateToPrice(y);
  const nearestLogical=chart.timeScale().coordinateToLogical(x);
  let logical=nearestLogical;
  // LWC coordinateToLogical rounds up to an integer bar. Recover the fractional
  // location from its public forward coordinates for continuous drawing geometry.
  if(nearestLogical!==null){const at=chart.timeScale().logicalToCoordinate(nearestLogical),before=chart.timeScale().logicalToCoordinate(nearestLogical-1);if(at!==null&&before!==null&&at!==before)logical=nearestLogical+(x-at)/(at-before);}
  if(logical!==null&&axisTimes.length>1){const left=Math.max(0,Math.min(axisTimes.length-2,Math.floor(logical)));time=Math.round(axisTimes[left]+(logical-left)*(axisTimes[left+1]-axisTimes[left]));}
  if(typeof time!=='number'||!Number.isFinite(price))return null;
  if(snap&&!ownerStudyId&&drawingMagnet!=='off'&&bars.length){
   let lo=0,hi=bars.length;while(lo<hi){const mid=(lo+hi)>>>1;if(bars[mid].time<time)lo=mid+1;else hi=mid;}
   const candidates=[bars[Math.max(0,lo-1)],bars[Math.min(bars.length-1,lo)]];
   const closest=candidates.reduce((best,bar)=>Math.abs(bar.time-time)<Math.abs(best.time-time)?bar:best,candidates[0]);
   const bx=coordinate.timeToX(closest.time);
   const prices=['open','high','low','close'].map(key=>({price:closest[key],y:coordinate.priceToY(closest[key])})).filter(p=>p.y!==null);
   const target=prices.reduce((best,p)=>Math.abs(p.y-y)<Math.abs(best.y-y)?p:best,prices[0]);
   if(bx!==null&&target&&(drawingMagnet==='strong'||Math.hypot(bx-x,target.y-y)<=12))return {time:closest.time,price:target.price};
  }
  return {time,price};
 }
 function pointFromEvent(event,ownerStudyId){const r=stage.getBoundingClientRect();return pointFromPixel(event.clientX-r.left,event.clientY-r.top,ownerStudyId);}
 function scheduleDraw(){if(!destroyed&&!drawFrame)drawFrame=requestAnimationFrame(()=>{drawFrame=null;renderDrawings();});}
 function projectionKey(){
  const price=bars.at(-1)?.close||1,other=price+Math.max(Math.abs(price)*.01,.000001);
  return JSON.stringify([chart.timeScale().width(),chart.timeScale().getVisibleLogicalRange(),chart.panes().map(pane=>pane.getHeight()),[mainSeries,...[...studyViews.values()].map(view=>view.series)].map(series=>[series?.priceToCoordinate(price),series?.priceToCoordinate(other)])]);
 }
 function scheduleLegends(){if(!destroyed&&!drawFrame&&!legendFrame)legendFrame=requestAnimationFrame(()=>{
  legendFrame=null;if(destroyed||drawFrame)return;
  // Price-axis drags or a wrapped legend can change price coordinates without
  // changing the time range. Reproject in that case, keeping hover-only moves cheap.
  if(drawingProjection!==projectionKey())renderDrawings();else if(legendTime!==hoverTime)renderStudyLegends();
 });}
 stage.addEventListener('pointermove',event=>{if(event.buttons)scheduleLegends();});
 stage.addEventListener('pointerup',scheduleLegends);
 function renderStudyLegends(){
  let legends=overlay.querySelector('[data-study-legends]');
  if(!legends){legends=svgEl('g',{'data-study-legends':''});overlay.append(legends);}
  legends.replaceChildren();
  const legendRows=new Map(),at=hoverTime??bars.at(-1)?.time;
  for(const study of studySpecs){const view=studyViews.get(study.uid),output=studyOutputs.get(study.uid);if(!output?.series?.length)continue;const pane=view?.paneIndex??0,row=legendRows.get(pane)??0;legendRows.set(pane,row+1);const top=paneView(study.uid).top;
   const values=output.series.filter(s=>!['hidden','markers'].includes(s.display)).map(s=>{const value=s.values.find(v=>v.time===at)?.value;return {name:s.name,value:Number.isFinite(value)?value.toFixed(2):'—'};});
   const title=svgEl('text',{'data-study-title':study.uid,x:10,y:top+15+row*16,fill:theme==='dark'?'#a8b5c7':'#536274','font-size':11});title.textContent=(studyDefinition(study.id)?.name??study.id)+' · '+values.map(v=>v.value).join(' / ');const detail=svgEl('title');detail.textContent=values.map(v=>v.name+' '+v.value).join(' · ');title.append(detail);legends.append(title);
  }
  legendTime=hoverTime;
 }
 function renderDrawings(){
  overlay.replaceChildren();
  for(const item of studyOverlays){
   if(item.graphics?.kind==='horizontal_levels'){
    const group=svgEl('g',{'data-study-graphics':item.uid}),lastTime=bars.at(-1)?.time,width=chart.timeScale().width(),height=chart.panes()[0]?.getHeight()??0;
    for(const level of item.graphics.lines??[]){
     const knownAt=level.knownAt??item.graphics.knownAt,cutoff=Number.isSafeInteger(item.graphics.knownAt)?item.graphics.knownAt:lastTime;if(!Number.isSafeInteger(knownAt)||knownAt>cutoff||!Number.isFinite(level.price))continue;
     const y=coordinate.priceToY(level.price);if(y===null||y<0||y>height)continue;
     const x1=level.extendLeft?0:coordinate.timeToX(level.startTime??knownAt),x2=level.extendRight?width:coordinate.timeToX(level.endTime??lastTime);
     if(x1===null||x2===null||Math.max(x1,x2)<0||Math.min(x1,x2)>width)continue;
     const attrs={'data-level-name':level.name,'data-known-at':knownAt,stroke:level.color??'#815ad6','stroke-width':level.lineWidth??1,'stroke-dasharray':level.lineStyle==='dashed'?'6 4':level.lineStyle==='dotted'?'2 3':undefined};
     group.append(svgEl('line',{...attrs,x1:Math.max(0,Math.min(width,x1)),x2:Math.max(0,Math.min(width,x2)),y1:y,y2:y}));
     const label=svgEl('text',{'data-level-label':level.name,x:Math.max(0,Math.min(width,x2)-4),y:Math.max(12,y-4),fill:attrs.stroke,'font-size':11,'text-anchor':'end'});label.textContent=level.name+' '+mainSeries.priceFormatter().format(level.price);group.append(label);
    }
    overlay.append(group);
   }
   for(const fill of item.fills??[]){
    const upper=item.series.find(s=>s.name===fill.from),lower=item.series.find(s=>s.name===fill.to);if(!upper||!lower)continue;
    const lowerValues=new Map(lower.values.map(row=>[row.time,row.value])),colors=new Map((fill.colorValues??[]).map(row=>[row.time,row.color]));let top=[],bottom=[],color=fill.color??'rgba(38,104,217,.12)';
    const flush=()=>{if(top.length>1)overlay.append(svgEl('polygon',{'data-study-fill':item.uid,points:[...top,...[...bottom].reverse()].map(p=>p.x+','+p.y).join(' '),fill:color,opacity:fill.opacity??1,stroke:'none'}));top=[];bottom=[];};
    for(const row of upper.values){const low=lowerValues.get(row.time);if(!Number.isFinite(row.value)||!Number.isFinite(low)){flush();continue;}const x=coordinate.timeToX(row.time),y1=coordinate.priceToY(row.value),y2=coordinate.priceToY(low);if(x===null||y1===null||y2===null){flush();continue;}const logical=chart.timeScale().coordinateToLogical(x);const xu=logical===null?x:chart.timeScale().logicalToCoordinate(logical+(upper.offset??0)),xl=logical===null?x:chart.timeScale().logicalToCoordinate(logical+(lower.offset??0));if(xu===null||xl===null){flush();continue;}const nextColor=colors.get(row.time)??fill.color??color;if(nextColor!==color&&top.length){const lastTop=top.at(-1),lastBottom=bottom.at(-1);flush();top=[lastTop];bottom=[lastBottom];}color=nextColor;top.push({x:xu,y:y1});bottom.push({x:xl,y:y2});}flush();
   }
   for(const marker of item.markers??[]){
    if(!Number.isFinite(marker.price)||marker.knownAt>bars.at(-1)?.time)continue;
    const x=coordinate.timeToX(marker.pivotTime??marker.time),y=coordinate.priceToY(marker.price);if(x===null||y===null||x< -8||x>chart.timeScale().width()+8)continue;
    const attrs={'data-study-marker':item.uid,fill:marker.color??'#815ad6',stroke:'none'};let glyph;
    if(marker.shape==='circle')glyph=svgEl('circle',{...attrs,cx:x,cy:y,r:2.5});
    else if(marker.shape==='square')glyph=svgEl('rect',{...attrs,x:x-3,y:y-3,width:6,height:6});
    else glyph=svgEl('polygon',{...attrs,points:marker.shape==='arrowDown'?[[x,y],[x-4,y-8],[x+4,y-8]].map(p=>p.join(',')).join(' '):[[x,y],[x-4,y+8],[x+4,y+8]].map(p=>p.join(',')).join(' ')});
    if(marker.text||marker.knownAt){const title=svgEl('title');title.textContent=(marker.text??'')+(marker.knownAt?' · 确认UTC秒 '+marker.knownAt:'');glyph.append(title);}overlay.append(glyph);
   }
   if(item.profile){
    const profile=item.profile,group=svgEl('g',{'data-study-profile':item.uid});const width=Math.min(180,chart.timeScale().width()*.23),right=chart.timeScale().width();
    const mode=profile.volumeMode??item.volumeMode??'total',max=Math.max(0,...profile.rows.map(r=>mode==='delta'?Math.abs(r.delta??0):r.volume));
    for(const [index,row] of profile.rows.entries()){
     const y0=coordinate.priceToY(row.priceTo),y1=coordinate.priceToY(row.priceFrom);if(y0===null||y1===null)continue;
     const selected=row.inValueArea??(row.priceFrom>=profile.val&&row.priceTo<=profile.vah),opacity=selected?0.5:0.28;
     const rectangle=(amount,offset,part,color)=>{
      if(!max||!(amount>0))return;
      group.append(svgEl('rect',{'data-profile-bin':index,'data-volume-part':part,x:right-width*(amount+offset)/max,y:Math.min(y0,y1),width:width*amount/max,height:Math.max(1,Math.abs(y1-y0)),fill:color,opacity}));
     };
     if(mode==='up_down'&&Number.isFinite(row.upVolume)&&Number.isFinite(row.downVolume)){
      rectangle(row.upVolume,0,'up','#198778');rectangle(row.downVolume,row.upVolume,'down','#d45156');
     }else if(mode==='delta')rectangle(Math.abs(row.delta??0),0,'delta',row.delta>=0?'#198778':'#d45156');
     else rectangle(row.volume,0,'total',selected?'#2668d9':'#7e8ea3');
    }
    const y=coordinate.priceToY(profile.poc);if(y!==null)group.append(svgEl('line',{x1:right-width,x2:right,y1:y,y2:y,stroke:'#b95624','stroke-width':2}));
    overlay.append(group);
   }
   if(item.geometry?.pivots){
    const points=item.geometry.pivots.map(p=>({x:coordinate.timeToX(p.pivotTime??p.time),y:coordinate.priceToY(p.price)})).filter(p=>p.x!==null&&p.y!==null);
    if(points.length>1)overlay.append(svgEl('polyline',{'data-study-pivots':item.uid,points:points.map(p=>p.x+','+p.y).join(' '),fill:'none',stroke:'#815ad6','stroke-width':2}));
   }
  }
  renderStudyLegends();
  const visibleDrawings=store.list().map(d=>{
   if(preview?.id===d.id)return preview;
   if(preview&&drag?.anchorIndex===null&&drag.members.some(member=>member.id===d.id)){const dt=drag.current.anchors[0].time-drag.original.anchors[0].time,dp=drag.current.anchors[0].price-drag.original.anchors[0].price;return {...d,anchors:d.anchors.map(a=>({time:Math.round(a.time+dt),price:a.price+dp}))};}
   return d;
  });
  if(preview&&!visibleDrawings.some(d=>d.id===preview.id))visibleDrawings.push(preview);
  for(const drawing of visibleDrawings){
   if(drawing.hidden)continue;
   let geometry,ownerView;try{ownerView=paneView(drawing.ownerStudyId);geometry=drawingGeometry(drawing,drawingCoordinate(drawing),{width:Math.max(1,chart.timeScale().width()),height:Math.max(1,ownerView.pane?.getHeight()??stage.clientHeight),bars});}catch(e){emit('error',e);continue;}
   if(geometry.dataStatus&&geometry.dataStatus!=='OK'&&geometry.warnings?.length)emit('warning',geometry.warnings.join('；'));
   const group=svgEl('g',{'data-drawing-id':drawing.id,'data-study-owner':drawing.ownerStudyId,transform:ownerView.top?'translate(0 '+ownerView.top+')':undefined});const stroke=drawing.style?.stroke??drawing.style?.color??'#2668d9';
   if(drawing.ownerStudyId){const clipId='pane-clip-'+drawing.id;const clip=svgEl('clipPath',{id:clipId});clip.append(svgEl('rect',{x:0,y:0,width:chart.timeScale().width(),height:ownerView.pane.getHeight()}));overlay.append(clip);group.setAttribute('clip-path','url(#'+clipId+')');}
   for(const part of geometry.paths??[]){
    const attrs={stroke:part.stroke??stroke,fill:part.fill??drawing.style?.fill??'none',opacity:part.opacity??drawing.style?.opacity??1,'stroke-width':part.lineWidth??drawing.style?.lineWidth??2,'stroke-dasharray':part.lineStyle==='dashed'?'6 4':part.lineStyle==='dotted'?'2 3':undefined,'vector-effect':'non-scaling-stroke'};
    if(part.fillGradient?.type==='radial'){
     const gradientId='drawing-gradient-'+visibleDrawings.indexOf(drawing)+'-'+group.childElementCount;
     const gradient=svgEl('radialGradient',{id:gradientId,gradientUnits:'userSpaceOnUse',cx:part.fillGradient.cx,cy:part.fillGradient.cy,r:part.fillGradient.r});
     for(const stop of part.fillGradient.stops??[])gradient.append(svgEl('stop',{offset:stop.offset,'stop-color':stop.color,'stop-opacity':stop.opacity??1}));
     const defs=svgEl('defs');defs.append(gradient);group.append(defs);attrs.fill='url(#'+gradientId+')';
    }
    let el;
    const pts=part.points?.map(p=>p.x+','+p.y).join(' ');
    if(part.kind==='rect')el=svgEl('rect',{...attrs,x:part.x,y:part.y,width:part.width,height:part.height});
    else if(part.kind==='ellipse')el=svgEl('ellipse',{...attrs,cx:part.cx,cy:part.cy,rx:part.rx,ry:part.ry,transform:part.rotation?('rotate('+part.rotation+' '+part.cx+' '+part.cy+')'):undefined});
    else if(part.d)el=svgEl('path',{...attrs,d:part.d});
    else el=svgEl(part.kind==='polygon'?'polygon':'polyline',{...attrs,points:pts});
    el.style.pointerEvents=tool?'none':'visibleStroke';el.style.cursor=drawing.locked?'default':'move';
    el.addEventListener('pointerdown',e=>beginDrag(e,drawing.id,null));group.append(el);
   }
   for(const label of geometry.labels??[]){
    const text=svgEl('text',{x:label.x,y:label.y,fill:label.color??stroke,opacity:label.opacity??drawing.style?.opacity??1,'font-size':label.fontSize??12,'font-family':drawing.style?.fontFamily??'-apple-system,sans-serif','font-weight':drawing.style?.bold?'700':'400','font-style':drawing.style?.italic?'italic':'normal','text-anchor':label.align??'start'});
    const lines=String(label.text).split('\n');for(const [index,line]of lines.entries()){const span=svgEl('tspan',{x:label.x,y:label.y+index*(label.fontSize??12)*1.35});span.textContent=line;text.append(span);}text.style.pointerEvents=tool?'none':'auto';text.addEventListener('pointerdown',e=>beginDrag(e,drawing.id,null));group.append(text);
   }
   if(selected===drawing.id&&!drawing.locked&&!tool)for(const h of geometry.handles??[]){
    const handle=svgEl('circle',{cx:h.x,cy:h.y,r:5,fill:'#fff',stroke,'stroke-width':2});handle.style.pointerEvents='auto';handle.style.cursor='crosshair';
    handle.addEventListener('pointerdown',e=>beginDrag(e,drawing.id,h.index));group.append(handle);
   }
   overlay.append(group);
  }
  drawingProjection=projectionKey();
 }
 function normalizeSectorDrawing(drawing){
  if(drawing.type!=='sector')return drawing;
  const view=paneView(drawing.ownerStudyId),geometry=drawingGeometry(drawing,drawingCoordinate(drawing),{width:chart.timeScale().width(),height:view.pane.getHeight(),bars});
  const points=sectorCreationPoints(geometry).map(p=>pointFromPixel(p.x,p.y+view.top,drawing.ownerStudyId,{snap:false}));
  if(points.some(p=>!p))throw new Error('扇形控制点的坐标无法确定');
  return {...drawing,anchors:points};
 }
 function beginDrag(event,id,anchorIndex){
  if(tool)return;
  event.preventDefault();event.stopPropagation();selected=id;const d=store.get(id);emit('selection',clone(d));scheduleDraw();
  if(!d||d.locked)return;
  const memberGroup=store.listGroups().find(group=>group.members.includes(id));const members=memberGroup?.members.map(member=>store.get(member))??[d];if(members.some(member=>member.locked))return;
  const start=pointFromEvent(event,d.ownerStudyId);if(!start)return;
  const view=paneView(d.ownerStudyId);const geometry=drawingGeometry(d,drawingCoordinate(d),{width:chart.timeScale().width(),height:view.pane?.getHeight()??stage.clientHeight,bars});
  drag={id,anchorIndex,start,original:clone(d),current:clone(d),geometry,members,top:view.top};overlay.setPointerCapture(event.pointerId);
  overlay.style.pointerEvents='auto';
 }
 function updateDrag(event){
  const p=pointFromEvent(event,drag?.original.ownerStudyId);if(!p||!drag)return;
  const next=clone(drag.original);
  if(drag.anchorIndex!==null&&drag.geometry.handles?.[drag.anchorIndex]?.editMode==='sector_equal_radii'){
   const rect=stage.getBoundingClientRect(),points=sectorControlEditPoints(drag.geometry,drag.anchorIndex,{x:event.clientX-rect.left,y:event.clientY-rect.top-drag.top});
   const logical=points.map(v=>pointFromPixel(v.x,v.y+drag.top,drag.original.ownerStudyId,{snap:false}));if(logical.some(p=>!p))return;next.anchors=logical;
  }else if(drag.anchorIndex!==null&&drag.geometry.handles?.[drag.anchorIndex]?.editMode==='disjoint_three_point'){
   next.anchors=disjointAnchorEditPoints(drag.original,drag.anchorIndex,p);
  }else if(drag.anchorIndex!==null&&drag.geometry.handles?.[drag.anchorIndex]?.editMode==='ellipse_axis_minor'){
   const rect=stage.getBoundingClientRect(),points=ellipseControlEditPoints(drag.geometry,drag.anchorIndex,{x:event.clientX-rect.left,y:event.clientY-rect.top-drag.top});
   const logical=points.map(v=>pointFromPixel(v.x,v.y+drag.top,drag.original.ownerStudyId,{snap:false}));if(logical.some(p=>!p))return;next.anchors=logical;
  }else if(drag.anchorIndex!==null&&drag.geometry.handles?.[drag.anchorIndex]?.editMode==='rotated_ellipse_bbox'){
   const rect=stage.getBoundingClientRect(),points=ellipseAnchorEditPoints(drag.geometry,drag.anchorIndex,{x:event.clientX-rect.left,y:event.clientY-rect.top-drag.top});
   const logical=points.map(v=>pointFromPixel(v.x,v.y+drag.top,drag.original.ownerStudyId,{snap:false}));if(logical.some(p=>!p))return;next.anchors=logical;
  }else if(drag.anchorIndex!==null)next.anchors[drag.anchorIndex]=p;
  else next.anchors=next.anchors.map(a=>({time:Math.round(a.time+p.time-drag.start.time),price:a.price+p.price-drag.start.price}));
  drag.current=next;preview=next;
  // Show preview geometry while keeping the store transaction atomic.
  const originalHidden=store.get(drag.id);if(originalHidden){selected=drag.id;}
  scheduleDraw();
 }
 function completeDrawing(){
  const def=DRAWING_TOOLS.find(x=>x.id===tool);if(!def||anchors.length<(def.minPoints??def.points??2))return;
  const parameters=clone(drawingParameters);
  let finalAnchors=anchors;
  if(tool==='bars_pattern'&&!parameters.bars){
   if(anchors.length===2){const view=paneView();const capture=captureBarsPattern(anchors,bars,{priceToY:price=>mainSeries.priceToCoordinate(price),yToPrice:y=>mainSeries.coordinateToPrice(y),height:view.pane.getHeight(),mode:parameters.mode??0});finalAnchors=capture.anchors;Object.assign(parameters,capture.parameters);}
   else{parameters.bars=bars.filter(bar=>bar.time>=Math.min(anchors[0].time,anchors[1].time)&&bar.time<=Math.max(anchors[0].time,anchors[1].time));if(parameters.bars.length<2)throw new Error('K线片段至少需要两根真实来源bar');}
  }
  if(['anchored_note','anchored_text'].includes(tool)){
   const x=coordinate.timeToX(anchors[0].time),y=coordinate.priceToY(anchors[0].price);
   if(x===null||y===null)throw new Error('固定标注的屏幕位置无法确定');
   parameters.position={x:x/chart.timeScale().width(),y:y/(chart.panes()[0]?.getHeight()??stage.clientHeight)};
  }
  const drawing=normalizeSectorDrawing(createDrawing(tool,finalAnchors,{style:{stroke:drawingColor,color:drawingColor,lineWidth:2,fill:'none'},label:drawingText,parameters}));
  store.add(drawing);selected=drawing.id;anchors=[];preview=null;if(!stayInDrawingMode)tool=null;overlay.style.pointerEvents=tool?'auto':'none';scheduleDraw();emit('change',snapshot());emit('drawing',{action:'create',id:drawing.id});emit('tool',tool);
 }
 overlay.addEventListener('pointerdown',event=>{
  if(!tool)return;const p=pointFromEvent(event);if(!p)return;event.preventDefault();anchors.push(p);
  if(['brush','highlighter'].includes(tool)){painting=true;lastPaintPixel={x:event.clientX,y:event.clientY};overlay.setPointerCapture(event.pointerId);return;}
  const def=DRAWING_TOOLS.find(x=>x.id===tool);if(def?.points>0&&anchors.length>=def.points)completeDrawing();
 });
 overlay.addEventListener('pointermove',event=>{
  if(drag){updateDrag(event);return;}if(!tool||!anchors.length)return;const p=pointFromEvent(event);if(!p)return;
  if(painting){
   if(lastPaintPixel&&Math.hypot(event.clientX-lastPaintPixel.x,event.clientY-lastPaintPixel.y)<2)return;
   if(anchors.length>=2048){emit('warning','笔迹已达到2048个锚点，请结束当前笔迹');return;}
   anchors.push(p);lastPaintPixel={x:event.clientX,y:event.clientY};
   try{preview=createDrawing(tool,anchors,{style:{stroke:drawingColor,color:drawingColor,lineWidth:2},label:drawingText});}catch{preview=null;}scheduleDraw();return;
  }
  const def=DRAWING_TOOLS.find(x=>x.id===tool);
  const temp=[...anchors,p];if(def?.points>1)while(temp.length<def.points)temp.push(p);
  try{preview=createDrawing(tool,temp,{style:{stroke:drawingColor,color:drawingColor,lineWidth:2},label:drawingText});}catch{preview=null;}scheduleDraw();
 });
 overlay.addEventListener('pointerup',event=>{
  if(painting){painting=false;lastPaintPixel=null;if(overlay.hasPointerCapture(event.pointerId))overlay.releasePointerCapture(event.pointerId);if(anchors.length>=2)completeDrawing();else anchors=[];return;}
  if(!drag)return;const d=drag;drag=null;preview=null;
  if(JSON.stringify(d.original.anchors)!==JSON.stringify(d.current.anchors)){
   if(d.anchorIndex===null&&d.members.length>1){const delta={time:d.current.anchors[0].time-d.original.anchors[0].time,price:d.current.anchors[0].price-d.original.anchors[0].price};const state=JSON.parse(store.serialize()),ids=new Set(d.members.map(member=>member.id));state.drawings=state.drawings.map(item=>ids.has(item.id)?{...item,anchors:item.anchors.map(a=>({time:Math.round(a.time+delta.time),price:a.price+delta.price}))}:item);store.load(state);}
   else store.update(d.id,{anchors:d.current.anchors});
   emit('drawing',{action:'move',id:d.id});
  }
  if(overlay.hasPointerCapture(event.pointerId))overlay.releasePointerCapture(event.pointerId);
  overlay.style.pointerEvents=tool?'auto':'none';scheduleDraw();emit('change',snapshot());
 });
 overlay.addEventListener('dblclick',event=>{if(tool){event.preventDefault();completeDrawing();}});
 overlay.addEventListener('pointercancel',()=>{drag=null;painting=false;anchors=[];preview=null;lastPaintPixel=null;overlay.style.pointerEvents=tool?'auto':'none';scheduleDraw();});
 function refreshVisibleProfiles(){
  visibleProfileFrame=null;if(destroyed)return;
  let changed=false;
  const view=chart.timeScale().getVisibleRange();
  for(const study of studySpecs){
   if(studyDefinition(study.id)?.id!=='volume_profile_visible')continue;
   const item=studyOverlays.find(item=>item.uid===study.uid),previous=studyOutputs.get(study.uid);
   if(!view){if(item)item.profile=null;emit('warning','当前可见范围没有行情，成交量分布已隐藏');continue;}
   const next=visibleProfileParameters(bars,study.parameters);
   if(item?.profile&&previous?.parameters?.rangeFrom===next.rangeFrom&&previous?.parameters?.rangeTo===next.rangeTo)continue;
   try{
    const result=calculateStudy(study.id,bars,next);studyOutputs.set(study.uid,result);if(item){item.profile=result.profile;item.volumeMode=result.parameters?.volumeMode;}changed=true;
   }catch(error){if(item)item.profile=null;emit('warning','当前可见范围的成交量分布不可用：'+error.message);}
  }
  scheduleDraw();if(changed)emit('change',snapshot());
 }
 chart.timeScale().subscribeVisibleLogicalRangeChange(()=>{
  scheduleDraw();if(!visibleProfileFrame&&!destroyed&&studySpecs.some(study=>studyDefinition(study.id)?.id==='volume_profile_visible'))visibleProfileFrame=requestAnimationFrame(refreshVisibleProfiles);
 });
 chart.subscribeCrosshairMove(param=>{hoverTime=typeof param.time==='number'?param.time:null;emit('crosshair',param);scheduleLegends();});
 const resizeObserver=new ResizeObserver(scheduleDraw);resizeObserver.observe(stage);
 function addSeries(def,opts={},pane=0){const series=chart.addSeries(def,opts,pane);renderSeries.push(series);return series;}
 function rebuild(prepared){
  const results=prepared??prepareStudies(bars);
  const visible=chart.timeScale().getVisibleLogicalRange();
  axisTimes=[...new Set([...bars.map(b=>b.time),...compareSpecs.flatMap(s=>s.bars.map(b=>b.time))])].sort((a,b)=>a-b);
  axisTimeSet=new Set(axisTimes);
  const previousSeries=[...renderSeries];renderSeries=[];studyOverlays=[];studyViews=new Map();studyOutputs=results;
  const green=priceColors.upColor,red=priceColors.downColor,blue=priceColors.lineColor;
  const ohlc=chartType==='heikin-ashi'?heikinAshi(bars):bars;
  const definition={
   candles:L.CandlestickSeries,bars:L.BarSeries,'heikin-ashi':L.CandlestickSeries,'hollow-candles':L.CandlestickSeries,
   line:L.LineSeries,'line-with-markers':L.LineSeries,'step-line':L.LineSeries,area:L.AreaSeries,baseline:L.BaselineSeries,columns:L.HistogramSeries
  }[chartType];
  if(definition)mainSeries=addSeries(definition,{upColor:green,downColor:red,wickUpColor:green,wickDownColor:red,borderVisible:chartType==='hollow-candles',color:blue,lineColor:blue,topColor:'rgba(38,104,217,.22)',bottomColor:'rgba(38,104,217,.03)',pointMarkersVisible:chartType==='line-with-markers',lineType:chartType==='step-line'?L.LineType.WithSteps:L.LineType.Simple,baseValue:{type:'price',price:bars[0]?.close??0}});
  else {mainSeries=chart.addCustomSeries(new OHLCView(chartType),{});renderSeries.push(mainSeries);}
  mainSeries.applyOptions({priceFormat:priceFormatFor(meta)});
  const isOHLC=['candles','bars','heikin-ashi','hollow-candles','hlc-bars','high-low','volume-candles','hlc-area'].includes(chartType);
  mainSeries.setData(isOHLC?ohlc.map((b,i)=>chartType==='hollow-candles'?{...b,color:b.close>=b.open?'rgba(255,255,255,0)':(b.close>=(ohlc[i-1]?.close??b.open)?green:red),borderColor:b.close>=(ohlc[i-1]?.close??b.open)?green:red,wickColor:b.close>=(ohlc[i-1]?.close??b.open)?green:red}:b):ohlc.map(b=>({time:b.time,value:b.close,color:chartType==='columns'?(b.close>=b.open?green:red):undefined})));
  // Keep the main pane alive while replacing its series; deleting all series first
  // can leave a zero-height pane in Lightweight Charts after repeated rebuilds.
  for(const s of previousSeries.reverse())chart.removeSeries(s);
  let pane=1;
  if(volumeVisible&&bars.some(b=>b.volume!==undefined)){
   const s=addSeries(L.HistogramSeries,{priceFormat:{type:'volume'},priceLineVisible:false,lastValueVisible:false},pane++);
   s.setData(bars.map(b=>b.volume===undefined?{time:b.time}:{time:b.time,value:b.volume,color:b.close>=b.open?priceColors.volumeUpColor:priceColors.volumeDownColor}));
   chart.panes()[1]?.setHeight(100);
  }
  for(const study of studySpecs){
   const result=results.get(study.uid);const ownPane=studyDefinition(study.id)?.overlay||!result.series.length?0:pane++;
   if(result.profile||result.geometry||result.graphics||result.markers||result.fills)studyOverlays.push({uid:study.uid,volumeMode:result.parameters?.volumeMode,profile:result.profile,geometry:result.geometry,graphics:result.graphics,markers:result.markers,fills:result.fills,series:result.series});
   for(const warning of result.warnings??[])emit('warning',warning);
   for(const [i,output]of result.series.entries()){
    if(['hidden','markers'].includes(output.display))continue;
    const offset=output.offset??0;
    const color=output.color??['#d48a27','#815ad6','#2668d9','#3c987c'][i%4],targetPane=output.pane==='price'?0:ownPane;
    const s=offset?chart.addCustomSeries(new OffsetPlotView(offset,output.type,color),{},targetPane):addSeries(output.type==='histogram'?L.HistogramSeries:L.LineSeries,{color,lineWidth:1,lineVisible:output.display!=='points',pointMarkersVisible:output.display==='points',pointMarkersRadius:2.5,priceLineVisible:false,lastValueVisible:false},targetPane);
    if(offset)renderSeries.push(s);
    s.setData(output.values.map(row=>Number.isFinite(row.value)?{time:row.time,value:row.value,...(row.color?{color:row.color}:{})}:{time:row.time}));
    if(!studyViews.has(study.uid))studyViews.set(study.uid,{series:s,paneIndex:targetPane});
   }
   if(!studyViews.has(study.uid)&&ownPane===0)studyViews.set(study.uid,{series:mainSeries,paneIndex:0});
   if(ownPane>0)chart.panes()[ownPane]?.setHeight(140);
  }
  const graphicLevels=studyOverlays.flatMap(item=>item.graphics?.kind==='horizontal_levels'?(item.graphics.lines??[]).map(line=>({...line,knownAt:line.knownAt??item.graphics.knownAt,cutoff:item.graphics.knownAt})):[]);
  if(graphicLevels.length)mainSeries.applyOptions({autoscaleInfoProvider:original=>{
   const info=original(),visible=chart.timeScale().getVisibleRange(),lastTime=bars.at(-1)?.time;
   if(!info?.priceRange)return info;
   const from=typeof visible?.from==='number'?visible.from:bars[0]?.time,to=typeof visible?.to==='number'?visible.to:lastTime;
   const prices=graphicLevels.filter(level=>Number.isSafeInteger(level.knownAt)&&level.knownAt<=(Number.isSafeInteger(level.cutoff)?level.cutoff:lastTime)&&Number.isFinite(level.price)&&(level.extendLeft||(level.startTime??level.knownAt)<=to)&&(level.extendRight||(level.endTime??lastTime)>=from)).map(level=>level.price);
   return prices.length?{...info,priceRange:{minValue:Math.min(info.priceRange.minValue,...prices),maxValue:Math.max(info.priceRange.maxValue,...prices)}}:info;
  }});
  for(const comp of compareSpecs)addSeries(L.LineSeries,{color:comp.color??'#815ad6',priceScaleId:comp.id,lineWidth:2}).setData(comp.bars.map(b=>({time:b.time,value:b.close})));
  const panes=chart.panes(),available=Math.max(240,stage.clientHeight-28),aux=panes.length-1;
  const auxHeight=aux?Math.min(130,Math.max(55,(available-160)/aux)):0;
  for(let i=1;i<panes.length;i++)panes[i].setHeight(auxHeight);
  panes[0]?.setHeight(Math.max(140,available-aux*auxHeight));
  if(visible)chart.timeScale().setVisibleLogicalRange(visible);else chart.timeScale().fitContent();
  scheduleDraw();
 }
 function snapshot(){return {schema:'research-chart-layout.v1',meta:clone(meta),chartType,theme,scaleMode,gridVisible,crosshairMagnet,drawingMagnet,stayInDrawingMode,volumeVisible,studies:clone(studySpecs),comparisons:clone(compareSpecs),drawings:JSON.parse(store.serialize()),drawingNamespaces:[...symbolStores.entries()].filter(([symbol])=>symbol!==meta.symbol).map(([symbol,s])=>({symbol,drawings:JSON.parse(s.serialize())})),visibleLogicalRange:chart.timeScale().getVisibleLogicalRange(),bars:clone(bars)};}
 function keydown(event){
  if(!root.contains(document.activeElement))return;
  if(document.activeElement?.isContentEditable)return;
  if(['INPUT','SELECT','TEXTAREA'].includes(document.activeElement?.tagName))return;
  if(event.key==='Escape'){tool=null;anchors=[];preview=null;drag=null;painting=false;overlay.style.pointerEvents='none';scheduleDraw();emit('tool',null);}
  if((event.ctrlKey||event.metaKey)&&event.key.toLowerCase()==='z'){event.preventDefault();event.shiftKey?api.redo():api.undo();}
  if((event.key==='Delete'||event.key==='Backspace')&&selected){event.preventDefault();api.removeDrawing(selected);}
  if(event.key==='Enter'&&tool)completeDrawing();
 }
 document.addEventListener('keydown',keydown);
 const api={
  engine:chart,container:stage,
  on(name,fn){if(!listeners.has(name))listeners.set(name,new Set());listeners.get(name).add(fn);return ()=>listeners.get(name)?.delete(fn);},
  getBars(){return clone(bars);},getMeta(){return clone(meta);},getState:snapshot,
  setData(input,newMeta){const validated=validateBars(input),nextMeta=newMeta?.symbol&&newMeta.symbol!==meta.symbol?{symbol:newMeta.symbol,interval:'unknown',source:'未声明',dataMode:'unknown',asOf:null,warnings:[],...newMeta}:{...meta,...newMeta};createTimeFormatter({timezone:nextMeta.timezone,locale:options.locale??'zh-CN'});priceFormatFor(nextMeta);if(typeof nextMeta.symbol!=='string'||!nextMeta.symbol)throw new Error('标的必须有明确symbol');if(chartType==='volume-candles'&&validated.some(b=>b.volume===undefined))throw new Error('量宽K线需要完整 volume');if(!newMeta||!Object.hasOwn(newMeta,'asOf'))nextMeta.asOf=validated.at(-1)?.time??null;const results=prepareStudies(validated,studySpecs,nextMeta);switchDrawingSymbol(nextMeta.symbol);bars=validated;meta=nextMeta;configureTime(meta);rebuild(results);emit('change',snapshot());},
  update(bar,{historical=false,meta:newMeta}={}){if(!historical&&bars.length&&bar.time<bars.at(-1).time)throw new Error('旧时间应使用 historical 更新');const next=mergeBars(bars,[bar],{historyOnly:historical});api.setData(next,newMeta);},
  formatPrice(value){return mainSeries.priceFormatter().format(value);},
  setChartType(type){if(!CHART_TYPES.some(x=>x.id===type))throw new Error('未实现的图型 '+type);if(type==='volume-candles'&&bars.some(b=>b.volume===undefined))throw new Error('量宽K线需要完整 volume；缺失数据不补零');chartType=type;rebuild();emit('change',snapshot());},
  setTheme(value){theme=value==='dark'?'dark':'light';chart.applyOptions({layout:{background:{type:'solid',color:theme==='dark'?'#111b29':'#ffffff'},textColor:theme==='dark'?'#a8b5c7':'#536274'},grid:{vertLines:{color:theme==='dark'?'#263242':'#eef1f5'},horzLines:{color:theme==='dark'?'#263242':'#eef1f5'}}});emit('theme',theme);emit('change',snapshot());},
  setColors(value){if(!value||typeof value!=='object'||Array.isArray(value))throw new Error('颜色设置无效');for(const [key,color] of Object.entries(value))if(!(key in priceColors)||typeof color!=='string'||!CSS.supports('color',color))throw new Error('颜色设置无效');priceColors={...priceColors,...value};rebuild();emit('change',snapshot());},
  setPriceScale(mode){const modes={normal:L.PriceScaleMode.Normal,log:L.PriceScaleMode.Logarithmic,percent:L.PriceScaleMode.Percentage,indexed:L.PriceScaleMode.IndexedTo100};if(!(mode in modes))throw new Error('价格轴模式无效');scaleMode=mode;chart.priceScale('right').applyOptions({mode:modes[mode]});emit('change',snapshot());},
  setGridVisible(visible){gridVisible=!!visible;chart.applyOptions({grid:{vertLines:{visible:gridVisible},horzLines:{visible:gridVisible}}});emit('change',snapshot());},
  setCrosshairMagnet(magnet){crosshairMagnet=!!magnet;chart.applyOptions({crosshair:{mode:crosshairMagnet?L.CrosshairMode.Magnet:L.CrosshairMode.Normal}});emit('change',snapshot());},
  fitContent(){chart.timeScale().fitContent();},
  setVisibleLogicalRange(range){if(!range||!Number.isFinite(range.from)||!Number.isFinite(range.to)||range.from>=range.to)throw new Error('可见逻辑范围无效');chart.timeScale().setVisibleLogicalRange(range);},
  setVolumeVisible(value){volumeVisible=!!value;rebuild();emit('change',snapshot());},
  applyOptions(value){chart.applyOptions(value);scheduleDraw();},
  refreshDrawings(){scheduleDraw();},
  getIndicatorDefinitions(){return clone([...INDICATORS,...[...customStudies.values()].map(item=>item.definition)]);},
  registerIndicator(definition,calculate){
   const checked=validateCustomDefinition(definition,calculate);if(customStudies.has(checked.id))throw new Error('自定义指标ID重复');customStudies.set(checked.id,{definition:checked,calculate});return checked.id;
  },
  unregisterIndicator(id){if(studySpecs.some(s=>s.id===id))throw new Error('请先移除该自定义指标实例');return customStudies.delete(id);},
  getIndicatorOutput(uid){const result=studyOutputs.get(uid);return result?clone(result):null;},
  getIndicatorValues(time=hoverTime??bars.at(-1)?.time){return studySpecs.map(study=>({uid:study.uid,id:study.id,name:studyDefinition(study.id)?.name??study.id,time,plots:(studyOutputs.get(study.uid)?.series??[]).map(s=>({name:s.name,value:s.values.find(v=>v.time===time)?.value??null,offset:s.offset??0,calculatedAt:time}))}));},
  addIndicator(id,parameters={}){const uid='study-'+Math.random().toString(36).slice(2),next=[...studySpecs,{uid,id,parameters:clone(parameters)}],results=prepareStudies(bars,next);studySpecs=next;rebuild(results);emit('change',snapshot());return uid;},
  updateIndicator(uid,parameters){if(!studySpecs.some(x=>x.uid===uid))throw new Error('指标不存在');const next=studySpecs.map(s=>s.uid===uid?{...s,parameters:clone(parameters)}:s),results=prepareStudies(bars,next);studySpecs=next;rebuild(results);emit('change',snapshot());},
  removeIndicator(uid){const next=studySpecs.filter(x=>x.uid!==uid),results=prepareStudies(bars,next);studySpecs=next;for(const s of symbolStores.values())s.removeOwnerStudy(uid);if(selected&&!store.get(selected))selected=null;rebuild(results);emit('change',snapshot());},
  createIndicatorTemplate(){return {schema:'research-study-template.v1',studies:clone(studySpecs)};},
  applyIndicatorTemplate(value){if(value.schema!=='research-study-template.v1'||!Array.isArray(value.studies))throw new Error('指标模板无效');const ids=new Set();for(const s of value.studies){if(typeof s.uid!=='string'||!s.uid||ids.has(s.uid))throw new Error('模板指标ID无效或重复');ids.add(s.uid);}const next=clone(value.studies),results=prepareStudies(bars,next);for(const s of studySpecs)if(!ids.has(s.uid))for(const namespace of symbolStores.values())namespace.removeOwnerStudy(s.uid);studySpecs=next;rebuild(results);emit('change',snapshot());},
  setDrawingMagnet(mode){if(!['off','weak','strong'].includes(mode))throw new Error('绘图吸附模式无效');drawingMagnet=mode;emit('change',snapshot());},
  setStayInDrawingMode(value){stayInDrawingMode=!!value;emit('change',snapshot());},
  setDrawingTool(id,{color=drawingColor,label=drawingText,parameters={}}={}){if(id!==null&&!DRAWING_TOOLS.some(x=>x.id===id))throw new Error('工具未实现 '+id);if(!parameters||typeof parameters!=='object'||Array.isArray(parameters))throw new Error('绘图参数必须是对象');tool=id;drawingColor=color;drawingText=label;drawingParameters=clone(parameters);anchors=[];preview=null;if(id!==null){selected=null;emit('selection',null);}overlay.style.pointerEvents=id?'auto':'none';overlay.style.cursor=id?'crosshair':'default';scheduleDraw();emit('tool',id);},
  addDrawing(type,points,settings={}){if(settings.ownerStudyId&&!studyViews.has(settings.ownerStudyId))throw new Error('绘图所属指标不存在或没有价格轴');if(type==='bars_pattern'&&!settings.parameters?.bars){if(points.length===2){const view=paneView(settings.ownerStudyId);const capture=captureBarsPattern(points,bars,{priceToY:price=>view.series.priceToCoordinate(price),yToPrice:y=>view.series.coordinateToPrice(y),height:view.pane.getHeight(),mode:settings.parameters?.mode??0});points=capture.anchors;settings={...settings,parameters:{...settings.parameters,...capture.parameters}};}else{const source=bars.filter(b=>b.time>=Math.min(points[0]?.time,points[1]?.time)&&b.time<=Math.max(points[0]?.time,points[1]?.time));if(source.length<2)throw new Error('K线片段至少需要两根真实来源bar');settings={...settings,parameters:{...settings.parameters,bars:source}};}}const d=normalizeSectorDrawing(createDrawing(type,points,settings));store.add(d);selected=d.id;scheduleDraw();emit('change',snapshot());emit('drawing',{action:'create',id:d.id});return d.id;},
  listDrawings(){return store.list();},
  getDrawingGeometry(id){const drawing=store.get(id);if(!drawing)throw new Error('绘图不存在');const view=paneView(drawing.ownerStudyId);return clone(drawingGeometry(drawing,drawingCoordinate(drawing),{width:chart.timeScale().width(),height:view.pane.getHeight(),bars}));},
  getSelectedDrawing(){return selected?store.get(selected):null;},
  selectDrawing(id){selected=id;scheduleDraw();emit('selection',id?store.get(id):null);},
  updateDrawing(id,changes){
   const drawing=store.get(id);
   if(drawing?.type==='bars_pattern'&&drawing.anchors.length===2&&changes.parameters&&!changes.anchors){
    const patch={};for(const key of ['mode','mirrored','flipped'])if(changes.parameters[key]!==undefined)patch[key]=changes.parameters[key];
    if(Object.keys(patch).length){const view=paneView(drawing.ownerStudyId),changed=barsPatternPropertyPatch(drawing,patch,{priceToY:price=>view.series.priceToCoordinate(price),yToPrice:y=>view.series.coordinateToPrice(y)});changes={...changes,anchors:changed.anchors,parameters:{...changes.parameters,...changed.parameters}};}
   }
   if(drawing?.type==='ellipse'&&drawing.anchors.length===3&&changes.parameters?.rotation!==undefined){
    const requested=changes.parameters.rotation;if(!Number.isFinite(requested))throw new Error('椭圆角度必须为有限数值');const geometry=api.getDrawingGeometry(id).paths.find(path=>path.controlMode==='axis_minor'),delta=(requested-geometry.rotation)*Math.PI/180,view=paneView(drawing.ownerStudyId);
    const points=geometry.controlPoints.map(p=>{const x=p.x-geometry.cx,y=p.y-geometry.cy;return pointFromPixel(geometry.cx+x*Math.cos(delta)-y*Math.sin(delta),geometry.cy+x*Math.sin(delta)+y*Math.cos(delta)+view.top,drawing.ownerStudyId,{snap:false});});if(points.some(p=>!p))throw new Error('椭圆旋转的坐标无法确定');changes={...changes,anchors:points,parameters:{...changes.parameters}};delete changes.parameters.rotation;
   }
   if(changes.ownerStudyId&&!studyViews.has(changes.ownerStudyId))throw new Error('绘图所属指标不存在或没有价格轴');const state=JSON.parse(store.serialize()),probe=new DrawingStore(state);probe.update(id,changes);if(drawing?.type==='sector'&&changes.anchors){const normalized=normalizeSectorDrawing(probe.get(id));changes={...changes,anchors:normalized.anchors};probe.update(id,{anchors:normalized.anchors});}validateOwners(JSON.parse(probe.serialize()));store.update(id,changes);scheduleDraw();emit('change',snapshot());emit('drawing',{action:'update',id});
  },
  removeDrawing(id){store.remove(id);if(selected===id)selected=null;scheduleDraw();emit('change',snapshot());emit('drawing',{action:'remove',id});},
  historyState(){return {canUndo:store.canUndo(),canRedo:store.canRedo()};},
  undo(){store.undo();scheduleDraw();emit('change',snapshot());},
  redo(){store.redo();scheduleDraw();emit('change',snapshot());},
  clearDrawings({includeLocked=true}={}){const old=JSON.parse(store.serialize()),drawings=includeLocked?[]:old.drawings.filter(d=>d.locked),kept=new Set(drawings.map(d=>d.id)),groups=(old.groups??[]).map(g=>({...g,members:g.members.filter(id=>kept.has(id))})).filter(g=>g.members.length);store.load({version:1,drawings,...(groups.length?{groups}:{})});selected=null;scheduleDraw();emit('change',snapshot());},
  groupDrawings(ids,settings={}){const owners=new Set(ids.map(id=>store.get(id)?.ownerStudyId??null));if(owners.size>1)throw new Error('同一绘图组必须属于同一pane');const id=store.group(ids,settings);scheduleDraw();emit('change',snapshot());return id;},
  ungroupDrawings(id){const changed=store.ungroup(id);scheduleDraw();emit('change',snapshot());return changed;},
  listDrawingGroups(){return store.listGroups();},
  reorderDrawing(id,direction){const changed=store.reorder(id,direction);scheduleDraw();emit('change',snapshot());return changed;},
  setDrawingGroupLocked(id,value=true){store.setGroupLocked(id,value);scheduleDraw();emit('change',snapshot());},
  setDrawingGroupHidden(id,value=true){store.setGroupHidden(id,value);scheduleDraw();emit('change',snapshot());},
  lockAllDrawings(value=true){store.lockAll(value);scheduleDraw();emit('change',snapshot());},
  hideAllDrawings(value=true){store.hideAll(value);scheduleDraw();emit('change',snapshot());},
  addComparison(id,input,color){if(typeof id!=='string'||!id||compareSpecs.some(s=>s.id===id))throw new Error('比较标的ID无效或重复');const data=validateBars(input);compareSpecs.push({id,bars:data,color});rebuild();emit('change',snapshot());},
  removeComparison(id){compareSpecs=compareSpecs.filter(s=>s.id!==id);rebuild();emit('change',snapshot());},
  saveDrawings(){return store.serialize();},
  loadDrawings(value){const probe=new DrawingStore(typeof value==='string'?JSON.parse(value):value);validateOwners(JSON.parse(probe.serialize()));store.load(value);selected=null;scheduleDraw();emit('change',snapshot());},
  getSettings(){return {theme,scaleMode,gridVisible,crosshairMagnet,drawingMagnet,stayInDrawingMode,volumeVisible};},
  applySettings(value){
   validateSettings(value);
   if(value.theme!==undefined)api.setTheme(value.theme);if(value.scaleMode!==undefined)api.setPriceScale(value.scaleMode);if(value.gridVisible!==undefined)api.setGridVisible(value.gridVisible);if(value.crosshairMagnet!==undefined)api.setCrosshairMagnet(value.crosshairMagnet);if(value.drawingMagnet!==undefined)api.setDrawingMagnet(value.drawingMagnet);if(value.stayInDrawingMode!==undefined)api.setStayInDrawingMode(value.stayInDrawingMode);if(value.volumeVisible!==undefined)api.setVolumeVisible(value.volumeVisible);
  },
  save:()=>JSON.stringify(snapshot(),null,2),
  load(value){
   const state=typeof value==='string'?JSON.parse(value):clone(value);
   if(!state||state.schema!=='research-chart-layout.v1'||!CHART_TYPES.some(x=>x.id===state.chartType))throw new Error('布局格式无效');
   if(!state.meta||typeof state.meta!=='object'||Array.isArray(state.meta)||typeof state.meta.symbol!=='string'||!state.meta.symbol||!['light','dark'].includes(state.theme))throw new Error('布局元信息或主题无效');
   validateSettings(state);
   createTimeFormatter({timezone:state.meta.timezone,locale:options.locale??'zh-CN'});
   priceFormatFor(state.meta);
   if(!Array.isArray(state.studies))throw new Error('布局指标列表无效');
   const data=validateBars(state.bars);if(state.chartType==='volume-candles'&&data.some(b=>b.volume===undefined))throw new Error('量宽K线缺 volume');
   const studyIds=new Set();for(const s of state.studies){if(typeof s.uid!=='string'||!s.uid||studyIds.has(s.uid))throw new Error('布局指标ID无效或重复');studyIds.add(s.uid);}const results=prepareStudies(data,state.studies,state.meta);
   if(state.scaleMode&&!['normal','log','percent','indexed'].includes(state.scaleMode))throw new Error('布局价格轴模式无效');
   if(state.drawingMagnet&&!['off','weak','strong'].includes(state.drawingMagnet))throw new Error('布局绘图吸附模式无效');
   const vr=state.visibleLogicalRange;if(vr&&(!Number.isFinite(vr.from)||!Number.isFinite(vr.to)||vr.to<=vr.from))throw new Error('布局可见范围无效');
   if(state.comparisons!==undefined&&!Array.isArray(state.comparisons))throw new Error('布局比较标的列表无效');
   const comparisonIds=new Set();const comparisons=(state.comparisons??[]).map(s=>{if(!s||typeof s.id!=='string'||!s.id||comparisonIds.has(s.id))throw new Error('布局比较标的ID无效或重复');comparisonIds.add(s.id);return {...clone(s),bars:validateBars(s.bars)};});
   const probe=new DrawingStore();probe.load(state.drawings);validateOwners(JSON.parse(probe.serialize()),state.studies);
   if(state.drawingNamespaces!==undefined&&!Array.isArray(state.drawingNamespaces))throw new Error('标的绘图命名空间格式无效');
   const namespaces=new Map([[state.meta.symbol,probe]]);for(const namespace of state.drawingNamespaces??[]){if(!namespace||typeof namespace.symbol!=='string'||!namespace.symbol||namespaces.has(namespace.symbol))throw new Error('绘图命名空间symbol无效或重复');const s=new DrawingStore(namespace.drawings);validateOwners(JSON.parse(s.serialize()),state.studies);namespaces.set(namespace.symbol,s);}
   bars=data;meta=clone(state.meta);chartType=state.chartType;studySpecs=clone(state.studies??[]);compareSpecs=comparisons;volumeVisible=state.volumeVisible!==false;drawingMagnet=state.drawingMagnet??'off';stayInDrawingMode=!!state.stayInDrawingMode;symbolStores.clear();for(const [symbol,s]of namespaces)symbolStores.set(symbol,s);store=probe;selected=null;tool=null;anchors=[];preview=null;drag=null;overlay.style.pointerEvents='none';
   configureTime(meta);rebuild(results);api.setTheme(state.theme);api.setPriceScale(state.scaleMode??'normal');api.setGridVisible(state.gridVisible!==false);api.setCrosshairMagnet(!!state.crosshairMagnet);if(state.visibleLogicalRange)chart.timeScale().setVisibleLogicalRange(state.visibleLogicalRange);emit('change',snapshot());
  },
  exportCSV:()=>barsToCSV(bars),
  async screenshot(){
   renderDrawings();const original=chart.takeScreenshot();const result=document.createElement('canvas');result.width=original.width;result.height=original.height;
   const c=result.getContext('2d');c.drawImage(original,0,0);
   const copy=overlay.cloneNode(true);copy.setAttribute('width',String(stage.clientWidth));copy.setAttribute('height',String(stage.clientHeight));
   copy.setAttribute('viewBox','0 0 '+stage.clientWidth+' '+stage.clientHeight);
   const url=URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(copy)],{type:'image/svg+xml'}));
   try{const image=new Image();await new Promise((resolve,reject)=>{image.onload=resolve;image.onerror=reject;image.src=url;});c.drawImage(image,0,0,result.width,result.height);}finally{URL.revokeObjectURL(url);}
   return result;
  },
  async connectProvider(provider,symbol,resolution,range){
   if(destroyed)throw new Error('图表已销毁');const generation=++providerGeneration;providerStop?.();providerStop=null;emit('loading',true);
   try{
    const result=await provider.load(symbol,resolution,range);
    if(destroyed||generation!==providerGeneration)return {status:'superseded'};
    api.setData(result.bars,result.meta);
    providerStop=provider.subscribe?.(result.symbolInfo,resolution,bar=>{if(destroyed||generation!==providerGeneration)return;try{api.update(bar,{meta:{dataMode:'live'}});}catch(e){emit('error',e);}},e=>{if(!destroyed&&generation===providerGeneration)emit('error',e);});
    return {status:'connected',meta:api.getMeta()};
   }catch(e){if(destroyed||generation!==providerGeneration)return {status:'superseded'};emit('error',e);throw e;}
   finally{if(!destroyed&&generation===providerGeneration)emit('loading',false);}
  },
  destroy(){if(destroyed)return;destroyed=true;providerGeneration++;providerStop?.();resizeObserver.disconnect();if(drawFrame)cancelAnimationFrame(drawFrame);if(legendFrame)cancelAnimationFrame(legendFrame);if(visibleProfileFrame)cancelAnimationFrame(visibleProfileFrame);clearTimeout(autoSaveTimer);document.removeEventListener('keydown',keydown);chart.remove();root.replaceChildren();listeners.clear();customStudies.clear();}
 };
 for(const custom of options.customIndicators??[])api.registerIndicator(custom.definition,custom.calculate);
 configureTime(meta);rebuild();if(options.chartType)api.setChartType(options.chartType);
 if(options.settings)api.applySettings(options.settings);
 return api;
}

