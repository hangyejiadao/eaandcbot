/* Research desk: level ladder, chart toolbar and structure reading rendered from ChanApp context.
   Controls reuse the existing delegated data-product-* handlers; tools forward to the experience toolbar. */
(function(){
  'use strict';
  const $=id=>document.getElementById(id);
  const esc=value=>String(value??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const PERIODS={'1w':'周线','1d':'日线','60m':'60分钟','30m':'30分钟','15m':'15分钟','5m':'5分钟','1m':'1分钟'};
  const RELATION={above:'中枢上方',inside:'中枢内',below:'中枢下方',unknown:'中枢待形成'};
  const STAGES={forming:'形成中',center_closed:'中枢已结束',center_promoted:'中枢已升阶',departure_pending:'离开后待核',boundary_touch:'触及中枢边界',inside_position:'中枢区间内',unknown:'阶段待核'};
  const TYPES={consolidation:'盘整走势',uptrend:'上涨走势',downtrend:'下跌走势'};
  const FORCE={not_weaker:'未见减弱',weaker:'出现减弱',weakening:'出现减弱',unmeasured:'待测量',incomparable:'不可比'};
  const TOOLS=[['measure','测量','M3 17 17 3l4 4L7 21zM7 13l2 2M10 10l2 2M13 7l2 2'],['interval','区间套','M3 3h18v18H3zM8 8h8v8H8z'],['compare','比力度','M4 20V10M10 20V4M16 20v-7M22 20H2'],['conditions','条件','M6 3v12M18 9v12M6 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM18 3a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM6 15c0-4 12-2 12-6'],['display','显示方案','M4 5h16v11H4zM9 20h6M12 16v4']];
  const RAIL_KEY='chanlun-desk-rail';
  let api,workbench,workspace,panel,rail,ident,ladder,toolbar,status,inspector,mounted=false,tab='judge',railOpen=true,pending=0;
  const icon=(path,size=15)=>'<svg viewBox="0 0 24 24" width="'+size+'" height="'+size+'" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+path+'"/></svg>';
  const set=(node,html)=>{if(node&&node.__html!==html){node.innerHTML=html;node.__html=html;}};
  const time=(value,tz)=>value?window.ChanCore.formatTime(value,{timeZone:tz}):'—';
  function price(context,value){
    if(!Number.isFinite(value))return '—';
    try{const spec=window.ChanDisplay.priceSpec(context.dataset.bars,api.getDisplaySettings?.()||{},context.dataset);return window.ChanDisplay.formatPrice(value,spec);}catch{return value.toFixed(2);}
  }
  function quote(context,count=context.step?.count){
    const d=context.dataset,bars=d?.bars||[],last=bars[count-1],prev=bars[count-2];
    if(!last)return null;
    const change=prev?.close?(last.close-prev.close)/Math.abs(prev.close)*100:null;
    const closedAt=Date.parse(last.timestamp)+(d.timestamp_semantics==='bar_open'?({'30m':30,'60m':60}[d.timeframe]||0)*60000:0);
    return {close:last.close,change,closedAt};
  }
  const sideClass=change=>change==null?'':change>=0?'desk-up':'desk-down';
  const pct=change=>change==null?'':(change>=0?'+':'')+change.toFixed(2)+'%';

  let signalMemo={snapshot:null,level:null,rows:[]};
  function signalRecords(context){
    if(signalMemo.snapshot===context.snapshot&&signalMemo.level===context.centerLevel)return signalMemo.rows;
    const rows=computeSignalRecords(context);signalMemo={snapshot:context.snapshot,level:context.centerLevel,rows};return rows;
  }
  function computeSignalRecords(context){
    try{
      const signals=window.ChanSignalExplanation.coverage(context.snapshot,{level:context.centerLevel})?.signals;
      return (signals?.allRecords||signals?.records||[]).filter(row=>row.level===context.centerLevel&&!row.failed)
        .sort((a,b)=>String(b.knownAt||'').localeCompare(String(a.knownAt||'')));
    }catch{return [];}
  }
  const stamp=(value,tz)=>value?window.ChanCore.formatTime(value,{timeZone:tz,year:'always'}):'';
  function signalTime(context,row){
    const tz=context.dataset?.timezone;
    if(!row.formed)return '判断依据 '+stamp(row.knownAt,tz);
    const first=window.ChanTerms?.firstVisibility(context.snapshot,row.id)?.first_same_point?.as_of;
    return first?'回放首见 '+stamp(first,tz):'首见待核 · 点开查看';
  }

  /* ---------- watch rail ---------- */
  const cachedWatchQuotes=new WeakMap();
  function watchQuote(dataset){
    if(!cachedWatchQuotes.has(dataset)){
      const plan=window.ChanCore.observationPlan(dataset);
      cachedWatchQuotes.set(dataset,plan.blocked?null:quote({dataset},plan.steps.at(-1)?.count));
    }
    return cachedWatchQuotes.get(dataset);
  }
  function renderRail(context){
    const watch=context.watchlist||[],symbols=new Set(watch.map(row=>row.symbol)),quotes=new Map();
    for(const d of context.datasets||[]){
      if(!symbols.has(d.instrument_id)||d.synthetic||d.timeframe!=='30m'||d.market?.cache_status!=='last_verified')continue;
      const q=watchQuote(d);if(q&&(!quotes.has(d.instrument_id)||q.closedAt>quotes.get(d.instrument_id).q.closedAt))quotes.set(d.instrument_id,{d,q});
    }
    const watchRows=watch.map(item=>{
      const active=context.dataset.instrument_id===item.symbol,stored=quotes.get(item.symbol);
      const d=active?context.dataset:stored?.d,q=active?quote(context):stored?.q;
      const period=PERIODS[d?.timeframe],when=q&&Number.isFinite(q.closedAt)?time(q.closedAt,d.timezone):null;
      const label=when?(active&&context.clock?'回放 · ':'')+when+' · '+period:item.symbol;
      return '<button type="button" class="desk-watch'+(active?' is-active':'')+'" data-product-open-watch="'+esc(item.symbol)+'" title="'+esc(item.symbol+(when?' · '+period+'收盘 '+q.close+' · '+when:''))+'"><b>'+esc(item.name||item.symbol)+'</b>'+
        '<span class="desk-num '+sideClass(q?.change)+'">'+(q?esc(price({dataset:d},q.close)):'—')+'</span><small>'+esc(label)+'</small><small class="desk-num '+sideClass(q?.change)+'">'+esc(pct(q?.change))+'</small></button>';
    }).join('');
    set(rail,'<div class="desk-rail-head"><span>自选</span><button type="button" class="desk-icon-button" data-product-action="search" aria-label="添加证券">'+icon('M12 5v14M5 12h14')+'</button><button type="button" class="desk-icon-button" data-desk-rail-toggle aria-label="收起列表">'+icon('M15 6l-6 6 6 6')+'</button></div>'+
      '<div class="desk-rail-list">'+(watchRows||'<p class="desk-hint">还没有自选。搜索证券后点“加自选”。</p>')+'</div>');
  }

  /* ---------- identity row ---------- */
  function cacheNote(context){
    if(!context.dataset.market)return '';
    const {freshness,status,newerClose,reading,readFailed}=context.market||{},replay=context.clock!==null||context.replayOpen;
    const position=status?.interest_queue_position,waiting=status?.interest_waiting;
    const ranked=freshness?.pending&&status?.update_state==='queued'&&Number.isInteger(position)&&position>0;
    const rank=ranked?' · 排队 · 第'+position+'位':'';
    const queueHint=ranked&&Number.isInteger(waiting)&&waiting>0?' title="当前排队'+waiting+'只证券"':'';
    const notice=freshness?.text?' · <span class="desk-cache-note" data-market-freshness="'+esc(freshness.state)+'" role="status"'+queueHint+'>'+esc(freshness.text+rank)+'</span>':'';
    if(reading)return notice+' · <span class="desk-cache-note">正在读取新K线</span>';
    if(newerClose!=null){
      const label=readFailed?'读取未完成':'新K线可读',title='缓存已到 '+time(newerClose,context.dataset.timezone);
      return notice+' · '+(replay?'<span class="desk-cache-note" title="'+esc(title)+'">'+label+'</span>':
        '<button type="button" class="text-button desk-cache-note" data-product-refresh-cache title="'+esc(title)+'">'+(readFailed?'重试更新':'读取最新K线')+'</button>');
    }
    return notice;
  }
  function renderIdent(context){
    const d=context.dataset;if(!d)return;
    const q=quote(context),watched=(context.watchlist||[]).some(row=>row.symbol===d.instrument_id);
    const week=context.market?.formingWeek;
    const forming=week?' · <span class="desk-cache-note" title="开 '+esc(week.open)+'、高 '+esc(week.high)+'、低 '+esc(week.low)+'、现价 '+esc(week.close)+'。结构和信号按已收盘周线计算。">未收盘 '+esc(price(context,week.close))+' · 行情截至 '+esc(time(week.asOf,d.timezone))+'</span>':'';
    const source=d.synthetic?'教学示例':d.market?
      (d.source||'历史行情').split(' · ',1)[0]+({forward:' · 前复权',backward:' · 后复权',none:' · 不复权'}[d.adjustment]||''):(d.source||'历史行情');
    set(ident,'<button type="button" class="desk-icon-button desk-rail-open" data-desk-rail-toggle aria-label="展开列表">'+icon('M4 6h16M4 12h16M4 18h16')+'</button>'+
      '<h1>'+esc(d.display_name||d.instrument_id)+'</h1><span class="desk-chip" title="'+esc(d.source||source)+'">'+esc(d.instrument_id+' · '+source)+'</span>'+
      (q?'<span class="desk-price desk-num"><strong title="所示周期的K线收盘价：'+esc(q.close)+'">'+esc(price(context,q.close))+'</strong><span title="较上一根K线" class="'+sideClass(q.change)+'">'+esc(pct(q.change))+'</span></span>':'')+
      '<span class="desk-meta desk-num">'+(context.clock?'<b class="desk-replay-flag">回放中</b> ':'')+
      (q?'收盘截至 '+esc(time(q.closedAt,d.timezone)):'暂无已完成K线')+' · '+esc(PERIODS[d.timeframe]||d.timeframe)+
      ' · '+esc(context.step?.count||0)+'根'+forming+cacheNote(context)+'</span>'+
      '<span class="desk-actions"><button type="button" class="desk-btn" data-product-action="watchCurrent" aria-pressed="'+watched+'">'+icon('m12 3 2.6 5.6 6 .6-4.5 4 1.3 6L12 16l-5.4 3.2 1.3-6-4.5-4 6-.6z')+'<span>'+(watched?'已自选':'加自选')+'</span></button>'+
      '<button type="button" class="desk-btn" data-product-action="share">'+icon('M4 12v7a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-7M16 6l-4-4-4 4M12 2v14')+'<span>分享</span></button>'+
      '<button type="button" class="desk-btn desk-btn-primary" data-desk-replay aria-pressed="'+!!context.replayOpen+'">'+(context.replayOpen?icon('M6 6h12v12H6z'):'<svg viewBox="0 0 24 24" width="15" height="15" fill="currentColor" aria-hidden="true"><path d="M8 5v14l11-7z"/></svg>')+'<span>'+(context.replayOpen?'结束回放':'回放')+'</span></button></span>');
  }

  /* ---------- level ladder ---------- */
  function renderLadder(context){
    const rows=context.periodSummaries||[],active=context.dataset?.timeframe;
    if(!rows.length){set(ladder,'');return;}
    set(ladder,rows.map(row=>{
      const s=row.summary||{},rel=s.relation||'unknown',latest=row.latestSignal,counts=row.signalCounts||{};
      const loadable=row.available||row.canLoad;
      const trend=row.error?'读取未完成':s.title?(TYPES[s.direction]||String(s.title).replace(/。$/,'').replace(/走势形成中$/,'').replace(/^本级走势/,'')||'待核'):row.loading?'计算中':row.canLoad?'可载入':row.available?'待核':'暂无数据';
      const chip=latest?'<span class="desk-sig desk-sig-'+esc(latest.side)+'">'+esc(latest.code)+'</span>':counts.pending?'<span class="desk-sig is-pending">待核 '+esc(counts.pending)+'</span>':'';
      const sub=row.loading?'核对本周期':row.error||!row.available?(row.canLoad?'点击读取该周期':'缺少可用结构'):
        rel==='unknown'?(s.stage==='forming'?'不足三段，中枢待形成':'中枢待核'):RELATION[rel]+(s.range?' '+price(context,s.range.zd)+'–'+price(context,s.range.zg):'');
      return '<button type="button" class="desk-level'+(row.period===active?' is-active':'')+'" data-product-period="'+esc(row.period)+'"'+(loadable?'':' disabled')+' aria-pressed="'+(row.period===active)+'">'+
        '<span class="desk-glyph" data-relation="'+esc(rel)+'" aria-hidden="true"><i class="desk-glyph-axis"></i><i class="desk-glyph-zone"></i><i class="desk-glyph-dot"></i></span>'+
        '<span class="desk-level-text"><span class="desk-level-name">'+esc(row.label||PERIODS[row.period])+chip+'</span><strong><span>'+esc(trend)+'</span><i class="desk-glyph-bar" data-relation="'+esc(rel)+'"></i></strong><small>'+esc(sub)+'</small></span></button>';
    }).join(''));
  }

  /* ---------- chart toolbar ---------- */
  function renderToolbar(context){
    const layers=context.layers||[],visual=context.visual||{},ind=context.indicators||{};
    const on=value=>' aria-pressed="'+!!value+'"';
    const enabled=key=>Array.isArray(ind[key])?ind[key].some(row=>row.enabled):!!ind[key]?.enabled;
    const swatch=color=>'<i class="desk-swatch" style="background:'+color+'"></i>';
    const palette=window.ChanTheme?.chart||{};
    const structure=[['layer','stroke','笔',swatch(palette.stroke)],['layer','segment','线段',swatch(palette.segment)],['layer','center','中枢',swatch(palette.center)],['visual','moves','走势',''],['visual','signals','买卖点','<i class="desk-swatch desk-swatch-split"></i>'],['visual','divergence','背驰',''],['layer','fractal','分型','']];
    const toolActive=name=>context.tool===name||(name==='conditions'&&!$('experienceConditions')?.hidden);
    set(toolbar,'<div class="desk-group" role="group" aria-label="结构图层"><span class="desk-group-label">结构</span>'+
      structure.map(([kind,key,label,mark])=>'<button type="button" class="desk-toggle" data-product-'+kind+'="'+key+'"'+on(kind==='layer'?layers.includes(key):visual[key])+'>'+mark+label+'</button>').join('')+'</div>'+
      '<div class="desk-group" role="group" aria-label="指标"><span class="desk-group-label">指标</span>'+
      ['ma','ema','boll','macd'].map(key=>'<button type="button" class="desk-toggle" data-product-indicator-toggle="'+key+'"'+on(enabled(key))+'>'+key.toUpperCase()+'</button>').join('')+
      '<button type="button" class="desk-toggle desk-toggle-icon" data-product-action="indicators" aria-label="指标参数">'+icon('M4 7h10M18 7h2M4 17h4M12 17h8M14 4v6M8 14v6')+'</button></div>'+
      '<span class="desk-spacer"></span>'+
      '<div class="desk-group" role="group" aria-label="看图工具">'+TOOLS.map(([key,label,path])=>'<button type="button" class="desk-toggle desk-tool" data-desk-tool="'+key+'"'+on(toolActive(key))+' title="'+label+'">'+icon(path)+'<span>'+label+'</span></button>').join('')+'</div>'+
      '');
  }

  /* ---------- chart status line ---------- */
  function renderStatus(context){
    const records=signalRecords(context),formed=records.filter(row=>row.formed);
    const inWindow=$('productWindowSignals')?.dataset.formed;
    const levelSelect=$('productCenterLevel');
    const options=levelSelect?[...levelSelect.options].map(o=>'<option value="'+esc(o.value)+'"'+(Number(o.value)===context.centerLevel?' selected':'')+'>L'+esc(o.value)+' · '+esc(o.textContent)+'</option>').join(''):'';
    const engine=$('engineStatus')?.textContent||'';
    set(status,'<span class="desk-live'+(context.error?' is-error':context.loading?' is-busy':'')+'">'+esc(context.error?'计算出错':context.loading?'正在计算':'引擎就绪')+'</span>'+
      '<span class="desk-num">'+(inWindow!=null?'本图 '+esc(inWindow)+' 个已形成买卖点 · ':'')+'本级历史 '+formed.length+' 个</span>'+
      (context.market?.message?'<span class="desk-hint">'+esc(context.market.message)+'</span>':'')+
      '<span class="desk-spacer"></span>'+(options?'<label class="desk-level-select"><span>结构级别</span><select data-desk-center-level aria-label="结构级别">'+options+'</select></label>':'')+
      '<span class="desk-hint" title="'+esc(engine)+'">'+esc(context.summary?.level?.label||'')+'</span>'+
      '<div class="desk-group" role="group" aria-label="缩放"><button type="button" class="desk-toggle desk-toggle-icon" data-product-action="zoomOut" aria-label="缩小">'+icon('M5 12h14',14)+'</button><button type="button" class="desk-toggle desk-toggle-icon" data-product-action="zoomIn" aria-label="放大">'+icon('M12 5v14M5 12h14',14)+'</button><button type="button" class="desk-toggle desk-toggle-icon" data-product-action="resetChartView" aria-label="显示全图">'+icon('M3 12a9 9 0 1 0 3-6.7M3 4v5h5',14)+'</button><button type="button" class="desk-toggle desk-toggle-icon" data-product-action="fullscreen" aria-label="全屏">'+icon('M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5',14)+'</button></div>');
  }

  /* ---------- inspector ---------- */
  function judgePane(context){
    const sum=context.summary?.sections||{},obs=context.observations||{},cur=sum.current||{},center=sum.center||{},force=sum.force||{};
    const d=context.dataset,tz=d?.timezone,latestPrice=context.summary?.source?.latestPrice??quote(context)?.close;
    const title=TYPES[cur.type]||String(cur.text||'走势待核').replace(/。$/,'');
    const forming=cur.completion==='forming'||cur.tailForming;
    const formed=signalRecords(context).filter(row=>row.formed),last=formed[0];
    const metric=(force.metrics||[]).find(row=>row.comparable&&Array.isArray(row.areas))||{},areas=metric.areas||force.areas||[];
    const max=Math.max(...areas.map(Math.abs),1e-9);
    const rel=center.relation||'unknown';
    let html='<section class="desk-verdict"><p class="desk-eyebrow">'+esc((PERIODS[d?.timeframe]||'')+' · '+(context.summary?.level?.label||'')+' · 截至 '+time(context.step?.as_of,tz))+'</p>'+
      '<h2>'+esc(title)+(cur.type?'<span class="desk-state'+(forming?' is-forming':'')+'">'+(forming?'形成中':'已完成')+'</span>':'')+'</h2>'+
      '<p>'+esc(center.text||cur.text||'当前数据尚不足以形成结构判断。')+'</p></section>';
    if(context.summary?.source?.status==='incomplete'){
      const warnings=context.summary.source.warnings||[];
      html+='<section class="desk-section"><h3>数据连续性</h3>'+warnings.slice(1).map(message=>'<p class="desk-note">'+esc(message)+'</p>').join('')+'</section>';
    }
    html+='<div class="desk-kpis desk-num">'+
      '<button type="button" class="desk-kpi"'+(center.centerId?' data-product-inspect-kind="center" data-product-inspect-id="'+esc(center.centerId)+'"':'')+'><span>当前中枢</span><strong>'+(center.range?esc(price(context,center.range.zd)+' – '+price(context,center.range.zg)):'待形成')+'</strong><small>'+esc(STAGES[center.stage]||'')+'</small></button>'+
      '<div class="desk-kpi"><span>价格位置</span><strong class="'+(rel==='below'?'desk-down':rel==='above'?'desk-up':'')+'">'+esc({below:'↓ 中枢下方',above:'↑ 中枢上方',inside:'中枢内'}[rel]||'—')+'</strong><small>收盘价 '+esc(price(context,latestPrice))+'</small></div>'+
      '<button type="button" class="desk-kpi" data-product-judgment="divergence"><span>力度比较'+(metric.label?' · '+esc(metric.label):'')+'</span><strong>'+esc(FORCE[force.forceState]||(force.text?String(force.text).replace(/^已测量，?/,'').replace(/。$/,''):'待测量'))+'</strong>'+
        (areas.length===2?'<span class="desk-force"><i style="--w:'+(Math.abs(areas[0])/max*100).toFixed(0)+'%"></i><i class="is-late" style="--w:'+(Math.abs(areas[1])/max*100).toFixed(0)+'%"></i></span>':'')+'</button>'+
      (last?'<button type="button" class="desk-kpi" data-product-show-signal="'+esc(last.id)+'"><span>最近买卖点</span><strong class="'+(last.side==='buy'?'desk-up':'desk-down')+'">'+esc(last.code+' '+last.label)+'</strong><small>'+esc(price(context,last.price)+' · 依据 '+String(last.knownAt||'').slice(5,10).replace('-','/'))+'</small></button>':'<div class="desk-kpi"><span>最近买卖点</span><strong>暂无</strong><small>本级尚无已形成点</small></div>')+
      '</div>';
    const L=obs.levels;
    if(L&&[L.gg,L.zg,L.zd,L.dd].every(Number.isFinite)&&Number.isFinite(latestPrice)){
      const hi=Math.max(L.gg,latestPrice),lo=Math.min(L.dd,latestPrice),span=(hi-lo)||1,H=176,y=v=>8+(hi-v)/span*(H-16);
      let prev=-99;const ticks=[['GG',L.gg],['ZG',L.zg],['ZD',L.zd],['DD',L.dd]].map(([k,v])=>{let t=y(v);if(t-prev<16)t=prev+16;prev=t;return [k,v,t];});
      html+='<section class="desk-section"><h3>价位尺<small>中枢与外围高低点</small></h3><div class="desk-ruler desk-num" style="height:'+H+'px"><div class="desk-ruler-band" style="top:'+y(L.zg).toFixed(1)+'px;height:'+(y(L.zd)-y(L.zg)).toFixed(1)+'px"></div>'+
        ticks.map(([k,v,t])=>'<div class="desk-ruler-tick" style="top:'+t.toFixed(1)+'px"><b>'+k+'</b><em>'+esc(price(context,v))+'</em></div>').join('')+
        '<div class="desk-ruler-now is-'+esc(rel)+'" style="top:'+y(latestPrice).toFixed(1)+'px"><i></i><span>收盘价 '+esc(price(context,latestPrice))+'</span></div></div></section>';
    }
    const steps=obs.phaseSteps||[];
    if(steps.length){
      const now=steps.findIndex(step=>step.state!=='known');
      html+='<section class="desk-section"><h3>阶段<small>点击查看依据</small></h3><div class="desk-steps" style="--n:'+steps.length+'">'+steps.map((step,i)=>{
        const done=step.state==='known'&&(now<0?i<steps.length-1:i<now),current=now<0?i===steps.length-1:i===now;
        return '<button type="button" class="desk-step'+(done?' is-done':'')+(current?' is-now':'')+'" data-experience-phase="'+i+'" title="'+esc(step.detail||'')+'"><i>'+(done?'✓':i+1)+'</i><span>'+esc(step.label)+'</span></button>';}).join('')+'</div></section>';
    }
    const branches=obs.branches||[];
    if(branches.length||obs.message){
      html+='<section class="desk-section"><h3>下一步观察<small>条件，不代表必然发生</small></h3>'+(obs.message?'<p class="desk-note">'+esc(obs.message)+'</p>':'')+
        branches.map((b,i)=>'<button type="button" class="desk-branch'+(b.active?' is-active':'')+'" data-desk-branch="'+i+'"><i aria-hidden="true"></i><b>'+esc(b.label)+(b.active?'<span>当前位置</span>':'')+'</b><small>'+esc(b.condition)+'</small>'+(b.active&&b.meaning?'<small class="desk-branch-meaning">'+esc(b.meaning)+'</small>':'')+'</button>').join('')+'</section>';
    }
    html+='<section class="desk-section"><h3>依据</h3><div class="desk-evidence">'+
      (cur.nodeIds?.[0]?'<button type="button" data-product-inspect-kind="type" data-product-inspect-id="'+esc(cur.nodeIds[0])+'">走势依据 ↗</button>':'')+
      (center.centerId?'<button type="button" data-product-inspect-kind="center" data-product-inspect-id="'+esc(center.centerId)+'">中枢依据 ↗</button>':'')+
      '<button type="button" data-product-judgment="divergence">背驰与力度 ↗</button><button type="button" data-product-judgment="signals">买卖点依据 ↗</button><button type="button" data-product-judgment="nesting">级别与嵌套 ↗</button></div></section>';
    return html;
  }
  function signalsPane(context){
    const records=signalRecords(context);
    const formed=records.filter(row=>row.formed),buy=formed.filter(row=>row.side==='buy').length;
    if(!records.length)return '<p class="desk-hint">当前级别没有已形成或形成中的可用点位。</p>';
    return '<div class="desk-kpis desk-num"><div class="desk-kpi"><span>已形成</span><strong>'+formed.length+' 个</strong></div><div class="desk-kpi"><span>买 / 卖</span><strong><span class="desk-up">买 '+buy+'</span> · <span class="desk-down">卖 '+(formed.length-buy)+'</span></strong></div></div>'+
      '<section class="desk-section"><h3>时间线<small>点开查看依据</small></h3><div class="desk-timeline">'+records.slice(0,80).map(row=>
        '<div class="desk-tl desk-tl-'+esc(row.side)+(row.formed?'':' is-pending')+'"><button type="button" class="desk-tl-main" data-product-show-signal="'+esc(row.id)+'"><span class="desk-sig desk-sig-'+esc(row.side)+(row.formed?'':' is-pending')+'">'+esc(row.code)+'</span><span>'+esc(row.label+' · '+(row.displayState||row.state))+'</span><b class="desk-num '+(row.side==='buy'?'desk-up':'desk-down')+'">'+esc(price(context,row.price))+'</b><small class="desk-num">'+esc(signalTime(context,row))+'</small></button>'+
        (row.formed&&row.localizable?'<button type="button" class="desk-icon-button" data-product-locate-signal="'+esc(row.id)+'" aria-label="在图上定位">'+icon('M12 2v4M12 18v4M2 12h4M18 12h4M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8z')+'</button>':'')+'</div>').join('')+'</div></section>';
  }
  function renderInspector(context){
    const notes=(context.notes||[]).length,signals=signalRecords(context).filter(row=>row.formed).length;
    const cur=context.summary?.sections?.current||{},center=context.summary?.sections?.center||{};
    set(inspector.querySelector('.desk-peek'),'<b>'+esc(TYPES[cur.type]||String(cur.text||'结构研判').replace(/。$/,''))+'</b>'+(cur.type?'<span class="desk-state'+(cur.completion==='forming'||cur.tailForming?' is-forming':'')+'">'+(cur.completion==='forming'||cur.tailForming?'形成中':'已完成')+'</span>':'')+'<span>'+esc(RELATION[center.relation]?'价格在'+RELATION[center.relation]:'')+'</span>');
    set(inspector.querySelector('.desk-tabs'),[['judge','研判',''],['signals','买卖点',signals],['notes','笔记',notes]].map(([key,label,count])=>'<button type="button" role="tab" data-desk-tab="'+key+'" aria-selected="'+(tab===key)+'">'+label+(count!==''?'<span>'+count+'</span>':'')+'</button>').join(''));
    for(const pane of inspector.querySelectorAll('.desk-pane'))pane.hidden=pane.dataset.pane!==tab;
    const notesPanel=$('notesPanel');
    if(notesPanel&&inspector.contains(notesPanel))notesPanel.hidden=tab!=='notes';
    if(tab==='judge')set(inspector.querySelector('[data-pane="judge"]'),judgePane(context));
    if(tab==='signals')set(inspector.querySelector('[data-pane="signals"]'),signalsPane(context));
  }

  /* ---------- other pages ---------- */
  function ensure(id,cls,anchor){
    let node=$(id);if(node&&anchor&&node.previousElementSibling===anchor)return node;if(!anchor)return null;
    if(!node){node=document.createElement('section');node.id=id;node.className=cls;}
    anchor.after(node);return node;
  }
  function renderPalette(){
    const palette=ensure('deskPalette','desk-page-section desk-palette',$('nativeProfileCard'));
    if(palette){
      const current=document.documentElement.dataset.theme;
      set(palette,'<div class="desk-page-section-head"><h2>界面配色</h2><p>全站与图表同步切换，保存在本机。</p></div><div class="desk-palette-options">'+
        [['dark','石墨蓝','冷色深底，现代金融终端','#0a0d12','#11161d','#5b9bff','#f0616d','#22ab94'],['ink','墨金','暖黑与金色，宋体标题','#0d0c0b','#151412','#d9a54a','#e2574c','#3fae8c'],['cyan','宣纸','暖白浅色，适合白天长读','#f4f1ea','#fffdf8','#a66d10','#c8392f','#1d7f63']].map(([key,name,desc,bg,surface,accent,up,down])=>
          '<button type="button" class="desk-palette-card" data-product-theme="'+key+'" aria-pressed="'+(current===key)+'"><span class="desk-palette-preview" style="background:'+bg+'"><i style="background:'+surface+'"></i><i style="background:'+accent+'"></i><i style="background:'+up+'"></i><i style="background:'+down+'"></i></span><b>'+name+'</b><small>'+desc+'</small></button>').join('')+'</div>');
    }
  }

  /* ---------- render loop ---------- */
  function render(){
    pending=0;const context=api.context();if(!context?.dataset)return;
    const root=document.documentElement.style,header=document.querySelector('.app-header'),nav=[...document.querySelectorAll('.mobile-bottom-nav,.native-product-nav')].find(node=>node.getBoundingClientRect().height>0&&getComputedStyle(node).position==='fixed');
    root.setProperty('--desk-top',(header?.getClientRects().length&&getComputedStyle(header).position!=='fixed'?header.getBoundingClientRect().height:0)+'px');
    const navBox=nav?nav.getBoundingClientRect():null;
    root.setProperty('--desk-sheet-bottom',(navBox&&innerWidth<1100&&navBox.top>innerHeight/2?Math.max(0,innerHeight-navBox.top+8):0)+'px');
    renderPalette();renderRail(context);renderIdent(context);renderLadder(context);renderToolbar(context);renderStatus(context);renderInspector(context);
  }
  const schedule=()=>{if(!pending)pending=requestAnimationFrame(render);};

  function setRail(open,persist){
    railOpen=open;document.body.classList.toggle('desk-rail-closed',!open);
    if(persist)try{localStorage.setItem(RAIL_KEY,open?'open':'closed');}catch{}
  }
  function forwardTool(key){
    const button=document.querySelector('#experienceChartToolbar [data-experience="'+key+'"]');
    if(button)button.click();else api.startTool?.(key);
    schedule();
  }

  function mount(){
    if(mounted)return;
    api=window.ChanApp;workbench=window.ChanWorkbench;workspace=document.querySelector('#view-workbench>.workspace');panel=workspace?.querySelector('.chart-panel');
    const chartArea=panel?.querySelector('.experience-chart-area');
    if(!api||!workspace||!panel||!chartArea)return;
    mounted=true;document.body.classList.add('chan-desk');
    const make=(tag,id,cls,label)=>{const node=document.createElement(tag);node.id=id;node.className=cls;if(label)node.setAttribute('aria-label',label);return node;};
    rail=make('aside','deskRail','desk-rail','自选证券');
    ident=make('section','deskIdent','desk-ident','当前证券');
    ladder=make('nav','deskLadder','desk-ladder','级别阶梯：点击切换主图级别');
    toolbar=make('div','deskToolbar','desk-toolbar','图表工具栏');toolbar.setAttribute('role','toolbar');
    status=make('div','deskStatus','desk-status','图表状态');
    inspector=make('aside','deskInspector','desk-inspector','结构研判');
    inspector.innerHTML='<button type="button" class="desk-peek" data-desk-sheet aria-expanded="false"></button><div class="desk-tabs" role="tablist" aria-label="研判面板"></div><div class="desk-pane" data-pane="judge" role="tabpanel"></div><div class="desk-pane" data-pane="signals" role="tabpanel" hidden></div><div class="desk-pane" data-pane="notes" role="tabpanel" hidden></div>';
    workspace.prepend(rail,ident,ladder);
    panel.before(inspector);
    panel.prepend(toolbar);chartArea.after(status);
    const notes=$('notesPanel');if(notes)inspector.querySelector('[data-pane="notes"]').append(notes);
    try{railOpen=localStorage.getItem(RAIL_KEY)!=='closed';}catch{}
    setRail(railOpen,false);

    document.addEventListener('click',event=>{
      const target=event.target instanceof Element?event.target:null;if(!target)return;
      if(target.closest('[data-desk-rail-toggle]')){setRail(!railOpen,true);return;}
      if(target.closest('[data-desk-replay]')){api.toggleReplay();schedule();return;}
      const tool=target.closest('[data-desk-tool]');if(tool){forwardTool(tool.dataset.deskTool);return;}
      const tabButton=target.closest('[data-desk-tab]');if(tabButton){tab=tabButton.dataset.deskTab;inspector.classList.add('is-open');render();return;}
      if(target.closest('[data-desk-sheet]')){const open=!inspector.classList.contains('is-open');inspector.classList.toggle('is-open',open);target.closest('[data-desk-sheet]').setAttribute('aria-expanded',String(open));return;}
      const branch=target.closest('[data-desk-branch]');
      if(branch){const step=api.context()?.observations?.branches?.[Number(branch.dataset.deskBranch)];if(step)window.ChanExperience?.openPhase?.(step,true);return;}
    });
    document.addEventListener('change',event=>{const select=event.target.closest?.('[data-desk-center-level]');if(select)api.setCenterLevel(Number(select.value));});
    api.subscribe(schedule);
    window.addEventListener('chan-theme-change',schedule);
    window.addEventListener('resize',schedule);
    window.addEventListener('hashchange',()=>setTimeout(schedule,50));
    new MutationObserver(schedule).observe($('productSignalStatus')||document.body,{childList:true,subtree:true,attributes:true,attributeFilter:['data-formed']});
    render();
  }
  window.ChanDesk={mount};
  function connect(){
    if(window.ChanExperience?.uiReady&&document.body.classList.contains('chan-native-fidelity'))window.ChanExperience.uiReady.then(()=>setTimeout(mount,0)).catch(()=>{});
    else setTimeout(connect,100);
  }
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',connect,{once:true});else connect();
})();
