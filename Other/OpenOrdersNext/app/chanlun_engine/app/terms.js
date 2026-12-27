// Contextual explanations share the same definitions in the chart and inspector.
(function(){
'use strict';
const terms={
 inclusion:{title:'包含关系',summary:'相邻两根K线中，一根的高低范围包住另一根，就是包含关系。',reading:'先看合并后的K线，再看分型位置。'},
 fractal:{title:'分型',summary:'处理包含后，中间K线的高低点都高于两侧是顶分型，都低于两侧是底分型。',reading:'图上▼是顶、▲是底，点选可看三根K线的位置。'},
 stroke:{title:'笔',summary:'笔连接符合条件的一顶一底，表示一段上涨或下跌。',reading:'看细线的两个端点，虚线表示还在形成。'},
 segment:{title:'线段',summary:'线段由多笔组成，表示更大一段上涨或下跌。',reading:'看紫色线条和两端，实线表示已确认，虚线表示形成中。'},
 center:{title:'中枢',summary:'中枢是连续走势共同重叠的价格区间。',reading:'看图中的色框，按当前观察模型核对组成、重叠范围与结构级别。'},
 timeframe:{title:'周期与级别',summary:'周期是每根K线覆盖的时间，理论级别是结构之间的层次。',reading:'用周期控件切换主图，在图层设置里选择结构递归级别；观察模型另行声明。'},
 replay:{title:'历史回放',summary:'历史回放按时间展示当时已经出现的数据和结构。',reading:'沿时间向前查看图上的变化。'},
 confirmation:{title:'已确认与形成中',summary:'已确认表示所需条件已满足，形成中表示还在等待后续K线。',reading:'看实线与虚线，再点选结构查看时间和范围。'}
};
function contextualTerm(key,item){
 const term=terms[key];if(!term||!['center','timeframe'].includes(key))return term;
 const context=window.ChanWorkbench?.context?.(),graph=context?.snapshot?.recursive_structure;
 const names={'30m':'30分钟','60m':'60分钟','1d':'日线','1w':'周线'};
 const basis=graph?.scope_identity?.basis_timeframe||graph?.minimum_resolution||(context?.structureScope==='primary_model'?context?.dataset?.timeframe:context?.structureScope==='base30m'?'30m':null);
 if(!names[basis])return term;
 const level=[item?.level,item?.value?.level,context?.centerLevel].find(value=>Number.isInteger(value)&&value>=0)??0;
 const scope=graph&&(graph.scope_identity?.basis_timeframe||graph.minimum_resolution)&&window.ChanSignalExplanation?.scopeLabel?window.ChanSignalExplanation.scopeLabel(context.snapshot,level):names[basis]+'基准'+(level?'以上'+level+'层':'');
 const chart=names[context?.dataset?.timeframe];
 return {...term,reading:term.reading+(key==='timeframe'&&chart?'当前主图为'+chart+'，结构观察为'+scope+'。':'当前观察层为'+scope+'。')};
}
const esc=value=>String(value).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const card=document.createElement('div');
card.id='termPopover';card.className='term-popover';card.hidden=true;
card.setAttribute('role','dialog');card.setAttribute('aria-modal','false');card.setAttribute('aria-labelledby','termTitle');
document.body.append(card);
const signalSheet=document.createElement('dialog');signalSheet.id='signalDetailDialog';signalSheet.className='signal-detail-dialog';signalSheet.setAttribute('aria-labelledby','termTitle');document.body.append(signalSheet);
signalSheet.addEventListener('cancel',event=>{event.preventDefault();const origin=active?.trigger;close();returnFocus(origin);});
let active=null,pinned=false,suppressFocus=false,hoverTimer,hideTimer,onDetail=()=>{},onSource=null,onPatternTrace=null,traceController=null;
const patternVisibilityCache=new Map();
const visibilityKey=(snapshot,id)=>JSON.stringify([snapshot?.engine_profile?.profile_fingerprint,snapshot?.input_sha256,snapshot?.as_of,id]);
const firstVisibility=(snapshot,id)=>snapshot?.input_sha256?patternVisibilityCache.get(visibilityKey(snapshot,id)):null;
function returnFocus(origin){suppressFocus=true;const id=origin?.getAttribute('data-engine-signal-id'),target=origin?.isConnected?origin:id?[...document.querySelectorAll('[data-engine-signal-id]')].find(node=>node.getAttribute('data-engine-signal-id')===id)||document.getElementById('chart'):null;target?.focus({preventScroll:true});suppressFocus=false;}
function close(){
 clearTimeout(hoverTimer);clearTimeout(hideTimer);
 traceController?.abort();traceController=null;
 active?.trigger?.setAttribute('aria-expanded','false');
 card.hidden=true;card.classList.remove('signal-explanation','signal-sheet-card');card.removeAttribute('data-signal-id');active=null;pinned=false;
 if(signalSheet.open)signalSheet.close();if(card.parentElement===signalSheet)document.body.append(card);card.setAttribute('role','dialog');card.setAttribute('aria-labelledby','termTitle');signalSheet.style.transform='';document.body.classList.remove('signal-sheet-open');
}
function position(){
 if(!active||card.hidden||signalSheet.open)return;
 const rect=active.trigger?.getBoundingClientRect()||active.anchor;
 const width=card.offsetWidth,height=card.offsetHeight,gap=10;
 let left=rect.left,top=rect.bottom+gap;
 if(top+height>innerHeight-12)top=rect.top-height-gap;
 card.style.left=Math.max(12,Math.min(left,innerWidth-width-12))+'px';
 card.style.top=Math.max(12,Math.min(top,innerHeight-height-12))+'px';
}
function show(key,{trigger=null,anchor=null,item=null,span='',pin=false}={}){
 const term=contextualTerm(key,item);if(!term||pinned&&!pin)return;
 clearTimeout(hoverTimer);clearTimeout(hideTimer);
 if(active?.key===key&&active.trigger===trigger&&active.item?.id===item?.id&&!card.hidden){pinned=pin||pinned;return;}
 close();active={key,trigger,anchor,item};pinned=pin;
 trigger?.setAttribute('aria-expanded','true');
 const status=item?(item.status==='open'?'形成中':item.kind==='fractal'?'分型位置':item.kind==='segment'?'已确认线段':item.kind==='stroke'?'已完成的笔':'中枢已形成'):'';
 const context=item?'<div class="term-context"><strong>当前图上 · '+esc(window.ChanInspector?.title(item)||term.title)+'</strong><span>'+esc(span)+' · '+status+'</span></div>':'';
 card.innerHTML='<div class="term-popover-heading"><strong id="termTitle">'+esc(term.title)+'</strong><button class="icon-button" data-term-close aria-label="关闭术语解释">×</button></div><p class="term-summary">'+esc(term.summary)+'</p><p class="term-reading">'+esc(item?.kind==='segment'&&item.status==='open'?'这条虚线是尚未通过终结条件的线段假设，端点仍可能延长或重新划分。':term.reading)+'</p>'+context+'<div class="term-footer">'+(item?'<button class="text-button" data-term-detail>查看详情 →</button>':'')+'<span>Esc 关闭</span></div>';
 card.querySelector('[data-term-close]').onclick=()=>{const origin=active?.trigger;close();returnFocus(origin);};

 card.querySelector('[data-term-detail]')?.addEventListener('click',()=>{const selected=active?.item;close();if(selected)onDetail(selected);});
 card.hidden=false;position();
}
function hideSoon(){clearTimeout(hoverTimer);if(!pinned){clearTimeout(hideTimer);hideTimer=setTimeout(close,200);}}
function showSignal(row,snapshot,{trigger=null,anchor=null,chartTimeframe=null,timeZone=window.ChanWorkbench?.context?.()?.dataset?.timezone}={}){
 const info=window.ChanSignalExplanation?.detail(row,snapshot,{chartTimeframe,timeZone});showEvidence(info,{trigger,anchor,sourceSnapshot:snapshot,chartTimeframe,timeZone});
}
function nestingMarkup(value){
 if(!value)return '';
 const count=value.groups.reduce((n,group)=>n+group.items.length,0);
 return '<details class="signal-details signal-nesting"><summary>内部依据'+(count?' · '+count+'项':' · 待核')+'</summary>'+value.groups.map(group=>'<div class="nesting-group"><strong>'+esc(group.title)+'</strong><ol>'+group.items.map(item=>'<li><strong>'+esc(item.title)+'</strong><p>'+esc(item.text)+'</p>'+(onSource?(item.nodeIds||[]).map((id,i)=>'<button class="text-button" data-nesting-node="'+esc(id)+'" aria-label="'+esc(item.title)+' · 定位'+(item.nodeIds.length>1?' '+(i+1):'')+'">'+(item.nodeIds.length>1?['前段','后段'][i]||'组成 '+(i+1):'定位')+' ↗</button>').join(''):'')+'</li>').join('')+'</ol></div>').join('')+'<p class="product-footnote">'+esc(value.scope)+'。'+esc(value.summary)+' '+esc(value.pending.filter(text=>text.includes('严格')).join(' '))+'</p></details>';
}
function showEvidence(info,{trigger=null,anchor=null,sourceSnapshot=null,chartTimeframe=null,learningTopic=null,timeZone=window.ChanWorkbench?.context?.()?.dataset?.timezone}={}){
 if(!info)return;
 trigger??=document.activeElement;close();active={key:'signal',trigger,anchor,sourceSnapshot,item:{kind:info.code?'signal':info.id?.startsWith('phase:')?'phase':'divergence',id:info.id,label:info.title}};pinned=true;trigger?.setAttribute('aria-expanded','true');
 card.classList.add('signal-explanation');card.setAttribute('data-signal-id',info.id||'coverage');
 const extra=(info.nesting?.pending||[]).filter(text=>!text.includes('严格买卖点确认')||info.state==='已形成');
 const pending=[...new Set([...(info.pending||[]),...extra])];
 card.innerHTML='<div class="term-popover-heading"><strong id="termTitle">'+esc(info.title)+'</strong><button class="icon-button" data-term-close aria-label="关闭判断说明">×</button></div><p class="signal-scope">'+esc(info.scope)+'</p><p class="term-summary">'+esc(info.summary)+'</p><dl class="signal-evidence">'+info.evidence.map(item=>'<div><dt>'+esc(item.label)+'</dt><dd>'+esc(item.text)+'</dd></div>').join('')+'</dl>'+(pending.length?'<p class="signal-pending"><strong>待确认：</strong>'+pending.map(esc).join(' ')+'</p>':'')+'<p class="signal-next"><strong>下一步：</strong>'+esc(info.next)+'</p>'+nestingMarkup(info.nesting)+(info.patternLinks?.length?'<div class="nesting-pattern-links">'+info.patternLinks.map(link=>'<button class="text-button" data-nesting-pattern="'+esc(link.id)+'">'+esc(link.label)+' ↗</button>').join('')+'</div>':'')+'<div class="term-boundary">'+esc(info.point)+'<br>'+esc(info.clock)+'</div>';
 if(info.patternLinksTitle){const list=card.querySelector('.nesting-pattern-links');if(list){const details=document.createElement('details'),summary=document.createElement('summary');details.className='signal-details';summary.textContent=info.patternLinksTitle+' · '+info.patternLinks.length+'项';list.before(details);details.append(summary,list);}}
 card.querySelector('[data-term-close]').onclick=()=>{const origin=active?.trigger;close();returnFocus(origin);};
 if(info.comparisonLinks?.length){
  const list=document.createElement('details');list.className='signal-details';
  list.innerHTML='<summary>历史比较 · '+info.comparisonLinks.length+'组</summary><div class="nesting-pattern-links">'+info.comparisonLinks.map(link=>'<button class="text-button" data-divergence-open="'+esc(link.id)+'">'+esc(link.label)+' ↗</button>').join('')+'</div>';
  card.querySelector('.term-boundary').before(list);
  for(const button of list.querySelectorAll('[data-divergence-open]'))button.onclick=()=>{const row=sourceSnapshot?.pattern_analysis?.divergences?.find(r=>r.id===button.dataset.divergenceOpen);if(row)showEvidence(window.ChanSignalExplanation.divergence(row,sourceSnapshot,{timeZone}),{trigger,anchor,sourceSnapshot,chartTimeframe,timeZone});};
 }
 for(const button of card.querySelectorAll('[data-nesting-node]'))button.onclick=()=>{const source=active?.sourceSnapshot,id=button.dataset.nestingNode;close();if(source)onSource?.(id,source);};
 for(const button of card.querySelectorAll('[data-nesting-pattern]'))button.onclick=()=>{const row=sourceSnapshot?.pattern_analysis?.patterns?.find(p=>p.id===button.dataset.nestingPattern);if(row)showSignal(row,sourceSnapshot,{trigger,anchor,chartTimeframe,timeZone});};
 if(info.code){
  card.classList.add('signal-sheet-card');card.setAttribute('data-signal-side',info.side);
  card.setAttribute('role','document');card.removeAttribute('aria-labelledby');
  const handle=document.createElement('div');handle.className='signal-sheet-handle';handle.setAttribute('aria-hidden','true');handle.innerHTML='<span></span>';card.prepend(handle);
  let dragStart=null,dragDistance=0;
  handle.onpointerdown=event=>{if(event.button!==0)return;dragStart=event.clientY;dragDistance=0;handle.setPointerCapture(event.pointerId);};
  handle.onpointermove=event=>{if(dragStart===null)return;dragDistance=Math.max(0,event.clientY-dragStart);signalSheet.style.transform='translateY('+dragDistance+'px)';};
  handle.onpointerup=()=>{dragStart=null;signalSheet.style.transform='';if(dragDistance>90){const origin=active?.trigger;close();returnFocus(origin);}};
  handle.onpointercancel=()=>{dragStart=null;signalSheet.style.transform='';};
  const title=card.querySelector('#termTitle');title.innerHTML='<span class="signal-detail-code">'+esc(info.code)+'</span><span>'+esc(info.title.replace(/\s*·[^·]*$/,''))+'</span>';
  const done=card.querySelector('[data-term-close]');done.className='text-button';done.textContent='完成';done.setAttribute('aria-label','关闭买卖点详情');
  const metricMarkup=fields=>fields.map(field=>'<div><dt>'+esc(field.label)+'</dt><dd>'+esc(field.value)+'</dd></div>').join('');
  const primary=info.fields.slice(0,4),secondary=info.fields.slice(4),metrics=document.createElement('dl');metrics.className='signal-detail-metrics';metrics.innerHTML=metricMarkup(primary);
  card.querySelector('.signal-scope').after(metrics);
  if(info.clockNote){const note=document.createElement('p');note.className='signal-measurement-note signal-clock-note';note.textContent=info.clockNote;metrics.after(note);}
  const sourceRow=sourceSnapshot?.pattern_analysis?.patterns?.find(row=>row.id===info.id);
  if(sourceRow?.formation?.status==='formed'){
   const line=document.createElement('div');
   line.innerHTML='<dt>回放首见</dt><dd data-signal-first-visible aria-live="polite">待核</dd>';
   metrics.append(line);
   const status=line.querySelector('dd');
   if(!onPatternTrace||sourceRow.chart_scope?.point_in_verified_chart!==true){
    status.textContent='此图暂无可核验的点位';
   }else{
    const button=document.createElement('button');
    button.className='text-button';button.textContent='重试首见核验';button.hidden=true;
    (card.querySelector('.signal-clock-note')||metrics).after(button);
    const time=value=>window.ChanCore.formatTime(value,{year:'always',timeZone});
    function display(result){
     const first=result.first_same_point;
     const crossed=first.price_states?.length&&first.price_states.every(value=>['invalidated','rejected_at_initial_knowledge'].includes(value));
     const stamp=document.createElement('time');stamp.dateTime=first.as_of;stamp.textContent=time(first.as_of);
     status.replaceChildren(stamp);
     if(crossed)status.append(' · 首见时已越界');
     if(result.same_point_has_earlier_record)status.append('。本条依据首见 '+time(result.first_record.as_of));
    }
    button.onclick=async()=>{
     traceController?.abort();const controller=traceController=new AbortController();
     button.hidden=true;status.textContent='正在按已收盘数据回放…';
     try{
      const result=await onPatternTrace(info.id,sourceSnapshot,{signal:controller.signal,onProgress:progress=>{
       if(traceController===controller&&progress.phase==='observing')status.textContent='已核验 '+progress.completed+' / '+progress.total+' 个观察时点…';
      }});
      if(traceController!==controller||controller.signal.aborted)return;
      patternVisibilityCache.set(visibilityKey(sourceSnapshot,info.id),result);
      if(patternVisibilityCache.size>64)patternVisibilityCache.delete(patternVisibilityCache.keys().next().value);
      display(result);
     }catch(error){
      if(traceController===controller&&error.name!=='AbortError'){
       status.textContent='未完成 · '+error.message;button.hidden=false;
      }
     }finally{if(traceController===controller)traceController=null;}
    };
    const cached=firstVisibility(sourceSnapshot,info.id);
    if(cached)display(cached);
    else{
     status.textContent='正在准备回放…';
     requestAnimationFrame(()=>{if(line.isConnected&&active?.item?.id===info.id)button.onclick();});
    }
   }
  }
  const auxiliary=document.createElement('details');auxiliary.className='signal-details signal-auxiliary';auxiliary.innerHTML='<summary>辅助指标'+(secondary.every(field=>['未知','未分档'].includes(field.value))?' · 暂无':'')+'</summary><dl class="signal-detail-metrics">'+metricMarkup(secondary)+'</dl><p class="signal-measurement-note">'+esc(info.measurementNote)+'</p>';card.querySelector('.signal-next').after(auxiliary);
  if(info.state==='已形成'&&info.summary==='本次结构条件已具备。')card.querySelector('.term-summary').remove();
  card.querySelector('.term-boundary').textContent='截至 '+window.ChanCore.formatTime(sourceSnapshot?.as_of,{empty:'未知',timeZone});
  const evidence=card.querySelector('.signal-evidence'),details=document.createElement('details');details.className='signal-details signal-formation-details';details.innerHTML='<summary>成立依据 · '+info.evidence.length+'项</summary>';evidence.before(details);details.append(evidence);
  addLearningLink('signals','一二三类买卖点');
  presentEvidenceSheet(done);
 }else{addLearningLink(learningTopic||(info.title.includes('背驰')?'divergence':'signals'),learningTopic==='center'?'中枢与条件':'对应主题');presentEvidenceSheet(card.querySelector('[data-term-close]'));}
}
function addLearningLink(topic,label){
 const learn=document.createElement('a');learn.className='signal-learning-link';learn.href='#settings/learn?topic='+encodeURIComponent(topic);learn.textContent='学习：'+label+' ↗';
 learn.onclick=event=>{if(!window.ChanLearning)return;event.preventDefault();const selected=active?.item,original=active?.sourceSnapshot;close();window.ChanLearning.open(topic,{kind:selected?.kind,id:selected?.id,sourceAsOf:original?.as_of});};card.append(learn);
}
function presentEvidenceSheet(done){
 card.classList.add('signal-sheet-card');card.setAttribute('role','document');card.removeAttribute('aria-labelledby');
 if(!card.querySelector('.signal-sheet-handle')){const handle=document.createElement('div');handle.className='signal-sheet-handle';handle.setAttribute('aria-hidden','true');handle.innerHTML='<span></span>';card.prepend(handle);let start=null,offset=0;handle.onpointerdown=e=>{if(e.button!==0)return;start=e.clientY;offset=0;handle.setPointerCapture(e.pointerId);};handle.onpointermove=e=>{if(start===null||innerWidth>760)return;offset=Math.max(0,e.clientY-start);signalSheet.style.transform='translateY('+offset+'px)';};handle.onpointerup=()=>{start=null;signalSheet.style.transform='';if(offset>90){const origin=active?.trigger;close();returnFocus(origin);}};handle.onpointercancel=()=>{start=null;signalSheet.style.transform='';};}
 done.className='text-button';done.textContent='完成';done.setAttribute('aria-label','关闭结构详情');
 const display=window.ChanWorkbench?.getDisplaySettings?.();card.querySelectorAll('.signal-auxiliary').forEach(node=>{node.open=display?.detail==='professional';});
 signalSheet.append(card);card.style.left='';card.style.top='';card.hidden=false;document.body.classList.add('signal-sheet-open');
 signalSheet.setAttribute('aria-modal',String(innerWidth<=760));if(innerWidth<=760)signalSheet.showModal();else signalSheet.show();signalSheet.scrollTop=0;done.focus({preventScroll:true});
}
function hover(key,options){if(pinned)return;clearTimeout(hoverTimer);clearTimeout(hideTimer);hoverTimer=setTimeout(()=>show(key,options),180);}
const triggerFor=target=>target instanceof Element?target.closest('button[data-term]'):null;
document.addEventListener('pointerover',event=>{const trigger=triggerFor(event.target);if(event.pointerType==='mouse'&&trigger&&!trigger.contains(event.relatedTarget))hover(trigger.dataset.term,{trigger});});
document.addEventListener('pointerout',event=>{const trigger=triggerFor(event.target);if(trigger&&!trigger.contains(event.relatedTarget)&&!card.contains(event.relatedTarget))hideSoon();});
document.addEventListener('focusin',event=>{const trigger=triggerFor(event.target);if(trigger&&!suppressFocus)show(trigger.dataset.term,{trigger});});
document.addEventListener('focusout',event=>{if((triggerFor(event.target)||card.contains(event.target))&&!card.contains(event.relatedTarget)&&!active?.trigger?.contains(event.relatedTarget))hideSoon();});
document.addEventListener('click',event=>{const trigger=triggerFor(event.target);if(!trigger)return;event.preventDefault();if(active?.trigger===trigger&&pinned)close();else show(trigger.dataset.term,{trigger,pin:true});});
document.addEventListener('pointerdown',event=>{if(signalSheet.open&&innerWidth>760&&!card.contains(event.target))return;if(!card.contains(event.target)&&!triggerFor(event.target)){const origin=active?.trigger;close();if(event.target===signalSheet)returnFocus(origin);}});
document.addEventListener('keydown',event=>{
 if(event.key==='Escape'&&!card.hidden){const origin=active?.trigger;close();returnFocus(origin);event.preventDefault();event.stopImmediatePropagation();}
 if(event.key==='Tab'&&signalSheet.open&&innerWidth<=760){const nodes=[...card.querySelectorAll('button,a[href],summary,input,select,textarea,[tabindex]')].filter(node=>!node.disabled&&node.tabIndex>=0&&node.getClientRects().length),first=nodes[0],last=nodes.at(-1),inside=card.contains(document.activeElement);if(event.shiftKey&&(!inside||document.activeElement===first)){event.preventDefault();last?.focus();}else if(!event.shiftKey&&(!inside||document.activeElement===last)){event.preventDefault();first?.focus();}return;}
 if(event.key==='Tab'&&pinned&&active?.trigger===event.target&&!event.shiftKey){event.preventDefault();card.querySelector('button,a')?.focus();}
},true);
card.addEventListener('pointerenter',()=>{clearTimeout(hideTimer);clearTimeout(hoverTimer);});
card.addEventListener('pointerleave',hideSoon);
card.addEventListener('toggle',position,true);
document.addEventListener('scroll',event=>{if(event.target!==card&&!card.contains(event.target)){if(pinned&&active?.key==='signal')position();else close();}},true);
window.addEventListener('resize',close);window.addEventListener('hashchange',close);window.addEventListener('chan-theme-change',close);
window.addEventListener('chan-workbench-context',()=>{if(active?.sourceSnapshot&&window.ChanWorkbench?.context()?.snapshot?.input_sha256!==active.sourceSnapshot.input_sha256)close();});
window.ChanTerms={
 get:key=>contextualTerm(key),close,hideSoon,showSignal,showEvidence,isDocked:()=>signalSheet.open&&innerWidth>760,
 keepSignalOnRedraw:snapshot=>Boolean(signalSheet.open&&active?.item?.kind==='signal'&&snapshot&&
   active.sourceSnapshot?.input_sha256===snapshot.input_sha256),
 help:key=>'<button class="term-help" data-term="'+key+'" aria-label="了解'+esc(terms[key].title)+'" aria-haspopup="dialog" aria-expanded="false" aria-controls="termPopover">?</button>',
 hoverObject:(item,point,span)=>{if(item)hover(item.kind,{anchor:{left:point.x,top:point.y,right:point.x,bottom:point.y},item,span});else hideSoon();},
 onDetail:callback=>{onDetail=callback;},onSource:callback=>{onSource=callback;},
 firstVisibility,onPatternTrace:callback=>{onPatternTrace=callback;}
};
})();
