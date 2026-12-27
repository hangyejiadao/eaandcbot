export class ChartDataError extends Error {
  constructor(message, field='bars') { super(message); this.name='ChartDataError'; this.field=field; }
}
const finite=x=>typeof x==='number'&&Number.isFinite(x);
export function validateBars(input) {
  if(!Array.isArray(input)) throw new ChartDataError('行情必须是数组');
  let previous=-Infinity;
  return input.map((bar,index)=>{
    if(!bar||typeof bar!=='object') throw new ChartDataError('第 '+index+' 根不是对象');
    const b={...bar};
    if(!Number.isSafeInteger(b.time)||Math.abs(b.time)>=1e11) throw new ChartDataError('time 必须是 UTC 秒，禁止毫秒或无效时间','time');
    if(b.time<=previous) throw new ChartDataError('时间必须严格递增，禁止重复或乱序','time');
    previous=b.time;
    for(const k of ['open','high','low','close']) if(!finite(b[k])) throw new ChartDataError(k+' 必须是有限数值',k);
    if(b.high<Math.max(b.open,b.close,b.low)||b.low>Math.min(b.open,b.close,b.high)) throw new ChartDataError('OHLC 的 high/low 范围无效','ohlc');
    if(b.volume!==undefined&&(!finite(b.volume)||b.volume<0)) throw new ChartDataError('volume 必须非负；缺失应省略','volume');
    return b;
  });
}
export function mergeBars(existing, incoming, {historyOnly=false}={}) {
  const current=validateBars(existing), next=validateBars(incoming);
  const map=new Map(current.map(b=>[b.time,b]));
  for(const b of next) {
    if(historyOnly&&!map.has(b.time)) throw new ChartDataError('历史更新时间不属于目标 series；补缺口请合并后 setData','time');
    map.set(b.time,b);
  }
  return validateBars([...map.values()].sort((a,b)=>a.time-b.time));
}
const SECONDS={'1':60,'5':300,'15':900,'30':1800,'60':3600,'240':14400,'1D':86400,'1W':604800};
export function aggregateBars(bars,resolution) {
  const input=validateBars(bars),seconds=SECONDS[resolution];
  if(!seconds) throw new ChartDataError('未支持的周期 '+resolution,'interval');
  const result=[];let group=null;
  for(const b of input) {
    const origin=resolution==='1W'?4*86400:0;
    const bucket=Math.floor((b.time-origin)/seconds)*seconds+origin;
    if(!group||group.time!==bucket) { group={...b,time:bucket};result.push(group); }
    else { group.high=Math.max(group.high,b.high);group.low=Math.min(group.low,b.low);group.close=b.close;
      if(group.volume===undefined||b.volume===undefined) delete group.volume; else group.volume+=b.volume;
    }
  }
  return result;
}
export function heikinAshi(bars) {
  const input=validateBars(bars);let previous;
  return input.map(b=>{
    const close=(b.open+b.high+b.low+b.close)/4;
    const open=previous?(previous.open+previous.close)/2:(b.open+b.close)/2;
    const row={...b,open,high:Math.max(b.high,open,close),low:Math.min(b.low,open,close),close};
    previous=row;return row;
  });
}
export function parseOHLCV(text) {
  if(typeof text!=='string') throw new ChartDataError('CSV 必须是文本');
  const lines=text.replace(/^\uFEFF/,'').trim().split(/\r?\n/);
  if(lines.length<2) throw new ChartDataError('CSV 没有行情记录');
  const header=lines.shift().split(',').map(x=>x.trim().toLowerCase());
  const fields=['time','open','high','low','close'];
  for(const k of fields) if(!header.includes(k)) throw new ChartDataError('CSV 缺少列 '+k,k);
  const rows=lines.filter(Boolean).map((line,i)=>{
    const cells=line.split(',').map(x=>x.trim());const b={};
    for(const key of [...fields,'volume']) {
      const index=header.indexOf(key);if(index<0||cells[index]==='') continue;
      if(key==='time') {
        const value=Number(cells[index]);
        if(Number.isFinite(value))b.time=value;
        else {
          if(!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})$/.test(cells[index]))throw new ChartDataError('第 '+(i+2)+' 行日期必须带明确UTC或时区偏移','time');
          b.time=Date.parse(cells[index])/1000;
        }
      }
      else b[key]=Number(cells[index]);
    }
    return b;
  });
  return validateBars(rows);
}
export function barsToCSV(bars) {
  const rows=validateBars(bars);return 'time,open,high,low,close,volume\n'+rows.map(b=>[b.time,b.open,b.high,b.low,b.close,b.volume??''].join(',')).join('\n');
}
/** Display timezone changes labels only; source UTC timestamps remain immutable. */
export function createTimeFormatter({timezone='Etc/UTC',locale='zh-CN',dateOnly=false}={}) {
  const zone=timezone&&timezone!=='unknown'?timezone:'Etc/UTC';
  let date,clock,full,calendar;
  try{
    date=new Intl.DateTimeFormat(locale,{timeZone:dateOnly?'Etc/UTC':zone,year:'numeric',month:'2-digit',day:'2-digit'});
    clock=new Intl.DateTimeFormat(locale,{timeZone:zone,hour:'2-digit',minute:'2-digit',hourCycle:'h23'});
    full=new Intl.DateTimeFormat(locale,{timeZone:zone,year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hourCycle:'h23'});
    calendar=[{year:'numeric'},{month:'short'},{day:'2-digit'}].map(part=>new Intl.DateTimeFormat(locale,{timeZone:dateOnly?'Etc/UTC':zone,...part}));
  }catch{throw new ChartDataError('显示时区或语言无效','timezone');}
  const timestamp=time=>typeof time==='number'?time*1000:typeof time==='string'?Date.parse(time+'T00:00:00Z'):Date.UTC(time.year,time.month-1,time.day);
  return {timezone:zone,timeFormatter:time=>dateOnly?date.format(timestamp(time)):full.format(timestamp(time)),tickMarkFormatter:(time,type)=>calendar[type]?calendar[type].format(timestamp(time)):!dateOnly&&type>=3?clock.format(timestamp(time)):date.format(timestamp(time))};
}
export function priceFormatFor(meta={}) {
  if(meta.pricescale===undefined)return {type:'price',precision:2,minMove:.01};
  if(!finite(meta.pricescale)||meta.pricescale<=0||!finite(meta.minmov??1)||(meta.minmov??1)<=0)throw new ChartDataError('pricescale/minmov必须为正数','priceFormat');
  const minMove=(meta.minmov??1)/meta.pricescale;if(minMove<1e-12)throw new ChartDataError('默认价格格式最多支持12位小数，此pricescale未支持','priceFormat');const decimal=minMove.toFixed(12).replace(/0+$/,'').split('.')[1];
  return {type:'price',precision:decimal?.length??0,minMove};
}
export function syntheticBars({count=600,start=1735689600,seconds=3600,seed=17}={}) {
  let r=seed>>>0,price=100;const random=()=>((r=(Math.imul(r,1664525)+1013904223)>>>0)/4294967296);
  return Array.from({length:count},(_,i)=>{
    const open=price,close=open+(random()-.47)*2.4;
    const high=Math.max(open,close)+random()*1.3,low=Math.min(open,close)-random()*1.3;
    price=close;return {time:start+i*seconds,open,high,low,close,volume:Math.round(800+random()*8000)};
  });
}
function callbackPromise(invoke,timeout=15000) {
  return new Promise((resolve,reject)=>{
    let settled=false;const timer=setTimeout(()=>{if(!settled){settled=true;reject(new ChartDataError('Datafeed 回调超时','provider'));}},timeout);
    const done=value=>{if(!settled){settled=true;clearTimeout(timer);resolve(value);}};
    const fail=error=>{if(!settled){settled=true;clearTimeout(timer);reject(new ChartDataError(String(error),'provider'));}};
    try { invoke(done,fail); } catch(e){fail(e.message);}
  });
}
export function adaptAdvancedDatafeed(datafeed,{source='自定义 Datafeed',timezone='Etc/UTC',timeout=15000,barTimeUnit='milliseconds'}={}) {
  if(!datafeed||typeof datafeed.resolveSymbol!=='function'||typeof datafeed.getBars!=='function') throw new ChartDataError('需要 resolveSymbol 和 getBars 回调接口','provider');
  if(!['milliseconds','seconds'].includes(barTimeUnit)) throw new ChartDataError('明确指定 datafeed barTimeUnit','provider');
  const convert=bars=>{if(!Array.isArray(bars))throw new ChartDataError('Datafeed bars 必须为数组','provider');return validateBars(bars.map(b=>({...b,time:barTimeUnit==='milliseconds'?b.time/1000:b.time})));};
  let readyPromise;
  const adapter={
    ready(){
      if(!readyPromise)readyPromise=typeof datafeed.onReady==='function'?callbackPromise(done=>datafeed.onReady(done),timeout).then(config=>{if(!config||typeof config!=='object'||Array.isArray(config))throw new ChartDataError('onReady 配置无效','provider');return {...config};}).catch(error=>{readyPromise=null;throw error;}):Promise.resolve({supported_resolutions:null,warnings:['数据源未实现onReady']});
      return readyPromise.then(config=>structuredClone(config));
    },
    async searchSymbols(query,{exchange='',type=''}={}){
      if(typeof datafeed.searchSymbols!=='function')throw new ChartDataError('数据源未提供searchSymbols','provider');
      await adapter.ready();
      return callbackPromise(done=>datafeed.searchSymbols(String(query),exchange,type,items=>{if(!Array.isArray(items)){done(null);return;}done(items);}),timeout).then(items=>{if(!items)throw new ChartDataError('searchSymbols结果必须为数组','provider');return structuredClone(items);});
    },
    async resolve(symbol){
      await adapter.ready();
      const info=await callbackPromise((done,fail)=>datafeed.resolveSymbol(symbol,done,fail),timeout);
      if(!info||typeof info!=='object'||Array.isArray(info))throw new ChartDataError('resolveSymbol结果无效','provider');
      return structuredClone(info);
    },
    async load(symbol,resolution,{from,to,countBack=600}={}) {
      const config=await adapter.ready();
      if(Array.isArray(config.supported_resolutions)&&!config.supported_resolutions.includes(resolution))throw new ChartDataError('数据源未支持周期 '+resolution,'interval');
      const info=await adapter.resolve(symbol);
      const until=to??Math.floor(Date.now()/1000);const since=from??until-600*86400;
      if(!Number.isSafeInteger(until)||!Number.isSafeInteger(since)||since>=until||!Number.isSafeInteger(countBack)||countBack<1)throw new ChartDataError('历史请求范围或countBack无效','provider');
      const response=await callbackPromise((done,fail)=>datafeed.getBars(info,resolution,{from:since,to:until,countBack,firstDataRequest:true},(bars,meta)=>done({bars,meta}),fail),timeout);
      const bars=convert(response.bars);return {bars,meta:{symbol:info.name??symbol,exchange:info.exchange??null,timezone:info.timezone??timezone,session:info.session??null,interval:resolution,pricescale:info.pricescale,minmov:info.minmov,currency:info.currency_code??null,adjustment:'unknown',source,asOf:bars.at(-1)?.time??null,dataMode:'historical',warnings:response.meta?.noData?['数据源声明 noData']:[]},symbolInfo:info};
    },
    subscribe(symbolInfo,resolution,onBar,onError) {
      if(typeof datafeed.subscribeBars!=='function') return ()=>{};
      if(typeof datafeed.unsubscribeBars!=='function')throw new ChartDataError('实时数据源必须实现unsubscribeBars以清理订阅','provider');
      const id='research-'+Math.random().toString(36).slice(2);
      let stopped=false;
      datafeed.subscribeBars(symbolInfo,resolution,bar=>{if(stopped)return;try{onBar(convert([bar])[0]);}catch(e){onError?.(e);}},id,()=>{if(!stopped)onError?.(new ChartDataError('数据源要求重置缓存','provider'));});
      return ()=>{if(!stopped){stopped=true;datafeed.unsubscribeBars(id);}};
    }
  };
  return adapter;
}

