(function(){
'use strict';
const C=window.ChanCore,R=window.ChanResearch,N=window.ChanNotes,I=window.ChanInspector,$=id=>document.getElementById(id);
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const uid=prefix=>prefix+'-'+crypto.randomUUID();
const periodLabel=p=>({'1w':'周线','1d':'日线','5m':'5分钟','30m':'30分钟','60m':'60分钟'}[p]||p);
const adjustmentLabel=p=>({none:'不复权',forward:'前复权',backward:'后复权',unknown:'未设置'}[p]||p);
const semanticsLabel=p=>({bar_open:'K线开始时刻',bar_close:'K线结束时刻',unknown:'未设置'}[p]||p);
const KIND={fractal:'分型',stroke:'笔',segment:'线段',center:'中枢'};
const patternState=p=>C.patternFormation(p)?.state||(p.current_validity?.status==='invalidated'?'已失效':p.current_validity?.status==='rejected_at_initial_knowledge'?'未成立':p.current_validity?.status==='not_evaluated'&&p.status==='structure_complete'?'待计算':({structure_complete:'已形成',candidate:'形成中',rejected:'未成立'}[p.status]||'待计算'));
function patternTiming(p){
 const known=p.known_at||p.availability,v=p.current_validity||{},verdict=C.patternFormation(p),stamp=value=>typeof value==='string'?value:value?.observed_at;
 const reference=v.price_basis==='third_center_nonreentry_price_condition'?'中枢价格':v.price_basis==='second_own_retest_extreme_not_first_point_price'?'回试价':'转折价';
 if(verdict)return '<dl><dt>判断时间</dt><dd>'+esc(when(stamp(known),ds().timezone))+'</dd>'+(v.invalidated_at?'<dt>后续价格变化</dt><dd>'+esc(when(stamp(v.invalidated_at),ds().timezone))+' · 价格越过'+reference+'</dd>':'')+'</dl><p class="quiet">'+esc(verdict.reason)+'</p>';
 return '<dl><dt>形成时间</dt><dd>'+esc(when(stamp(known),ds().timezone))+'</dd>'+(v.invalidated_at?'<dt>失效时间</dt><dd>'+esc(when(stamp(v.invalidated_at),ds().timezone))+'</dd>':'')+'</dl>'+(v.status==='invalidated'||v.status==='rejected_at_initial_knowledge'?'<p class="quiet">价格已越过'+reference+'。</p>':v.status==='not_evaluated'?'<p class="quiet">等待价格数据。</p>':'');
}
function chartPatterns(analysis){const rows=analysis.patterns||[];return {visible:rows.filter(p=>p.chart_scope?.point_in_verified_chart===true),background:rows.filter(p=>p.chart_scope?.point_in_verified_chart!==true&&p.chart_scope?.status==='background_30m_context').length,unlocalized:rows.filter(p=>p.chart_scope?.point_in_verified_chart!==true&&p.chart_scope?.status!=='background_30m_context').length};}
const terms=window.ChanTerms;
const when=(t,zone='Asia/Shanghai',short=false)=>C.formatTime(t,{timeZone:zone});
const price=p=>window.ChanDisplay?window.ChanDisplay.formatPrice(p,window.ChanWorkbench?.getPriceSpec()):typeof p==='number'&&Number.isFinite(p)?p.toLocaleString('zh-CN',{minimumFractionDigits:2,maximumFractionDigits:8}):'未知';
const volume=value=>Number(value).toLocaleString('zh-CN',{maximumFractionDigits:4});
function divergenceEvidence(rows,timezone='Asia/Shanghai',lookup=()=>null){
 if(!rows?.length)return '';
 const states={structural_conditions_pending:'条件未齐',closed_MA_weakening_observed:'均线力度减弱',no_MA_weakening_in_declared_subset:'均线力度未减弱',auxiliary_weakening_observed:'MACD辅助力度减弱',window_MA_weakening_observed:'均线区间辅助减弱',no_auxiliary_weakening_observed:'已测量，未见减弱',indicator_disagreement:'指标分歧',force_measurement_pending:'测量待核'};
 const number=value=>typeof value==='number'&&Number.isFinite(value)?value.toLocaleString('zh-CN',{maximumSignificantDigits:8}):typeof value==='string'?esc(value):'—';
 const reasons={terminal_did_not_make_new_price_extreme:'离开段未创出与入段相比的新高或新低',terminal_is_complete_sublevel_type:'离开段的完整次级走势尚未核实',terminal_has_two_named_own_level_centers:'离开段内部的两个次级中枢未齐',B_third_point_inside_terminal_verified:'离开段内未核实末中枢的第三类点',reference_connection_basis_verified:'入段的连接证据未齐',internal_closed_MA_force_chain:'更小级别的力度链尚未闭合',base_named_trend_geometry:'同级趋势结构尚未齐备',same_direction:'比较方向未一致',reference_level_not_above_terminal:'比较入段的级别不合适'};
 return '<details class="structure-extra" id="divergenceEvidence"><summary>30分钟力度 · '+rows.length+'</summary>'+rows.map((row,i)=>{
  const f=row.force||{},ma=f.original_definition_measurement||{},aux=f.MACD_auxiliary||{};
  const fallback=row.comparison_scope==='last_center_oscillation_fallback',missing=row.fallback_from?.failed_trend_conditions||row.missing_structure||[];
  const explanation=[...new Set(missing.map(key=>reasons[key]).filter(Boolean))];if(missing.some(key=>!reasons[key]))explanation.push('另有结构条件待核，完整计算结果保留了对应记录');
  const controls=['first','center','second'].map(part=>{const link=lookup(row,part),label=part==='first'?'比较段①':part==='second'?'比较段②':'所依中枢';return '<button class="mini-button" data-divergence-row="'+i+'" data-divergence-part="'+part+'" '+(link?'':'disabled')+'>'+label+'</button>'+(link?'<small>'+esc('来源30分钟 K'+(link.rawStart+1)+'—K'+(link.rawEnd+1))+'</small>':'');}).join('');
  return '<details class="structure-comparison" data-detail-key="divergence-'+esc(row.id||String(i))+'" data-comparison-scope="'+(fallback?'last-center-fallback':row.kind==='trend'?'trend':'consolidation')+'"><summary>'+(fallback?'盘整回退':row.kind==='trend'?'趋势':'盘整')+' · L'+esc(row.level)+' · '+esc(states[row.status]||'待计算')+'</summary>'+(fallback?'<p>趋势背驰条件未齐，围绕最后一个中枢另看入段与离段的力度。</p>':'')+(explanation.length?'<p class="quiet">'+esc(explanation.join('；'))+'。</p>':'')+'<dl><dt>方向</dt><dd>'+(row.direction==='up'?'向上':'向下')+'</dd><dt>均线面积</dt><dd>'+(ma.available?number(ma.areas?.[0])+' → '+number(ma.areas?.[1]):'未完成')+'</dd><dt>MACD面积</dt><dd>'+(aux.available?number(aux.signed_histogram_areas?.[0])+' → '+number(aux.signed_histogram_areas?.[1]):'未完成')+'</dd>'+(row.known_at?.observed_at?'<dt>观察时间</dt><dd>'+esc(when(row.known_at.observed_at,timezone))+'</dd>':'')+(ma.known_at?.observed_at?'<dt>对比时间</dt><dd>'+esc(when(ma.known_at.observed_at,timezone))+'</dd>':'')+'</dl><div class="force-actions">'+controls+'</div>'+(row.kind==='consolidation'?'<p class="quiet">盘整比较不要求价格创新极值，不能据此确认同级趋势背驰或一类点。</p>':'')+(row.consolidation_fallback?.status==='unavailable'?'<p class="quiet">末中枢附近尚无完整、连续的两段可作盘整比较。</p>':'')+'</details>';
 }).join('')+'</details>';
}
// Public edition: one browser-local workspace, with no provider or account service.
let state=null,demos=[],db=null,storageWorks=true,saveTimer,toastTimer,csvDraft=null,projectDraft=null;
let chart=null,chartDataset='',zoom=null,selected=null,filter='center',noteDrafts={},noteDataset='',recoveryReady=false;
let revision=0,currentSnapshot=null,currentResultKey='',latestRequest=null,running=false,inflightKey='',computeTimer,engineError='',traceResult=null,traceBusy=false;
const cache=new Map();let pendingSelection=null,centerLevel=0,centerOverview=false;
let workspaceGeneration=0;
const research={clock:null,open:false,playing:false,timer:null,linked:true,windows:new Map(),panels:new Map(),drill:[],generation:0,prefetch:0,diff:null,diffKey:'',diffGeneration:0,timeWindow:null,windowFrame:null,windowDriver:null,applyingWindow:false,windowSettleTimer:null};
const analyses=new R.ResearchCache({maxEntries:12});
const observationJobs=new Map();
const precomputedSnapshots=new WeakSet();
const ds=()=>state.datasets.find(d=>d.id===state.view.dataset_id)||state.datasets[0];
const plans=new WeakMap();
const plan=()=>observationFor(ds());
const currentStep=()=>{const p=plan();return research.clock?{...R.stepAt(p,research.clock),as_of:research.clock}:p.steps.at(-1)||{count:0,as_of:null};};
const currentKey=()=>analysisKey(ds(),currentStep(),centerLevel);
const baseMatches=d=>state.datasets.filter(x=>x.timeframe==='30m'&&x.instrument_id===d.instrument_id&&x.adjustment===d.adjustment&&['none','forward','backward'].includes(d.adjustment)&&C.priceBasisCompatible(d,x)&&R.compatible(d,x)).sort((a,b)=>b.bars.length-a.bars.length);
function baseDataset(d=ds()){
 if(d.timeframe==='30m')return d;
 const matches=baseMatches(d);return matches.find(x=>x.id===state.view.base_context_id)||matches[0];
}
const inputMeta=d=>({instrument_id:d.instrument_id,timeframe:d.timeframe,timestamp_semantics:d.timestamp_semantics,adjustment:d.adjustment,timezone:d.timezone,...C.sourceContextMetadata(d)});
const payload=()=>{return payloadFor(ds(),currentStep(),centerLevel);};
function structureScope(){return state?.view?.structure_scope||'base30m';}
function payloadFor(d,step,level=0,scope=structureScope()){
 if(!C.supportedTimeframe(d.timeframe))throw new Error('5分钟档案不参与本版计算。');
 const base=baseDataset(d),out={meta:inputMeta(d),bars:d.bars.slice(0,step.count),as_of:step.as_of,structure_scope:scope};
 if(base&&base!==d){
  const bp=C.observationPlan(base),visible=bp.blocked?null:bp.steps.filter(s=>Date.parse(s.as_of)<=Date.parse(step.as_of)).at(-1);
  const count=Number.isInteger(step.base_count)?step.base_count:visible?.count||0;
  if(!bp.blocked&&(count||Number.isInteger(step.base_count)))out.base_context={meta:inputMeta(base),bars:base.bars.slice(0,count),...C.calendarMetadata(base)};
 }
 if(level!==null)out.center_level=level;
 if(scope==='primary_model'||d.timeframe==='30m')Object.assign(out,C.calendarMetadata(d));
 return out;
}
function observationFor(d){
 const base=baseDataset(d),calendar=JSON.stringify(C.calendarMetadata(base||d)),source=JSON.stringify([C.sourceContextMetadata(d),C.sourceContextMetadata(base||d)]),saved=plans.get(d);
 if(!saved||saved.base!==base||saved.calendar!==calendar||saved.source!==source)plans.set(d,{base,calendar,source,value:C.observationPlan(d,base)});
 return plans.get(d).value;
}
function cutoffStep(d,cutoff){return {...R.stepAt(observationFor(d),cutoff),as_of:cutoff};}
function analysisKey(d,step,level=0,scope=structureScope()){
 const base=baseDataset(d),sourceStep=base&&base!==d?R.stepAt(C.observationPlan(base),step.as_of):null;
 return R.stableKey(d,step,'local-0.21.1',{revision,level,scope,calendar:C.calendarMetadata(d),baseCalendar:base?C.calendarMetadata(base):null,base:sourceStep?R.stableKey(base,sourceStep,'local-0.21.1',{revision}):null});
}
function allResearchDatasets(){return state.datasets;}
function legacyViewKey(d){return [d.instrument_id,d.timeframe,d.adjustment,d.timezone,d.synthetic?'synthetic':d.source].join('|');}
function viewKey(d,scope=structureScope()){return scope+'|'+legacyViewKey(d);}
function saveViewMemory(){
 if(!state||!zoom)return;const d=ds(),n=currentStep().count;if(!n)return;
 const a=Math.min(n-1,Math.max(0,Math.floor(zoom.start/100*n))),b=Math.min(n-1,Math.max(a,Math.ceil(zoom.end/100*n)));
 research.windows.set(viewKey(d),{from:new Date(barStart(d,a)).toISOString(),to:new Date(barClose(d,b)).toISOString(),selected,centerLevel,centerOverview,structureScope:structureScope(),mobile_default_bars:innerWidth<=760?50:null});
 while(research.windows.size>60)research.windows.delete(research.windows.keys().next().value);
 saveResearchPreferences();
}
function restoreViewMemory(d){
 const memory=research.windows.get(viewKey(d))||(structureScope()==='base30m'?research.windows.get(legacyViewKey(d)):null),n=currentStep().count;
 if(!memory||!n)return;
 const range=R.spanFor(d,memory.from,memory.to,n);
 if(range){zoom=innerWidth<=760&&memory.mobile_default_bars!==50?C.recentChartRange(n,50):{start:range.start/n*100,end:range.end/n*100};selected=memory.selected;centerLevel=memory.centerLevel;centerOverview=memory.centerOverview;}
}
let researchSaveTimer;
function saveResearchPreferences(){
 clearTimeout(researchSaveTimer);const generation=workspaceGeneration,database=db;
 researchSaveTimer=setTimeout(()=>{if(database&&database===db&&generation===workspaceGeneration&&storageWorks)writeStored('research-view-v1',{clock:research.clock,open:research.open,linked:research.linked,windows:[...research.windows]}).catch(()=>{});},180);
}
async function restoreResearchPreferences(){
 centerLevel=state?.view?.center_level||0;
 const savedClock=state?.view?.visible_as_of;
 research.clock=typeof savedClock==='string'&&Number.isFinite(Date.parse(savedClock))?savedClock:null;
 if(!db||!storageWorks)return;
 const database=db,generation=workspaceGeneration;
 try{const preferences=await getStored('research-view-v1');if(database!==db||generation!==workspaceGeneration||!preferences)return;
  if(preferences.clock===null||typeof preferences.clock==='string'&&Number.isFinite(Date.parse(preferences.clock)))research.clock=preferences.clock;
  research.open=preferences.open===true;research.linked=true;
  for(const row of (Array.isArray(preferences.windows)?preferences.windows:[]).slice(-60)){
   if(!Array.isArray(row)||row.length!==2||typeof row[0]!=='string'||row[0].length>400)continue;const m=row[1];
   if(!m||!Number.isFinite(Date.parse(m.from))||!Number.isFinite(Date.parse(m.to))||Date.parse(m.from)>Date.parse(m.to))continue;
   const selected=m.selected&&Object.keys(KIND).includes(m.selected.kind)&&typeof m.selected.id==='string'?{kind:m.selected.kind,id:m.selected.id.slice(0,600),geometryKey:typeof m.selected.geometryKey==='string'?m.selected.geometryKey.slice(0,600):null}:null;
   research.windows.set(row[0],{from:m.from,to:m.to,selected,centerLevel:m.centerLevel===null?null:Number.isInteger(m.centerLevel)&&m.centerLevel>=0&&m.centerLevel<=12?m.centerLevel:0,centerOverview:m.centerOverview===true,structureScope:m.structureScope==='primary_model'?'primary_model':'base30m'});
  }
  restoreViewMemory(ds());
 }catch{/* Workspace data remains usable if a saved display preference is damaged. */}
}
function stopPlay(){research.playing=false;clearTimeout(research.timer);research.timer=null;if($('replayPlay')){$('replayPlay').textContent='播放';$('replayPlay').setAttribute('aria-pressed','false');}}
function resetResearch(){
 workspaceGeneration++;stopPlay();clearTimeout(researchSaveTimer);analyses.clear();observationJobs.clear();research.generation++;research.prefetch++;research.diffGeneration++;
 selected=null;pendingSelection=null;zoom=null;chartDataset='';chartGeneration++;traceResult=null;traceBusy=false;centerLevel=0;centerOverview=false;
 research.clock=null;research.open=false;research.linked=true;research.windows.clear();research.drill=[];research.diff=null;research.diffKey='';
 if(research.windowFrame!==null)cancelAnimationFrame(research.windowFrame);research.windowFrame=null;research.timeWindow=null;research.windowDriver=null;
 clearTimeout(research.windowSettleTimer);research.windowSettleTimer=null;
 linkedObserver?.disconnect();if(linkedVisibilityFrame)cancelAnimationFrame(linkedVisibilityFrame);linkedVisibilityFrame=null;
 for(const panel of research.panels.values())panel.chart?.destroy();research.panels.clear();if($('linkedCharts')){$('linkedCharts').replaceChildren();$('linkedCharts').setAttribute('aria-busy','false');}
}
async function resetWorkspaceResearch(){
 resetResearch();
 try{await engine.resetSession();return true;}
 catch{toast('新工作区暂未打开：观察记录未能清空，请重启引擎后重试。');return false;}
}
function replayIndex(){return R.stepPosition(plan(),currentStep().count,currentStep().as_of);}
function setReplayIndex(index,keepPlaying=false){
 const p=plan();if(p.blocked||!p.steps.length)return;if(!keepPlaying)stopPlay();saveViewMemory();research.open=true;
 const i=Math.max(0,Math.min(p.steps.length-1,Math.trunc(index))),step=p.steps[i];research.clock=step.as_of;state.view.visible_bar_count=step.count;
 research.prefetch++;research.diffGeneration++;research.diff=null;research.diffKey='';selected=null;traceResult=null;zoom=null;clearChartLoad();
 render();saveResearchPreferences();persistSoon();
}
function moveReplay(delta){setReplayIndex(replayIndex()+delta);}
function latestReplay(){stopPlay();saveViewMemory();research.clock=null;research.diff=null;research.diffKey='';research.prefetch++;zoom=null;clearChartLoad();render();saveResearchPreferences();persistSoon();}
function togglePlay(){
 if(research.playing){stopPlay();return;}const p=plan();if(p.blocked||p.steps.length<2)return;
 research.playing=true;research.open=true;
 if(replayIndex()>=p.steps.length-1){
  const count=currentStep().count,range=chart?.getRange?.()||zoom||C.recentChartRange(count,innerWidth<=760?50:150);
  const firstCount=Math.max(1,Math.min(count-1,Math.floor(range.start*count/100)+1));
  const first=p.steps.findIndex(step=>step.count>=firstCount);
  setReplayIndex(Math.max(0,Math.min(p.steps.length-2,first)),true);
 }else{renderReplay();schedulePlay();}
}
function schedulePlay(){
 clearTimeout(research.timer);if(!research.playing||!result())return;
 if(replayIndex()>=plan().steps.length-1){stopPlay();renderReplay();return;}
 research.timer=setTimeout(()=>setReplayIndex(replayIndex()+1,true),Number($('replaySpeed').value)||650);
}
function renderReplay(){
 if(!state)return;const p=plan(),step=currentStep(),i=replayIndex();
 $('replayPanel').hidden=!research.open;$('replayToggle').setAttribute('aria-expanded',String(research.open));
 $('replaySlider').max=Math.max(0,p.steps.length-1);$('replaySlider').value=Math.max(0,i);$('replaySlider').disabled=!!p.blocked;
 $('replaySlider').setAttribute('aria-valuetext',when(step.as_of,ds().timezone)+' · '+step.count+'根K线');
 $('replayTime').textContent=when(step.as_of,ds().timezone)+' · '+step.count+'根';
 $('replayPrev').disabled=!!p.blocked||i<=0;$('replayNext').disabled=!!p.blocked||i>=p.steps.length-1;$('replayPlay').disabled=!!p.blocked||p.steps.length<2;
 $('replayPlay').textContent=research.playing?'暂停':'播放';$('replayPlay').setAttribute('aria-pressed',String(research.playing));
 $('replayLatest').disabled=!research.clock;
 $('replayBasis').textContent=p.blocked?p.blocked:'播放从当前观察时点继续；在最新位置播放时，从当前可见区间的起点开始。仅显示该时点前已完成的K线，同批到达的K线一起前进。'+(p.arrival_assumed?'缺少实际到达时间时按收盘推定。':'')+(ds().adjustment==='forward'?'使用本批快照的复权价格。':'');
 const names={new:'新增',extended:'延伸',withdrawn:'撤回',revised:'修订'},events=research.diffKey===currentKey()?research.diff?.events||[]:[];
 $('replayChanges').innerHTML=events.length?events.slice(0,18).map((e,i)=>'<button data-change-index="'+i+'">'+names[e.type]+' '+KIND[(e.after||e.before).kind]+'</button>').join('')+(events.length>18?'<span>另有 '+(events.length-18)+' 项变化</span>':''):'<span>'+(research.diffKey===currentKey()?'本观察步暂无结构变化':research.clock&&result()?'正在比较上一观察步…':'拖动时间轴或逐步播放，查看结构如何形成。')+'</span>';
 $('replayChanges').querySelectorAll('[data-change-index]').forEach(button=>button.onclick=()=>{const event=events[Number(button.dataset.changeIndex)];if(event.after)selectElement(event.after);else toast('这项结构在上一观察步出现，当前前缀已不再输出；不将它当作已确认结构。');});
}
function groupsFor(snapshot=result(),d=ds(),step=currentStep()){return Object.fromEntries(Object.keys(KIND).map(kind=>[kind,elements(kind,snapshot,d,step)]));}
async function updateFrameDiff(snapshot,key){
 if(!research.open||!research.clock||research.diffKey===key)return;
 const generation=++research.diffGeneration,d=ds(),level=centerLevel,steps=observationFor(d).steps,i=R.stepPosition({steps},currentStep().count,currentStep().as_of),step=steps[i-1];
 try{const previous=step?.count?await analyses.getOrCompute(analysisKey(d,step,level),()=>engine.run({action:'snapshot',payload:payloadFor(d,step,level)},{observe:false,priority:'background'})):null;
  if(generation!==research.diffGeneration||key!==currentKey())return;
  research.diff=R.diffElements(Object.values(groupsFor(previous,d,step||{count:0})).flat(),Object.values(groupsFor(snapshot)).flat());research.diffKey=key;renderReplay();renderRules();drawChart();
 }catch{if(generation===research.diffGeneration&&key===currentKey()){$('replayChanges').textContent='本帧已计算，前一观察步暂时无法比较。';}}
}
function selectionRelationships(){const item=selectedElement();return item?R.relationships(item,groupsFor(),result()):{relatedIds:[],items:[],evidence:[],rawSpans:[]};}
function selectionTimeSpan(item=selectedElement(),d=ds(),snapshot=result()){
 if(!item)return null;const a=item.start.index,b=item.end.index,base=baseDataset(d),matches=snapshot?.recursive_structure?.source?.matches||[];
 const rows=matches.filter(m=>m.primary_index>=a&&m.primary_index<=b&&m.ohlc_match===true&&m.period_complete===true&&m.partial_initial_week!==true).sort((x,y)=>x.primary_index-y.primary_index);
 if(base&&base!==d&&rows.length===b-a+1&&rows.every((m,i)=>m.primary_index===a+i)&&base.bars[rows[0].base_raw_start]&&base.bars[rows.at(-1).base_raw_end])return {start:barStart(base,rows[0].base_raw_start),end:barClose(base,rows.at(-1).base_raw_end)};
 return {start:barStart(d,a),end:barClose(d,b)};
}
function barClose(d,index){const b=d.bars[index];return b?Date.parse(b.timestamp)+(d.timestamp_semantics==='bar_open'?({'30m':30,'60m':60}[d.timeframe]||0)*60000:0):NaN;}
function barStart(d,index){const b=d.bars[index];return b?Date.parse(b.timestamp)-(d.timestamp_semantics==='bar_close'?({'30m':30,'60m':60}[d.timeframe]||0)*60000:0):NaN;}
function lowerDataset(){const order=C.SUPPORTED_TIMEFRAMES,rank=order.indexOf(ds().timeframe);return Object.values(R.relatedDatasets(ds(),allResearchDatasets())).filter(d=>order.indexOf(d.timeframe)<rank).sort((a,b)=>order.indexOf(b.timeframe)-order.indexOf(a.timeframe))[0];}
function evidenceWhen(value){return C.formatTime(value,{timeZone:ds().timezone,year:'always'});}
function structureRangeText(range){if(!range)return '时间资料待核';const a=evidenceWhen(range.start,ds().timezone),b=evidenceWhen(range.end,ds().timezone);return a===b?a:a+' — '+b;}
function structureDescription(item){return I.describe(item,{snapshot:result(),dataset:ds(),sourceDataset:structureScope()==='primary_model'||ds().timeframe==='30m'?ds():baseDataset(ds()),groups:groupsFor(),observationSteps:observationFor(ds()).steps});}
function relationshipHtml(item){
 const detail=structureDescription(item),rel=selectionRelationships();
 let html='<div class="structure-relations"><h3>结构的组成与依据</h3><p>'+esc(detail.summary)+'</p>';
 if(detail.parts.length)html+='<div class="structure-parts-table-wrap"><table class="structure-parts-table"><thead><tr><th>构成</th><th>K线时间</th><th>价格与状态</th></tr></thead><tbody>'+detail.parts.map(part=>'<tr><td>'+(part.relatedId?'<button class="text-button" data-related-id="'+esc(part.relatedId)+'" data-related-kind="'+esc(part.kind)+'">'+esc(part.label)+' ↗</button>':esc(part.label))+'</td><td>'+esc(structureRangeText(part.range))+(part.knownAt?'<small>'+esc(part.knownLabel||'完成依据可用')+' '+esc(evidenceWhen(part.knownAt,ds().timezone))+'</small>':'')+'</td><td>'+(typeof part.valueText==='string'?esc(part.valueText):typeof part.price==='number'?price(part.price):typeof part.low==='number'&&typeof part.high==='number'?price(part.low)+' — '+price(part.high):'价格资料待核')+(part.status?'<small>'+esc(part.status)+'</small>':'')+'</td></tr>').join('')+'</tbody></table></div>';
 if(detail.checks.length)html+='<ul class="structure-criteria">'+detail.checks.map(row=>'<li data-condition-met="'+String(row.met)+'">'+esc(row.text)+(row.met?'。':'；当前条件仍待核。')+'</li>').join('')+'</ul>';
 for(const message of [...detail.missing,...detail.notes])html+='<p class="quiet">'+esc(message)+'</p>';
 if(rel.missingIds?.length&&!detail.missing.length)html+='<p class="quiet">部分下级来源尚未取得，未按位置相近补造关联。</p>';
 const lower=lowerDataset();if(lower)html+='<button class="text-button" id="drillStructure">在'+periodLabel(lower.timeframe)+'查看该时间范围 →</button>';
 return html+'</div>';
}
function drillSelection(){
 const item=selectedElement(),target=lowerDataset(),span=selectionTimeSpan(item);if(!item||!target||!span)return;
 const cutoff=currentStep().as_of,step=cutoffStep(target,cutoff),range=R.spanFor(target,span.start,span.end,step.count);
 if(!range){toast('这段区间没有已完成且可用的下级K线。');return;}
 saveViewMemory();research.drill.push({id:ds().id,clock:research.clock,zoom:{...zoom},selected:{...selected},centerLevel,centerOverview,label:periodLabel(ds().timeframe)+' '+I.title(item)+' · '+spanText(item)});
 research.clock=cutoff;selectDataset(target.id);zoom={start:range.start/step.count*100,end:range.end/step.count*100};selected=null;renderBreadcrumb();drawChart();renderLinked();saveViewMemory();
}
function renderBreadcrumb(){
 const row=research.drill.at(-1);$('drillBreadcrumb').hidden=!row;if(!row)return;
 $('drillBreadcrumb').innerHTML='<button class="text-button" id="drillBack">← 返回 '+esc(row.label)+'</button><span>当前 '+periodLabel(ds().timeframe)+' · 同一观察时点</span>';
 $('drillBack').onclick=()=>{const saved=research.drill.pop();if(!state.datasets.some(d=>d.id===saved.id)){toast('上级数据已移除。');renderBreadcrumb();return;}selectDataset(saved.id);research.clock=saved.clock;zoom=saved.zoom;selected=saved.selected;centerLevel=saved.centerLevel;centerOverview=saved.centerOverview;render();saveViewMemory();};
}
function syncResearchCursor(d,bar){
 const close=Date.parse(bar.timestamp||new Date(bar.time*1000).toISOString())+(d.timestamp_semantics==='bar_open'?({'30m':30,'60m':60}[d.timeframe]||0)*60000:0);
 const cursor=(target,count)=>{let lo=0,hi=count-1,found=-1;while(lo<=hi){const mid=(lo+hi)>>1;if(barClose(target,mid)<=close){found=mid;lo=mid+1;}else hi=mid-1;}return found<0?null:target.bars[found].timestamp;};
 if(d.id!==ds().id)chart?.setCursor(cursor(ds(),currentStep().count));
 for(const panel of research.panels.values())if(panel.dataset&&panel.dataset.id!==d.id)panel.chart?.setCursor(cursor(panel.dataset,panel.step.count));
}
function applyLinkedTimeWindow(driver=null){
 const window=research.timeWindow;
 if(!research.linked||!window||Date.parse(window.asOf)!==Date.parse(currentStep().as_of)||!R.compatible(window.dataset,ds()))return;
 const label=C.formatRange(window.from,window.to,{timeZone:ds().timezone});
 $('linkedTimeWindow').textContent='联动时间窗：'+label+' · 缩放或平移任意图，同步其余周期';
 research.applyingWindow=true;
 try{for(const panel of research.panels.values()){
  if(!panel.chart||!panel.dataset||Date.parse(panel.step?.as_of)!==Date.parse(window.asOf)||!R.compatible(window.dataset,panel.dataset)||!['ready','window-empty'].includes(panel.node.dataset.state))continue;
  const area=panel.node.querySelector('[data-linked-chart]'),empty=panel.node.querySelector('[data-linked-empty]'),counter=panel.node.querySelector('[data-linked-count]');
  counter.title='';
  const projection=R.rangeForTimeWindow(panel.dataset,window,panel.step.count);
  panel.node.dataset.windowFrom=window.from;panel.node.dataset.windowTo=window.to;
  panel.node.dataset.visibleCount=projection?String(projection.count):'';
  area.hidden=false;area.style.visibility=projection?.count?'':'hidden';
  empty.hidden=!!projection?.count;
  if(!projection?.count){
   const name=({'1w':'周K','1d':'日K','60m':'60分钟K线','30m':'30分钟K线'})[panel.dataset.timeframe];empty.dataset.windowEmpty='true';empty.textContent=projection?'此时间窗内没有已完成的'+name+'。可在其他周期缩小，扩大时间窗。':'该周期的时间范围暂不能核实';
   counter.textContent=projection?'可见0 / '+panel.step.count+'根':'时间范围待核';panel.node.dataset.state='window-empty';continue;
  }
  delete empty.dataset.windowEmpty;panel.node.dataset.state='ready';
  const whole=projection.partial&&['1w','1d'].includes(panel.dataset.timeframe)?' · 整'+(panel.dataset.timeframe==='1w'?'周':'日')+'参照':'';
  counter.textContent='可见'+projection.count+' / '+panel.step.count+'根'+whole+(projection.limited?' · 覆盖不全':'');
  counter.title='联动时间窗 '+label+'；数据截止 '+when(barClose(panel.dataset,panel.step.count-1),panel.dataset.timezone)+(whole?'。边界K线包含整周期数据，不是所选分钟单独生成的K线。':'');
  if(panel!==driver){panel.chart.setTimeWindow(window);panel.range=projection.range;}
 }}finally{research.applyingWindow=false;}
}
function syncLinkedTimeWindow(panel,window,{dragging=false}={}){
 if(!research.linked||research.applyingWindow||!panel.dataset||Date.parse(panel.step?.as_of)!==Date.parse(currentStep().as_of)||!R.compatible(panel.dataset,ds()))return;
 research.timeWindow={...window,dataset:panel.dataset,asOf:panel.step.as_of};research.windowDriver=panel;
 $('linkedCharts').setAttribute('aria-busy','true');clearTimeout(research.windowSettleTimer);
 if(!dragging)research.windowSettleTimer=setTimeout(()=>{
  research.windowSettleTimer=null;
  if(research.windowFrame!==null){cancelAnimationFrame(research.windowFrame);research.windowFrame=null;research.windowDriver=null;}
  const settled=research.timeWindow;applyLinkedTimeWindow();
  requestAnimationFrame(()=>requestAnimationFrame(()=>{if(research.timeWindow===settled)$('linkedCharts').setAttribute('aria-busy','false');}));
 },160);
 if(research.windowFrame!==null)return;
 research.windowFrame=requestAnimationFrame(()=>{research.windowFrame=null;const driver=research.windowDriver;research.windowDriver=null;applyLinkedTimeWindow(driver);});
}
let linkedResizeFrame=null;
window.addEventListener('resize',()=>{
 if(linkedResizeFrame!==null)cancelAnimationFrame(linkedResizeFrame);
 linkedResizeFrame=requestAnimationFrame(()=>{linkedResizeFrame=requestAnimationFrame(()=>{linkedResizeFrame=null;applyLinkedTimeWindow();});});
});
let linkedObserver, linkedVisibilityFrame;
function watchLinkedCard(panel){
 if(typeof IntersectionObserver!=='function'){panel.near=true;return;}
 if(!linkedObserver)linkedObserver=new IntersectionObserver(entries=>{
  let entered=false;
  for(const entry of entries){
   const slot=research.panels.get(entry.target.dataset.linkedPeriod);
   if(!slot||slot.node!==entry.target)continue;
   if(entry.isIntersecting&&!slot.near)entered=true;
   slot.near=entry.isIntersecting;
  }
  if(entered&&!linkedVisibilityFrame)linkedVisibilityFrame=requestAnimationFrame(()=>{
   linkedVisibilityFrame=null;
   if($('view-workbench').classList.contains('active'))void renderLinked();
  });
 },{rootMargin:'100px 0px'});
 linkedObserver.observe(panel.node);
}
async function renderLinked(){
 if(!state||!$('view-workbench').classList.contains('active'))return;research.linked=true;$('linkedPanel').hidden=false;
 if(!result()){
  research.generation++;
  for(const panel of research.panels.values()){panel.node.dataset.state='loading';panel.node.querySelector('[data-linked-chart]').hidden=true;const empty=panel.node.querySelector('[data-linked-empty]');empty.hidden=false;empty.textContent='主图就绪后载入此周期';const counter=panel.node.querySelector('[data-linked-count]');counter.textContent='';counter.title='';}
  return;
 }
 const generation=++research.generation,d=ds(),cutoff=currentStep().as_of,related=R.relatedDatasets(d,allResearchDatasets()),desired=['1w','1d','60m','30m'];
 if(!research.timeWindow||Date.parse(research.timeWindow.asOf)!==Date.parse(cutoff)||!R.compatible(research.timeWindow.dataset,d)){
  const window=R.timeWindowForRange(d,chartDataset===d.id&&chart?.getRange?.()||zoom||C.recentChartRange(currentStep().count,innerWidth<=760?50:150),currentStep().count);
  research.timeWindow=window?{...window,dataset:d,asOf:cutoff}:null;
 }
 $('linkedClock').textContent='截至 '+when(cutoff,d.timezone);
 for(const period of desired){
  let panel=research.panels.get(period);
  if(!panel){const node=document.createElement('article');node.className='linked-card';node.dataset.linkedPeriod=period;node.innerHTML='<div class="linked-card-heading"><strong>'+periodLabel(period)+'</strong><span class="quiet" data-linked-count></span></div><div class="linked-chart" data-linked-chart tabindex="0" aria-label="'+periodLabel(period)+'联动图"></div><div class="linked-empty" data-linked-empty></div>';node.querySelector('[data-linked-empty]').addEventListener('wheel',event=>{if(event.cancelable)event.preventDefault();},{passive:false});$('linkedCharts').append(node);panel={node,chart:null,dataset:null,snapshot:null,step:null,range:null,near:false};research.panels.set(period,panel);watchLinkedCard(panel);}
  panel.node.style.order=desired.indexOf(period);
  if(Date.parse(panel.step?.as_of)!==Date.parse(cutoff)||!panel.dataset||!R.compatible(panel.dataset,d)){panel.node.dataset.state='loading';panel.node.querySelector('[data-linked-chart]').hidden=true;const empty=panel.node.querySelector('[data-linked-empty]');delete empty.dataset.windowEmpty;empty.hidden=false;empty.textContent='正在对齐当前观察时点…';}
 }
 for(const period of desired){
  const panel=research.panels.get(period),area=panel.node.querySelector('[data-linked-chart]'),empty=panel.node.querySelector('[data-linked-empty]'),counter=panel.node.querySelector('[data-linked-count]');
  if(!panel.near){
   if(panel.node.dataset.state!=='ready'){panel.node.dataset.state='deferred';area.hidden=true;empty.hidden=false;empty.textContent='滚动至此时载入联动图';}
   continue;
  }
  panel.node.dataset.state='loading';empty.hidden=false;empty.textContent='正在读取并计算…';delete empty.dataset.windowEmpty;area.style.visibility='';counter.textContent='';counter.title='';
  try{
   let target=related[period],prepared=null;const modelLevel=structureScope()==='primary_model'&&period!==d.timeframe?0:centerLevel;
   if(!target&&d.market&&window.ChanMarket?.preview){prepared=await window.ChanMarket.preview(d.instrument_id,period,cutoff,modelLevel,structureScope());target=prepared.dataset;}
   if(generation!==research.generation||!research.linked||cutoff!==currentStep().as_of)return;
   if(!target)throw new Error('缺少兼容的'+periodLabel(period)+'数据');
   const step=prepared?{count:prepared.snapshot.closed_bar_count,as_of:prepared.snapshot.as_of}:cutoffStep(target,cutoff);
   if(!step.count)throw new Error('当前时点尚无完整K线');
   if(panel.dataset?.id!==target.id)panel.range=null;panel.dataset=target;panel.step=step;
   const key=analysisKey(target,step,modelLevel),snapshot=prepared?.snapshot||await analyses.getOrCompute(key,()=>engine.run({action:'snapshot',payload:payloadFor(target,step,modelLevel)},{observe:false,priority:'background'}));
   if(generation!==research.generation||!research.linked)return;
   panel.snapshot=snapshot;cache.set(key,snapshot);while(cache.size>12)cache.delete(cache.keys().next().value);
   area.hidden=false;empty.hidden=true;
   if(!panel.chart){panel.chartPromise??=window.ChanChart.create(area,{onCrosshair:bar=>syncResearchCursor(panel.dataset,bar),onRange:range=>{panel.range=range;},onTimeRange:(window,gesture)=>syncLinkedTimeWindow(panel,window,gesture),onSelect:()=>window.ChanApp?.selectPeriod(period),onSignal:(id,position)=>{const row=panel.snapshot?.pattern_analysis?.patterns?.find(value=>value.id===id);if(row)terms.showSignal(row,panel.snapshot,{...position,chartTimeframe:period,timeZone:panel.dataset.timezone});},onDivergence:(id,position)=>{const row=panel.snapshot?.pattern_analysis?.divergences?.find(value=>value.id===id);terms.showEvidence(window.ChanSignalExplanation?.divergence(row,panel.snapshot,{timeZone:panel.dataset.timezone}),{...position,sourceSnapshot:panel.snapshot,chartTimeframe:period,timeZone:panel.dataset.timezone});}});panel.chart=await panel.chartPromise;}
   if(generation!==research.generation||!research.linked)return;
   const view=panel.range||C.recentChartRange(step.count,innerWidth<=760?50:100);
   panel.chart.set({dataset:target,visible:target.bars.slice(0,step.count),asOf:step.as_of,layers:state.view.layers,elements:groupsFor(snapshot,target,step),selected:null,range:view});
   const product=window.ChanApp?.context();if(product?.indicators)panel.chart.setIndicators(product.indicators);if(product?.visual)panel.chart.setVisual(product.visual,snapshot);
   panel.range=view;counter.textContent=step.count+'根 · '+when(barClose(target,step.count-1),target.timezone);empty.hidden=true;panel.node.dataset.state='ready';panel.node.dataset.asOf=step.as_of;panel.node.dataset.count=step.count;applyLinkedTimeWindow();
  }catch(error){if(generation!==research.generation)return;window.ChanTelemetry?.report(error,{module:'multicycle'});area.hidden=true;empty.hidden=false;empty.textContent='该周期暂不可用：'+error.message;counter.textContent='';panel.node.dataset.state='error';}
 }
}
let prefetchTimer;
function prefetchNearby(){
 clearTimeout(prefetchTimer);if(research.linked||research.playing||!state||!result())return;
 const generation=++research.prefetch,d=ds(),cutoff=currentStep().as_of,related=Object.values(R.relatedDatasets(d,allResearchDatasets())).filter(x=>x.id!==d.id);
 prefetchTimer=setTimeout(async()=>{for(const target of related){if(generation!==research.prefetch||research.linked||research.playing||latestRequest||running)return;const step=cutoffStep(target,cutoff);if(!step.count||observationFor(target).blocked)continue;const key=analysisKey(target,step,0);try{const snapshot=await analyses.getOrCompute(key,()=>engine.run({action:'snapshot',payload:payloadFor(target,step,0)},{observe:false}));if(generation!==research.prefetch)return;cache.set(key,snapshot);while(cache.size>12)cache.delete(cache.keys().next().value);}catch{/* A prefetch failure cannot replace the selected chart. */}}},300);
}
$('replayToggle').onclick=()=>{research.open=!research.open;if(!research.open)stopPlay();renderReplay();if(research.open&&result())updateFrameDiff(result(),currentKey());saveResearchPreferences();};
$('replayPrev').onclick=()=>moveReplay(-1);$('replayNext').onclick=()=>moveReplay(1);$('replayPlay').onclick=togglePlay;$('replayLatest').onclick=latestReplay;
$('replaySlider').oninput=()=>setReplayIndex(Number($('replaySlider').value));$('replaySpeed').onchange=()=>schedulePlay();
function showLinkedCharts(){
 void renderLinked();
 $('linkedPanel').scrollIntoView({block:'start',behavior:'instant'});
}
$('linkedToggle').onclick=showLinkedCharts;
let chartLoad=null,chartLoadTimer=null,chartDrawnKey='',chartBarsKey='';
const chartPaint=()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
const startupStages=new Set();
function reportStartupStage(stage,outcome='success'){
 if(!window.ChanTelemetry?.performance||startupStages.has(stage))return;
 startupStages.add(stage);
 window.ChanTelemetry.performance(stage,{durationMs:performance.now(),outcome});
}

function clearChartLoad(){
 clearInterval(chartLoadTimer);chartLoadTimer=null;chartLoad=null;
 $('chartLoading').hidden=true;$('chart').removeAttribute('aria-busy');$('chart').inert=false;$('chartStage').classList.remove('is-loading');notifyProduct();
}
function renderChartLoad(){
 const load=chartLoad;if(!load)return;
 const index=['data','compute','draw'].indexOf(load.phase),failed=!!load.error;
 const preview=load.key===chartBarsKey&&load.phase!=='data';
 $('chartLoading').hidden=false;$('chartLoading').dataset.preview=String(preview);$('chartLoading').dataset.phase=load.phase;$('chartLoading').dataset.state=failed?'error':'loading';
 $('chartStage').classList.add('is-loading');$('chart').setAttribute('aria-busy',String(!failed));$('chart').inert=!preview;
 $('chartLoadTarget').textContent=load.target;
 $('chartLoadTitle').textContent=failed?{data:'行情获取未完成',compute:'缠论结构计算未完成',draw:'图表绘制未完成'}[load.phase]:{data:'正在加载K线',compute:'正在计算缠论结构',draw:'正在绘制图表'}[load.phase];
 $('chartLoadMessage').textContent=load.error||load.message;
 $('chartLoadSteps').querySelectorAll('li').forEach((item,i)=>{
  const skipped=i===1&&load.blocked;
  item.dataset.state=skipped?'skipped':i<index?'done':i===index?(failed?'error':'active'):'waiting';
  if(i===index)item.setAttribute('aria-current','step');else item.removeAttribute('aria-current');
  item.querySelector('span').textContent=skipped?'—':i<index?'✓':String(i+1);
  item.querySelector('b').textContent=skipped?'结构待确认':['加载K线','计算缠论','绘制图表'][i];
 });
 $('chartLoadActions').hidden=!failed;$('chartLoadRetry').textContent={data:'重新获取',compute:'重试计算',draw:'重试绘制'}[load.phase];
 updateChartLoadTime();
}
function updateChartLoadTime(){if(chartLoad)$('chartLoadTime').textContent='已用时 '+Math.floor((Date.now()-chartLoad.startedAt)/1000)+' 秒'+(chartLoad.error?' · 未完成':'');}
function startChartLoad(options){
 clearChartLoad();clearTimeout(toastTimer);$('toast').hidden=true;chartLoad={startedAt:Date.now(),...options};renderChartLoad();chartLoadTimer=setInterval(updateChartLoadTime,1000);return chartLoad;
}
function setChartLoad(load,phase,message){if(chartLoad!==load||load.error)return;load.phase=phase;load.message=message;renderChartLoad();}
function failChartLoad(load,phase,message,retry){
 if(!load||chartLoad!==load)return;
 window.dispatchEvent(new CustomEvent('chan-workbench-chart-failed',{detail:{phase,key:load.key}}));
 if(state&&ds().market&&!ds().synthetic){
  if(phase==='data'||phase==='draw'&&load.key!==chartBarsKey)reportStartupStage('first_bars','failure');
  reportStartupStage('structure_complete','failure');
 }
 clearInterval(chartLoadTimer);load.phase=phase;load.error=message;load.retry=retry;renderChartLoad();
}
function computeChartLoad(key){
 if(chartLoad?.phase==='data'||chartLoad?.error)return;
 const d=ds();if(!chartLoad||chartLoad.key!==key)startChartLoad({key,phase:'compute',target:d.display_name+' · '+d.instrument_id+' · '+periodLabel(d.timeframe)});
 setChartLoad(chartLoad,'compute',!engine.ready?'正在准备计算…':running&&inflightKey!==key?'正在切换图表…':'正在计算 '+currentStep().count.toLocaleString('zh-CN')+' 根K线…');
}
function drawingChartLoad(key){
 if(chartLoad?.phase==='data'||chartLoad?.error)return null;
 const d=ds();if(!chartLoad&&chartDrawnKey!==key)startChartLoad({key,phase:'draw',blocked:!!plan().blocked,target:d.display_name+' · '+d.instrument_id+' · '+periodLabel(d.timeframe)});
 if(chartLoad?.key!==key)return null;
 setChartLoad(chartLoad,'draw',plan().blocked?'正在绘制K线…':'正在绘制图表…');return chartLoad;
}
$('chartLoadRetry').onclick=()=>chartLoad?.retry?.();
$('chartLoadDismiss').onclick=()=>{clearChartLoad();$('chart').focus({preventScroll:true});};
function toast(message){$('toast').textContent=message;$('toast').hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>$('toast').hidden=true,4000);}
function download(content,type,name){const url=URL.createObjectURL(new Blob([content],{type})),a=document.createElement('a');a.href=url;a.download=name;document.body.append(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1500);}
function openDb(){return new Promise((resolve,reject)=>{const req=indexedDB.open(window.ChanAccount?.workspaceName||'chanlun-engine-public-v1',1);req.onupgradeneeded=()=>req.result.createObjectStore('workspace');req.onsuccess=()=>resolve(req.result);req.onerror=()=>reject(req.error);req.onblocked=()=>reject(new Error('存储被其他页面占用'));});}
function getStored(key){return new Promise((resolve,reject)=>{const req=db.transaction('workspace','readonly').objectStore('workspace').get(key);req.onsuccess=()=>resolve(req.result);req.onerror=()=>reject(req.error);});}
function writeStored(key,value){return writeStoredBatch([[key,value]]);}
function writeStoredBatch(entries){return new Promise((resolve,reject)=>{if(!db)throw new Error('本机存储尚未就绪。');const tx=db.transaction('workspace','readwrite'),store=tx.objectStore('workspace');for(const [key,value]of entries)store.put(value,key);tx.oncomplete=()=>resolve();tx.onerror=()=>reject(tx.error);tx.onabort=()=>reject(tx.error);});}
function storageFailed(error){window.ChanTelemetry?.report(error instanceof Error?error:new Error('本机保存失败'),{module:'data'});storageWorks=false;$('storageStatus').textContent='仅临时使用';$('storageWarning').hidden=false;$('storageWarning').textContent='保存失败，请导出备份。';}
async function persist(){
 if(!db||!storageWorks)return;
 try{await writeStoredBatch([['current',structuredClone(state)],['research-view-v1',{clock:research.clock,open:research.open,linked:research.linked,windows:[...research.windows]}]]);$('storageStatus').textContent='已保存到本机';}catch{storageFailed();}
}
function persistSoon(){clearTimeout(saveTimer);saveTimer=setTimeout(persist,180);}
async function checkpoint(){if(!db||!storageWorks){toast('无法保存恢复副本，请先导出当前项目。');return false;}try{await window.ChanExperience.ready;const full=window.ChanWorkspace.createEnvelope(projectForExport());await writeStoredBatch([['recovery-before-change',full.project],['recovery-workspace-v2',full]]);recoveryReady=true;return true;}catch(e){toast('完整恢复副本未能保存，当前工作区未改变：'+e.message);return false;}}

function setMobileActive(tab){document.querySelectorAll('[data-mobile]').forEach(b=>{const active=b.dataset.mobile===tab;b.classList.toggle('active',active);if(active)b.setAttribute('aria-current','page');else b.removeAttribute('aria-current');});}
function openInspector(tab){if(tab==='watch'){closeLibrary();go('watch');return;}document.body.classList.add('product-inspector-open');switchInspector(tab);if(innerWidth<=760){$('rightSidebar').classList.add('open');$('libraryBackdrop').hidden=false;}setMobileActive(tab);}
function openLibrary(){closeLibrary();go('settings');requestAnimationFrame(()=>{const panel=$('productDataManagement');const section=panel?.closest('.native-setting-section');if(section)section.open=true;const rows=$('productLoadedData');if(rows){rows.open=true;rows.scrollIntoView({block:'nearest'});}});}
function closeLibrary(){document.body.classList.remove('product-inspector-open');$('rightSidebar').classList.remove('open');$('libraryBackdrop').hidden=true;setMobileActive('chart');}
function closeToolMenus(except){document.querySelectorAll('.tool-menu,.data-info').forEach(menu=>{if(menu!==except)menu.open=false;});}
let lastProductRoute=null;
function go(route){if(route==='learn')route='settings/learn';if(location.hash!=='#'+route)location.hash=route;else showRoute();}
function showRoute(){if(!state)return;terms.close();const requested=location.hash.slice(1).split('?')[0],route=requested==='radar'?'analysis':['learn','settings/learn'].includes(requested)?'learn':['analysis','watch','workbench','settings','import','project'].includes(requested)?requested:'workbench';const canonical=route==='learn'?'settings/learn':route;if(requested!==canonical)history.replaceState(history.state,'','#'+canonical);if(route!=='workbench'){stopPlay();clearChartLoad();}document.querySelectorAll('.view').forEach(v=>v.classList.toggle('active',v.id==='view-'+route));document.querySelectorAll('[data-route]').forEach(a=>a.classList.toggle('active',a.dataset.route===route));closeToolMenus();if(route!=='workbench'){closeLibrary();setMobileActive(route==='project'?'project':'');}else if(!$('rightSidebar').classList.contains('open'))setMobileActive('chart');if(route==='workbench')render();if(route==='project')renderProject();if(lastProductRoute!==route){lastProductRoute=route;requestAnimationFrame(()=>window.scrollTo({top:0,behavior:'instant'}));}notifyProduct();}
function switchInspector(tab){tab=tab==='notes'?'notes':'rules';state.view.selected_tab=tab;if($('rightSidebar').classList.contains('open'))setMobileActive(tab);document.querySelectorAll('[data-inspector]').forEach(b=>b.setAttribute('aria-selected',String(b.dataset.inspector===tab)));$('rulesPanel').hidden=tab!=='rules';$('notesPanel').hidden=tab!=='notes';$('libraryPanel').hidden=true;persistSoon();}
function invalidateEngine(){revision++;analyses.clear();research.prefetch++;research.diffGeneration++;research.diff=null;research.diffKey='';cache.clear();currentSnapshot=null;currentResultKey='';latestRequest=null;selected=null;traceResult=null;traceBusy=false;engineError='';}
function normalizeView(){let d=ds();if(!C.supportedTimeframe(d.timeframe))d=state.datasets.find(x=>C.supportedTimeframe(x.timeframe)&&x.instrument_id===d.instrument_id)||state.datasets.find(x=>C.supportedTimeframe(x.timeframe))||d;state.view.dataset_id=d.id;const step=currentStep();state.view.visible_bar_count=step.count;state.view.visible_as_of=step.as_of;}
function selectDataset(id,count){
 const requested=state.datasets.find(d=>d.id===id);if(!requested||!C.supportedTimeframe(requested.timeframe)){toast('请选择30分钟及以上的数据。');return;}
 clearChartLoad();saveViewMemory();stopPlay();research.prefetch++;research.generation++;research.diffGeneration++;research.diff=null;research.diffKey='';
 if(!R.compatible(ds(),requested)||C.observationPlan(requested).blocked)research.clock=null;
 pendingSelection=null;state.view.dataset_id=id;state.view.center_level=0;centerLevel=0;centerOverview=false;
 const d=ds();state.view.visible_bar_count=d.bars.length;normalizeView();selected=null;traceResult=null;zoom=null;restoreViewMemory(d);renderSettings();render();persistSoon();closeLibrary();go('workbench');
}
function setStep(index){setReplayIndex(index);}
function renderLibrary(){renderWatchlist();const q=$('librarySearch').value.trim().toLowerCase(),items=state.datasets.filter(d=>C.supportedTimeframe(d.timeframe)&&(d.display_name+' '+d.instrument_id).toLowerCase().includes(q));$('libraryList').innerHTML=items.length?items.map(d=>'<button class="dataset-row '+(d.id===ds().id?'active':'')+'" data-dataset="'+esc(d.id)+'"><span class="row-kind">'+(d.synthetic?'示例':'导入')+'</span><strong>'+esc(d.display_name)+'</strong><small>'+esc(d.instrument_id)+' · '+periodLabel(d.timeframe)+' · '+d.bars.length+'根</small></button>').join(''):'<div class="empty-list">没有匹配的数据。可导入自己的历史数据。</div>';$('libraryList').querySelectorAll('button').forEach(b=>b.onclick=()=>selectDataset(b.dataset.dataset));}
function renderChartPrice(){if(!state)return;const bars=ds().bars,n=currentStep().count,last=bars[n-1],previous=bars[n-2];$('chartPrice').innerHTML=last?'<strong>'+price(last.close)+'</strong>'+(previous&&previous.close?'<small>较上一根 '+((last.close-previous.close)/Math.abs(previous.close)*100>=0?'+':'')+((last.close-previous.close)/Math.abs(previous.close)*100).toFixed(2)+'%</small>':''):'暂无K线';}
function renderControls(){
 const d=ds(),v=state.view,p=plan(),step=currentStep();
 $('datasetKicker').textContent=(research.clock?'回放中 · ':'')+(d.synthetic?'示例数据':'导入数据');$('securityCode').textContent=d.synthetic?'':d.instrument_id;$('datasetName').textContent=d.display_name;
 const last=step.count?d.bars[step.count-1]:null,previous=step.count>1?d.bars[step.count-2]:null;
 renderChartPrice();
 $('datasetMeta').textContent=d.instrument_id+'　·　'+periodLabel(d.timeframe)+'　·　'+d.timezone+'　·　'+d.bars.length+'根　·　复权：'+adjustmentLabel(d.adjustment);
 const related=Object.values(R.relatedDatasets(d,allResearchDatasets()));
 $('periodControls').innerHTML=['1w','1d','60m','30m'].map(period=>{const found=related.find(x=>x.timeframe===period);return '<button class="mini-button '+(d.timeframe===period?'selected':!found?'unavailable':'')+'" data-period="'+period+'" aria-pressed="'+(d.timeframe===period)+'">'+periodLabel(period)+(found?'':' · 缺数据')+'</button>';}).join('');
 $('periodControls').innerHTML+=terms.help('timeframe');
 $('periodControls').querySelectorAll('[data-period]').forEach(b=>b.onclick=()=>{if(b.dataset.period===d.timeframe)return;const found=related.find(x=>x.timeframe===b.dataset.period);if(found)selectDataset(found.id);else toast('请导入同来源、同复权的'+periodLabel(b.dataset.period)+'数据，并在数据设置中声明一致的来源。');});
 $('layerControls').innerHTML=Object.entries(KIND).map(([kind,name])=>'<div class="layer-option"><button class="mini-button '+(v.layers.includes(kind)?'selected':'')+'" data-layer="'+kind+'" aria-pressed="'+v.layers.includes(kind)+'" '+(p.blocked?'disabled':'')+'>'+name+'</button>'+terms.help(kind)+'</div>').join('');
 $('layerControls').querySelectorAll('[data-layer]').forEach(b=>b.onclick=()=>{v.layers=v.layers.includes(b.dataset.layer)?v.layers.filter(x=>x!==b.dataset.layer):v.layers.concat(b.dataset.layer);renderControls();drawChart();persistSoon();});
 $('chartTitle').textContent=p.archived?'5分钟归档数据':p.blocked?'K线预览':periodLabel(d.timeframe)+'K线与结构';
 $('sourceCaption').textContent=d.synthetic?'示例数据':'CSV导入';
}
function renderSettings(){const d=ds();if(!C.supportedTimeframe(d.timeframe)){$('datasetSettings').innerHTML='<p>5分钟数据已归档。</p>';return;}$('datasetSettings').innerHTML='<div class="form-grid"><label class="field">显示名称<input id="editName" maxlength="60" value="'+esc(d.display_name)+'"></label><label class="field">K线时间<select id="editSemantics">'+['bar_close','bar_open','unknown'].map(s=>'<option value="'+s+'" '+(s===d.timestamp_semantics?'selected':'')+'>'+semanticsLabel(s)+'</option>').join('')+'</select></label><label class="field">复权方式<select id="editAdjustment">'+['none','forward','backward','unknown'].map(s=>'<option value="'+s+'" '+(s===d.adjustment?'selected':'')+'>'+adjustmentLabel(s)+'</option>').join('')+'</select></label><label class="field">数据来源<input id="editSource" maxlength="200" value="'+esc(d.source)+'"></label></div><div class="data-actions"><button class="button" id="saveDatasetSettings">保存设置</button><button class="text-button" id="downloadCsv">导出CSV</button></div>';
 $('downloadCsv').onclick=()=>download(C.csvForDataset(ds()),'text/csv;charset=utf-8',ds().instrument_id.replace(/[^\w-]/g,'_')+'-history.csv');
 $('saveDatasetSettings').onclick=async()=>{const original=ds(),name=$('editName').value.trim();if(!name){toast('请填写名称。');return;}const updated={...original,display_name:name,source:$('editSource').value.trim()||'未说明',timestamp_semantics:$('editSemantics').value,adjustment:$('editAdjustment').value};try{C.observationPlan(updated);}catch(e){toast(e.message);return;}if(updated.timestamp_semantics!==original.timestamp_semantics||updated.adjustment!==original.adjustment){if(state.datasets.length>=30||state.datasets.reduce((s,d)=>s+d.bars.length,0)+updated.bars.length>C.MAX_PROJECT_BARS){toast('数据数量已达上限，请先备份并移除不需要的数据。');return;}updated.id=uid('version');updated.display_name=name.slice(0,50)+' · 新版本';updated.synthetic=false;state.datasets.push(updated);selectDataset(updated.id);toast('已另存一份数据。');}else{state.datasets[state.datasets.indexOf(original)]=updated;renderSettings();render();toast('设置已保存。');}await persist();};
}
const engine=new window.LocalEngine((status,message)=>{
 $('workbenchStatus').textContent=status==='ready'?'引擎就绪':status==='error'?'计算未完成':'正在准备引擎…';$('workbenchStatus').dataset.state=status;
 $('engineStatus').textContent=status==='ready'?'引擎就绪':status==='error'?'计算未完成':'正在准备引擎…';document.querySelector('.product-strip').dataset.state=status;$('retryEngine').hidden=status!=='error';
 if(status==='error'&&(!currentSnapshot||!precomputedSnapshots.has(currentSnapshot)||!state||currentResultKey!==currentKey())){engineError=message;cache.clear();currentSnapshot=null;currentResultKey='';selected=null;if(state)drawChart();}if(status==='ready')engineError='';if(state){renderRules();if(chartLoad?.phase==='compute'&&!chartLoad.error)computeChartLoad(currentKey());}
},{autoStart:false});
async function reusableSnapshot(job){
 const persist=job.reuse&&window.ChanWorkbenchCache;
 const lookup=persist?await persist.lookup(job.request.payload,job.admitted===true):null;
 if(lookup?.hit){
  precomputedSnapshots.add(lookup.hit.snapshot);
  performance.mark?.('chanlun:structure:'+lookup.hit.source);
  return lookup.hit.snapshot;
 }
 const result=await engine.run(job.request);
 if(lookup)void lookup.save(result);
 return result;
}
function ensureCurrentObservation(snapshot,key){
 if(!snapshot||key!==currentKey())return Promise.resolve();
 if(engine.audit?.input_sha256===snapshot.input_sha256)return Promise.resolve();
 if(observationJobs.has(key))return observationJobs.get(key);
 const scope=workspaceGeneration,version=revision,request=payload();
 const job=engine.run({action:'snapshot',payload:request}).then(observed=>{
  if(scope!==workspaceGeneration||version!==revision||key!==currentKey())return;
  if(observed.input_sha256!==snapshot.input_sha256)throw new Error('缓存与当前观察输入不一致，请重新计算。');
  renderRules();
 }).finally(()=>{if(observationJobs.get(key)===job)observationJobs.delete(key);});
 observationJobs.set(key,job);return job;
}
function acceptSnapshot(snapshot,key){
 if(snapshot.runtime_guard?.status==='FAIL')throw new Error('运行时证据检查失败，已停止显示结构。');
 if(centerOverview&&Number.isInteger(snapshot.recursive_structure?.center_level)){
  const level=C.overviewCenterLevel(snapshot.recursive_structure);
  if(level!==snapshot.recursive_structure.center_level){
   centerLevel=level;
   if(chartLoad?.key===key)chartLoad.key=currentKey();
   scheduleCompute();return;
  }
 }
 const scope=workspaceGeneration,version=revision;
 currentSnapshot=snapshot;currentResultKey=key;engineError='';applyPendingSelection();renderRules();drawChart();renderReplay();if(!precomputedSnapshots.has(snapshot))ensureCurrentObservation(snapshot,key).catch(error=>{if(scope===workspaceGeneration&&version===revision&&key===currentKey())toast('图表已显示，观察记录未完成：'+error.message);});updateFrameDiff(snapshot,key);renderLinked();schedulePlay();prefetchNearby();
}
function scheduleCompute(){
 if(!state)return;const p=plan(),key=currentKey();
 if(p.blocked||!currentStep().count){currentSnapshot=null;currentResultKey='';latestRequest=null;renderRules();drawChart();return;}
 if(cache.has(key)){acceptSnapshot(cache.get(key),key);return;}
 if(currentResultKey===key)return;
 if(inflightKey===key){latestRequest=null;computeChartLoad(key);renderRules();return;}
 if(latestRequest?.key===key)return;
 currentSnapshot=null;currentResultKey='';engineError='';const reuse=research.clock===null&&!research.open&&structureScope()==='primary_model'&&centerLevel===0&&currentStep().count>0;latestRequest={key,scope:workspaceGeneration,version:revision,reuse,request:{action:'snapshot',payload:payload()}};computeChartLoad(key);renderRules();
 clearTimeout(computeTimer);computeTimer=setTimeout(pump,35);
}
async function pump(){
 if(running||!latestRequest)return;const job=latestRequest;latestRequest=null;running=true;inflightKey=job.key;if(job.key===currentKey())computeChartLoad(job.key);
 try{const result=await analyses.getOrCompute(job.key,()=>job.reuse?reusableSnapshot(job):engine.run(job.request));if(job.scope!==workspaceGeneration||job.version!==revision)return;if(result.runtime_guard?.status==='FAIL')throw new Error('运行时证据检查失败，已停止显示结构。');cache.set(job.key,result);while(cache.size>12)cache.delete(cache.keys().next().value);if(job.key===currentKey())acceptSnapshot(result,job.key);}
 catch(e){if(job.scope===workspaceGeneration&&job.version===revision&&job.key===currentKey()){window.ChanTelemetry?.report(e,{module:'structure'});engineError=e.message;currentSnapshot=null;currentResultKey='';if(chartLoad?.key===job.key)failChartLoad(chartLoad,'compute',e.message+' K线已保留，可以重试计算或先查看K线。',retryEngine);renderRules();drawChart();}}
 finally{running=false;inflightKey='';if(latestRequest)pump();}
}
function result(){return currentResultKey===currentKey()?currentSnapshot:null;}
function endpoint(snapshot,i,p,side,d=ds()){const merged=snapshot.merged[i];if(merged)for(let k=merged.ri0;k<=merged.ri1;k++)if(d.bars[k]?.[side]===p)return {index:k,span:[merged.ri0,merged.ri1]};throw new Error('结构端点未对应原始K线极值，已停止绘制。');}
function elements(kind,s=result(),dataset=ds(),step=currentStep()){
 if(!s)return [];
 let input=kind==='fractal'?s.fractals:kind==='stroke'?[...s.stroke_records,...s.stroke_role_evidence.current_candidate]:kind==='segment'?s.segment_records:s.centers;
 return input.map((value,i)=>{
  let geometry=kind==='segment'?(value.preview_geometry||value.segment):kind==='center'?[value.start_i,value.end_i,value.zd,value.zg]:kind==='stroke'?value.geometry:value;
  if(kind==='center'){
   const projected=C.centerChartCoordinates(s,value,step.count);if(!projected)return null;
   const bars=dataset.bars,a=projected.start,b=projected.end;
   return {id:'center:'+value.center_id,kind,geometry,value,index:i,start:{index:a,span:[a,a],timestamp:bars[a].timestamp,source_timestamp:value.start_timestamp},end:{index:b,span:[b,b],timestamp:bars[b].timestamp,source_timestamp:value.end_timestamp},status:'formed'};
  }
  const first=geometry,last=geometry;
  const a=kind==='fractal'?endpoint(s,geometry[0],geometry[2],geometry[1]==='top'?'high':'low',dataset):endpoint(s,first[0],first[1],first[4]==='up'?'low':'high',dataset);
  const b=kind==='fractal'?a:endpoint(s,last[2],last[3],last[4]==='up'?'high':'low',dataset);
  return {id:kind+':'+JSON.stringify(geometry),kind,geometry,value,index:i,start:a,end:b,status:kind==='segment'?value.status:kind==='stroke'&&value.status==='unfinished_candidate'?'open':'confirmed'};
 }).filter(Boolean);
}
terms.onPatternTrace?.(async(id,original,options)=>{
 const panel=[...research.panels.values()].find(value=>value.snapshot?.input_sha256===original.input_sha256);
 const main=result()?.input_sha256===original.input_sha256;
 if(!main&&!panel)throw new Error('观察输入已变化，请在当前图表重新打开这条记录。');
 const d=main?ds():panel.dataset,step=main?currentStep():panel.step;
 const input=payloadFor(d,step,original.recursive_structure.center_level,original.structure_scope);
 const response=await engine.run({action:'trace_pattern',payload:input,pattern_id:id,input_sha256:original.input_sha256,
  steps:observationFor(d).steps.filter(value=>Date.parse(value.as_of)<=Date.parse(step.as_of))},{observe:false,module:'signals',...options});
 if(response.source_input_sha256!==original.input_sha256||response.pattern_id!==id||response.source_as_of!==original.as_of)throw new Error('核验结果与所选记录不一致，请重新打开详情。');
 return response;
});
function applyPendingSelection(){if(!pendingSelection||pendingSelection.key!==currentKey()||!result())return;const item=elements(pendingSelection.kind).find(e=>e.id===pendingSelection.id||(pendingSelection.geometryKey&&e.value.geometry_key===pendingSelection.geometryKey));pendingSelection=null;if(item){selected={kind:item.kind,id:item.id};filter=item.kind;focusElement(item);}}
function selectedElement(){return selected?elements(selected.kind).find(x=>x.id===selected.id||selected.geometryKey&&x.value.geometry_key===selected.geometryKey):null;}
function selectElement(item){if(window.ChanApp?.captureSelection?.(item))return;terms.close();if(!state.view.layers.includes(item.kind)){state.view.layers.push(item.kind);renderControls();}pendingSelection=null;selected={kind:item.kind,id:item.id,geometryKey:item.value.geometry_key||null};traceResult=null;traceBusy=false;filter=item.kind;openInspector('rules');renderRules();focusElement(item);drawChart();renderLinked();saveViewMemory();document.querySelector('.evidence-detail')?.scrollIntoView({block:'nearest'});}
terms.onDetail(selectElement);
function focusElement(item){const n=currentStep().count,padding=Math.max(12,Math.round((item.end.index-item.start.index)*.15)),from=Math.max(0,item.start.index-padding),until=Math.min(n-1,item.end.index+padding);zoom={start:from/Math.max(1,n-1)*100,end:until/Math.max(1,n-1)*100};}
let chartPromise=null,chartGeneration=0,displaySettings=window.ChanDisplay?.normalize();
async function drawChart(){
 if(!state||!$('view-workbench').classList.contains('active'))return;
 if(!terms.keepSignalOnRedraw?.(result()))terms.close();
 const generation=++chartGeneration,key=currentKey();
 if(!window.ChanChart){void prepareChartModule();return;}
 try{
  if(!chartPromise)chartPromise=window.ChanChart.create($('chart'),{onSignal:(id,position)=>{const snapshot=result(),row=snapshot?.pattern_analysis?.patterns?.find(value=>value.id===id);if(row)terms.showSignal(row,snapshot,{...position,chartTimeframe:ds().timeframe,timeZone:ds().timezone});},onDivergence:(id,position)=>{const snapshot=result(),row=snapshot?.pattern_analysis?.divergences?.find(value=>value.id===id);terms.showEvidence(window.ChanSignalExplanation?.divergence(row,snapshot,{timeZone:ds().timezone}),{...position,sourceSnapshot:snapshot,chartTimeframe:ds().timeframe,timeZone:ds().timezone});},onContextMenu:showChartNoteMenu,onNote:ids=>openChartNote(ids[0]),onToolComplete:value=>window.ChanApp?.onToolComplete?.(value),onRange:range=>{if(!terms.isDocked?.())terms.close();zoom=range;updateWindow();saveViewMemory();},onSelect:item=>selectElement(item),onHover:(item,point)=>terms.hoverObject(item,point,item?spanText(item):''),onCrosshair:b=>{syncResearchCursor(ds(),b);$('chartReadout').textContent=when(b.time*1000,ds().timezone)+'　开 '+price(b.open)+'　高 '+price(b.high)+'　低 '+price(b.low)+'　收 '+price(b.close)+'　量 '+(b.volume===undefined?'未知':volume(b.volume));}});
  chart=await chartPromise;if(generation!==chartGeneration)return;if(displaySettings)chart.setDisplaySettings(displaySettings);
  const d=ds(),step=currentStep(),n=step.count,ready=!!result()||!!plan().blocked,load=ready?drawingChartLoad(key):null;
  if(load){await chartPaint();if(generation!==chartGeneration||key!==currentKey())return;}
  if(chartDataset!==d.id){chartDataset=d.id;if(!zoom)restoreViewMemory(d);}
  if(!zoom)zoom=C.recentChartRange(n,innerWidth<=760?50:d.synthetic?330:150);
  chart.set({dataset:d,visible:d.bars.slice(0,n),asOf:step.as_of,layers:state.view.layers,elements:{fractal:elements('fractal'),stroke:elements('stroke'),segment:elements('segment'),center:elements('center')},selected,range:zoom,relatedIds:selectionRelationships().relatedIds,changes:research.diffKey===key?research.diff?.byId||{}:{},highlightSpan:selectionTimeSpan()});chart.setNotes?.(state.view.note_markers!==false?N.markers(resolvedNotes().filter(row=>row.status==='ready'&&noteMatches(row))):[]);
  renderChartPrice();notifyProduct();updateWindow();const completeAt=barClose(d,n-1);$('chartReadout').textContent=(research.clock?'回放完整K线截至 ':'本图完整K线截至 ')+when(completeAt,d.timezone)+(Date.parse(step.as_of)!==completeAt?' · 观察截止 '+when(step.as_of,d.timezone):'')+' · '+n+'根K线';
  if(ready)renderReplay();
  if((n>0&&chartBarsKey!==key)||ready){
   await chartPaint();
   if(generation!==chartGeneration||key!==currentKey()||!$('view-workbench').classList.contains('active'))return;
   if(n>0&&chartBarsKey!==key){
    chartBarsKey=key;
    if(chartLoad?.key===key)renderChartLoad();
    if(!d.synthetic&&d.market)reportStartupStage('first_bars');
   }
   if(ready){
    chartDrawnKey=key;
    if(load&&chartLoad===load&&!load.error){const complete=load.complete;clearChartLoad();if(complete)toast(complete);}
    if(result()){
     const snapshot=result();
     const complete=snapshot.recursive_structure?.status==='source_reconciled';
     if(!d.synthetic&&d.market)reportStartupStage('structure_complete',complete?'success':'failure');
     window.dispatchEvent(new CustomEvent('chan-workbench-structure-ready',{detail:{id:d.id,symbol:d.instrument_id,period:d.timeframe,asOf:step.as_of,complete}}));
     if(precomputedSnapshots.has(snapshot))setTimeout(()=>{
      if(!state||key!==currentKey()||result()!==snapshot)return;
      void ensureCurrentObservation(snapshot,key).catch(error=>{
       if(key===currentKey())window.ChanTelemetry?.report(error,{module:'structure'});
      });
     },0);
    }
   }
  }
 }catch(error){if(generation!==chartGeneration)return;window.ChanTelemetry?.report(error,{module:'chart'});currentSnapshot=null;currentResultKey='';selected=null;engineError='证据坐标校验失败：'+error.message;if(chart){try{chart.set({dataset:ds(),visible:ds().bars.slice(0,currentStep().count),asOf:currentStep().as_of,layers:[],elements:{fractal:[],stroke:[],segment:[],center:[]},selected:null,range:zoom});}catch{chart.destroy();chart=null;chartPromise=null;$('chart').replaceChildren();}}renderRules();$('chartReadout').textContent='图表未能完成：'+error.message;if(chartLoad?.phase!=='data'){const load=chartLoad||startChartLoad({key,phase:'draw',target:ds().display_name+' · '+periodLabel(ds().timeframe)});failChartLoad(load,'draw',error.message+' 当前行情已保留，可重试绘制。',()=>{clearChartLoad();chartDrawnKey='';if(!chart)chartPromise=null;drawChart();});}}
}
window.addEventListener('chan-chart-ready',()=>drawChart());
let chartModuleRequest;
function prepareChartModule(){
 if(window.ChanChart)return Promise.resolve(window.ChanChart);
 if(!chartModuleRequest){
  chartModuleRequest=(window.ChanDeferredAssets?.chart()||import('./chart-bridge.js?v=0.30.4')).catch(error=>{
   window.ChanTelemetry?.report(error,{module:'chart'});
   chartModuleRequest=null;
   const load=chartLoad|| (state?drawingChartLoad(currentKey()):null);
   if(load&&load.phase!=='data')failChartLoad(load,'draw','绘图组件未能载入，已保存的行情和笔记仍可使用。',()=>{clearChartLoad();void prepareChartModule();});
   return null;
  });
 }
 return chartModuleRequest;
}
window.addEventListener('chan-theme-change',()=>{chart?.setTheme(window.ChanTheme.current);drawChart();renderLinked();});
function updateWindow(){if(!state)return;const n=currentStep().count,start=Math.min(n,Math.max(1,Math.floor((zoom?.start||0)/100*n+1e-7)+1)),end=Math.min(n,Math.ceil((zoom?.end??100)/100*n-1e-7)+1);$('chartWindow').textContent=n?'K'+start+'—K'+end+' / '+n:'暂无完整K线';window.dispatchEvent(new Event('chan-chart-window'));}
function spanText(item){return structureRangeText(I.chartRange(item,ds()));}
function renderRules(){
 if(!state)return;
 const s=result(),blocked=plan().blocked;
 $('exportSnapshot').disabled=!s;
 $('exportSessionLedger').disabled=!s;
 $('exportSnapshot').onclick=exportCalculation;
 $('exportSessionLedger').onclick=exportObservationRecord;
 let html='<div class="inspector-content"><h2>结构</h2>';
 if(!currentStep().count&&!blocked)html+='<p class="quiet">此观察时点尚无已完成K线，可继续回放或回到最新。</p>';
 else if(blocked)html+=plan().archived?'<p>5分钟数据已归档。</p><button class="button" id="openThirtyExample">打开30分钟示例</button><button class="text-button" id="importSupportedPeriod">导入数据</button>':'<p>请选择K线时间和复权方式。</p><button class="button" id="openSettings">数据设置</button>';
 else if(engineError)html+='<p class="runtime-error">计算未完成，请重试。</p><button class="button" id="retryInPanel">重新计算</button>';
 else if(!s)html+='<p class="status-note busy-dot">正在计算…</p>';
 else{
  const counts=Object.fromEntries(Object.keys(KIND).map(kind=>[kind,elements(kind).length]));
  html+='<div class="evidence-controls">'+Object.keys(KIND).map(kind=>'<button class="mini-button '+(filter===kind?'selected':'')+'" data-filter="'+kind+'" aria-pressed="'+(filter===kind)+'">'+KIND[kind]+' '+counts[kind]+'个</button>').join('')+'</div>';
  const items=elements(filter);
  if(filter==='center'){
   const recursive=s.recursive_structure,levels=recursive?.levels||[];
   html+='<label class="field">中枢级别<select id="centerLevel">'+Array.from({length:9},(_,level)=>{const entry=levels.find(x=>x.level===level),count=(entry?.natural_centers||entry?.centers||[]).filter(c=>c.source_link_verified).length;return '<option value="'+level+'" '+(level===centerLevel?'selected':'')+'>L'+level+' · '+count+'个</option>';}).join('')+'</select></label><p class="quiet">自然中枢：延伸保留原上下沿；升阶另标上级中枢。</p>';
   if(ds().timeframe!=='30m')html+='<label class="field">30分钟数据<select id="baseContext"><option value="">自动选择</option>'+baseMatches(ds()).map(d=>'<option value="'+esc(d.id)+'" '+(d.id===state.view.base_context_id?'selected':'')+'>'+esc(d.display_name)+' · '+d.bars.length+'根</option>').join('')+'</select></label>';
   const reasons={base_identity_or_adjustment_missing:'请设置证券代码和复权方式。',base_context_missing:'缺少30分钟数据。',base_context_pending:'等待30分钟数据。',base_context_incomplete:'部分30分钟数据缺失。',source_conflict:'数据不一致，请更新或重新导入。'};
   if(reasons[recursive?.status])html+='<p class="status-note">'+reasons[recursive.status]+'</p>';
  }
  const item=selectedElement();
  if(item){
   const detail=structureDescription(item);html+='<section class="evidence-detail"><strong>'+esc(detail.title)+' · '+(item.status==='open'?'形成中':'已形成')+'</strong><dl><dt>标注K线时间</dt><dd>'+esc(spanText(item))+'</dd>'+(item.kind==='center'?'<dt>核心价格</dt><dd>'+price(item.value.zd)+'—'+price(item.value.zg)+'</dd>':'')+'<dt>完成依据可用</dt><dd>'+esc(detail.knownAt?evidenceWhen(detail.knownAt):item.status==='open'?'尚未完成':'未单列，可查首次出现')+'</dd><dt>观察截至</dt><dd>'+esc(evidenceWhen(s.as_of))+'</dd></dl>';
   if(item.kind==='center'&&item.value.natural_status==='promoted')html+='<p class="quiet">此中枢已升至L'+item.value.promotion.target_level+'；本框保留升阶前的自然延伸及原核心，重组子中枢保留在计算依据中。</p>';
   html+='<button class="text-button" id="traceStructure" '+(traceBusy||item.status==='open'?'disabled':'')+'>'+(traceBusy?'正在查找…':'查看首次出现')+'</button>'+(traceResult?(traceResult.error?'<p class="runtime-error">暂时无法查询，请重试。</p>':'<p class="quiet">'+esc(evidenceWhen(traceResult.as_of))+'</p>'):'');
   if(traceResult&&!traceResult.error)html+='<button class="text-button" id="jumpTrace">回到该时点</button>';
   html+=relationshipHtml(item);html+='</section>';
  }
  html+='<div class="structure-list">'+(items.length?items.slice().reverse().map(item=>'<button class="structure-item '+(selected?.id===item.id?'selected':'')+'" data-element="'+item.index+'"><strong>'+esc(I.title(item))+(item.status==='open'?' · 形成中':'')+'</strong><small>'+spanText(item)+(filter==='center'?' · '+price(item.value.zd)+'—'+price(item.value.zg):'')+'</small></button>').join(''):'<p class="quiet">暂无'+KIND[filter]+'。</p>')+'</div>';
  if(filter==='center'){
   const analysis=s.pattern_analysis;
   if(analysis){const scoped=chartPatterns(analysis);if(scoped.visible.length)html+='<details class="structure-extra"><summary>一二三类点 · '+scoped.visible.length+'</summary>'+scoped.visible.slice(-20).reverse().map(p=>'<details class="structure-comparison"><summary>'+({first:'一类',second:'二类',third:'三类'}[p.pattern]||'形态')+' · L'+p.level+' · '+(p.side==='buy'?'向上':'向下')+' · '+patternState(p)+(p.point?.price!==null&&p.point?.price!==undefined?' · '+price(p.point.price):'')+'</summary>'+patternTiming(p)+'</details>').join('')+'</details>';}
   if(analysis?.divergences?.length)html+=divergenceEvidence(analysis.divergences,ds().timezone,(row,part)=>R.divergencePart(row,s,part));
  }
 }
 html+='</div>';$('rulesPanel').innerHTML=html;notifyProduct();
 $('openSettings')?.addEventListener('click',event=>{event.stopPropagation();closeLibrary();closeToolMenus($('dataInfo'));$('dataInfo').open=true;document.querySelector('.dataset-settings').open=true;$('editSemantics').focus();});
 $('retryInPanel')?.addEventListener('click',retryEngine);
 $('openThirtyExample')?.addEventListener('click',openThirtyExample);
 $('importSupportedPeriod')?.addEventListener('click',()=>go('import'));
 $('centerLevel')?.addEventListener('change',e=>{centerLevel=Number(e.target.value);state.view.center_level=centerLevel;centerOverview=false;invalidateEngine();renderRules();scheduleCompute();drawChart();persistSoon();});
 $('baseContext')?.addEventListener('change',e=>{state.view.base_context_id=e.target.value;state.view.visible_as_of='';invalidateEngine();normalizeView();renderRules();scheduleCompute();drawChart();persistSoon();});
 $('rulesPanel').querySelectorAll('[data-filter]').forEach(b=>b.onclick=()=>{filter=b.dataset.filter;selected=null;traceResult=null;renderRules();drawChart();});
 $('rulesPanel').querySelectorAll('[data-element]').forEach(b=>b.onclick=()=>{const item=elements(filter).find(x=>x.index===Number(b.dataset.element));if(item)selectElement(item);});
 $('traceStructure')?.addEventListener('click',traceSelected);
 $('drillStructure')?.addEventListener('click',()=>drillSelection());
 $('rulesPanel').querySelectorAll('[data-related-id]').forEach(button=>button.onclick=()=>{const row=elements(button.dataset.relatedKind).find(x=>x.id===button.dataset.relatedId);if(row)selectElement(row);});
 $('jumpTrace')?.addEventListener('click',()=>{const item=selectedElement(),wanted=item?{...selected,geometryKey:item.value.geometry_key}:selected,index=traceResult.observation_index;stopPlay();setReplayIndex(index);if(wanted){pendingSelection={...wanted,key:currentKey()};applyPendingSelection();renderRules();drawChart();}});
}
async function exportObservationRecord(){
 const key=currentKey(),expected=result()?.input_sha256;
 if(!expected){toast('请先完成计算。');return;}
 try{research.prefetch++;clearTimeout(prefetchTimer);await ensureCurrentObservation(result(),key);const audit=await engine.exportAudit();if(currentKey()!==key||audit.input_sha256!==expected)throw new Error('图表已切换，请重新导出。');download(JSON.stringify(audit,null,2),'application/json','chanlun-observation-ledger.json');}catch(e){toast('导出失败：'+e.message);}
}
async function exportCalculation(){
 try{

  const snapshot=result();if(!snapshot){toast('请先完成计算。');return;}
  const frozen={dataset:{id:ds().id,instrument_id:ds().instrument_id,source:ds().source},input:payload(),snapshot},response=await fetch('engine/manifest.json');
  if(!response.ok)throw new Error('暂时无法读取版本，请稍后重试。');
  Object.assign(frozen,window.ChanApp?.exportExtras?.(frozen.snapshot.input_sha256)||{});
  frozen.engine=await response.json();C.verifySnapshotManifest(frozen.snapshot,frozen.engine);
  download(JSON.stringify(frozen,null,2),'application/json','chanlun-evidence-'+frozen.snapshot.closed_bar_count+'.json');
 }catch(e){toast(e.message.includes('清单')?'版本已更新，请刷新页面后重新导出。':'导出失败：'+e.message);}
}

async function traceSelected(){const item=selectedElement();if(!item||item.status==='open'||traceBusy)return;const key=currentKey(),id=item.id;traceBusy=true;traceResult=null;renderRules();try{const response=await engine.run({action:'trace',payload:payload(),kind:item.kind,geometry:item.kind==='center'?[item.value.start_i,item.value.seed_end_i??item.value.end_i,item.value.zd,item.value.zg]:item.geometry,steps:plan().steps.filter(s=>Date.parse(s.as_of)<=Date.parse(currentStep().as_of))});if(currentKey()===key&&selected?.id===id)traceResult=response;}catch(e){if(currentKey()===key&&selected?.id===id)traceResult={error:e.message};}finally{traceBusy=false;renderRules();}}
function retryEngine(){clearChartLoad();engine.retry();invalidateEngine();scheduleCompute();toast('已重新启动本地引擎。');}
let chartNoteMenu=null,chartNotePoint=null,pendingNoteAnchor=null,focusedNoteId=null,noteDraftIdentity=null,noteScope='current',noteQuery='';
function closeChartNoteMenu(){if(chartNoteMenu)chartNoteMenu.hidden=true;chartNotePoint=null;}
function showChartNoteMenu(point){
 if(!state||!point?.bar)return;
 if(!chartNoteMenu){
  chartNoteMenu=document.createElement('div');chartNoteMenu.className='chart-note-menu';chartNoteMenu.setAttribute('role','menu');chartNoteMenu.setAttribute('aria-label','图表操作');
  chartNoteMenu.innerHTML='<small></small><button type="button" role="menuitem">在此处写笔记</button>';document.body.append(chartNoteMenu);
  chartNoteMenu.querySelector('button').onclick=()=>{
   const target=chartNotePoint;closeChartNoteMenu();if(!target||target.datasetId!==ds().id)return;
   openInspector('notes');renderNotes();
   const index=ds().bars.findIndex(bar=>Math.floor(Date.parse(bar.timestamp)/1000)===target.bar.time);if(index<0){toast('这条K线已变化，请重新选择。');return;}pendingNoteAnchor=N.createAnchor(ds(),index,'bar');renderNotes();$('noteText').focus();
  };
  document.addEventListener('pointerdown',event=>{if(!chartNoteMenu.contains(event.target))closeChartNoteMenu();},true);
  document.addEventListener('keydown',event=>{if(event.key==='Escape'&&!chartNoteMenu.hidden){closeChartNoteMenu();$('chart').firstElementChild?.focus();}});
  window.addEventListener('wheel',closeChartNoteMenu,{passive:true});window.addEventListener('resize',closeChartNoteMenu);
 }
 chartNotePoint={...point,datasetId:ds().id};chartNoteMenu.querySelector('small').textContent=when(point.bar.time*1000,ds().timezone);
 chartNoteMenu.hidden=false;chartNoteMenu.style.left=Math.max(8,Math.min(point.x,innerWidth-chartNoteMenu.offsetWidth-8))+'px';chartNoteMenu.style.top=Math.max(8,Math.min(point.y,innerHeight-chartNoteMenu.offsetHeight-8))+'px';chartNoteMenu.querySelector('button').focus({preventScroll:true});
}
function resolvedNotes(d=ds(),step=currentStep()){return N.resolveAll(state?.notes||[],d,state?.datasets||[],step);}
function noteScopeName(note){const anchor=N.materialize(note,state.datasets),d=state.datasets.find(d=>d.id===note.dataset_id);return (d?.display_name||anchor?.instrument_id||'原数据待核')+' · '+periodLabel(anchor?.timeframe||d?.timeframe||'未知周期');}
function noteLocations(){
 const locations=new Map();if(!state.notes.length)return locations;
 const candidates=[ds(),...state.datasets.filter(d=>d.id!==ds().id).sort((a,b)=>C.lastClosedAt(b)-C.lastClosedAt(a))];
 for(const d of candidates){const step=observationFor(d).steps.at(-1);if(!step)continue;for(const row of N.resolveAll(state.notes,d,state.datasets,step))if(row.status==='ready'&&!locations.has(row.note.id))locations.set(row.note.id,{dataset:d,row,step});}
 return locations;
}
function noteMatches(row){return !noteQuery||[row.note.text,row.note.as_of,row.anchor?.timestamp,evidenceWhen(row.note.as_of,ds().timezone),row.anchor?evidenceWhen(row.anchor.timestamp,ds().timezone):'',noteScopeName(row.note)].join(' ').toLowerCase().includes(noteQuery.toLowerCase());}
function persistNoteDrafts(){if(db&&storageWorks)writeStored('note-drafts',noteDrafts).catch(()=>{});}
function noteEditMarkup(note){return '<small>编辑笔记（关联时间不变）</small><label class="field">笔记内容<textarea data-note-edit-input="'+esc(note.id)+'" aria-label="笔记内容" maxlength="2000" rows="5">'+esc(noteDrafts['edit:'+note.id]??note.text)+'</textarea></label><div class="note-actions"><button class="button primary" data-save-note-edit="'+esc(note.id)+'">保存修改</button><button class="button" data-cancel-note-edit="'+esc(note.id)+'">取消</button></div>';}
function noteLocation(note,locations=null){return (locations||noteLocations()).get(note.id)||null;}
function locateNote(id){
 const note=state.notes.find(row=>row.id===id),location=note&&noteLocation(note);if(!location){toast('原笔记保留，但当前没有身份、时间与原价格均相符的K线。');return;}
 let d=location.dataset;if(ds().id!==d.id)selectDataset(d.id);
 let row=N.resolve(note,ds(),state.datasets,currentStep());
 if(row.status==='future'){
  const index=plan().steps.findIndex(step=>Date.parse(step.as_of)===Date.parse(note.as_of));
  if(index<0){toast('原观察时点不在当前可用历史中，请先回到最新后再定位。');return;}
  setReplayIndex(index);row=N.resolve(note,ds(),state.datasets,currentStep());
 }
 if(row.status!=='ready'){toast(row.reason);return;}
 focusedNoteId=id;state.view.note_markers=true;const n=currentStep().count,width=Math.min(Math.max(1,n-1),49),start=Math.max(0,Math.min(row.index-width/2,n-1-width));zoom={start:start/n*100,end:(start+width)/n*100};
 if(innerWidth<=760)closeLibrary();chart?.resetPriceScale?.();drawChart();renderNotes();saveViewMemory();persistSoon();$('chart').scrollIntoView({block:'center',behavior:'smooth'});toast('已定位到 '+evidenceWhen(row.anchor.timestamp,ds().timezone)+' 的笔记K线。');
}
function openChartNote(id){
 if(!state.notes.some(note=>note.id===id))return;
 const row=resolvedNotes().find(row=>row.note.id===id);noteScope=row?.status==='other'?'all':'current';if(row&&!noteMatches(row))noteQuery='';focusedNoteId=id;openInspector('notes');renderNotes();
 requestAnimationFrame(()=>{const article=[...$('notesList').querySelectorAll('[data-note]')].find(node=>node.dataset.note===id);article?.focus({preventScroll:true});article?.scrollIntoView({block:'nearest'});});
}
function setNoteMarkers(value){if(typeof value!=='boolean')throw new Error('笔记标记开关无效。');state.view.note_markers=value;drawChart();persistSoon();notifyProduct();}
function renderNotes(){
 const d=ds(),step=currentStep(),resolved=resolvedNotes(),ready=resolved.filter(row=>row.status==='ready'),future=resolved.filter(row=>row.status==='future');
 if(noteDataset!==d.id){const carry=noteDrafts[noteDataset];if(carry&&noteDraftIdentity&&JSON.stringify(noteDraftIdentity)===JSON.stringify(N.identity(d))&&!noteDrafts[d.id]){noteDrafts[d.id]=carry;persistNoteDrafts();}else pendingNoteAnchor=null;noteDataset=d.id;noteDraftIdentity=N.identity(d);$('noteText').value=noteDrafts[d.id]||'';}
 $('noteCount').textContent=ready.length;$('noteCount').hidden=!ready.length;
 $('noteAnchor').textContent=pendingNoteAnchor?(pendingNoteAnchor.kind==='bar'?'关联所选K线 ':'关联观察K线 ')+evidenceWhen(pendingNoteAnchor.timestamp,d.timezone)+'；观察截至 '+evidenceWhen(step.as_of,d.timezone):'关联观察截至 '+evidenceWhen(step.as_of,d.timezone)+' 的完整K线';
 if($('resetNoteAnchor'))$('resetNoteAnchor').hidden=!pendingNoteAnchor;
 if($('noteScope'))$('noteScope').value=noteScope;if($('noteSearch'))$('noteSearch').value=noteQuery;
 const locations=noteLocations(),list=resolved.filter(row=>noteScope==='all'||row.status!=='other'&&row.status!=='future').filter(noteMatches);
 $('notesList').innerHTML=(list.length?list.slice().reverse().map(row=>{const n=row.note,location=noteLocation(n,locations),anchor=row.anchor,time=anchor?evidenceWhen(anchor.timestamp,d.timezone):'锚点待核',jumpLabel=location?(row.status==='future'?'前往记录时点':location.dataset.id===d.id?'定位K线':'查看对应图表'):'暂不能定位';if(Object.hasOwn(noteDrafts,'edit:'+n.id))return '<article tabindex="-1" class="note-item" data-note="'+esc(n.id)+'">'+noteEditMarkup(n)+'</article>';return '<article tabindex="-1" class="note-item'+(focusedNoteId===n.id?' note-focused':'')+'" data-note="'+esc(n.id)+'"><small>'+esc(noteScopeName(n))+'</small><p class="note-time">'+esc((anchor?.kind==='bar'?'所选K线：':'观察关联K线：')+time)+'</p><small>记录观察截至 '+esc(evidenceWhen(n.as_of,d.timezone))+'</small><p>'+esc(n.text)+'</p>'+(row.status!=='ready'?'<p class="note-location-status">'+esc(row.reason)+'</p>':'')+'<div class="note-actions"><button class="text-button" data-note-jump="'+esc(n.id)+'"'+(location?'':' disabled')+'>'+jumpLabel+'</button><button class="text-button" data-note-edit="'+esc(n.id)+'">编辑</button><button class="text-button danger-text" data-note-remove="'+esc(n.id)+'">移除</button></div></article>';}).join(''):'<p class="quiet">'+(noteQuery?'没有符合筛选条件的笔记。':'暂无笔记。')+'</p>')+(noteScope==='current'&&future.length?'<p class="quiet">有后续观察笔记，可在“全部笔记”查看时间；当前回放不会绘制这些标记。</p>':'');
 $('notesList').querySelectorAll('[data-note-jump]').forEach(b=>b.onclick=()=>locateNote(b.dataset.noteJump));
 $('notesList').querySelectorAll('[data-note-edit]').forEach(b=>b.onclick=()=>{const n=state.notes.find(n=>n.id===b.dataset.noteEdit);noteDrafts['edit:'+n.id]=n.text;persistNoteDrafts();renderNotes();[...$('notesList').querySelectorAll('[data-note-edit-input]')].find(node=>node.dataset.noteEditInput===n.id)?.focus();});
 $('notesList').querySelectorAll('[data-note-edit-input]').forEach(input=>input.oninput=()=>{noteDrafts['edit:'+input.dataset.noteEditInput]=input.value;persistNoteDrafts();});
 $('notesList').querySelectorAll('[data-cancel-note-edit]').forEach(b=>b.onclick=()=>{delete noteDrafts['edit:'+b.dataset.cancelNoteEdit];persistNoteDrafts();renderNotes();});
 $('notesList').querySelectorAll('[data-save-note-edit]').forEach(b=>b.onclick=async()=>{const n=state.notes.find(n=>n.id===b.dataset.saveNoteEdit),text=(noteDrafts['edit:'+n.id]||'').trim();if(!text){toast('请填写笔记。');return;}n.text=text;delete noteDrafts['edit:'+n.id];await persist();persistNoteDrafts();renderNotes();drawChart();toast('笔记已修改，关联时间保持不变。');});
 $('notesList').querySelectorAll('[data-note-remove]').forEach(b=>b.onclick=async()=>{if(!await checkpoint())return;state.notes=state.notes.filter(n=>n.id!==b.dataset.noteRemove);await persist();renderNotes();drawChart();toast('笔记已移除。');});
 notifyProduct();
}
function render(){if(!state)return;normalizeView();renderLibrary();renderControls();drawChart();renderRules();renderNotes();renderReplay();renderBreadcrumb();renderLinked();switchInspector(state.view.selected_tab);scheduleCompute();notifyProduct();}
function metaFromForm(){return {instrument_id:$('importSymbol').value.trim(),display_name:$('importName').value.trim()||'我的历史数据',timeframe:$('importTimeframe').value,timezone:$('importTimezone').value,timestamp_semantics:$('importSemantics').value,adjustment:$('importAdjustment').value,source:$('importSource').value.trim()||'用户导入（来源未说明）'};}
function invalidateCsv(){csvDraft=null;$('commitCsv').disabled=true;$('validationResult').innerHTML='';}
function validateInput(){
 invalidateCsv();try{
 if(new TextEncoder().encode($('csvText').value).length>C.MAX_FILE)throw new Error('CSV超过20MB限制。');
 const parsed=C.parseCsv($('csvText').value),signature=JSON.stringify(parsed.headers),names=C.FIELD_NAMES;
 if($('mappingGrid').dataset.signature!==signature){const automatic=C.defaultMapping(parsed.headers);$('mappingGrid').innerHTML=Object.keys(names).map(k=>'<label class="field">'+names[k]+'<select data-map="'+k+'"><option value="-1">未提供 / 请选择</option>'+parsed.headers.map((h,i)=>'<option value="'+i+'" '+(automatic[k]===i?'selected':'')+'>'+esc(h)+'</option>').join('')+'</select></label>').join('');$('mappingGrid').dataset.signature=signature;$('mappingGrid').querySelectorAll('select').forEach(s=>s.onchange=invalidateCsv);}
 $('mappingPanel').hidden=false;const mapping=C.defaultMapping(parsed.headers);$('mappingGrid').querySelectorAll('[data-map]').forEach(s=>mapping[s.dataset.map]=Number(s.value));const meta=metaFromForm(),checked=C.validateCsv(parsed,mapping,meta);
 if(checked.errors.length)throw new Error(checked.errors.slice(0,8).join('\n')+(checked.errors.length>8?'\n另有'+(checked.errors.length-8)+'处错误':''));
 if(state.datasets.length>=30||state.datasets.reduce((sum,d)=>sum+d.bars.length,0)+checked.bars.length>C.MAX_PROJECT_BARS)throw new Error('本机项目最多30个数据、总计100000根K线；可先导出并移除旧数据。');
 const p=C.observationPlan({...meta,bars:checked.bars});csvDraft={meta,bars:checked.bars};
 $('validationResult').innerHTML='<div class="validation-box"><strong>已读取 '+checked.bars.length+'根K线</strong><div>'+esc(when(checked.bars[0].timestamp,meta.timezone))+' — '+esc(when(checked.bars.at(-1).timestamp,meta.timezone))+'</div>'+'<div class="preview-scroll"><table class="preview-table"><thead><tr><th>时间</th><th>开</th><th>高</th><th>低</th><th>收</th><th>量</th></tr></thead><tbody>'+checked.bars.slice(0,3).map(b=>'<tr><td>'+esc(when(b.timestamp,meta.timezone))+'</td><td>'+price(b.open)+'</td><td>'+price(b.high)+'</td><td>'+price(b.low)+'</td><td>'+price(b.close)+'</td><td>'+(b.volume===null?'未知':b.volume)+'</td></tr>').join('')+'</tbody></table></div></div>';$('commitCsv').disabled=false;
 }catch(e){$('validationResult').innerHTML='<div class="validation-box error"><strong>还不能导入</strong><ul>'+String(e.message).split('\n').map(s=>'<li>'+esc(s)+'</li>').join('')+'</ul></div>';}
}
function projectForExport(){const base=baseDataset();return C.projectWithSources(state,base?[base]:[]);}
async function exportProject(){
 stopPlay();try{await window.ChanExperience.ready;const bundle=window.ChanWorkspace.createEnvelope(projectForExport());bundle.exported_at=new Date().toISOString();bundle.product_version='0.30.4';const text=JSON.stringify(bundle,null,2);if(new TextEncoder().encode(text).length>C.MAX_FILE)throw new Error('完整工作区超过20MB导入上限，请先分开备份数据。');download(text,'application/json','chanlun-'+new Date().toISOString().slice(0,10)+'.chanlun.json');toast('完整工作区已下载：数据、笔记、自选、显示方案和学习记录。');}
 catch(error){toast('工作区导出未完成：'+error.message);}
}
async function installValidatedProject(value){
 const clean=C.sanitizeProject(value);if(!db||!storageWorks)throw new Error('本机存储暂不可写，原工作区保留。');
 clearTimeout(saveTimer);clearTimeout(researchSaveTimer);if(!await resetWorkspaceResearch())throw new Error('观察会话未能重置，原项目保留。');
 const preferences={clock:clean.view.visible_as_of||null,open:false,linked:true,windows:[]};
 await writeStoredBatch([['current',structuredClone(clean)],['research-view-v1',preferences],['note-drafts',{}]]);
 state=clean;research.clock=state.view.visible_as_of||null;centerLevel=state.view.center_level||0;centerOverview=false;noteDataset='';noteDrafts={};invalidateEngine();normalizeView();renderSettings();render();go('workbench');
}
async function applyWorkspaceImport(prepared){
 await window.ChanExperience.ready;const previous=projectForExport();
 const preferences={clock:research.clock,open:research.open,linked:research.linked,windows:[...research.windows]},drafts=structuredClone(noteDrafts);
 await window.ChanWorkspace.importState(prepared,{applyProject:installValidatedProject,rollbackProject:async()=>{await installValidatedProject(previous);research.clock=preferences.clock;research.open=preferences.open;research.linked=preferences.linked;research.windows=new Map(preferences.windows);noteDrafts=drafts;await writeStoredBatch([['research-view-v1',preferences],['note-drafts',drafts]]);render();}});
}

function renderProject(){
 $('projectSummary').textContent=state.datasets.length+'份数据 · '+state.datasets.reduce((sum,d)=>sum+d.bars.length,0)+'根K线 · '+state.notes.length+'条笔记。';
 $('projectDatasets').innerHTML=state.datasets.map(d=>'<div class="project-data-row"><div><strong>'+esc(d.display_name)+'</strong><small>'+esc(d.instrument_id)+' · '+periodLabel(d.timeframe)+' · '+d.bars.length+'根'+'</small></div><div class="data-actions"><button class="text-button" data-open-dataset="'+esc(d.id)+'" '+(C.supportedTimeframe(d.timeframe)?'':'disabled')+'>'+(C.supportedTimeframe(d.timeframe)?'打开 →':'已归档，可备份')+'</button><button class="text-button danger-text" data-remove-dataset="'+esc(d.id)+'" '+(state.datasets.length<=1?'disabled':'')+'>移除</button></div></div>').join('')+'<button class="text-button" id="restoreExamples">添加示例数据</button>';
 $('projectDatasets').querySelectorAll('[data-open-dataset]').forEach(b=>b.onclick=()=>selectDataset(b.dataset.openDataset));
 $('projectDatasets').querySelectorAll('[data-remove-dataset]').forEach(b=>b.onclick=async()=>{if(!await checkpoint())return;const id=b.dataset.removeDataset;state.datasets=state.datasets.filter(d=>d.id!==id);state.notes=state.notes.filter(n=>n.dataset_id!==id);if(state.view.dataset_id===id){research.clock=null;state.view.dataset_id=state.datasets[0].id;state.view.visible_bar_count=ds().bars.length;}delete noteDrafts[id];invalidateEngine();await persist();renderProject();toast('数据及关联笔记已移除。');});
 $('restoreExamples').onclick=async()=>{try{await loadExamples();}catch(error){toast(error.message);return;}const missing=demos.filter(d=>!state.datasets.some(x=>x.id===d.id));if(!missing.length){toast('内置案例已齐全。');return;}if(state.datasets.length+missing.length>30||state.datasets.reduce((a,d)=>a+d.bars.length,0)+missing.reduce((a,d)=>a+d.bars.length,0)>C.MAX_PROJECT_BARS){toast('空间上限不足，请先备份旧数据。');return;}state.datasets.push(...structuredClone(missing));await persist();renderProject();toast('示例已添加。');};
 $('restoreRecovery').disabled=!recoveryReady;$('restoreRecovery').textContent='恢复上一份数据';
}
async function loadExamples(){
 if(demos.length)return demos;
 if(window.ChanDeferredAssets)demos=await window.ChanDeferredAssets.examples();
 else{
  const response=await fetch('fixtures/examples.json');
  if(!response.ok)throw new Error('合成案例未能载入。');
  demos=await response.json();
 }
 return demos;
}
async function openThirtyExample(){
 try{await loadExamples();}catch(error){toast(error.message);return;}
 const example=demos.find(d=>d.id==='demo-recursion-30m-v11')||demos.find(d=>d.timeframe==='30m');
 if(!example){toast('30分钟合成案例尚未加载，请先导入支持周期。');return;}
 if(!state.datasets.some(d=>d.id===example.id)){
  if(state.datasets.length>=30||state.datasets.reduce((n,d)=>n+d.bars.length,0)+example.bars.length>C.MAX_PROJECT_BARS){toast('项目空间不足，请先完整备份；原5分钟资料未修改。');go('import');return;}
  state.datasets.push(structuredClone(example));invalidateEngine();
 }
 selectDataset(example.id);await persist();renderProject();
}
async function checkProject(){projectDraft=null;$('commitProject').disabled=true;try{await window.ChanExperience.ready;if(new TextEncoder().encode($('projectJson').value).length>C.MAX_FILE)throw new Error('项目包超过20MB限制。');projectDraft=window.ChanWorkspaceCore.prepareImport(JSON.parse($('projectJson').value),{core:C,validateLearning:window.ChanLearning.validateState});const project=projectDraft.project;$('projectValidation').innerHTML='<div class="validation-box">可导入 '+project.datasets.length+'个数据、'+project.notes.length+'条笔记。<p>'+esc(projectDraft.scope)+'</p><p>导入前会保存当前工作区的恢复副本。</p></div>';$('commitProject').disabled=false;}catch(e){$('projectValidation').innerHTML='<div class="validation-box error">'+esc(e.message)+'</div>';}}

// Offline resource cache only contains this app's static files, never user projects.
let installPrompt=null,swRegistration=null,offlinePreparing=false;
function offlineMessage(text,detail){$('offlineStatus').textContent=text;$('offlineDetail').textContent=detail||text;}
async function prepareOffline(){if(window.ChanAccount){offlineMessage('在线账号工作区','网站版需要联网验证登录。笔记保存在此设备，导出项目包可跨设备接续。');$('prepareOffline').hidden=true;$('installApp').hidden=true;return;}if(offlinePreparing)return;if(!('serviceWorker'in navigator)){offlineMessage('此浏览器未开放离线缓存','请使用Chrome或Safari。');return;}offlinePreparing=true;offlineMessage('正在检查离线资源…','正在准备离线文件…');try{swRegistration=await navigator.serviceWorker.register('./sw.js',{scope:'./',updateViaCache:'none'});const watchUpdate=()=>{const installing=swRegistration.installing;installing?.addEventListener('statechange',()=>{if(installing.state==='installed'&&swRegistration.active){$('updateApp').hidden=false;$('updateNotice').hidden=false;}});if(swRegistration.waiting){$('updateApp').hidden=false;$('updateNotice').hidden=false;}};swRegistration.addEventListener('updatefound',watchUpdate);watchUpdate();if(swRegistration.active)await swRegistration.update();const reg=await navigator.serviceWorker.ready;const worker=reg.active;if(!worker)throw new Error('离线服务尚未就绪');const channel=new MessageChannel();const response=await new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error('离线检查超时')),60000);channel.port1.onmessage=e=>{clearTimeout(timer);resolve(e.data);};worker.postMessage({type:'VERIFY_CACHE'},[channel.port2]);});if(!response.ready)throw new Error(response.error||'资源尚未完整缓存');offlineMessage('离线可用 · 0.30.4','离线文件已准备好（'+response.files+'项）。');if(reg.waiting){$('updateApp').hidden=false;$('updateNotice').hidden=false;}reg.addEventListener('updatefound',()=>{const installing=reg.installing;installing?.addEventListener('statechange',()=>{if(installing.state==='installed'&&reg.active){$('updateApp').hidden=false;$('updateNotice').hidden=false;}});});}catch(e){offlineMessage('离线资源尚未就绪','离线准备失败：'+e.message+'，请重试。');}finally{offlinePreparing=false;}}
window.addEventListener('beforeinstallprompt',e=>{e.preventDefault();installPrompt=e;$('installApp').hidden=false;});
window.addEventListener('appinstalled',()=>{$('installApp').hidden=true;installPrompt=null;toast('已安装到此设备。');});
$('installApp').onclick=async()=>{if(!installPrompt)return;await installPrompt.prompt();installPrompt=null;$('installApp').hidden=true;};
$('prepareOffline').onclick=prepareOffline;
$('updateApp').onclick=async()=>{await persist();if(swRegistration?.waiting){await new Promise(resolve=>{navigator.serviceWorker.addEventListener('controllerchange',resolve,{once:true});swRegistration.waiting.postMessage({type:'SKIP_WAITING'});setTimeout(resolve,3000);});}location.reload();};
document.querySelectorAll('[data-go]').forEach(b=>b.onclick=()=>go(b.dataset.go));document.querySelectorAll('[data-action=export]').forEach(b=>b.onclick=exportProject);document.querySelectorAll('[data-inspector]').forEach(b=>b.onclick=()=>switchInspector(b.dataset.inspector));
$('openLibrary').onclick=openLibrary;$('closeLibrary').onclick=closeLibrary;$('libraryBackdrop').onclick=closeLibrary;$('librarySearch').oninput=renderLibrary;$('retryEngine').onclick=retryEngine;
$('chart').onkeydown=event=>{if(!research.open||event.altKey||event.ctrlKey||event.metaKey)return;if(event.key==='ArrowLeft'||event.key==='ArrowRight'){event.preventDefault();moveReplay(event.key==='ArrowRight'?1:-1);}else if(event.key===' '){event.preventDefault();togglePlay();}};
$('resetZoom').onclick=()=>{zoom={start:0,end:100};drawChart();};
$('refreshChart').onclick=()=>retryEngine();
$('noteText').oninput=()=>{if(!state)return;if(!pendingNoteAnchor&&currentStep().count){pendingNoteAnchor=N.createAnchor(ds(),currentStep().count-1,'observation');$('noteAnchor').textContent='关联观察K线 '+when(pendingNoteAnchor.timestamp,ds().timezone);$('resetNoteAnchor').hidden=false;}noteDrafts[ds().id]=$('noteText').value;persistNoteDrafts();};
$('saveNote').onclick=async()=>{const step=currentStep();if(!step.count){$('noteMessage').textContent='当前没有完整可用前缀，请补齐数据后再关联观察。';return;}const text=$('noteText').value.trim();if(!text){$('noteMessage').textContent='请填写笔记。';return;}if(state.notes.length>=1000){toast('项目最多1000条笔记，请先导出归档。');return;}const anchor=pendingNoteAnchor?N.sanitizeAnchor(pendingNoteAnchor):N.createAnchor(ds(),step.count-1,'observation');if(Number.isFinite(N.closeAt(anchor,{timestamp:anchor.timestamp}))&&N.closeAt(anchor,{timestamp:anchor.timestamp})>Date.parse(step.as_of)){toast('当前回放尚未到关联K线，请先前进或重新关联。');return;}state.notes.push({id:uid('note'),dataset_id:ds().id,text,visible_bar_count:step.count,as_of:step.as_of,created_at:new Date().toISOString(),anchor});noteDrafts[ds().id]='';$('noteText').value='';pendingNoteAnchor=null;await persist();if(db&&storageWorks)writeStored('note-drafts',noteDrafts).catch(()=>{});$('noteMessage').textContent=storageWorks?'笔记已保存，可点击图上的“笔记”标记查看。':'请导出备份保存笔记。';renderNotes();drawChart();};
$('noteScope').onchange=event=>{noteScope=event.target.value==='all'?'all':'current';renderNotes();};
$('noteSearch').oninput=event=>{noteQuery=event.target.value;renderNotes();drawChart();$('noteSearch').focus();};
$('resetNoteAnchor').onclick=()=>{pendingNoteAnchor=null;renderNotes();};
$('csvText').oninput=invalidateCsv;['importSymbol','importName','importTimeframe','importTimezone','importSemantics','importAdjustment','importSource'].forEach(id=>$(id).oninput=invalidateCsv);
$('csvFile').onchange=async e=>{const f=e.target.files[0];if(!f)return;invalidateCsv();try{if(f.size>C.MAX_FILE)throw new Error('文件超过20MB限制。');$('csvText').value=await f.text();$('csvFilename').textContent=f.name;invalidateCsv();}catch(error){toast(error.message);}e.target.value='';};
$('fillSampleCsv').onclick=async()=>{try{await loadExamples();}catch(error){toast(error.message);return;}const sample=demos[0];$('csvText').value=C.csvForDataset({...sample,bars:sample.bars.slice(0,300)});$('importSymbol').value='SYNTH-IMPORT';$('importName').value='合成CSV导入示例';$('importSource').value='内置合成教学数据';$('importAdjustment').value=sample.adjustment;$('importSemantics').value=sample.timestamp_semantics;$('importTimeframe').value=sample.timeframe;$('importTimezone').value=sample.timezone;invalidateCsv();toast('已填入300根合成K线及对应口径，可校验后计算。');};
$('checkCsv').onclick=validateInput;$('commitCsv').onclick=async()=>{if(!csvDraft)return;const id=uid('local');state.datasets.push({...csvDraft.meta,id,synthetic:false,bars:csvDraft.bars});csvDraft=null;$('commitCsv').disabled=true;invalidateEngine();selectDataset(id);await persist();toast(storageWorks?'历史数据已导入，正在本地计算。':'历史数据已临时打开，请导出项目。');};
$('projectJson').oninput=()=>{projectDraft=null;$('commitProject').disabled=true;$('projectValidation').innerHTML='';};$('projectFile').onchange=async e=>{const f=e.target.files[0];if(!f)return;projectDraft=null;$('commitProject').disabled=true;try{if(f.size>C.MAX_FILE)throw new Error('项目包超过20MB限制。');$('projectJson').value=await f.text();checkProject();}catch(error){toast(error.message);}e.target.value='';};$('checkProject').onclick=checkProject;
$('commitProject').onclick=async()=>{if(!projectDraft||!await checkpoint())return;const prepared=projectDraft;$('commitProject').disabled=true;try{await applyWorkspaceImport(prepared);projectDraft=null;$('projectJson').value='';$('projectValidation').textContent='';toast(prepared.legacy?'项目已导入，现有自选和个人设置保留。':'完整工作区已导入并保存到当前浏览器。');}catch(error){$('commitProject').disabled=false;$('projectValidation').textContent='导入未完成：'+error.message;toast('导入未完成，请检查恢复说明。');}};

