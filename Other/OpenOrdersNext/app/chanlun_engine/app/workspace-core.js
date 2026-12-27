(function () {
  'use strict';
  const Notes = typeof module==='object'&&module.exports ? require('./chan-note-core.js') : window.ChanNotes;
  const DESIGN_SCHEMA = 'chanlun.workspace.v1';
  const LEGACY_SCHEMA = 'chanlun.design-workspace.v1';
  const MAX_BARS = 50000;
  const MAX_PROJECT_BARS = 100000;
  const MAX_FILE = 20 * 1024 * 1024;
  const MAX_CALENDAR_DAYS = 50000;
  const SUPPORTED_TIMEFRAMES = Object.freeze(['30m','60m','1d','1w']);
  const supportedTimeframe = value => SUPPORTED_TIMEFRAMES.includes(value);
  const FIELD_NAMES = {timestamp:'时间',open:'开盘',high:'最高',low:'最低',close:'收盘',volume:'成交量（可缺失）',available_at:'到达时间（可缺失）',complete:'已完成标记（可缺失）',gap_before:'前有缺口（可缺失）',completed_at:'结束时刻（可缺失）'};
  const ALIASES = {
    timestamp:['timestamp','date','datetime','time','日期','时间','交易时间'],
    open:['open','o','开盘','开盘价'],high:['high','h','最高','最高价'],
    low:['low','l','最低','最低价'],close:['close','c','收盘','收盘价'],
    volume:['volume','vol','v','成交量'],available_at:['available_at','到达时间','可用时间'],complete:['complete','已完成'],gap_before:['gap_before','前有缺口'],completed_at:['completed_at','结束时刻']
  };
  function parseCsv(text) {
    text=String(text).replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').replace(/\r/g,'\n');
    if(!text.trim()) throw new Error('请先选择文件或粘贴CSV。');
    const first=text.split('\n')[0], delimiter=first.includes('\t')?'\t':',';
    const records=[];let row=[],cell='',quoted=false;
    for(let i=0;i<text.length;i++){
      const c=text[i];
      if(c==='"'){if(quoted&&text[i+1]==='"'){cell+='"';i++;}else quoted=!quoted;}
      else if(c===delimiter&&!quoted){row.push(cell.trim());cell='';}
      else if(c==='\n'&&!quoted){row.push(cell.trim());if(row.some(x=>x!==''))records.push(row);row=[];cell='';}
      else cell+=c;
    }
    if(quoted)throw new Error('CSV引号未闭合，请检查文件。');
    row.push(cell.trim());if(row.some(x=>x!==''))records.push(row);
    if(records.length<2)throw new Error('需要表头及至少一行数据。');
    const headers=records.shift();
    if(new Set(headers.map(x=>x.toLowerCase())).size!==headers.length)throw new Error('表头有重复列名，请先修改。');
    if(records.length>MAX_BARS)throw new Error('每个快照最多50000根K线，请缩小数据范围。');
    return {headers:headers,rows:records};
  }
  function defaultMapping(headers){
    const out={};
    Object.keys(ALIASES).forEach(k=>{out[k]=headers.findIndex(h=>ALIASES[k].includes(h.toLowerCase()));});
    return out;
  }
  function timestamp(value, timezone){
    let s=String(value||'').trim().replace(/\//g,'-');
    s=s.replace(' ','T');
    const parts=/^(\d{4})-(\d{1,2})-(\d{1,2})(?:T(\d{1,2}):(\d{2})(?::(\d{2})(\.\d{1,3})?)?)?(Z|[+-]\d{2}:\d{2})?$/i.exec(s);
    if(!parts)return null;
    const year=Number(parts[1]),month=Number(parts[2]),day=Number(parts[3]),hour=parts[4]===undefined?15:Number(parts[4]),minute=Number(parts[5]||0),second=Number(parts[6]||0),check=new Date(Date.UTC(year,month-1,day));
    if(check.getUTCFullYear()!==year||check.getUTCMonth()!==month-1||check.getUTCDate()!==day||hour>23||minute>59||second>59)return null;
    const zone=parts[8]||(timezone==='UTC'?'Z':'+08:00');
    s=parts[1]+'-'+parts[2].padStart(2,'0')+'-'+parts[3].padStart(2,'0')+'T'+String(hour).padStart(2,'0')+':'+String(minute).padStart(2,'0')+':'+String(second).padStart(2,'0')+(parts[7]||'')+zone;
    const n=Date.parse(s);
    return Number.isFinite(n)?new Date(n).toISOString():null;
  }
  function finite(value){
    if(value===null||value===undefined||String(value).trim()==='')return null;
    const n=Number(value);return Number.isFinite(n)?n:null;
  }
  function validateCsv(parsed,mapping,meta){
    const errors=[],bars=[];let previous=-Infinity;
    const required=['timestamp','open','high','low','close'];
    required.forEach(k=>{if(!Number.isInteger(mapping[k])||mapping[k]<0)errors.push('请为“'+FIELD_NAMES[k]+'”选择对应列。');});
    const used=required.map(k=>mapping[k]);
    if(new Set(used).size!==used.length)errors.push('必填字段不能重复对应同一列。');
    if(!String(meta.instrument_id||'').trim())errors.push('请填写标识或证券代码。');
    if(!supportedTimeframe(meta.timeframe))errors.push('本版仅支持30分钟、60分钟、日线和周线；最低递归来源为30分钟。5分钟档案请通过项目备份保留。');
    if(errors.length)return {errors:errors,bars:[]};
    parsed.rows.forEach((row,index)=>{
      const line=index+2, t=timestamp(row[mapping.timestamp],meta.timezone);
      if(!t){errors.push('第'+line+'行：时间无法解析。');return;}
      const ms=Date.parse(t);
      if(row.length!==parsed.headers.length){errors.push('第'+line+'行：列数与表头不一致。');return;}
      if(ms<=previous)errors.push('第'+line+'行：时间重复或没有严格递增。');
      previous=ms;
      const b={timestamp:t,open:finite(row[mapping.open]),high:finite(row[mapping.high]),low:finite(row[mapping.low]),close:finite(row[mapping.close]),volume:mapping.volume>=0?finite(row[mapping.volume]):null,available_at:null};
      if([b.open,b.high,b.low,b.close].some(n=>n===null)){errors.push('第'+line+'行：OHLC有缺失或非有限数值。');return;}
      if(b.high<Math.max(b.open,b.close,b.low)||b.low>Math.min(b.open,b.close,b.high))errors.push('第'+line+'行：最高/最低价与开盘、收盘不一致。');
      if(mapping.volume>=0&&row[mapping.volume]!==''&&b.volume===null)errors.push('第'+line+'行：成交量不是有效数值。');
      if(b.volume!==null&&b.volume<0)errors.push('第'+line+'行：成交量不能为负数。');
      if(mapping.available_at>=0&&row[mapping.available_at]){
        b.available_at=timestamp(row[mapping.available_at],meta.timezone);
        if(!b.available_at)errors.push('第'+line+'行：到达时间无法解析。');
      }
      if(b.available_at&&meta.timestamp_semantics!=='unknown'){
        const delta=meta.timestamp_semantics==='bar_open'?({"30m":30,"60m":60}[meta.timeframe]||0)*60000:0;
        if(Date.parse(b.available_at)<ms+delta)errors.push('第'+line+'行：到达时间早于K线结束。');
      }
      for(const key of ['complete','gap_before'])if(mapping[key]>=0&&row[mapping[key]]!==''){
        const flag=String(row[mapping[key]]).trim().toLowerCase();
        if(!['true','false','1','0'].includes(flag))errors.push('第'+line+'行：'+FIELD_NAMES[key]+'须为true或false。');
        else b[key]=flag==='true'||flag==='1';
      }
      if(mapping.completed_at>=0&&row[mapping.completed_at]){
        b.completed_at=timestamp(row[mapping.completed_at],meta.timezone);
        if(!b.completed_at)errors.push('第'+line+'行：结束时刻无效。');
      }
      bars.push(b);
    });
    return {errors:errors,bars:bars};
  }
  function cleanText(x,max){return typeof x==='string'?x.slice(0,max):'';}
  const SOURCE_EVIDENCE_SCHEMA='chanlun.source-evidence.v1';
  function sourceEvidence(value){
    if(value==null)return undefined;
    const hashes=['raw_source_sha256','revision_sha256','dataset_sha256','factor_sha256'];
    const allowed=['schema',...hashes,'adjustment_anchor','observed_at'];
    if(typeof value!=='object'||Array.isArray(value)||value.schema!==SOURCE_EVIDENCE_SCHEMA||Object.keys(value).some(k=>!allowed.includes(k)))throw new Error('来源证据格式或字段不受支持。');
    const out={schema:SOURCE_EVIDENCE_SCHEMA};
    for(const key of hashes)if(value[key]!=null){if(typeof value[key]!=='string'||value[key].length!==64||!(/^[a-f0-9]{64}$/i).test(value[key]))throw new Error('来源证据摘要须为64位SHA256。');out[key]=value[key].toLowerCase();}
    const date=text=>{
      if(typeof text!=='string'||text.length!==10||!(/^\d{4}-\d{2}-\d{2}$/).test(text))throw new Error('来源调整锚点须为ISO日期。');
      const [y,m,d]=text.split('-').map(Number),stamp=new Date(0);stamp.setUTCFullYear(y,m-1,d);stamp.setUTCHours(0,0,0,0);
      if(y<1||stamp.getUTCFullYear()!==y||stamp.getUTCMonth()!==m-1||stamp.getUTCDate()!==d)throw new Error('来源证据日期无效。');return text;
    };
    if(value.adjustment_anchor!=null)out.adjustment_anchor=date(value.adjustment_anchor);
    if(value.observed_at!=null){
      const text=value.observed_at,match=typeof text==='string'&&/^(\d{4}-\d{2}-\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d{1,6})?(Z|[+-]\d{2}:\d{2})$/.exec(text);
      if(!match||match[0]!==text||Number(match[2])>23||Number(match[3])>59||Number(match[4])>59)throw new Error('来源观察时间须为含时区的ISO时刻。');
      date(match[1]);const zone=match[5],stamp=new Date(text);
      if(zone!=='Z'&&(Number(zone.slice(1,3))>23||Number(zone.slice(4))>59)||!Number.isFinite(+stamp)||stamp.getUTCFullYear()<1||stamp.getUTCFullYear()>9999)throw new Error('来源观察时间或时区无效。');
      out.observed_at=text; // Preserve microseconds; receipts normalize separately.
    }
    return out;
  }
  function sourceConfiguration(dataset){
    const direct=dataset.adjustment_method,legacy=dataset.market?.adjustment_method;
    const valid=value=>typeof value==='string'&&value.length>0&&value.length<=512&&value.trim()===value&&!(/[\x00-\x1f\x7f-\x9f]/).test(value);
    if(direct!=null&&!valid(direct)||legacy!=null&&!valid(legacy))throw new Error('复权算法声明须为有效文本。');
    if(direct!=null&&legacy!=null&&direct!==legacy)throw new Error('复权算法声明冲突。');
    return direct!=null||legacy!=null?{adjustment_method:direct??legacy}:{};
  }
  function sourceEvidenceForDataset(dataset){return sourceEvidence(dataset.source_evidence);}
  function sourceContextMetadata(dataset){
    const value=sourceEvidenceForDataset(dataset);return {...sourceConfiguration(dataset),...(value?{source_evidence:value}:{})};
  }
  function priceBasisCompatible(a,b){
    const left=sourceContextMetadata(a),right=sourceContextMetadata(b);
    if(left.adjustment_method&&right.adjustment_method&&left.adjustment_method!==right.adjustment_method)return false;
    for(const key of ['factor_sha256','adjustment_anchor'])if(left.source_evidence?.[key]&&right.source_evidence?.[key]&&left.source_evidence[key]!==right.source_evidence[key])return false;
    return true;
  }
  function verifySnapshotManifest(snapshot,manifest){
    const profile=snapshot?.engine_profile,source=profile?.source_identity;
    const failed=()=>{throw new Error('当前引擎清单与已计算快照不一致，请更新并重新计算后导出。');};
    if(!manifest||!source||profile.schema!=='chanlun.engine-profile.v1'||!snapshot.engine_version||manifest.engine_version!==snapshot.engine_version||profile.engine_version!==snapshot.engine_version||source.engine_version!==snapshot.engine_version)failed();
    const modules=value=>{
      if(!Array.isArray(value)||!value.length||value.length>128)failed();const seen=new Set();
      return value.map(item=>{if(!item||Object.keys(item).sort().join(',')!=='name,sha256'||typeof item.name!=='string'||item.name.trim()!==item.name||!(/^[A-Za-z_][A-Za-z0-9_]*\.py$/).test(item.name)||typeof item.sha256!=='string'||item.sha256.length!==64||!(/^[a-f0-9]{64}$/).test(item.sha256)||seen.has(item.name))failed();seen.add(item.name);return [item.name,item.sha256];}).sort((a,b)=>a[0].localeCompare(b[0]));
    };
    if(JSON.stringify(modules(manifest.runtime_files))!==JSON.stringify(modules(source.runtime_files)))failed();
    const required=['profile','stroke_policy','center_policy','confirmation_policy','stroke_confirmation','fractal_policy','segment_candidate_discovery','initialization','definition_mode','runtime_output_validation','original_audit_profile','web_structure_scope','legacy_api_structure_scope','strict_original','prefix_immutability_proven','max_recursive_level','minimum_resolution','supported_timeframes'];
    const optional=['incremental_policy','revision_ledger_policy','engine_profile_policy','segment_incremental_policy','decomposition_reuse_policy','force_policy','divergence_policy','manual_force_policy','pattern_policy','nesting_policy','observation_model_policy'];
    const keys=required.concat(optional.filter(key=>Object.hasOwn(manifest,key))).sort(),rules=profile.rules;
    if(!rules||typeof rules!=='object'||Array.isArray(rules)||JSON.stringify(Object.keys(rules).sort())!==JSON.stringify(keys))failed();
    for(const key of keys)if(!Object.hasOwn(manifest,key)||JSON.stringify(rules[key])!==JSON.stringify(manifest[key]))failed();
    if(snapshot.engine_version==='local-0.21.1'&&snapshot.pattern_analysis)for(const row of snapshot.pattern_analysis.patterns||[]){if(!row.formation)failed();patternFormation(row);}
    return true;
  }
  function projectWithSources(project,sources=[]){
    const bundle=sanitizeProject(project),active=bundle.datasets.find(d=>d.id===bundle.view.dataset_id);
    for(const value of sources){
      const source=sanitizeProject({schema_version:DESIGN_SCHEMA,datasets:[value],notes:[],view:{dataset_id:value.id}}).datasets[0];
      const index=bundle.datasets.findIndex(d=>d.id===source.id);
      if(index<0){bundle.datasets.push(source);continue;}
      const current=bundle.datasets[index];
      if(['instrument_id','timeframe','timestamp_semantics','timezone','adjustment'].some(key=>current[key]!==source[key])||JSON.stringify(current.bars)!==JSON.stringify(source.bars))throw new Error('同一快照ID对应不同K线或口径，项目导出已停止；请先分开保存版本。');
      if(active?.timeframe==='30m'&&active.id===source.id)continue;
      bundle.datasets[index]={...source,id:current.id,display_name:current.display_name};
    }
    return sanitizeProject(bundle);
  }
  // Generic declared calendar DTO. A provider/ready flag supplies no dates.
  function calendarMetadata(value){
    const input=value?.trading_dates,coverage=value?.calendar_coverage;
    if(input==null){if(coverage!=null)throw new Error('交易日历覆盖范围必须附带实际交易日期。');return {};}
    if(!Array.isArray(input)||!input.length||input.length>MAX_CALENDAR_DAYS)throw new Error('交易日期须为非空数组，最多50000日。');
    const date=value=>{
      if(typeof value==='number'){if(!Number.isInteger(value)||value<10000101||value>99991231)throw new Error('交易日期数字须为8位YYYYMMDD。');value=String(value);}
      if(typeof value!=='string'||![8,10].includes(value.length)||!(/^(?:\d{8}|\d{4}-\d{2}-\d{2})$/).test(value))throw new Error('交易日期须为YYYY-MM-DD或8位YYYYMMDD。');
      const text=value.length===8?value.slice(0,4)+'-'+value.slice(4,6)+'-'+value.slice(6):value;
      const [y,m,d]=text.split('-').map(Number),stamp=new Date(0);stamp.setUTCFullYear(y,m-1,d);stamp.setUTCHours(0,0,0,0);
      if(y<1||stamp.getUTCFullYear()!==y||stamp.getUTCMonth()!==m-1||stamp.getUTCDate()!==d)throw new Error('交易日期无效。');
      return {text,stamp:+stamp,weekday:stamp.getUTCDay()};
    };
    const dates=input.map(date),seen=new Set();
    for(const item of dates){if(seen.has(item.text)||[0,6].includes(item.weekday))throw new Error('交易日期须唯一且为常规工作日。');seen.add(item.text);}
    const result={trading_dates:dates.map(item=>item.text).sort()};
    if(coverage!=null){
      if(typeof coverage!=='object'||Array.isArray(coverage)||!Object.hasOwn(coverage,'start')||!Object.hasOwn(coverage,'end'))throw new Error('日历覆盖范围须包含start和end。');
      const start=date(coverage.start),end=date(coverage.end);
      if(start.stamp>end.stamp||(end.stamp-start.stamp)/86400000+1>MAX_CALENDAR_DAYS||dates.some(item=>item.stamp<start.stamp||item.stamp>end.stamp))throw new Error('交易日期超出有效日历覆盖范围。');
      result.calendar_coverage={start:start.text,end:end.text};
    }
    return result;
  }
  function sanitizeProject(value){
    if(!value||![DESIGN_SCHEMA,LEGACY_SCHEMA].includes(value.schema_version))throw new Error('不是支持的项目格式（支持 v1 及旧设计稿迁移）。原工作区未修改。');
    if(!Array.isArray(value.datasets)||value.datasets.length<1||value.datasets.length>30)throw new Error('项目数据清单无效。');
    const ids=new Set();let count=0;
    const datasets=value.datasets.map((d,di)=>{
      if(!d||typeof d.id!=='string'||!/^[\w-]{1,90}$/.test(d.id)||ids.has(d.id)||['__proto__','constructor','prototype'].includes(d.id))throw new Error('数据集标识无效或重复。');
      ids.add(d.id);
      if(!['1w','1d','5m','30m','60m'].includes(d.timeframe)||!['Asia/Shanghai','UTC'].includes(d.timezone))throw new Error('数据周期或时区不受支持。');
      if(!Array.isArray(d.bars)||!d.bars.length||d.bars.length>MAX_BARS)throw new Error('快照K线数量无效（支持1—50000根）。');
      count+=d.bars.length;if(count>MAX_PROJECT_BARS)throw new Error('项目总量最多100000根K线。');
      let prev=-Infinity;
      const bars=d.bars.map((b,i)=>{
        if(!b||typeof b.timestamp!=='string'||!/(Z|[+-]\d{2}:\d{2})$/i.test(b.timestamp))throw new Error('数据集'+(di+1)+'第'+(i+1)+'根时间缺少时区。');
        const canonical=timestamp(b.timestamp,d.timezone),t=canonical?Date.parse(canonical):NaN;
        if(!Number.isFinite(t)||t<=prev)throw new Error('项目中存在重复或无效时间。');
        prev=t;
        if(['open','high','low','close'].some(k=>typeof b[k]!=='number'||!Number.isFinite(b[k])))throw new Error('项目中存在无效OHLC。');
        if(b.high<Math.max(b.open,b.close,b.low)||b.low>Math.min(b.open,b.close,b.high))throw new Error('项目中存在不合法高低价。');
        if(b.volume!==null&&b.volume!==undefined&&(typeof b.volume!=='number'||!Number.isFinite(b.volume)||b.volume<0))throw new Error('项目中存在无效成交量。');
        const available=b.available_at===null||b.available_at===undefined?null:timestamp(b.available_at,d.timezone);
        if(b.available_at!==null&&b.available_at!==undefined&&(typeof b.available_at!=='string'||!available))throw new Error('项目中存在无效到达时间。');
        const flags={};
        for(const key of ['complete','gap_before'])if(Object.hasOwn(b,key)){
          if(typeof b[key]!=='boolean')throw new Error('完成和缺口标记必须为布尔值。');flags[key]=b[key];
        }
        if(b.completed_at!=null){flags.completed_at=timestamp(b.completed_at,d.timezone);if(!flags.completed_at)throw new Error('结束时刻无效。');}
        return {timestamp:new Date(t).toISOString(),open:b.open,high:b.high,low:b.low,close:b.close,volume:b.volume==null?null:b.volume,available_at:available,...flags};
      });
      return {id:d.id,instrument_id:cleanText(d.instrument_id,40)||'LOCAL',display_name:cleanText(d.display_name,60)||'历史快照',timeframe:d.timeframe,timezone:d.timezone,timestamp_semantics:['bar_open','bar_close','unknown'].includes(d.timestamp_semantics)?d.timestamp_semantics:'unknown',adjustment:['none','forward','backward','unknown'].includes(d.adjustment)?d.adjustment:'unknown',source:cleanText(d.source,200)||'未说明',synthetic:d.synthetic===true,illustration_key:cleanText(d.illustration_key,30),...sourceContextMetadata(d),...calendarMetadata(d),bars:bars};
    });
    if(value.notes&&!Array.isArray(value.notes))throw new Error('笔记清单无效。');
    if(value.notes&&value.notes.length>1000)throw new Error('项目最多1000条笔记，请先分开备份。');
    datasets.forEach(d=>observationPlan(d));
    const noteIds=new Set();
    const notes=(value.notes||[]).map((n,i)=>{
      if(!n||typeof n.dataset_id!=='string'||!/^[\w-]{1,90}$/.test(n.dataset_id)||['__proto__','constructor','prototype'].includes(n.dataset_id)||typeof n.text!=='string'||n.text.length>2000||!ids.has(n.dataset_id)&&n.anchor==null)throw new Error('笔记内容或关联快照无效。');
      const id=cleanText(n.id,90)||'note-'+i, d=datasets.find(d=>d.id===n.dataset_id), count=Number(n.visible_bar_count);
      const anchor=n.anchor!=null?Notes.sanitizeAnchor(n.anchor):Notes.legacyAnchor(n,d);
      if(noteIds.has(id)||!Number.isInteger(count)||count<1||count>MAX_BARS||!anchor&&count>d.bars.length)throw new Error('笔记标识重复或观察范围无效。');
      noteIds.add(id);
      const zone=d?.timezone||anchor.timezone,asof=timestamp(n.as_of,zone),created=timestamp(n.created_at,zone);
      if(!asof||!created)throw new Error('笔记观察时间或创建时间无效。');
      if(anchor&&Number.isFinite(Notes.closeAt(anchor,{timestamp:anchor.timestamp}))&&Notes.closeAt(anchor,{timestamp:anchor.timestamp})>Date.parse(asof))throw new Error('笔记观察时间早于关联K线结束。');
      return {id,dataset_id:n.dataset_id,text:n.text,as_of:asof,visible_bar_count:count,created_at:created,...(anchor?{anchor}:{})};
    });
    const view=value.view||{},requested=datasets.find(d=>d.id===view.dataset_id)||datasets[0];
    const ds=supportedTimeframe(requested.timeframe)?requested:datasets.find(d=>supportedTimeframe(d.timeframe)&&d.instrument_id===requested.instrument_id)||datasets.find(d=>supportedTimeframe(d.timeframe))||requested,active=ds.id;
    if(view.structure_scope!==undefined&&!['base30m','primary_model'].includes(view.structure_scope))throw new TypeError('未知的观察模型。');
    return {schema_version:DESIGN_SCHEMA,datasets:datasets,notes:notes,view:{...(view.structure_scope!==undefined?{structure_scope:view.structure_scope}:{}),dataset_id:active,visible_bar_count:requested.id===active?Math.max(1,Math.min(ds.bars.length,Math.floor(Number(view.visible_bar_count)||ds.bars.length))):ds.bars.length,visible_as_of:requested.id===active&&typeof view.visible_as_of==='string'&&Number.isFinite(Date.parse(view.visible_as_of))?new Date(view.visible_as_of).toISOString():'',layers:Array.isArray(view.layers)?view.layers.filter(x=>['fractal','stroke','segment','center'].includes(x)):['stroke','center'],selected_tab:view.selected_tab==='notes'?'notes':'rules',note_markers:view.note_markers!==false,center_level:Number.isInteger(view.center_level)&&view.center_level>=0&&view.center_level<=8?view.center_level:0,base_context_id:datasets.some(d=>d.id===view.base_context_id&&d.timeframe==='30m'&&d.instrument_id===ds.instrument_id&&d.adjustment===ds.adjustment)?view.base_context_id:''}};
  }
  // A step is the full available prefix at one arrival watermark, never a partial batch.
  function observationPlan(d,base=null) {
    const archived=d.timeframe==='5m';
    if(!supportedTimeframe(d.timeframe)&&!archived)throw new Error('不支持的周期；本版最低采用30分钟。');
    // Validate archived clocks with their original semantics, but never expose
    // any archived arrival step to the compute/replay consumer.
    const frequency = {'5m':5,'30m':30,'60m':60}[d.timeframe];
    let blocked = d.timestamp_semantics==='unknown' ? '时间戳含义尚未确认。请在数据设置中选择K线开始或结束时刻。' : '';
    if(['1d','1w'].includes(d.timeframe)&&d.timestamp_semantics==='bar_open') blocked='日线或周线开始时刻无法确定收盘时刻。请导入带结束时刻的数据，并在数据设置中确认。';
    const steps=[]; let watermark=-Infinity,pending=null;
    for(let i=0;i<d.bars.length;i++){
      const b=d.bars[i],stamp=Date.parse(b.timestamp);
      if(b.available_at!==null&&b.available_at!==undefined&&typeof b.available_at!=='string')throw new Error('到达时刻必须为时间文本或未知。');
      for(const key of ['complete','gap_before'])if(Object.hasOwn(b,key)&&typeof b[key]!=='boolean')throw new Error('完成及缺口标记必须为布尔值。');
      if(b.complete===false||b.gap_before===true){
        const reason=b.complete===false?'该K线尚未完成':'该K线前存在明确数据缺口';
        pending={raw_index:i,reason:'在第'+(i+1)+'根前停止：'+reason+'，后续数据未参与标注。'};
        if(!steps.length)blocked=pending.reason;
        break;
      }
      const close=stamp+(d.timestamp_semantics==='bar_open'&&frequency?frequency*60000:0);
      const arrival=b.available_at?Date.parse(b.available_at):close;
      if(b.available_at==='')throw new Error('到达时刻不能用空文本代替未知。');
      if(!Number.isFinite(arrival)||!Number.isFinite(close))throw new Error('数据中存在无效时间。');
      if(!blocked&&arrival<close)throw new Error('第'+(i+1)+'根到达时间早于K线结束。');
      if(!blocked&&b.completed_at!=null&&Date.parse(b.completed_at)!==close)throw new Error('第'+(i+1)+'根完成时间与声明的K线结束时刻不符。');
      watermark=Math.max(watermark,close,arrival);
      const time=new Date(watermark).toISOString();
      if(steps.length&&steps[steps.length-1].as_of===time)steps[steps.length-1].count=i+1;
      else steps.push({count:i+1,as_of:time});
    }
    if(archived)return {steps:[{count:0,as_of:d.bars[0]?.timestamp||null}],blocked:'此5分钟快照为保留档案，本版不再计算。请导入30分钟、60分钟、日线或周线，或打开30分钟合成案例。原数据、笔记与备份仍然保留。',pending:null,arrival_assumed:false,archived:true};
    if(!steps.length&&d.bars.length)steps.push({count:0,as_of:d.bars[0].timestamp});
    const result={steps,blocked,pending,arrival_assumed:d.bars.slice(0,steps.at(-1)?.count||0).some(b=>!b.available_at)};
    if(d.timeframe==='30m'||blocked||!base||base.timeframe!=='30m'||base.instrument_id!==d.instrument_id||base.adjustment!==d.adjustment)return result;
    const lower=observationPlan(base);if(lower.blocked)return result;
    const close=(bar,data)=>Date.parse(bar.timestamp)+(data.timestamp_semantics==='bar_open'?({'30m':30,'60m':60}[data.timeframe]||0)*60000:0);
    const events=Array.from(new Set([...steps,...lower.steps].map(s=>Date.parse(s.as_of)))).sort((a,b)=>a-b);
    const joined=[];let p=0,b=0,chartCount=0,availableBase=0,eligibleBase=0;
    for(const stamp of events){
      while(p<steps.length&&Date.parse(steps[p].as_of)<=stamp)chartCount=steps[p++].count;
      while(b<lower.steps.length&&Date.parse(lower.steps[b].as_of)<=stamp)availableBase=lower.steps[b++].count;
      if(!chartCount)continue;
      const chartClose=close(d.bars[chartCount-1],d);
      while(eligibleBase<base.bars.length&&close(base.bars[eligibleBase],base)<=chartClose)eligibleBase++;
      const baseCount=Math.min(availableBase,eligibleBase),previous=joined.at(-1);
      if(!previous||previous.count!==chartCount||previous.base_count!==baseCount)joined.push({count:chartCount,base_count:baseCount,as_of:new Date(stamp).toISOString()});
    }
    return {...result,steps:joined.length?joined:steps,arrival_assumed:result.arrival_assumed||base.bars.slice(0,joined.at(-1)?.base_count||0).some(b=>!b.available_at)};
  }
  function stepIndex(plan,count,asOf=null){
    let result=0;
    for(let i=0;i<plan.steps.length;i++){if(plan.steps[i].count>count||asOf&&Date.parse(plan.steps[i].as_of)>Date.parse(asOf))break;result=i;}
    return result;
  }
  function lastClosedAt(dataset){
    if(!dataset?.bars?.length)return -Infinity;
    const p=observationPlan(dataset),count=p.steps.at(-1)?.count||0;
    if(p.blocked||!count)return -Infinity;
    return Date.parse(dataset.bars[count-1].timestamp)+(dataset.timestamp_semantics==='bar_open'?({'30m':30,'60m':60}[dataset.timeframe]||0)*60000:0);
  }
  function sourceCoversChart(chart,source){
    if(source?.timeframe!=='30m'||source.instrument_id!==chart.instrument_id||source.adjustment!==chart.adjustment)return false;
    const end=lastClosedAt(source),target=lastClosedAt(chart);return Number.isFinite(end)&&Number.isFinite(target)&&end>=target;
  }
  function csvForDataset(d){
    const extras=['complete','gap_before','completed_at'].filter(k=>d.bars.some(b=>Object.hasOwn(b,k)));
    return 'timestamp,open,high,low,close,volume,available_at'+(extras.length?','+extras.join(','):'')+'\n'+d.bars.map(b=>[b.timestamp,b.open,b.high,b.low,b.close,b.volume==null?'':b.volume,b.available_at||'',...extras.map(k=>b[k]??'')].join(',')).join('\n');
  }
  function recentChartRange(count,visibleCount){
    // Logical coordinates include both endpoints: 50 candles span 49 intervals.
    if(!Number.isInteger(count)||count<1)return {start:0,end:100};
    const take=Math.max(1,Math.min(count,visibleCount));
    return {start:(count-take)/count*100,end:(count-1)/count*100};
  }
  function chartLogicalRange(range,count){
    if(count<2||!range||!Number.isFinite(range.from)||!Number.isFinite(range.to))return null;
    const width=Math.min(count-1,Math.max(1,range.to-range.from));
    const from=Math.max(0,Math.min(count-1-width,range.from));
    return {from,to:from+width};
  }
  function overviewCenterLevel(recursive){
    const levels=(recursive?.levels||[]).filter(l=>(l.natural_centers||l.centers).some(c=>c.source_link_verified===true));
    return levels.length?Math.max(...levels.map(l=>l.level)):0;
  }
  // Center coordinates are the exact reconciled chart members, never a nearest
  // timestamp or a source index clamped into a different-period chart.
  function sourceChartSpan(snapshot,start_i,end_i,count){
    const n=Number.isInteger(count)?count:snapshot?.closed_bar_count;
    if(!Number.isInteger(n)||n<1||!Number.isInteger(start_i)||!Number.isInteger(end_i)||start_i<0||end_i<start_i)return null;
    const matches=snapshot?.recursive_structure?.source?.matches||[];
    const valid=matches.filter(m=>Number.isInteger(m.primary_index)&&m.primary_index>=0&&m.primary_index<n&&
      m.ohlc_match===true&&m.partial_initial_week!==true&&m.period_complete===true&&
      Number.isInteger(m.base_raw_start)&&Number.isInteger(m.base_raw_end)&&m.base_raw_start<=m.base_raw_end).sort((a,b)=>a.base_raw_start-b.base_raw_start);
    let cursor=start_i,first=null,last=null;
    for(const match of valid){
      if(match.base_raw_end<cursor)continue;
      if(match.base_raw_start>cursor||last&&(match.primary_index!==last.primary_index+1||match.base_raw_start!==last.base_raw_end+1))return null;
      first=first||match;last=match;cursor=match.base_raw_end+1;if(cursor>end_i)break;
    }
    return cursor>end_i&&first&&last?{start:first.primary_index,end:last.primary_index}:null;
  }
  function centerChartCoordinates(snapshot,center,count){
    return center.source_link_verified===true?sourceChartSpan(snapshot,center.start_i,center.end_i,count):null;
  }
  // Display only. Original timestamps and observation clocks stay untouched.
  const displayClocks=new Map();
  function displayParts(value,options={}){
    if(value==null||value===''||typeof value==='boolean')return null;
    const date=new Date(typeof value==='object'&&!(value instanceof Date)?value.observed_at:value);
    if(!Number.isFinite(+date))return null;
    const zone=options.timeZone||'Asia/Shanghai';
    try{
      if(!displayClocks.has(zone))displayClocks.set(zone,new Intl.DateTimeFormat('zh-CN',{timeZone:zone,year:'numeric',month:'numeric',day:'numeric',hour:'numeric',minute:'2-digit',second:'2-digit',hourCycle:'h23',timeZoneName:'shortOffset'}));
      return {...Object.fromEntries(displayClocks.get(zone).formatToParts(date).filter(x=>x.type!=='literal').map(x=>[x.type,x.type==='timeZoneName'?x.value:Number(x.value)])),epoch:+date};
    }catch{return null;}
  }
  const displayDay=(p,year=true,month=true)=>(year?p.year+'年':'')+(month?p.month+'月':'')+p.day+'日';
  const displayHour=(p,options)=>p.hour+':'+String(p.minute).padStart(2,'0')+((options.seconds===true||options.seconds!==false&&p.second)?':'+String(p.second).padStart(2,'0'):'');
  function formatTime(value,options={}){
    const p=displayParts(value,options);if(!p)return options.empty??'—';
    const reference=displayParts(options.reference??new Date(),options),year=options.year==='always'||options.year!=='never'&&(!reference||reference.year!==p.year);
    return displayDay(p,year)+(options.dateOnly?'':' '+displayHour(p,options));
  }
  function formatRange(start,end,options={}){
    const a=displayParts(start,options),b=displayParts(end,options);if(!a||!b)return options.empty??'时间待核';
    const first=formatTime(start,options),sameYear=a.year===b.year,sameMonth=sameYear&&a.month===b.month,sameDay=sameMonth&&a.day===b.day;
    if(sameDay){
      if(options.dateOnly||a.epoch===b.epoch)return first;
      if(a.timeZoneName!==b.timeZoneName)return first+' '+a.timeZoneName+'–'+displayHour(b,options)+' '+b.timeZoneName;
      return first+'–'+displayHour(b,options);
    }
    const last=displayDay(b,!sameYear,!sameMonth)+(options.dateOnly?'':' '+displayHour(b,options));
    return first+'–'+last;
  }
  // v18 decisions describe formation, independently of later price action.
  // No ledger is a legacy snapshot, never an implicit new verdict.
  function patternFormation(row){
    const f=row?.formation;if(!f)return null;
    if(f.schema!=='chanlun.pattern-formation.v1'||!['formed','not_formed','forming'].includes(f.status)||!Array.isArray(f.conditions)||!f.conditions.length||!Array.isArray(f.failed_conditions)||!Array.isArray(f.pending_conditions))throw new Error('买卖点计算错误：结论依据不完整。');
    if(!f.conditions.every(c=>typeof c.key==='string'&&typeof c.met==='boolean'&&typeof c.text==='string')||f.status==='formed'&&f.conditions.some(c=>!c.met)||!f.failed_conditions.every(key=>f.conditions.some(c=>c.key===key&&!c.met&&!c.pending))||!f.pending_conditions.every(key=>f.conditions.some(c=>c.key===key&&!c.met&&c.pending)))throw new Error('买卖点计算错误：判断条件有冲突。');
    if(f.status==='formed'&&(f.failed_conditions.length||f.pending_conditions.length)||f.status==='not_formed'&&!f.failed_conditions.length||f.status==='forming'&&(!f.pending_conditions.length||f.failed_conditions.length))throw new Error('买卖点计算错误：结论与条件不一致。');
    return {status:f.status,state:({formed:'已形成',not_formed:'未形成',forming:'形成中'})[f.status],formed:f.status==='formed',failed:f.status==='not_formed',
      reason:f.status==='formed'?'本次结构条件已具备。':f.conditions.find(c=>c.met===false&&!c.pending)?.text||f.conditions.find(c=>c.pending)?.text,conditions:f.conditions};
  }
  const CORE={patternFormation,formatTime,formatRange,sourceEvidence,sourceEvidenceForDataset,sourceConfiguration,sourceContextMetadata,priceBasisCompatible,verifySnapshotManifest,projectWithSources,sourceChartSpan,SOURCE_EVIDENCE_SCHEMA,calendarMetadata,lastClosedAt,sourceCoversChart,MAX_CALENDAR_DAYS,recentChartRange,chartLogicalRange,overviewCenterLevel,centerChartCoordinates,supportedTimeframe,SUPPORTED_TIMEFRAMES,FIELD_NAMES,parseCsv,defaultMapping,validateCsv,timestamp,sanitizeProject,observationPlan,stepIndex,csvForDataset,MAX_BARS,MAX_PROJECT_BARS,MAX_FILE,SCHEMA:DESIGN_SCHEMA};
  if(typeof module!=='undefined'&&module.exports)module.exports=CORE;
  if(typeof window!=='undefined')window.ChanCore=CORE;
})();
