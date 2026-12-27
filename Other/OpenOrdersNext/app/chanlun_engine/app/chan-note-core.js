(function () {
  'use strict';
  const SCHEMA = 'chanlun.note-anchor.v1';
  const KEYS = ['schema','kind','instrument_id','timeframe','timezone','timestamp_semantics','adjustment','source','synthetic','timestamp','open','high','low','close','volume'];
  const clock = value => typeof value === 'string' ? Date.parse(value) : NaN;
  const finite = value => typeof value === 'number' && Number.isFinite(value);
  const identityFields = ['instrument_id','timeframe','timezone','timestamp_semantics','adjustment','source','synthetic'];
  function identity(dataset) { return Object.fromEntries(identityFields.map(key => [key,key === 'synthetic' ? dataset?.synthetic === true : dataset?.[key]])); }
  function closeAt(dataset, bar) {
    const at=clock(bar?.timestamp), minutes=dataset?.timestamp_semantics === 'bar_open' ? ({'5m':5,'30m':30,'60m':60}[dataset.timeframe] || 0) : 0;
    return Number.isFinite(at) && dataset?.timestamp_semantics !== 'unknown' ? at+minutes*60000 : NaN;
  }
  function sanitizeAnchor(value) {
    if (!value || typeof value !== 'object' || Array.isArray(value) || Object.keys(value).some(key=>!KEYS.includes(key)) || value.schema!==SCHEMA || !['bar','observation'].includes(value.kind)) throw new Error('笔记K线锚点格式无效。');
    if (typeof value.instrument_id!=='string' || !value.instrument_id.trim() || value.instrument_id.length>40 || typeof value.source!=='string' || !value.source.trim() || value.source.length>200 || !['5m','30m','60m','1d','1w'].includes(value.timeframe) || !['Asia/Shanghai','UTC'].includes(value.timezone) || !['bar_open','bar_close','unknown'].includes(value.timestamp_semantics) || !['none','forward','backward','unknown'].includes(value.adjustment) || typeof value.synthetic!=='boolean') throw new Error('笔记K线的证券、周期或来源身份无效。');
    if (!Number.isFinite(clock(value.timestamp)) || !/(Z|[+-]\d{2}:\d{2})$/i.test(value.timestamp) || ['open','high','low','close'].some(key=>!finite(value[key])) || value.high<Math.max(value.open,value.close,value.low) || value.low>Math.min(value.open,value.close,value.high) || value.volume!=null&&(!finite(value.volume)||value.volume<0)) throw new Error('笔记K线的时间或原始价格无效。');
    return {schema:SCHEMA,kind:value.kind,...identity(value),timestamp:new Date(clock(value.timestamp)).toISOString(),open:value.open,high:value.high,low:value.low,close:value.close,volume:value.volume??null};
  }
  function createAnchor(dataset, index, kind='observation') {
    if (!Number.isInteger(index) || index<0 || index>=(dataset?.bars?.length || 0)) throw new Error('关联笔记的K线不存在。');
    const bar=dataset.bars[index];
    return sanitizeAnchor({schema:SCHEMA,kind,...identity(dataset),timestamp:bar.timestamp,open:bar.open,high:bar.high,low:bar.low,close:bar.close,volume:bar.volume??null});
  }
  function timeIndex(dataset) {
    const map=new Map();
    for (let i=0;i<(dataset?.bars?.length||0);i++) { const at=clock(dataset.bars[i].timestamp); if (Number.isFinite(at)) map.set(at,map.has(at)?-1:i); }
    return map;
  }
  function legacyAnchor(note, dataset) {
    if (!dataset || !Number.isInteger(note?.visible_bar_count) || note.visible_bar_count<1 || !Number.isFinite(clock(note.as_of))) return null;
    const at=clock(note.as_of), rows=dataset.bars || [];
    // An old note records an observation cutoff, not an explicitly picked bar.
    // Prefer its exact closed timestamp; never snap to a nearby date or index.
    const exact=[];
    for(let i=0;i<rows.length;i++)if(closeAt(dataset,rows[i])===at && (rows[i].available_at==null||clock(rows[i].available_at)<=at))exact.push(i);
    if(exact.length===1)return createAnchor(dataset,exact[0]);
    const i=note.visible_bar_count-1,bar=rows[i];
    if(!bar || !Number.isFinite(closeAt(dataset,bar)) || closeAt(dataset,bar)>at || bar.available_at!=null&&clock(bar.available_at)>at) return null;
    const next=rows[i+1];
    if(next && closeAt(dataset,next)<=at && (next.available_at==null||clock(next.available_at)<=at))return null;
    return createAnchor(dataset,i);
  }
  function materialize(note, datasets) {
    if(note?.anchor!=null)return sanitizeAnchor(note.anchor);
    return legacyAnchor(note,(datasets||[]).find(d=>d.id===note?.dataset_id));
  }
  function resolve(note,dataset,datasets=[],step={},index=timeIndex(dataset)) {
    let anchor;
    try { anchor=materialize(note,datasets); } catch { return {note,status:'unmapped',reason:'笔记原始锚点无效，正文仍保留。'}; }
    if(!anchor)return {note,status:note?.dataset_id===dataset?.id?'unmapped':'other',reason:'旧笔记缺少可核对的原图数据，暂不能确定标记位置。'};
    if(Number.isFinite(closeAt(anchor,{timestamp:anchor.timestamp}))&&closeAt(anchor,{timestamp:anchor.timestamp})>clock(note.as_of))return {note,anchor,status:'unmapped',reason:'笔记观察时间早于关联K线结束，保留记录待核。'};
    const sameMarket=anchor.instrument_id===dataset?.instrument_id && anchor.timeframe===dataset?.timeframe;
    if(!sameMarket)return {note,anchor,status:'other',reason:'属于另一证券或周期。'};
    if(identityFields.some(key=>anchor[key]!==identity(dataset)[key]))return {note,anchor,status:'unmapped',reason:'当前图的来源、复权或时间口径与原笔记不同，暂不贴到图上。'};
    if((!anchor.instrument_id || ['LOCAL','UNKNOWN'].includes(anchor.instrument_id)) && note.dataset_id!==dataset.id)return {note,anchor,status:'unmapped',reason:'本机数据未声明可靠证券身份，不能跨快照自动关联。'};
    if(Number.isFinite(clock(step.as_of))&&clock(note.as_of)>clock(step.as_of))return {note,anchor,status:'future',reason:'属于当前回放之后的观察，在对应时点才显示标记。'};
    const i=index.get(clock(anchor.timestamp));
    if(!Number.isInteger(i)||i<0)return {note,anchor,status:'unmapped',reason:'当前数据没有这条准确时间的K线，笔记保留，未移动到附近位置。'};
    const bar=dataset.bars[i];
    if(['open','high','low','close'].some(key=>bar[key]!==anchor[key]))return {note,anchor,index:i,status:'unmapped',reason:'同一时间的价格已修订；原笔记保留，标记位置待核。'};
    const asOf=clock(step.as_of),count=step.count;
    if(!Number.isInteger(count)||count<1||!Number.isFinite(asOf))return {note,anchor,index:i,status:'future',reason:'当前尚无完整可见的观察前缀。'};
    if(i>=count || clock(note.as_of)>asOf || closeAt(dataset,bar)>asOf || bar.available_at!=null&&clock(bar.available_at)>asOf)return {note,anchor,index:i,status:'future',reason:'属于当前回放之后的观察，在对应时点才显示标记。'};
    return {note,anchor,index:i,bar,status:'ready',reason:anchor.kind==='bar'?'关联选中的K线':'关联这条笔记记录的观察截止'};
  }
  function resolveAll(notes,dataset,datasets,step) { const index=timeIndex(dataset);return (Array.isArray(notes)?notes:[]).map(note=>resolve(note,dataset,datasets,step,index)); }
  function markers(resolved) {
    const byTime=new Map();
    for(const row of resolved||[])if(row.status==='ready'){
      const key=clock(row.anchor.timestamp);let marker=byTime.get(key);
      if(!marker){marker={id:'note-marker-'+key,time:row.anchor.timestamp,price:row.bar.high,noteIds:[],count:0};byTime.set(key,marker);}
      marker.noteIds.push(row.note.id);marker.count++;
    }
    return [...byTime.values()].sort((a,b)=>clock(a.time)-clock(b.time));
  }
  const api=Object.freeze({SCHEMA,identity,closeAt,sanitizeAnchor,createAnchor,legacyAnchor,materialize,resolve,resolveAll,markers});
  if(typeof module==='object'&&module.exports)module.exports=api;
  if(typeof window==='object')window.ChanNotes=api;
})();