$('restoreRecovery').onclick=async()=>{if(!db||!storageWorks)return;try{await window.ChanExperience.ready;const [saved,full]=await Promise.all([getStored('recovery-before-change'),getStored('recovery-workspace-v2')]);if(!saved){toast('还没有恢复副本。');return;}const replacementFull=window.ChanWorkspace.createEnvelope(projectForExport()),prepared=window.ChanWorkspace.prepareImport(full||saved);await writeStoredBatch([['recovery-before-change',replacementFull.project],['recovery-workspace-v2',replacementFull]]);try{await applyWorkspaceImport(prepared);}catch(error){try{await writeStoredBatch([['recovery-before-change',saved],['recovery-workspace-v2',full]]);}catch(failure){throw new Error(error.message+'；恢复槽未能还原：'+failure.message);}throw error;}toast(full?'已恢复完整工作区，替换前内容也保留为恢复副本。':'已恢复旧版项目，现有个人设置保留。');}catch(error){toast('恢复未完成：'+error.message);}};

window.addEventListener('hashchange',showRoute);document.addEventListener('keydown',e=>{if(e.key==='Escape')closeLibrary();if((e.metaKey||e.ctrlKey)&&e.key.toLowerCase()==='k'){e.preventDefault();openSearch();}});window.addEventListener('pagehide',()=>{if(state)persist();});
if(typeof ResizeObserver!=='undefined')new ResizeObserver(()=>{if(chart)chart.resize();}).observe($('chart'));else window.addEventListener('resize',()=>chart?.resize());
// Local workspace initialization. Inputs stay in this browser's IndexedDB.
async function loadWorkspace(){
 const generation=++workspaceGeneration;let saved=null;
 try{db=await openDb();saved=await getStored('current');if(Array.isArray(saved?.watchlist)&&!await getStored('product-watchlist-v1'))await writeStored('product-watchlist-v1',saved.watchlist);noteDrafts=await getStored('note-drafts')||{};recoveryReady=!!await getStored('recovery-before-change');}catch{storageFailed();}
 try{state=C.sanitizeProject(saved||{schema_version:C.SCHEMA,datasets:structuredClone(demos),notes:[],view:{structure_scope:'primary_model',dataset_id:(demos.find(d=>d.id==='demo-recursion-30m-v11')||demos[0]).id,visible_bar_count:(demos.find(d=>d.id==='demo-recursion-30m-v11')||demos[0]).bars.length,layers:['stroke','segment','center'],selected_tab:'watch'}});}
 catch(error){storageWorks=false;state=C.sanitizeProject({schema_version:C.SCHEMA,datasets:structuredClone(demos),notes:[],view:{}});$('storageWarning').hidden=false;$('storageWarning').textContent='本机旧工作区未能读取，原副本保留；当前以临时合成案例打开：'+error.message;}

 await restoreResearchPreferences();if(generation!==workspaceGeneration)return;normalizeView();renderSettings();$('storageStatus').textContent=storageWorks?'本机工作区':'仅临时使用';
}
function openSearch(){if(window.ChanApp?.openSearch){window.ChanApp.openSearch();return;}openLibrary();requestAnimationFrame(()=>$('librarySearch').focus());}
function renderWatchlist(){$('watchlistRows').replaceChildren();$('catalogStatus').textContent='合成案例与导入数据 · 保存在此浏览器';}
$('openStockSearch').onclick=openSearch;
$('addStockButton').onclick=()=>go('import');
$('closeInspector').onclick=closeLibrary;
document.querySelectorAll('[data-mobile]').forEach(button=>button.onclick=()=>{if(button.dataset.mobile==='project'){go('project');return;}if(location.hash!=='#workbench')go('workbench');if(button.dataset.mobile==='chart')closeLibrary();else openInspector(button.dataset.mobile);});
$('structureTool').onclick=()=>openInspector('rules');
let magnet=false;$('crosshairTool').onclick=()=>{magnet=!magnet;chart?.setCrosshairMagnet(magnet);$('crosshairTool').setAttribute('aria-pressed',String(magnet));$('crosshairTool').textContent='光标吸附：'+(magnet?'开':'关');};

