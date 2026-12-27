(function(root,factory){
  const api=factory(typeof module==='object'&&module.exports?require('./structure-input.js'):root.ChanStructureInput,root);
  if(typeof module==='object'&&module.exports)module.exports=api;else root.ChanStructureCache=api;
})(typeof globalThis!=='undefined'?globalThis:this,function(S,root){
  'use strict';
  const MAX_TTL=7*86400000,encoder=new TextEncoder();
  function disabled(){return {manifestReady:false,manifestSha256:null,manifest:null,get:async()=>null,put:async()=>false,close(){}};}
  async function create({workspace,manifestBytes,expectedManifestSha256=null,enabled=false,remote=false,
    maxEntries=12,maxBytes=32*1024*1024,ttlMs=MAX_TTL,remoteTimeoutMs=1500,indexedDB=root.indexedDB,
    fetch:fetcher=root.fetch?.bind(root),now=Date.now}={}){
    if(enabled!==true||typeof workspace!=='string'||!workspace||workspace.length>180||/[\s\u0000-\u001f]/.test(workspace))return disabled();
    let manifest,manifestSha256;
    try{({manifest,manifestSha256}=await S.readManifest(manifestBytes,expectedManifestSha256));}catch{return disabled();}
    if(!Number.isInteger(maxEntries)||maxEntries<1||maxEntries>12||!Number.isInteger(maxBytes)||maxBytes<1||maxBytes>32*1024*1024||
      !Number.isFinite(ttlMs)||ttlMs<1||ttlMs>MAX_TTL||!Number.isFinite(remoteTimeoutMs)||remoteTimeoutMs<1||remoteTimeoutMs>5000)return disabled();
    const owner=await S.sha256(workspace),databaseName='chanlun-structure-cache-v1-'+owner;
    let closed=false,db=null,opening=null;
    const controllers=new Set();
    const valid=(input)=>!closed&&input?.workspace===workspace&&S.isDescriptor(input.descriptor)&&input.descriptor.manifestSha256===manifestSha256;
    async function accepted(input){
      if(closed||input?.workspace!==workspace)return null;
      if(valid(input))return input;
      const value=input.descriptor;
      if(value?.manifestSha256!==manifestSha256||!value.payload)return null;
      try{const descriptor=await S.describe(value.payload,manifestSha256);
        if(descriptor.key!==value.key||descriptor.payloadSha256!==value.payloadSha256||descriptor.engineInputSha256!==value.engineInputSha256)return null;
        return {...input,descriptor};
      }catch{return null;}
    }
    async function open(){
      if(closed||!indexedDB)return null;if(db)return db;if(opening)return opening;
      opening=new Promise(resolve=>{
        let settled=false,request;
        const finish=value=>{if(settled){value?.close();return;}settled=true;clearTimeout(timer);resolve(value);};
        const timer=setTimeout(()=>finish(null),1500);
        try{request=indexedDB.open(databaseName,1);}catch{finish(null);return;}
        request.onupgradeneeded=()=>{request.result.createObjectStore('entries',{keyPath:'key'});request.result.createObjectStore('meta',{keyPath:'key'});};
        request.onerror=request.onblocked=()=>finish(null);
        request.onsuccess=()=>{if(closed||settled){request.result.close();finish(null);return;}const value=request.result;value.onversionchange=()=>{value.close();if(db===value)db=null;};db=value;finish(value);};
      }).finally(()=>{opening=null;});
      return opening;
    }
    async function remove(key){
      const database=await open();if(!database||closed)return;
      try{const tx=database.transaction(['entries','meta'],'readwrite');tx.objectStore('entries').delete(key);tx.objectStore('meta').delete(key);}catch{}
    }
    async function read(key){
      const database=await open();if(!database||closed)return null;
      return new Promise(resolve=>{
        let body,meta,tx;const finish=value=>{clearTimeout(timer);resolve(value);};
        const timer=setTimeout(()=>{try{tx?.abort();}catch{}finish(null);},1000);
        try{tx=database.transaction(['entries','meta'],'readonly');
          const a=tx.objectStore('entries').get(key),b=tx.objectStore('meta').get(key);
          a.onsuccess=()=>{body=a.result;};b.onsuccess=()=>{meta=b.result;};
          tx.oncomplete=()=>finish(body&&meta?{body,meta}:null);tx.onerror=tx.onabort=()=>finish(null);
        }catch{finish(null);}
      });
    }
    async function write(value){
      let text,bytes;
      try{text=S.canonical(value);bytes=encoder.encode(text).length;}catch{return false;}
      if(bytes>S.MAX_BYTES||bytes>maxBytes)return false;
      const database=await open();if(!database||closed)return false;
      const stamp=now(),meta={key:value.key,owner,manifest:manifestSha256,bytes,expires:Math.min(value.expires_at,stamp+ttlMs),used:stamp};
      return new Promise(resolve=>{
        let tx;const finish=value=>{clearTimeout(timer);resolve(value);};
        const timer=setTimeout(()=>{try{tx?.abort();}catch{}finish(false);},1000);
        try{tx=database.transaction(['entries','meta'],'readwrite');const entries=tx.objectStore('entries'),metadata=tx.objectStore('meta');
          let rows,count,pending=2;
          const commit=()=>{if(--pending)return;
            if(closed){tx.abort();return;}
            if(rows.length>maxEntries||count!==rows.length){entries.clear();metadata.clear();rows=[];}
            meta.used=Math.max(stamp,...rows.map(row=>Number.isFinite(row.used)?row.used+1:stamp));
            const keep=[];
            for(const row of rows){
              if(row.key===value.key||row.owner!==owner||!Number.isInteger(row.bytes)||row.bytes<0||row.expires<=stamp){entries.delete(row.key);metadata.delete(row.key);}
              else keep.push(row);
            }
            keep.sort((a,b)=>a.used-b.used);let total=keep.reduce((n,row)=>n+row.bytes,0);
            while(keep.length>=maxEntries||total+bytes>maxBytes){const drop=keep.shift();if(!drop)break;entries.delete(drop.key);metadata.delete(drop.key);total-=drop.bytes;}
            entries.put({key:value.key,owner,text});metadata.put(meta);
          };
          const a=metadata.getAll(null,maxEntries+1),b=entries.count();a.onsuccess=()=>{rows=a.result;commit();};b.onsuccess=()=>{count=b.result;commit();};
          tx.oncomplete=()=>finish(true);tx.onerror=tx.onabort=()=>finish(false);
        }catch{finish(false);}
      });
    }
    async function get(input){
      input=await accepted(input);if(!input)return null;
      if(!valid(input)||input.signal?.aborted)return null;
      const descriptor=input.descriptor;
      try{
        const saved=await read(descriptor.key);
        if(!valid(input)||input.signal?.aborted)return null;
        if(saved){
          if(saved.body.owner!==owner||saved.meta.owner!==owner||saved.meta.manifest!==manifestSha256||saved.meta.expires<=now()||
            typeof saved.body.text!=='string'||encoder.encode(saved.body.text).length!==saved.meta.bytes||saved.meta.bytes>S.MAX_BYTES)throw new Error('Invalid local cache record');
          const packet=JSON.parse(saved.body.text),snapshot=await S.validateEnvelope(packet,descriptor,manifest,{now:now()});
          if(!valid(input)||input.signal?.aborted)return null;
          return {snapshot,source:'local',key:descriptor.key,manifestReady:true,manifestSha256};
        }
      }catch{await remove(descriptor.key);}
      if(!valid(input)||input.signal?.aborted||remote!==true||input.allowRemote!==true||input.admitted!==true||!fetcher||controllers.size>=2)return null;
      if(descriptor.identity.scope!=='primary_model'||descriptor.identity.level!==0||!/^\d{6}\.(SH|SZ|BJ)$/.test(descriptor.identity.instrument))return null;
      const controller=new AbortController(),abort=()=>controller.abort();let reader,resolveAbort;
      const cancelled=new Promise(resolve=>{resolveAbort=resolve;});
      controller.signal.addEventListener('abort',()=>{void reader?.cancel().catch(()=>{});resolveAbort(null);},{once:true});
      controllers.add(controller);input.signal?.addEventListener('abort',abort,{once:true});
      const timer=setTimeout(abort,remoteTimeoutMs);
      const operation=async()=>{try{
        const response=await fetcher('/account/standard-structure?key='+descriptor.key,{method:'GET',credentials:'same-origin',cache:'no-store',redirect:'error',signal:controller.signal});
        if(!valid(input)||controller.signal.aborted)return null;
        if(!response.ok||!response.headers.get('Content-Type')?.includes('application/json'))return null;
        const declared=Number(response.headers.get('Content-Length'));if(declared>S.MAX_BYTES)return null;
        if(!response.body?.getReader)return null;
        reader=response.body.getReader();const chunks=[];let size=0;
        while(true){const row=await reader.read();if(row.done)break;size+=row.value.byteLength;if(size>S.MAX_BYTES){await reader.cancel();return null;}chunks.push(row.value);}
        const bytes=new Uint8Array(size);let offset=0;for(const chunk of chunks){bytes.set(chunk,offset);offset+=chunk.byteLength;}
        const packet=JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(bytes));
        const snapshot=await S.validateEnvelope(packet,descriptor,manifest,{now:now(),kinds:['market']});
        if(!valid(input)||controller.signal.aborted)return null;
        void write(packet);
        return valid(input)&&!controller.signal.aborted?{snapshot,source:'precomputed',key:descriptor.key,manifestReady:true,manifestSha256}:null;
      }catch{return null;}};
      try{return await Promise.race([operation(),cancelled]);}
      finally{clearTimeout(timer);controllers.delete(controller);input.signal?.removeEventListener('abort',abort);}
    }
    async function put(input){
      input=await accepted(input);if(!input)return false;
      if(!valid(input))return false;
      try{const value=await S.envelope(input.snapshot,input.descriptor,manifest,{kind:'local',createdAt:now(),ttlMs});return valid(input)?await write(value):false;}catch{return false;}
    }
    return {manifestReady:true,manifest,manifestSha256,get,put,close(){closed=true;for(const controller of controllers)controller.abort();controllers.clear();db?.close();db=null;}};
  }
  return {create};
});
