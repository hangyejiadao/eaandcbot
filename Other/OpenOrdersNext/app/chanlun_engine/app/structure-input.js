(function(root,factory){
  const api=factory(typeof module==='object'&&module.exports?require('./core.js'):root.ChanCore,
    typeof module==='object'&&module.exports?require('./research-core.js'):root.ChanResearch,
    root.crypto|| (typeof require==='function'?require('node:crypto').webcrypto:null));
  if(typeof module==='object'&&module.exports)module.exports=api;else root.ChanStructureInput=api;
})(typeof globalThis!=='undefined'?globalThis:this,function(C,R,crypto){
  'use strict';
  const SCHEMA='chanlun.standard-structure.v1',KEY_SCHEMA='chanlun.structure-key.v1';
  const HEX=/^[a-f0-9]{64}$/,MAX_BYTES=8*1024*1024;
  const descriptors=new WeakSet();
  const encoder=new TextEncoder(),decoder=new TextDecoder('utf-8',{fatal:true});
  function pythonNumber(value,text){
    if(!/[.e]/.test(text)||Math.abs(value)>=1e-4||value===0)return text;
    const negative=text.startsWith('-'),raw=negative?text.slice(1):text;let mantissa,exponent;
    if(raw.includes('e')){const split=raw.split('e');mantissa=split[0];exponent=Number(split[1]);}
    else{const [whole,fraction='']=raw.split('.'),digits=whole+fraction,first=digits.search(/[1-9]/);exponent=whole.length-first-1;mantissa=digits[first]+(first+1<digits.length?'.'+digits.slice(first+1):'');}
    return (negative?'-':'')+mantissa+'e'+(exponent<0?'-':'+')+String(Math.abs(exponent)).padStart(2,'0');
  }
  function codepointOrder(a,b){
    const left=Array.from(a),right=Array.from(b);
    for(let i=0;i<Math.min(left.length,right.length);i++){const delta=left[i].codePointAt(0)-right[i].codePointAt(0);if(delta)return delta;}
    return left.length-right.length;
  }
  function canonical(value,{python=false}={}){
    const active=new Set();let nodes=0;
    function encode(item,depth){
      if(++nodes>1500000||depth>80)throw new Error('Structure value exceeds bounds');
      if(item===null||typeof item==='boolean')return JSON.stringify(item);
      if(typeof item==='string'){
        for(let i=0;i<item.length;i++){
          const n=item.charCodeAt(i);
          if(n>=0xd800&&n<=0xdbff){const next=item.charCodeAt(++i);if(!(next>=0xdc00&&next<=0xdfff))throw new Error('Unpaired Unicode surrogate');}
          else if(n>=0xdc00&&n<=0xdfff)throw new Error('Unpaired Unicode surrogate');
        }
        return JSON.stringify(item);
      }
      if(typeof item==='number'){
        if(!Number.isFinite(item)||Number.isInteger(item)&&!Number.isSafeInteger(item))throw new Error('Unsupported structure number');
        const text=JSON.stringify(item);return python?pythonNumber(item,text):text;
      }
      if(typeof item!=='object'||active.has(item))throw new Error('JSON structure value required');
      active.add(item);let output;
      if(Array.isArray(item)){
        const values=[];for(let i=0;i<item.length;i++){if(!Object.hasOwn(item,i))throw new Error('Sparse structure array');values.push(encode(item[i],depth+1));}
        output='['+values.join(',')+']';
      }else{
        const prototype=Object.getPrototypeOf(item);
        if(prototype!==null&&Object.getPrototypeOf(prototype)!==null)throw new Error('Plain structure object required');
        output='{'+Object.keys(item).sort(python?codepointOrder:undefined).map(key=>{
          if(['__proto__','constructor','prototype'].includes(key))throw new Error('Unsupported structure property');
          return encode(key,depth+1)+':'+encode(item[key],depth+1);
        }).join(',')+'}';
      }
      active.delete(item);return output;
    }
    return encode(value,0);
  }
  async function sha256(value){
    const bytes=typeof value==='string'?encoder.encode(value):value;
    return Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)),n=>n.toString(16).padStart(2,'0')).join('');
  }
  const inputMeta=d=>({instrument_id:d.instrument_id,timeframe:d.timeframe,timestamp_semantics:d.timestamp_semantics,
    adjustment:d.adjustment,timezone:d.timezone,...C.sourceContextMetadata(d)});
  function normalizeDataset(dataset){
    const clean=C.sanitizeProject({schema_version:C.SCHEMA,datasets:[dataset],notes:[],view:{dataset_id:dataset.id}}).datasets[0];
    if(dataset.market)clean.market=JSON.parse(canonical(dataset.market));
    return clean;
  }
  function buildPayload({dataset:d,base=null,step,level=0,scope='primary_model'}){
    if(!d||!C.supportedTimeframe(d.timeframe)||!step||!Number.isInteger(step.count)||step.count<1||step.count>d.bars.length)throw new Error('Invalid structure input');
    const out={meta:inputMeta(d),bars:d.bars.slice(0,step.count),as_of:step.as_of,structure_scope:scope};
    if(base&&base!==d){
      const plan=C.observationPlan(base),visible=plan.blocked?null:plan.steps.filter(s=>Date.parse(s.as_of)<=Date.parse(step.as_of)).at(-1);
      const count=Number.isInteger(step.base_count)?step.base_count:visible?.count||0;
      if(!plan.blocked&&(count||Number.isInteger(step.base_count)))out.base_context={meta:inputMeta(base),bars:base.bars.slice(0,count),...C.calendarMetadata(base)};
    }
    if(level!==null)out.center_level=level;
    if(scope==='primary_model'||d.timeframe==='30m')Object.assign(out,C.calendarMetadata(d));
    return out;
  }
  function latestInput({dataset,base=null,admitted=false,online=false,clock=null,level=0,scope='primary_model',now=Date.now()}={}){
    if(admitted!==true||online!==true||clock!==null||scope!=='primary_model'||level!==0||!dataset||dataset.synthetic!==false||
      !/^\d{6}\.(SH|SZ|BJ)$/.test(dataset.instrument_id)||!['none','forward'].includes(dataset.adjustment)||
      dataset.market?.cache_status!=='last_verified'||!HEX.test(dataset.market?.cache_generation||''))return null;
    if(dataset.timeframe==='30m')base=dataset;
    else if(!base||base.synthetic!==false||base.timeframe!=='30m'||base.market?.cache_generation!==dataset.market.cache_generation||
      base.market?.cache_status!=='last_verified'||!R.compatible(dataset,base)||!C.priceBasisCompatible(dataset,base)||!C.sourceCoversChart(dataset,base))return null;
    const plan=C.observationPlan(dataset,base),step=plan.steps.at(-1);
    if(plan.blocked||!step?.count||!Number.isFinite(Date.parse(step.as_of))||Date.parse(step.as_of)>now)return null;
    return buildPayload({dataset,base,step,level,scope});
  }
  function payloadIdentity(payload){
    if(!payload||!payload.meta||!Array.isArray(payload.bars)||payload.bars.length<1||payload.bars.length>50000||
      !C.supportedTimeframe(payload.meta.timeframe)||!Number.isFinite(Date.parse(payload.as_of)))throw new Error('Invalid cache payload');
    return {instrument:payload.meta.instrument_id,timeframe:payload.meta.timeframe,asOf:payload.as_of,
      scope:payload.structure_scope||'base30m',level:payload.center_level??null,count:payload.bars.length};
  }
  function freeze(value){if(value&&typeof value==='object'){for(const item of Object.values(value))freeze(item);Object.freeze(value);}return value;}
  async function describe(payload,manifestSha256){
    if(!HEX.test(manifestSha256||''))throw new Error('Engine manifest digest required');
    const text=canonical(payload);if(encoder.encode(text).length>32*1024*1024)throw new Error('Cache input too large');
    const copy=JSON.parse(text),identity=payloadIdentity(copy),payloadSha256=await sha256(text);
    const key=await sha256(canonical({schema:KEY_SCHEMA,engine_manifest_sha256:manifestSha256,payload_sha256:payloadSha256}));
    const engineInputSha256=await sha256(canonical(copy,{python:true}));
    const descriptor=freeze({key,payloadSha256,engineInputSha256,manifestSha256,canonicalPayload:text,payload:copy,identity});descriptors.add(descriptor);return descriptor;
  }
  async function readManifest(bytes,expectedSha256=null){
    const text=typeof bytes==='string'?bytes:decoder.decode(bytes),digest=await sha256(text);
    if(encoder.encode(text).length>256*1024)throw new Error('Engine manifest too large');
    if(expectedSha256!==null&&(!HEX.test(expectedSha256)||digest!==expectedSha256))throw new Error('Unexpected engine manifest');
    const manifest=freeze(JSON.parse(text));
    if(typeof manifest.engine_version!=='string'||!Array.isArray(manifest.runtime_files)||!manifest.runtime_files.length||manifest.runtime_files.length>128)throw new Error('Invalid engine manifest');
    return {manifest,manifestSha256:digest};
  }
  function validateSnapshot(snapshot,descriptor,manifest){
    const id=descriptor.identity;
    if(!snapshot||snapshot.schema!=='chanlun.product-snapshot.v2'||snapshot.input_sha256!==descriptor.engineInputSha256||!HEX.test(snapshot.input_sha256||'')||
      snapshot.as_of!==id.asOf||snapshot.closed_bar_count!==id.count||snapshot.structure_scope!==id.scope||
      snapshot.engine_version!==manifest.engine_version||snapshot.bar_integrity?.status!=='valid'||
      snapshot.strict_original!==false||snapshot.order_authorized!==false||!['validated_nonempty','no_observed_structure'].includes(snapshot.runtime_validation?.status)||
      snapshot.runtime_guard&&snapshot.runtime_guard.status!=='PASS')throw new Error('Snapshot validation failed');
    const context=snapshot.engine_profile?.context;
    if(!context||context.instrument_id!==id.instrument||context.timeframe!==id.timeframe||context.structure_scope!==id.scope)throw new Error('Snapshot identity mismatch');
    if(id.level!==null&&snapshot.recursive_structure?.center_level!==id.level)throw new Error('Snapshot level mismatch');
    C.verifySnapshotManifest(snapshot,manifest);
    return true;
  }
  async function envelope(snapshot,descriptor,manifest,{kind='market',createdAt=Date.now(),ttlMs=7*86400000}={}){
    validateSnapshot(snapshot,descriptor,manifest);
    const resultText=canonical(snapshot),copy=JSON.parse(resultText);
    const value={schema:SCHEMA,key:descriptor.key,engine_manifest_sha256:descriptor.manifestSha256,
      payload_sha256:descriptor.payloadSha256,engine_input_sha256:copy.input_sha256,engine_version:manifest.engine_version,
      input_identity:descriptor.identity,as_of:descriptor.identity.asOf,bar_count:descriptor.identity.count,kind,created_at:createdAt,expires_at:createdAt+ttlMs,
      snapshot_sha256:await sha256(resultText),snapshot:copy};
    if(encoder.encode(canonical(value)).length>MAX_BYTES)throw new Error('Structure artifact too large');
    return value;
  }
  async function validateEnvelope(value,descriptor,manifest,{now=Date.now(),kinds=['market','local']}={}){
    const fields=['schema','key','engine_manifest_sha256','payload_sha256','engine_input_sha256','engine_version','input_identity','as_of','bar_count','kind','created_at','expires_at','snapshot_sha256','snapshot'];
    if(!value||Object.keys(value).sort().join(',')!==fields.sort().join(',')||value.schema!==SCHEMA||value.key!==descriptor.key||value.engine_manifest_sha256!==descriptor.manifestSha256||
      value.payload_sha256!==descriptor.payloadSha256||value.engine_version!==manifest.engine_version||
      value.engine_input_sha256!==descriptor.engineInputSha256||value.engine_input_sha256!==value.snapshot?.input_sha256||!HEX.test(value.engine_input_sha256||'')||
      canonical(value.input_identity)!==canonical(descriptor.identity)||
      value.as_of!==descriptor.identity.asOf||value.bar_count!==descriptor.identity.count||!kinds.includes(value.kind)||
      !Number.isFinite(value.created_at)||!Number.isFinite(value.expires_at)||value.created_at>now+60000||value.expires_at<=now||
      value.expires_at<=value.created_at||value.expires_at-value.created_at>7*86400000||
      !HEX.test(value.snapshot_sha256||'')||await sha256(canonical(value.snapshot))!==value.snapshot_sha256)throw new Error('Invalid structure artifact');
    validateSnapshot(value.snapshot,descriptor,manifest);
    return value.snapshot;
  }
  return {SCHEMA,KEY_SCHEMA,MAX_BYTES,HEX,canonical,sha256,normalizeDataset,buildPayload,latestInput,describe,readManifest,payloadIdentity,validateSnapshot,envelope,validateEnvelope,isDescriptor:value=>descriptors.has(value)};
});