document.querySelectorAll('.tool-menu,.data-info').forEach(menu=>menu.addEventListener('toggle',()=>{if(menu.open)closeToolMenus(menu);}));
document.addEventListener('click',event=>{const owner=event.composedPath().find(node=>node instanceof Element&&node.matches('.tool-menu,.data-info'));closeToolMenus(owner);if(event.target.closest('.action-menu button,.action-menu a'))$('chartMenu').open=false;});
document.addEventListener('keydown',event=>{if(event.key!=='Escape'||document.querySelector('dialog[open]'))return;const menu=document.querySelector('.tool-menu[open],.data-info[open]');if(menu){closeToolMenus();menu.querySelector('summary').focus();}});
window.addEventListener('resize',()=>{if(innerWidth>760)closeLibrary();});


let productNotifyFrame=0;
function notifyProduct(){if(productNotifyFrame)return;productNotifyFrame=requestAnimationFrame(()=>{productNotifyFrame=0;window.dispatchEvent(new Event('chan-workbench-context'));});}
function productContext(){
 if(!state)return null;const input=payload(),d=ds(),step=currentStep(),snapshot=result();let source=structureScope()==='primary_model'||d.timeframe==='30m'?input:input.base_context;
 if(structureScope()==='primary_model'&&snapshot?.recursive_structure?.source?.matches)source={meta:input.meta,bars:snapshot.recursive_structure.source.matches.map(m=>input.bars[m.primary_index])};
 return {dataset:d,datasets:allResearchDatasets(),snapshot:result(),step:currentStep(),input,sourceBars:source?.bars||[],sourceMeta:source?.meta||null,groups:groupsFor(),selected:selectedElement(),layers:[...state.view.layers],clock:research.clock,centerLevel,structureScope:structureScope(),replayOpen:research.open,loading:!!chartLoad,error:engineError||'',notes:resolvedNotes(d,step).filter(row=>row.status!=='other').map(row=>row.note),noteMarkers:state.view.note_markers!==false,route:location.hash.slice(1).split('?')[0]||'workbench'};
}
async function importProductBundle(dataset,sources=[],{accept,followLatest=false}={}){
 if(!state)throw new Error('工作区尚未就绪');
 const byId=new Map(state.datasets.map(d=>[d.id,d]));let activeId=dataset.id;
 if(accept&&!accept())throw new DOMException('当前观察已变化。','AbortError');
 // Existing immutable datasets need navigation, not a new project generation.
 if(state.datasets.includes(dataset)&&sources.every(source=>allResearchDatasets().includes(source))){if(dataset!==ds())selectDataset(dataset.id);notifyProduct();return ds();}
 const signature=item=>JSON.stringify({instrument_id:item.instrument_id,timeframe:item.timeframe,source:item.source,timezone:item.timezone,synthetic:item.synthetic,semantics:item.timestamp_semantics,adjustment:item.adjustment,context:C.sourceContextMetadata(item),calendar:C.calendarMetadata(item),bars:item.bars});
 const incoming=[...sources,dataset],inserted=new Set();
 for(const original of incoming){
  if(!original||!C.supportedTimeframe(original.timeframe))throw new Error('当前数据源不支持这个周期');
  const item=C.sanitizeProject({schema_version:C.SCHEMA,datasets:[original],notes:[],view:{dataset_id:original.id}}).datasets[0],old=byId.get(item.id);
  if(old&&signature(old)!==signature(item)){
   const hash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(signature(item))))).map(x=>x.toString(16).padStart(2,'0')).join('');
   item.id=item.id.slice(0,72)+'-'+hash.slice(0,12);
   const version=byId.get(item.id);if(version&&signature(version)!==signature(item))throw new Error('数据版本指纹冲突，原工作区未修改');
  }
  byId.set(item.id,item);inserted.add(item.id);if(original===dataset)activeId=item.id;
 }
 if(accept&&!accept())throw new DOMException('当前观察已变化。','AbortError');
 if(followLatest){
  // Only replace superseded cache copies. Keep imports and any snapshots
  // referenced by a note, draft or watch entry.
  const pinned=new Set([...state.notes,...(state.watchlist||[])].map(row=>row.dataset_id));
  for(const [id,old] of byId){
   if(inserted.has(id)||pinned.has(id)||noteDrafts[id]?.trim()||old.market?.cache_status!=='last_verified')continue;
   if(incoming.some(d=>d.market?.provider===old.market.provider&&d.instrument_id===old.instrument_id&&
      d.timeframe===old.timeframe&&d.source===old.source&&d.adjustment===old.adjustment&&
      d.adjustment_method===old.adjustment_method&&d.timezone===old.timezone&&C.lastClosedAt(d)>=C.lastClosedAt(old)))byId.delete(id);
  }
 }
 const clean=C.sanitizeProject({...state,datasets:[...byId.values()]});
 if(followLatest){
  const range=chart?.getRange()||zoom,next=clean.datasets.find(d=>d.id===activeId),n=C.observationPlan(next).steps.at(-1)?.count||0;
  if(n){
   const span=range?Math.max(1,Math.round((range.end-range.start)*currentStep().count/100)+1):(innerWidth<=760?50:150);
   research.windows.set(viewKey(next),{from:new Date(barStart(next,Math.max(0,n-span))).toISOString(),
     to:new Date(barClose(next,n-1)).toISOString(),selected:null,centerLevel,centerOverview,structureScope:structureScope(),mobile_default_bars:innerWidth<=760?50:null});
  }
  zoom=null; // selectDataset must restore the new window, not save the old range over it.
 }
 state.datasets=clean.datasets;
 invalidateEngine();selectDataset(activeId);renderProject();await persist();notifyProduct();return ds();
}
function productDrill(start,end){
 const target=lowerDataset();if(!target)throw new Error('当前没有已加载且兼容的下级周期数据');const cutoff=currentStep().as_of,step=cutoffStep(target,cutoff),range=R.spanFor(target,start,end,step.count);if(!range)throw new Error('所选区间没有完整可用的下级K线');
 saveViewMemory();research.drill.push({id:ds().id,clock:research.clock,zoom:{...zoom},selected:selected?{...selected}:null,centerLevel,centerOverview,label:periodLabel(ds().timeframe)+'所选区间'});research.clock=cutoff;selectDataset(target.id);zoom={start:range.start/step.count*100,end:range.end/step.count*100};selected=null;renderBreadcrumb();drawChart();renderLinked();saveViewMemory();notifyProduct();
}
let weeklyPreview=null;
function weeklyPreviewFor(dataset){
 if(!state||!weeklyPreview||weeklyPreview.dataset!==dataset||ds()!==dataset||
    research.clock!==null||research.open||Date.now()>=weeklyPreview.candle.expiresAt)return null;
 return weeklyPreview.candle;
}
function setWeeklyPreview(dataset,candle){
 if((weeklyPreview?.candle||null)===candle&&(!candle||weeklyPreview.dataset===dataset))return;
 weeklyPreview=candle?{dataset,candle}:null;
 if(chartDataset===ds().id)chart?.setWeeklyPreview?.(weeklyPreviewFor(ds()));
 const panel=research.panels.get('1w');
 if(panel?.node.dataset.state==='ready')panel.chart?.setWeeklyPreview?.(weeklyPreviewFor(panel.dataset));
}
window.ChanWorkbench={
 context:productContext,
 structureDisplayed:()=>!!state&&chartDrawnKey===currentKey(),notify:notifyProduct,navigate:go,
 setWeeklyPreview,weeklyPreviewFor,
 selectDataset:id=>selectDataset(id),
 inspect(kind,id){const item=elements(kind).find(x=>x.id===id);if(!item)throw new Error('当前完整前缀中没有这个结构');selectElement(item);},
 openNotes(){openInspector('notes');renderNotes();$('noteText').focus();},
 openNote:id=>openChartNote(id),setNoteMarkers,
 setStructureScope(value){if(!['base30m','primary_model'].includes(value))throw new Error('观察模型无效');if(value===structureScope())return;saveViewMemory();state.view.structure_scope=value;state.view.center_level=0;centerLevel=0;centerOverview=false;selected=null;zoom=null;invalidateEngine();render();persistSoon();},
 setCenterLevel(value){if(!Number.isInteger(value)||value<0||value>8)throw new Error('结构级别应在L0—L8');centerLevel=value;state.view.center_level=value;centerOverview=false;invalidateEngine();renderRules();scheduleCompute();drawChart();persistSoon();},
 selectPeriod(period){const d=Object.values(R.relatedDatasets(ds(),allResearchDatasets())).find(x=>x.timeframe===period);if(!d)throw new Error('这个周期尚未加载');selectDataset(d.id);},
 setLayers(layers){if(!Array.isArray(layers)||layers.some(x=>!Object.hasOwn(KIND,x)))throw new Error('图层设置无效');state.view.layers=[...new Set(layers)];renderControls();drawChart();persistSoon();notifyProduct();},
 focusSpan(start,end){const range=R.spanFor(ds(),start,end,currentStep().count);if(!range)throw new Error('区间没有已完成且可用的K线');zoom={start:range.start/currentStep().count*100,end:range.end/currentStep().count*100};drawChart();saveViewMemory();},
 drillSpan:productDrill,
 async snapshotFor(datasetId,asOf,level=0,module='structure',scope=structureScope(),{signal}={}){
  const aborted=()=>new DOMException('当前观察已变化。','AbortError');
  if(signal?.aborted)return Promise.reject(aborted());
  const d=allResearchDatasets().find(x=>x.id===datasetId);if(!d)throw new Error('数据尚未载入');
  const step=asOf?cutoffStep(d,asOf):observationFor(d).steps.at(-1);if(!step||!step.count)throw new Error('当前时点无完整K线');
  const key=analysisKey(d,step,level,scope);
  const job=analyses.getOrCompute(key,()=>engine.run({action:'snapshot',payload:payloadFor(d,step,level,scope)},{observe:false,module,priority:'background'}));
  if(!signal)return job;
  // A foreground observation can share this cache entry. Cancel only this
  // consumer; never reject the shared computation underneath the main chart.
  return new Promise((resolve,reject)=>{
   const abort=()=>{signal.removeEventListener('abort',abort);reject(aborted());};
   signal.addEventListener('abort',abort,{once:true});
   job.then(value=>{signal.removeEventListener('abort',abort);if(!signal.aborted)resolve(value);},error=>{signal.removeEventListener('abort',abort);reject(error);});
  });
 },
 compare(geometries){return engine.run({action:'compare_strokes',payload:payload(),geometries});},
 importBundle:importProductBundle,
 async openTeachingCase(id){await loadExamples();const dataset=demos.find(row=>row.id===id&&row.synthetic===true);if(!dataset)throw new Error('这个合成案例未包含在当前版本中。');const sources=dataset.timeframe==='30m'?[]:demos.filter(row=>row.synthetic===true&&row.timeframe==='30m'&&R.compatible(dataset,row));return importProductBundle(dataset,sources);},
 replayBounds(){const p=plan();return {first:p.steps[0]?.as_of||null,last:p.steps.at(-1)?.as_of||null,timezone:ds().timezone};},
 seekReplay(timestamp){const p=plan(),at=Date.parse(timestamp);if(!Number.isFinite(at)||!p.steps.length||at<Date.parse(p.steps[0].as_of)||at>Date.parse(p.steps.at(-1).as_of))throw new Error('请选择已载入历史范围内的观察时点');const index=p.steps.findLastIndex(s=>Date.parse(s.as_of)<=at);setReplayIndex(index);},
 toggleReplay(){research.open=!research.open;if(!research.open)stopPlay();renderReplay();saveResearchPreferences();notifyProduct();},
 // Keep the existing API entry point as navigation; the charts stay expanded.
 toggleLinked:showLinkedCharts,
 fit(){zoom={start:0,end:100};drawChart();saveViewMemory();},
  resetChartView(){const n=currentStep().count;zoom=C.recentChartRange(n,innerWidth<=760?50:150);chart?.resetPriceScale?.();drawChart();saveViewMemory();},
 zoom(factor){if(!Number.isFinite(factor)||factor<=0)throw new Error('缩放倍率无效');const r=zoom||{start:0,end:100},width=Math.min(100,Math.max(1200/Math.max(12,currentStep().count),(r.end-r.start)*factor)),start=Math.max(0,Math.min((r.start+r.end-width)/2,100-width));zoom={start,end:start+width};drawChart();saveViewMemory();},
 tool(mode){if(!chart){if(mode==='none')return;throw new Error('请先等待图表完成加载');}chart.setTool?.(mode);},
 setIndicators(settings){chart?.setIndicators?.(settings);},
 setVisual(settings){chart?.setVisual?.(settings,result());},
 png(){if(!chart)throw new Error('图表尚未完成');return chart.png();},
 highlight(ids){chart?.highlight?.(ids);},
 viewport(){return {dataset_id:ds().id,as_of:currentStep().as_of,centerLevel,structureScope:structureScope(),range:chart?.getRange()||zoom,selected:selected?structuredClone(selected):null};},
 restoreViewport(view){if(view.dataset_id!==ds().id||view.as_of!==currentStep().as_of||view.centerLevel!==centerLevel||(view.structureScope||'base30m')!==structureScope())throw new Error('来源或观察时点已变化，不能恢复旧视图');const r=view.range;if(r&&[r.start,r.end].every(Number.isFinite)&&r.start>=0&&r.end<=100&&r.end>r.start)zoom={...r};selected=view.selected||null;drawChart();renderRules();saveViewMemory();},
 getPriceSpec(){return chart?.getPriceSpec?.()||window.ChanDisplay.priceSpec(state?ds().bars.slice(0,currentStep().count):[],displaySettings||{},state?ds():{});},
 getDisplaySettings(){return chart?.getDisplaySettings?.()||window.ChanDisplay.normalize(displaySettings||{});},
 setDisplaySettings(partial){displaySettings=window.ChanDisplay.normalize(partial,this.getDisplaySettings());chart?.setDisplaySettings?.(displaySettings);renderChartPrice();if(document.body.classList.contains('product-inspector-open'))renderRules();notifyProduct();return structuredClone(displaySettings);},
 getProject:projectForExport,
 restoreObservation(clock,asOf,open){if(clock===null){const latest=plan().steps.at(-1)?.as_of;if(latest!==asOf)throw new Error('原图数据已更新，请在最新图表重新核对。');latestReplay();}else{const value=C.timestamp(clock,ds().timezone);if(!value)throw new Error('原观察时点无效。');this.seekReplay(value);}if(typeof open==='boolean'){research.open=open;renderReplay();}return currentStep();},
 readLocal:key=>getStored(key),writeLocal:(key,value)=>writeStored(key,value),exportProject,toast
};

