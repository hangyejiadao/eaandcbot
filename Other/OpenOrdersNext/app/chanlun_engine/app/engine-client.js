(function(){
  'use strict';
  const clientSource=new URL(document.currentScript?.src||new URL('app/engine-client.js',location.href));
  class LocalEngine {
    constructor(onStatus,{autoStart=true}={}){this.onStatus=onStatus;this.sequence=0;this.pending=new Map();this.ready=false;this.failed=false;this.audit=null;this.auditGeneration=0;this.backgroundId=null;if(autoStart)this.start();}
    start(){
      this.failed=false;this.ready=false;this.failure=null;this.recoverOnSnapshot=false;
      const workerSource=new URL('./engine-worker.js',clientSource);
      for(const key of ['build','v','runtime'])if(clientSource.searchParams.has(key))workerSource.searchParams.set(key,clientSource.searchParams.get(key));
      const manifest=document.querySelector?.('meta[name="chanlun-engine-manifest"]')?.content;
      if(/^[a-f0-9]{64}$/.test(manifest||''))workerSource.searchParams.set('manifest',manifest);
      const worker=this.worker=new Worker(workerSource,{type:'module'});
      this.startupTimer=setTimeout(()=>this.fail(new Error('本地计算环境启动超时，请检查网络后重试。')),180000);
      worker.onmessage=({data})=>{
        if(this.worker!==worker||this.failed)return;
        if(data.type==='status')this.onStatus('loading',data.message);
        if(data.type==='ready'){clearTimeout(this.startupTimer);this.failed=false;this.ready=true;this.onStatus('ready','本地引擎已就绪');this.dispatchBackground();}
        if(data.type==='started'){
          const p=this.pending.get(data.id);
          if(this.backgroundId===data.id)this.backgroundTimer=setTimeout(()=>{if(this.backgroundId===data.id)this.fail(new Error('本地计算超时，请重试或减少数据量。'),{recoverOnSnapshot:true,context:p?.context});},60000);
          else if(p)p.timer=setTimeout(()=>this.expire(data.id,'本地计算超时，请重试或减少数据量。'),60000);
        }
        if(data.type==='progress'){
          const p=this.pending.get(data.id);
          if(p&&p.operation==='trace_pattern'){
            clearTimeout(p.timer);p.timer=setTimeout(()=>this.expire(data.id,'历史核验超时，当前观察记录已保留。可缩短回放范围后重试。'),60000);
            p.onProgress?.(data.progress);
          }
        }
        if(data.type==='result'||data.type==='error'){
          if(this.backgroundId===data.id){clearTimeout(this.backgroundTimer);this.backgroundId=null;}
          const p=this.pending.get(data.id);
          if(p){clearTimeout(p.timer);p.signal?.removeEventListener('abort',p.abort);this.pending.delete(data.id);if(data.audit&&p.observe&&p.generation===this.auditGeneration)this.audit=data.audit;
            window.ChanTelemetry?.event(p.module,data.type==='result'?'complete':'fail',data.type==='result'?'success':'error',{...p.context,operation:p.operation,...(data.result?.input_sha256?{inputHash:data.result.input_sha256}:{})},Date.now()-p.started);
            if(data.type==='result')p.resolve(data.result);else{const error=new Error(data.message);if(data.stack)error.stack+='\nWorker:\n'+data.stack;window.ChanTelemetry?.report(error,{module:p.module,kind:'engine',extra:{...p.context,operation:p.operation}});p.reject(error);}}
          else if(data.type==='error'&&data.id==null)this.fail(new Error(data.message));
          this.dispatchBackground();
        }
      };
      worker.onerror=e=>{if(this.worker===worker&&!this.failed)this.fail(new Error(e.message||'浏览器无法启动本地计算环境'));};
      worker.postMessage({type:'init'});
    }
    expire(id,message){
      const p=this.pending.get(id);if(!p)return;
      const error=new Error(message);
      if(p.operation!=='trace_pattern'){this.fail(error,{recoverOnSnapshot:true,context:p.context});return;}
      clearTimeout(p.timer);p.signal?.removeEventListener('abort',p.abort);this.pending.delete(id);
      this.worker.postMessage({type:'cancel',id});p.reject(error);this.dispatchBackground();
    }
    dispatchBackground(){
      if(!this.ready||this.failed||this.backgroundId!==null||[...this.pending.values()].some(p=>p.posted))return;
      for(const [id,p]of this.pending){if(!p.posted){p.posted=true;this.backgroundId=id;this.worker.postMessage({id,request:p.input});break;}}
    }
    fail(error,{report=true,recoverOnSnapshot=false,context}={}){
      clearTimeout(this.startupTimer);clearTimeout(this.backgroundTimer);
      const worker=this.worker;this.worker=null;worker?.terminate();
      this.failed=true;this.ready=false;this.recoverOnSnapshot=recoverOnSnapshot;this.backgroundId=null;
      this.failure=recoverOnSnapshot?error:new Error('引擎未就绪，请重试启动。',{cause:error});
      this.audit=null;this.auditGeneration++;
      const pending=[...this.pending.values()];this.pending.clear();
      this.onStatus('error',error.message);
      if(report)window.ChanTelemetry?.report(error,{module:'engine',kind:'engine',extra:context});
      for(const p of pending){
        clearTimeout(p.timer);p.signal?.removeEventListener('abort',p.abort);
        if(report)window.ChanTelemetry?.event(p.module,'fail','error',{operation:p.operation},Date.now()-p.started);
        p.reject(error);
      }
    }
    run(request,{observe=true,module,signal,onProgress,priority='foreground'}={}){
      const abortError=()=>Object.assign(new Error('历史核验已取消'),{name:'AbortError'});
      if(signal?.aborted)return Promise.reject(abortError());
      const snapshot=request.payload&&(!request.action||request.action==='snapshot'||request.action==='incremental_snapshot');
      // A stalled Worker is terminated. Only a new foreground chart may
      // start its replacement; automatic background work keeps the original error.
      if(this.failed&&!(this.recoverOnSnapshot&&snapshot&&observe&&priority==='foreground'))return Promise.reject(this.failure);
      if(!this.worker)this.start();
      const id=++this.sequence;
      const operation=request.action||'snapshot',owner=module||({compare_strokes:'compare',session_ledger:'export',reset_session:'system',trace:'structure'}[operation]||'structure');
      window.ChanTelemetry?.event(owner,'call','started',{operation});
      return new Promise((resolve,reject)=>{
        const background=priority==='background'&&snapshot&&!observe;
        const abort=()=>{const p=this.pending.get(id);if(!p)return;clearTimeout(p.timer);p.signal?.removeEventListener('abort',abort);this.pending.delete(id);if(p.posted&&this.backgroundId!==id)this.worker.postMessage({type:'cancel',id});reject(abortError());this.dispatchBackground();};
        const input=snapshot?{...request,action:observe?'incremental_snapshot':'snapshot'}:request;
        this.pending.set(id,{resolve,reject,timer:null,generation:this.auditGeneration,observe:observe&&!!snapshot,module:owner,operation,context:window.ChanTelemetry?.context?.({operation}),started:Date.now(),signal,abort,onProgress,input,posted:!background});
        signal?.addEventListener('abort',abort,{once:true});
        if(background)this.dispatchBackground();else this.worker.postMessage({id,request:input});
      });
    }
    exportAudit(){return this.run({action:'session_ledger'});}
    resetSession(){this.audit=null;this.auditGeneration++;return this.worker?this.run({action:'reset_session'}):Promise.resolve();}
    retry(){this.fail(new Error('计算已重新启动'),{report:false});this.start();}
  }
  window.LocalEngine=LocalEngine;
})();
