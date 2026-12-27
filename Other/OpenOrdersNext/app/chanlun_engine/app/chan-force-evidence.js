(function(root,factory){const api=factory();if(typeof module==='object'&&module.exports)module.exports=api;else root.ChanForceEvidence=api;})(typeof window==='object'?window:globalThis,function(){
'use strict';
const finite=x=>typeof x==='number'&&Number.isFinite(x);
const visible=(clock,snapshot)=>Number.isFinite(Date.parse(clock?.observed_at))&&Date.parse(clock.observed_at)<=Date.parse(snapshot?.as_of);
function evaluate(row,snapshot){
 const force=row?.force||{},closed=force.original_definition_measurement||{},window=force.MA_window_observation||{},aux=force.MACD_auxiliary||{};
 const metric=(key,label,value,clock,eligible=true)=>{
  const areas=value.areas||value.signed_histogram_areas;
  const measured=value.available===true&&visible(clock,snapshot)&&Array.isArray(areas)&&areas.length===2&&areas.every(finite);
  const comparable=measured&&areas[0]>0&&eligible;
  return {key,label,measured,comparable,areas:measured?areas.slice():null,weakening:comparable?areas[1]<areas[0]:null};
 };
 const mapped=force.terminal_actual_extreme_inside_measurement_geometry!==false;
 const ma=metric('MA_closed_subset','闭合均线面积',closed,closed.known_at,mapped);
 const observed=metric('MA_window_observation','均线面积',window,window.known_at,mapped);
 const macd=metric('MACD_auxiliary','MACD面积',aux,row?.known_at,mapped&&aux.price_sampling?.macd_context_eligible!==false);
 if(macd.weakening===true&&force.auxiliary_weakening_observed!==true)macd.weakening=false;
 const primary=ma.comparable?ma:observed.comparable?observed:macd.comparable?macd:null;
 const metrics=[ma.measured?ma:observed,macd].filter(x=>x.measured),votes=metrics.filter(x=>x.comparable);
 const weak=votes.filter(x=>x.weakening===true).length;
 const state=!votes.length?'pending':weak===votes.length?'weaker':weak?'mixed':'not_weaker';
 const labels={pending:'力度待核',weaker:'辅助减弱',mixed:'指标分歧',not_weaker:'未见减弱'};
 return {state,label:labels[state],weakening:state==='weaker'?true:state==='not_weaker'?false:null,
  structuralComplete:row?.structural_comparison_complete===true,closed:ma,window:observed,macd,metrics,
  primary,measurement:primary?.key||'unknown',areas:primary?.areas||null,
  note:state==='mixed'?'均线与MACD结论不一致，分别观察。':state==='weaker'?'本次测量范围内辅助减弱，背驰仍待确认。':state==='not_weaker'?'已测量，当前比较未见一致减弱。':'测量或可比性条件待核。'};
}
return {evaluate,visible};
});