if(window.Site)window.Site.exportProject=exportProject;
(async function init(){
 if(location.protocol==='file:'){
  $('datasetKicker').textContent='本地文件直开暂不支持';
  $('datasetName').textContent='请通过本地服务或在线版打开';
  $('workbenchStatus').textContent='请通过本地 HTTP 服务或在线版打开';
  $('engineStatus').textContent='需通过 HTTP 服务启动';
  const warn=$('storageWarning');
  warn.replaceChildren(
   '浏览器安全限制不允许直接双击 index.html 运行内置缠论引擎。请任选其一：① 直接打开 ',
   Object.assign(document.createElement('a'),{href:'https://noahnan-max.github.io/Chanlun-Engine/',target:'_blank',rel:'noopener noreferrer',textContent:'GitHub Pages 免安装在线体验版 ↗'}),
   '（无需安装、100% 本机浏览器运算）；② 在项目目录终端运行 python3 scripts/serve.py --port 8871（Windows 用 python scripts/serve.py --port 8871），再用浏览器打开 http://127.0.0.1:8871/ 。'
  );
  warn.hidden=false;
  return;
 }
 try{if(document.querySelector('meta[name=chanlun-account-mode]')&&!window.ChanAccount)throw new Error('账号组件未能加载，请重新登录。');await window.ChanAccount?.ready;window.ChanWorkbenchCache?.prepare();await loadExamples();await loadWorkspace();if(window.ChanAccount){window.ChanAccount.flush=async()=>{clearTimeout(saveTimer);await persist();if(db&&storageWorks)await writeStored('note-drafts',noteDrafts);if(!storageWorks)throw new Error('本机保存失败，请先导出项目再退出。');};window.ChanAccount.exportProject=exportProject;window.ChanAccount.freeze=()=>{stopPlay();clearTimeout(computeTimer);engine.worker?.terminate();};}render();renderProject();showRoute();prepareOffline();}catch(error){window.ChanTelemetry?.report(error,{module:'system'});$('storageWarning').textContent='应用启动未完成：'+error.message;$('storageWarning').hidden=false;}
})();
})();
