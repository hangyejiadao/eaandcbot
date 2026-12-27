(function(root,factory){const api=factory(typeof module==='object'&&module.exports?require('./core.js'):root.ChanCore,typeof module==='object'&&module.exports?require('./chan-force-evidence.js'):root.ChanForceEvidence);if(typeof module==='object'&&module.exports)module.exports=api;else root.ChanSignalExplanation=api;})(typeof window==='object'?window:globalThis,function(C,F){
'use strict';
const finite=value=>typeof value==='number'&&Number.isFinite(value);
const number=value=>finite(value)?value!==0&&Math.abs(value)<0.0001?value.toExponential(3):value.toLocaleString('zh-CN',{maximumFractionDigits:4}):'待核';
const price=value=>typeof window==='object'&&window.ChanDisplay&&window.ChanWorkbench?window.ChanDisplay.formatPrice(value,window.ChanWorkbench.getPriceSpec()):finite(value)?value.toLocaleString('zh-CN',{minimumFractionDigits:1,maximumFractionDigits:1}):'待核';
const timeFormatter=timeZone=>(value,reference)=>C.formatTime(value,{reference,empty:'待核',timeZone});
const periodName=value=>({'1w':'周线','1d':'日线','60m':'60分钟','30m':'30分钟'}[value]||'待核');
const badge=row=>({first:1,second:2,third:3}[row?.pattern]&&['buy','sell'].includes(row?.side)?(row.side==='buy'?'B':'S')+{first:1,second:2,third:3}[row.pattern]:'');
function scopeLabel(snapshot,level=0){
 const graph=snapshot?.recursive_structure||{},basis=graph.scope_identity?.basis_timeframe||graph.minimum_resolution||'30m';
 return periodName(basis)+'基准'+(level?'以上'+level+'层':'');
}
const formationLabel=row=>{const v=C.patternFormation(row);return v?.formed&&row.formation?.evaluation_basis?.kind==='selected_minimum_segments'?'模型已形成':v?.state||'待核';};
function priceState(row,snapshot){
 const v=row.current_validity||{},clock=v.invalidated_at||v.raw_break?.known_at||v.known_at;
 if(['invalidated','rejected_at_initial_knowledge'].includes(v.status)&&visible(clock,snapshot))return '已观测价位越界';
 return v.status==='no_price_invalidation_observed'?'未观测价格越界':'后续价位待核';
}
function detail(row,snapshot,options={}){
 const time=timeFormatter(options.timeZone);
 const info=build(row,snapshot,options);if(!info)return null;
 const verdict=C.patternFormation(row),formed=verdict?verdict.formed:info.state==='已形成',clock=row.formation?.known_at||row.known_at||row.availability;
 const clockNote=formed?'结构依据取当前划分的依赖时间。回放首见按本次行情的已收盘数据核对。':null;
 const times=snapshot.recursive_structure?.base_raw_timestamps||[],rawTime=Number.isInteger(row.point?.raw_i)?times[row.point.raw_i]:null;
 const pointTime=Date.parse(rawTime)<=Date.parse(snapshot.as_of)?rawTime:null;
 const precise=value=>finite(value)?value.toLocaleString('zh-CN',{minimumFractionDigits:2,maximumFractionDigits:20}):'未知';
 const comparisonKnown=!row.comparison?.known_at||visible(row.comparison.known_at,snapshot);
 const areas=row.comparison?.available===true&&comparisonKnown?row.comparison.signed_histogram_areas:null;
 const ratio=Array.isArray(areas)&&areas.length===2&&areas.every(finite)&&Math.abs(areas[0])>0?Math.abs(areas[1]/areas[0]):null;
 const peers=formed?(snapshot.pattern_analysis?.patterns||[]).filter(p=>p.scope_id===row.scope_id&&p.level===row.level&&p.pattern===row.pattern&&p.side===row.side&&p.point?.raw_i===row.point?.raw_i&&p.point?.price===row.point?.price&&C.patternFormation(p)?.formed&&visible(p.formation?.known_at||p.known_at||p.availability,snapshot)):[];
 if(peers.length>1)info.evidence.push({label:'同点依据',text:'同一类、同一极值的'+peers.length+'项结构记录合并一个图上标记；各自中枢与形成依据仍分别保留。'});
 return {...info,...(peers.length>1?{patternLinksTitle:'同点结构记录',patternLinks:peers.map((p,i)=>({id:p.id,label:'依据'+(i+1)+' · '+time((p.formation?.known_at||p.known_at||p.availability)?.observed_at,snapshot.as_of)}))}:{}),title:patternName(row)+' · '+formationLabel(row),code:badge(row),side:row.side,fields:[
  {label:formed?'结构依据':'成立',value:formed?time(clock?.observed_at,snapshot.as_of):'尚未成立'},
  {label:'极值 K 线',value:pointTime?time(pointTime,snapshot.as_of):'未知'},
  {label:'价格',value:precise(row.point?.price)},
  {label:'状态',value:formationLabel(row)},
  {label:'强弱',value:'未分档'},
  {label:'力度比 · MACD',value:finite(ratio)?number(ratio):'未知'}
 ],clockNote,measurementNote:finite(ratio)?'力度比为后段 / 前段的同向 MACD 柱面积绝对值，仅作辅助。':'当前证据未提供可比力度比；强弱未采用原 App 的分档规则。'};
}
function nesting(row,snapshot,chartTimeframe,timeZone){
 const time=timeFormatter(timeZone);
 const ledger=snapshot?.pattern_analysis?.structural_nesting,proof=ledger?.records?.[row.id],cutoff=Date.parse(snapshot?.as_of),nodes=snapshot?.recursive_structure?.evidence?.dag_nodes||{},times=snapshot?.recursive_structure?.base_raw_timestamps||[];
 const scope=scopeLabel(snapshot,row.level)+' · '+periodName(chartTimeframe)+'图';
 const output={title:'内部结构',scope,summary:'所属基准模型与递归层分别核验；图表周期不自动构成上下级关系。',groups:[],pending:[],strictConfirmation:false};
 if(ledger?.schema!=='chanlun.structural-nesting.v1'||!proof||proof.operating_level!==row.level||proof.timeframe_assignment!=='not_inferred_from_chart_period'){
  output.pending.push('缺少内部结构链，嵌套待核。');return output;
 }
 const known=(clock,bound)=>Number.isInteger(clock?.complete_prefix_count)&&Number.isInteger(bound?.complete_prefix_count)&&clock.complete_prefix_count<=bound.complete_prefix_count&&Number.isFinite(Date.parse(clock.observed_at))&&Date.parse(clock.observed_at)<=Math.min(cutoff,Date.parse(bound.observed_at));
 const initial=row.formation?.known_at||row.known_at||row.availability;
 if(proof.initial_known_at?.complete_prefix_count!==initial?.complete_prefix_count||Date.parse(proof.initial_known_at?.observed_at)!==Date.parse(initial?.observed_at)){output.pending.push('依据时间不一致，嵌套待核。');return output;}
 const publications=snapshot.recursive_structure?.evidence?.selected_publications,atoms=new Set((snapshot.recursive_structure?.evidence?.base_primitives||[]).map(n=>n.id));
 function nodeKnown(id,bound,seen=new Set()){
  const node=nodes[id];if(!node||seen.has(id)||node.complete!==true||!known(node.availability,bound))return false;
  if(publications?.[id]&&!known(publications[id].availability,bound))return false;
  if(node.kind==='primitive_segment')return node.level===-1&&atoms.has(id);
  if(!['uptrend','downtrend','consolidation'].includes(node.kind)||!node.child_ids?.length||!node.owned_center_ids?.length||!known(node.completion_evidence?.availability,bound))return false;
  const path=new Set(seen);path.add(id);
  return node.child_ids.every(k=>nodes[k]?.level===node.level-1&&nodeKnown(k,bound,path))&&node.owned_center_ids.every(k=>{
   const c=nodes[k];return c?.kind==='center'&&c.level===node.level&&c.seed_child_ids?.length===3&&known(c.formation_evidence?.availability,bound)&&(!publications?.[k]||known(publications[k].availability,bound))&&c.seed_child_ids.every(s=>node.child_ids.includes(s)&&nodeKnown(s,bound,path));
  });
 }
 const roles={terminal:'末段',opposite_turn:'转折',origin:'前置末段',first_rebound:'反向走势',first_retest:'回试',departure:'离开',first_return:'首次回试'};
 const kinds={primitive_segment:'线段',uptrend:'上涨走势',downtrend:'下跌走势',consolidation:'盘整走势'};
 const span=indices=>Array.isArray(indices)&&times[indices[0]]&&times[indices[1]]?C.formatRange(times[indices[0]],times[indices[1]],{reference:snapshot.as_of,timeZone}):'原始区间待核';
 const group=(data,bound,title)=>{
  const items=[];
  for(const part of data?.components||[]){
   const node=nodes[part.id];if(!node||node.level!==row.level-1||!nodeKnown(part.id,bound)||!known(part.known_at,bound)||node.actual_range?.low!==part.actual_range?.low||node.actual_range?.high!==part.actual_range?.high){items.push({title:roles[part.role]||'组成',text:'组成或依据时间待核。',nodeIds:[]});continue;}
   items.push({title:'L'+part.level+' '+(kinds[part.kind]||'组成')+' · '+(roles[part.role]||'组成'),text:span(part.source_raw_span)+' · '+price(part.actual_range?.low)+'—'+price(part.actual_range?.high)+' · 依据 '+time(part.known_at.observed_at,snapshot.as_of)+'。',nodeIds:[part.id]});
  }
  for(const step of data?.internal_comparisons||[]){
   const scopeNode=nodes[step.scope_id],ids=step.compared_ids||[];
   if(!scopeNode||scopeNode.level!==step.level||!nodeKnown(step.scope_id,bound)||!known(step.known_at,bound)||step.comparison_level!==step.level-1||ids.length!==2||!ids.every(id=>scopeNode.child_ids?.includes(id)&&nodeKnown(id,bound)))continue;
   items.push({title:'L'+step.level+' → L'+step.comparison_level+' 比较',text:(step.context_kind==='trend'?'趋势':'盘整')+'内部；新极值：'+(step.new_extreme&&step.terminal_is_scope_extreme?'已见':'待核')+'；MACD减弱：'+(step.auxiliary_weakening_observed?'已见':'未证实')+'；闭合均线面积减弱：'+(step.closed_MA_weakening_observed?'已见':'待核')+'。仅作力度观察。',nodeIds:ids});
  }
  const owned=new Set(),pending=[nodes[proof.focus_node_id]];
  while(pending.length){const n=pending.pop();if(!n||owned.has(n.id))continue;owned.add(n.id);for(const id of n.child_ids||[])pending.push(nodes[id]);}
  for(const lower of data?.lower_points||[]){
   const other=snapshot.pattern_analysis.patterns.find(p=>p.id===lower.pattern_id);
   const terminal=other?.pattern==='first'?other.terminal_id:other?.pattern==='second'?other.first_return_id:other?.return_id;
   if(!other||other.level>=row.level||other.level!==lower.level||other.side!==lower.side||other.pattern!==lower.pattern||terminal!==lower.terminal_id||(other.formation?C.patternFormation(other).failed:other.status==='rejected')||!known(other.formation?.known_at||other.known_at,bound)||!known(lower.known_at,bound)||!nodeKnown(proof.focus_node_id,bound)||!owned.has(lower.terminal_id)||!nodeKnown(lower.terminal_id,bound)||other.point?.raw_i!==lower.point?.raw_i||other.point?.price!==lower.point?.price)continue;
   const verdict=C.patternFormation(other);
   if(verdict){items.push({title:'内部 L'+lower.level+' '+patternName(lower)+' · '+verdict.state,text:'点位 '+price(lower.point?.price)+' · 判断 '+time((other.formation.known_at).observed_at,snapshot.as_of)+'。'+(lower.side===row.side?'属于当前末段。':'方向相反，分开观察。'),nodeIds:[lower.terminal_id]});continue;}
   const invalid=lower.relation==='invalidated_internal_observation';if(invalid&&!known(other.current_validity?.invalidated_at,bound))continue;
   const unverified=lower.relation==='unverified_internal_observation'||other.point?.actual_wick_verified!==true||other.current_validity?.status==='not_evaluated';
   items.push({title:'内部 L'+lower.level+' '+({first:'一',second:'二',third:'三'}[lower.pattern]||'')+(lower.side==='buy'?'买':'卖')+(invalid?' · 已失效':unverified?' · 待核':'候选'),text:'点位 '+price(lower.point?.price)+' · 依据 '+time(lower.known_at.observed_at,snapshot.as_of)+'。'+(invalid?'已失效，不作佐证。':unverified?'价格或有效性待核，不作佐证。':lower.side===row.side?'位于末段内，结构与力度仍待核。':'方向相反，不作同向佐证。'),nodeIds:[lower.terminal_id]});
  }
  if((data?.overlap_only_points||[]).some(p=>known(p.known_at,bound)))items.push({title:'归属未明',text:'仅时间相近，缺少归属证明，不作佐证。',nodeIds:[]});
  return {title,items};
 };
 output.groups.push(group(proof.at_initial_knowledge,initial,'最初依据'));
 if(proof.observation_clock_known&&Date.parse(proof.observation_at)<=cutoff&&JSON.stringify(proof.at_observation)!==JSON.stringify(proof.at_initial_knowledge)){
  const bound={complete_prefix_count:snapshot.recursive_structure?.source?.base_closed_count,observed_at:snapshot.as_of},current=group(proof.at_observation,bound,'后续变化'),before=new Set(output.groups[0].items.map(item=>JSON.stringify(item)));current.items=current.items.filter(item=>!before.has(JSON.stringify(item)));if(current.items.length)output.groups.push(current);
 }
 const missing=proof.at_observation?.missing||[];
 if(missing.includes('minimum_segments_do_not_certify_internal_completed_types'))output.pending.push('仅有线段，完整次级走势待核。');
 if(!missing.includes('minimum_segments_do_not_certify_internal_completed_types')&&missing.includes('owned_internal_lower_point_not_observed'))output.pending.push('内部同向候选未齐。');
 if(missing.includes('completed_same_sublevel_components_missing'))output.pending.push('完整次级组成待核。');
 if(row.small_to_large){
  const initial=row.small_to_large.necessary_third_condition,current=row.current_small_to_large?.necessary_third_condition;
  const observed=p=>p?.necessary_condition_met===true&&p.center_break_price_proof===true&&Number.isFinite(Date.parse(p.known_at?.observed_at))&&Date.parse(p.known_at.observed_at)<=cutoff;
  output.groups.push({title:'小级别转大级别',items:[{title:'末次级中枢三类点',text:'最初：'+(observed(initial)?'必要条件已见':'未齐')+'；当前：'+(observed(current)?'必要条件已见':'未齐')+'。'+(observed(current)?'末次级中枢 L'+current.level+'，区间 '+current.core?.map(price).join('—')+' · 依据 '+time(current.known_at.observed_at,snapshot.as_of)+'。':'')+'必要条件，不保证大级别转折（原著44讲）。',nodeIds:observed(current)?[current.departure_id,current.return_id].filter(Boolean):[]}]});
 }
 if(row.pattern==='second'){
  const links=snapshot.pattern_analysis?.second_first_links?.records?.[row.id],bound={complete_prefix_count:snapshot.recursive_structure?.source?.base_closed_count,observed_at:snapshot.as_of};
  const checked=(links?.at_observation||[]).filter(link=>{
   const child=snapshot.pattern_analysis.patterns.find(p=>p.id===link.child_pattern_id);
   return child?.pattern==='first'&&child.side===row.side&&child.level===row.level-1&&C.patternFormation(row)?.formed&&C.patternFormation(child)?.formed&&link.scope_id===snapshot.recursive_structure?.scope_identity?.id&&child.scope_id===row.scope_id&&known(row.formation.known_at,link.known_at)&&known(child.formation.known_at,link.known_at)&&known(link.known_at,bound)&&link.ownership_path?.[0]===row.first_return_id&&link.ownership_path.at(-1)===child.terminal_id&&link.ownership_path.every((id,i,path)=>nodeKnown(id,link.known_at)&&(!i||nodes[path[i-1]]?.child_ids?.includes(id)))&&child.point?.raw_i===row.point?.raw_i&&child.point?.price===row.point?.price;
  });
  output.groups.push({title:row.side==='buy'?'二买与次级一买':'二卖与次级一卖',items:checked.map(link=>({title:'同根、同位的次级一类点已核',text:'真实归属路径 '+link.ownership_path.length+' 项 · 依据 '+time(link.known_at.observed_at,snapshot.as_of)+'。双方形成条件分别通过，跨观察模型不沿用此结论。',nodeIds:link.ownership_path})).concat(checked.length?[]:[{title:'同位次级记录待核',text:'当前未核到满足归属和形成时钟的同位一类记录；本二类点仍按自身形成条件判断。',nodeIds:[]}])});
  const shared=snapshot.recursive_structure?.refinement_structure,candidates=snapshot.recursive_structure?.cross_scope_candidates?.records?.[row.id]||[];
  const items=candidates.filter(link=>link.structural_membership_verified===false&&Date.parse(link.known_at)<=cutoff).map(link=>{const child=shared?.pattern_analysis?.patterns?.find(p=>p.id===link.child_pattern_id);return child&&C.patternFormation(child)?.formed?{title:scopeLabel({recursive_structure:shared},child.level)+'同位'+patternName(child)+'候选',text:'价位 '+price(child.point.price)+' · 依据 '+time(link.known_at,snapshot.as_of)+'。共同来源已对齐，跨模型结构包含仍待核，不能当作已确认的上下级关系。',nodeIds:[]}:null;}).filter(Boolean);
  if(items.length)output.groups.push({title:'共同30分钟细化观察',items});
 }
 if(!row.formation)output.pending.push('严格买卖点确认仍待核。');
 return output;
}
const missingText={
 first_return_reentered_core:'首次回试重入中枢，三类条件未通过。',
 minimum_segment_atoms_are_not_completed_sublevel_types:'仅有线段，完整次级走势待核。',
 first_return_not_completed_or_not_yet_visible:'首次回试未完成或尚不可知。',
 leave_then_first_opposite_subtype_chain_not_proved:'离开与首次回试未接续。',
 unique_completed_previous_and_actual_terminal_same_direction_types_missing:'完整同向比较段未齐。',
 actual_terminal_and_turn_completion_witness_not_yet_visible:'末段与转折的完成依据未齐。',
 MACD_and_price_rate_are_auxiliary_not_exact_original_strength_proof:'MACD仅作辅助，背驰力度待核。',
 first_point_strength_support_not_established:'前置一类点力度待核。',
 first_sublevel_rebound_not_completed_connected_opposite:'首次反向次级走势未完成或未接续。',
 first_sublevel_retest_not_completed_connected_opposite:'首次次级回试未完成或未接续。',
 completed_lower_level_turn_after_actual_terminal_missing:'末段后的次级转折未完成。',
 comparison_uses_minimum_segment_atoms_not_completed_sublevel_types:'仅有线段，完整次级走势待核。',
 terminal_did_not_make_new_price_extreme:'末段没有相对前段创出方向一致的新高或新低。',
 proposed_terminal_not_extreme_of_prior_trend_context:'所选末段并非此前同级趋势的实际极值。',
 terminal_extreme_already_broken_before_initial_confirmation:'在确认所需证据齐备之前，所选末端极值已被突破。',
 same_direction_independent_trend_centers_not_proved:'尚未证明至少两个同级中枢具有独立的同向趋势关系。',
 trend_centers_not_same_level:'参与判断的趋势中枢级别尚未统一。',
 comparison_skips_or_mixes_level:'比较对象的级别关系尚未通过核验。',
 comparison_is_not_same_direction:'比较对象尚未证明方向一致。',
 terminal_movement_is_not_after_last_owned_center:'末段尚未证明位于最后一个所属中枢之后。',
 computed_MACD_area_does_not_support_weaker_terminal:'本次MACD辅助面积未显示末段力度减弱。',
 MACD_context_or_geometry_window_does_not_support_terminal_measurement:'MACD的测量范围与末段结构尚未完全对应。',
 lower_reference_connection_basis_not_proved:'较低级别参照段与当前走势的连接依据尚未齐备。',
 small_to_large_new_extreme_requires_comparable_weakness_evidence:'小级别转向涉及新极值，仍需对应区间的可比力度依据。'
};
function formationCard(row,snapshot,options){
 const time=timeFormatter(options.timeZone);
 const view=C.patternFormation(row),clock=row.formation.known_at,graph=snapshot.recursive_structure||{},nodes=graph.evidence?.dag_nodes||{},times=graph.base_raw_timestamps||[];
 if(!visible(clock,snapshot))return null;
 const evidence=view.conditions.map(c=>({label:c.pending?'待完成':c.met?'已满足':'未满足',text:c.text+(Array.isArray(c.areas)?'：'+c.areas.map(number).join(' → '):finite(c.return_price)&&finite(c.boundary)?'：回试 '+price(c.return_price)+'，边界 '+price(c.boundary)+(c.return_price!==c.boundary&&price(c.return_price)===price(c.boundary)?'（原始价'+(c.return_price>c.boundary?'高于':'低于')+'边界）':''):'')+'。'}));
 if(row.pattern==='third'){
  const center=(row.evidence_chain||[]).find(part=>['three_completed_center_components','center'].includes(part.stage)&&(!row.center_id||part.center_id===row.center_id));
  const core=center?.core,valid=Array.isArray(core)&&core.length===2&&core.every(finite)&&core[0]<=core[1];
  evidence.unshift({label:'中枢',text:valid?'L'+row.level+' · '+core.map(value=>value.toLocaleString('zh-CN',{minimumFractionDigits:2,maximumFractionDigits:20})).join('—')+'；本记录所用区间。':'本记录的中枢区间待核。'});
 }
 const chain=row.evidence_chain||[];
 if(row.pattern==='first'){
  const scoped=chain.find(part=>part.stage==='observed_same_level_trend_centers')?.centers;
  const owned=chain.flatMap(part=>part.relations||[]).at(-1)?.center_ids;
  const cores=scoped?.slice(-2).map(center=>center.core)||owned?.map(id=>[nodes[id]?.zd,nodes[id]?.zg]);
  if(cores?.length===2&&cores.every(core=>core?.length===2&&core.every(finite))){
   evidence.unshift({label:'同级趋势中枢',text:cores.map(core=>core.map(price).join('—')).join(' → ')+'。'});
  }
 }
 const anchor=row.pattern==='second'?(snapshot.pattern_analysis?.patterns||[]).find(p=>p.id===row.anchor_pattern_id):null;
 if(anchor&&visible(anchor.formation?.known_at||anchor.known_at,snapshot)){
  evidence.unshift({label:'前置点',text:'L'+anchor.level+' '+patternName(anchor)+' · '+price(anchor.point?.price)+' · '+formationLabel(anchor)+'。'});
 }
 const prior=chain.find(part=>part.stage==='previous_comparable')?.node_ids?.[0];
 const legs=row.pattern==='first'?[['同向前段',prior],['末段',row.terminal_id],['首次反向走势',row.turn_id]]
    :row.pattern==='second'?[['首次反向走势',row.first_rebound_id],['首次回试',row.first_return_id]]
    :[['离开',row.departure_id],['首次回试',row.return_id]];
 for(const [label,id] of legs){
  const node=nodes[id];if(node&&times[node.start_i]&&times[node.end_i])evidence.push({label,text:C.formatRange(times[node.start_i],times[node.end_i],{reference:snapshot.as_of,timeZone:options.timeZone})+' · '+price(node.actual_range?.low)+'—'+price(node.actual_range?.high)+'。'});
 }
 const v=row.current_validity||{},follow=v.invalidated_at||v.raw_break?.known_at;
 if(visible(follow,snapshot))evidence.push({label:'后续价格',text:time(follow.observed_at,snapshot.as_of)+' '+(row.pattern==='third'?'重入中枢':'越过原点位')+'；单列观察，不改写形成结论。'});
 const book=[...new Set(view.conditions.flatMap(c=>c.source_lessons||[]))].sort((a,b)=>a-b).join('、');
 evidence.push({label:'判断依据',text:'原著'+book+'讲；'+(row.formation.evaluation_basis?.kind==='selected_minimum_segments'?'选定最低观察起点的已完成线段模型；更细内部结构未认证。':row.pattern==='third'?'完整次级走势与不触枢条件。':'结构条件与MACD辅助核验。')});
 const internal=nesting(row,snapshot,options.chartTimeframe,options.timeZone);
 if(internal.pending.length)internal.groups.push({title:'更细结构范围',items:internal.pending.map(text=>({title:'来源范围',text,nodeIds:[]}))});
 internal.pending=[];
 return {id:row.id,title:patternName(row)+' · '+view.state,state:view.state,summary:view.reason,
  evidence,pending:[],next:view.status==='forming'?'待当前未完成走势结束后复核。':view.failed?'本次结构未形成该类点；新的结构另行核验。':'当前分解满足形成条件；后续价格另行观察。',
  scope:scope(snapshot,row.level)+' · '+periodName(options.chartTimeframe),point:finite(row.point?.price)?'点位 '+price(row.point.price)+(times[row.point.raw_i]?' · '+time(times[row.point.raw_i],snapshot.as_of):''):view.failed?'本次结构未形成该类点。':'当前走势尚未结束，点位未定。',
  clock:'判断 '+time(clock.observed_at,snapshot.as_of)+' · 截至 '+time(snapshot.as_of),nesting:internal};
}
function build(row,snapshot,options={}){
 const cutoff=Date.parse(snapshot?.as_of),known=row?.known_at||row?.availability;
 if(!row||!['first','second','third'].includes(row.pattern)||!['buy','sell'].includes(row.side)||!Number.isFinite(cutoff)||!Number.isFinite(Date.parse(known?.observed_at))||Date.parse(known.observed_at)>cutoff)return null;
 if(row.formation)return formationCard(row,snapshot,options);
 const graph=snapshot.recursive_structure||{},nodes=graph.evidence?.dag_nodes||{},rawTimes=graph.base_raw_timestamps||[];
 const reference=rawTimes[row.point?.raw_i]||snapshot.as_of,year=C.formatTime(reference,{timeZone:options.timeZone}).match(/^\d+年/)?.[0]||'',time=value=>C.formatTime(value,{reference,empty:'待核',timeZone:options.timeZone});
 const node=id=>{const n=nodes[id],at=Date.parse(n?.availability?.observed_at);return n&&Number.isFinite(at)&&at<=cutoff?n:null;};
 const chain=Array.isArray(row.evidence_chain)?row.evidence_chain:[],find=stage=>chain.find(x=>x.stage===stage);
 const span=n=>n&&rawTimes[n.start_i]&&rawTimes[n.end_i]?C.formatRange(rawTimes[n.start_i],rawTimes[n.end_i],{reference,timeZone:options.timeZone}):'范围待核';
 const buy=row.side==='buy',name=({first:'一',second:'二',third:'三'}[row.pattern])+(buy?'买':'卖'),v=row.current_validity||{};
 const invalidated=v.status==='invalidated'&&Date.parse(v.invalidated_at?.observed_at)<=cutoff;
 const rejected=row.status==='rejected'||v.status==='rejected_at_initial_knowledge';
 const formed=row.status==='structure_complete'&&v.status==='no_price_invalidation_observed'&&row.initialization_scope!=='minimum_segment_pattern';
 const state=invalidated?'已失效':rejected?'未成立':formed?'已形成':'候选';
 const evidence=[],pending=(row.missing||[]).map(key=>missingText[key]||'其他结构条件待核');
 let summary='',next='',boundary=null;
 if(row.pattern==='third'){
  const center=chain.find(x=>Array.isArray(x.core)&&x.core.length===2),core=center?.core;
  const dep=node(row.departure_id||find('completed_departure')?.node_ids?.[0]||find('departure')?.node_ids?.[0]);
  const ret=node(row.return_id||find('completed_first_return')?.node_ids?.[0]);
  const proof=find('completed_first_return'),extreme=finite(proof?.return_extreme)?proof.return_extreme:ret?.actual_range?.[buy?'low':'high'];
  boundary=finite(proof?.boundary)?proof.boundary:finite(row.invalidation?.boundary)?row.invalidation.boundary:core?.[buy?1:0];
  evidence.push({label:'中枢',text:core?.every(finite)?price(core[0])+'—'+price(core[1]):'中枢边界待核。'});
  evidence.push({label:buy?'向上离开':'向下离开',text:dep?span(dep)+'；末价 '+price(dep.end_price)+'。':'离开范围待核。'});
  const relation=finite(extreme)&&finite(boundary)?(buy?extreme>=boundary:extreme<=boundary):null;
  evidence.push({label:buy?'首次回试':'首次反弹',text:(ret?span(ret)+'；':'')+(finite(extreme)?(buy?'最低价 ':'最高价 ')+price(extreme)+(finite(boundary)&&!(extreme!==boundary&&price(extreme)===price(boundary))?(buy?(relation?' ≥ ':' < '):(relation?' ≤ ':' > '))+price(boundary):'')+'。'+(relation===true?(extreme===boundary?'触边，仅通过价格条件。':'未重入中枢。'):relation===false?'已重入中枢。':'边界关系待核。'):'回试极值待核。')});
  summary=invalidated?name+'价格条件已破坏。':rejected?'首次回试未通过，'+name+'未成立。':formed?'中枢、离开及首次回试条件已齐。':relation===true?(buy?'首次回试未重入中枢，':'首次反弹未重入中枢，')+name+'待确认。':'首次回试待核，'+name+'仍为候选。';
  next=invalidated||rejected?'等待新的离开与首次回试。':finite(boundary)?(formed?'观察边界；':'等待完整次级走势；')+(buy?'跌破 ':'突破 ')+price(boundary)+' 则失效。':'中枢边界待核。';
 }else if(row.pattern==='first'){
  const trend=node(row.trend_id),prior=node(find('previous_comparable')?.node_ids?.[0]),terminal=node(row.terminal_id);
  const context=row.trend_context,centers=context?.centers;
  const observed=context?.schema==='chanlun.first-point-context.v1'&&Array.isArray(centers)&&centers.length===2&&centers.every(c=>Array.isArray(c.core)&&c.core.length===2&&c.core.every(finite))&&Date.parse(context.known_at?.observed_at)<=cutoff;
  evidence.push({label:'趋势背景',text:trend?(trend.kind==='downtrend'?'同级下跌走势':trend.kind==='uptrend'?'同级上涨走势':'走势类型待核')+'；'+span(trend)+'。':observed?'两个同级中枢'+(context.direction==='down'?'依次向下':'依次向上')+'独立新生；前枢 '+centers[0].core.map(price).join('—')+'，后枢 '+centers[1].core.map(price).join('—')+'；末段之前已可知。':'同级趋势与两个独立中枢待核。'});
  evidence.push({label:'比较前段',text:prior?span(prior)+' · '+price(prior.actual_range?.low)+'—'+price(prior.actual_range?.high)+'。':'前段走势待核。'});
  evidence.push({label:'比较末段',text:terminal?span(terminal)+' · '+price(terminal.actual_range?.low)+'—'+price(terminal.actual_range?.high)+'。':'末段走势待核。'});
  const turn=node(row.turn_id),areas=row.comparison?.signed_histogram_areas;
  if(turn)evidence.push({label:'首次转折',text:span(turn)+'；反向且已完成。'});
  if(row.comparison?.available===true&&Array.isArray(areas)&&areas.length===2&&areas.every(finite))evidence.push({label:'MACD面积',text:number(areas[0])+' → '+number(areas[1])+'；'+(row.comparison.auxiliary_support_usable?'辅助减弱。':'辅助力度待核。')});
  summary=invalidated||rejected?'价格条件已破坏，等待新结构。':formed?'结构条件已齐，严格背驰仍待核。':turn&&terminal?'末段出现反向转折，力度依据仍待核。':'趋势或转折依据未齐，一类点待确认。';
  next='核对末段极值、力度和次级转折。';
 }else{
  const anchor=(snapshot.pattern_analysis?.patterns||[]).find(x=>x.id===row.anchor_pattern_id),rebound=node(row.first_rebound_id),ret=node(row.first_return_id);
  evidence.push({label:'前置一类点',text:anchor&&Date.parse(anchor.known_at?.observed_at)<=cutoff?'L'+anchor.level+' '+(anchor.side==='buy'?'一买':'一卖')+'候选，结构与力度待核。':'前置一类点待核。'});
  evidence.push({label:'反向走势',text:rebound?span(rebound)+' · '+price(rebound.actual_range?.low)+'—'+price(rebound.actual_range?.high)+'。':'首次反向走势尚未完成。'});
  evidence.push({label:'首次回试',text:ret?span(ret)+' · '+price(ret.actual_range?.low)+'—'+price(ret.actual_range?.high)+'。':'随后首次回试尚未完成。'});
  boundary=v.price_boundary;summary='二类点'+(state==='候选'?'待确认':state)+'；核对前置一类点、反向走势与首次回试。';
  next=finite(boundary)?'回试边界 '+price(boundary)+'；'+(buy?'跌破':'突破')+'则价格条件失效。':'等待完整回试，按回试自身边界判断。';
 }
 if(invalidated)evidence.push({label:'后续失效',text:time(v.invalidated_at?.observed_at,snapshot.as_of)+' 已观察'+(buy?'向下':'向上')+'越过价格边界'+(finite(v.price_boundary)?' '+price(v.price_boundary):'')+'。'});
 if(v.status==='rejected_at_initial_knowledge'){
  const brokenAt=v.invalidated_at||v.raw_break?.known_at||v.known_at,breakPrice=v.price??v.raw_break?.price,limit=v.price_boundary??row.invalidation?.price;
  if(Date.parse(brokenAt?.observed_at)<=cutoff)evidence.push({label:'形成前已破坏',text:time(brokenAt.observed_at,snapshot.as_of)+'，'+(finite(breakPrice)?'价格 '+price(breakPrice)+' 已':'价格已')+(buy?'跌破':'突破')+(row.pattern==='second'?'本次回试':'本次末端')+'边界'+(finite(limit)?' '+price(limit):'')+'；确认前已破坏。'});
 }
 if((invalidated||rejected)&&row.pattern!=='third')next='价格条件已破坏，等待新结构。';
 if(['second','third'].includes(row.pattern)&&finite(row.point?.price)&&Number.isInteger(row.point?.raw_i)){
  const other=(snapshot.pattern_analysis?.patterns||[]).find(p=>p.pattern===(row.pattern==='second'?'third':'second')&&p.level===row.level&&p.side===row.side&&p.point?.raw_i===row.point.raw_i&&p.point.price===row.point.price&&Date.parse(p.known_at?.observed_at)<=cutoff);
  if(other){const status=other.status==='rejected'||['not_established','rejected_at_initial_knowledge'].includes(other.current_validity?.status)?'未成立':other.current_validity?.status==='invalidated'&&Date.parse(other.current_validity.invalidated_at?.observed_at)<=cutoff?'已失效':other.status==='structure_complete'&&other.initialization_scope!=='minimum_segment_pattern'?'结构已齐':'候选';evidence.push({label:'同点核验',text:'同一来源位置还检出'+(other.pattern==='second'?'二':'三')+(buy?'买':'卖')+' · '+status+'；二、三类可重合，分别核验。'});}
 }
 if(v.status==='not_evaluated')pending.push('后续价格有效性待核。');
 return {id:row.id,title:name+' · '+state,state,summary,evidence,pending,next,
  scope:scopeLabel(snapshot,row.level)+' · '+periodName(options.chartTimeframe)+'图'+(year?' · '+year:'')+(row.formation?.evaluation_basis?.kind==='selected_minimum_segments'?' · 最低观察模型':row.initialization_scope==='minimum_segment_pattern'?' · 最低线段候选':''),
  point:'点位 '+price(row.point?.price)+(Number.isInteger(row.point?.raw_i)&&rawTimes[row.point.raw_i]?' · '+time(rawTimes[row.point.raw_i],snapshot.as_of):''),
  clock:'依据 '+time(known.observed_at,snapshot.as_of)+' · 截至 '+time(snapshot.as_of),nesting:nesting(row,snapshot,options.chartTimeframe,options.timeZone)};
}
const patternName=row=>({first:'一',second:'二',third:'三'}[row.pattern]||'')+(row.side==='buy'?'买':'卖');
const visible=(clock,snapshot)=>Number.isFinite(Date.parse(clock?.observed_at))&&Date.parse(clock.observed_at)<=Date.parse(snapshot?.as_of);
const scope=(snapshot,level)=>scopeLabel(snapshot,level);
const divergenceConditions={base_named_trend_geometry:'两个独立同级中枢的趋势',terminal_is_complete_sublevel_type:'末段为完整次级走势',reference_level_not_above_terminal:'前段级别不高于末段',same_direction:'前后段同向',terminal_has_two_named_own_level_centers:'末段内部中枢',B_third_point_inside_terminal_verified:'末段包含B中枢三类点',reference_connection_basis_verified:'前段连接依据',single_named_center:'同一所属中枢',complete_same_sublevel_legs:'完整同级比较段',contiguous_observed_oscillation:'连续震荡结构',same_center_scope:'比较段围绕同枢',owned_B_extent_and_comparison_clock_visible:'中枢范围与依据已可知'};
const forceMissing={multiple_directional_lobes_in_geometry_window:'多组均线面积无法唯一配对，闭合力度待核。',geometry_window_cuts_kiss_boundary_or_has_no_unique_directional_lobe:'区间截断均线交叉边界，闭合力度待核。',unclosed_directional_lobe:'均线面积尚未闭合。',left_kiss_not_observed:'起始交叉边界未完整观察。',insufficient_SMA_warmup:'均线预热数据不足。',movement_window_not_visible:'比较区间尚未完整可知。',empty_or_reversed_geometry_window:'比较区间无效。',comparison_geometry_windows_overlap_or_are_out_of_order:'比较区间重叠或顺序不符。',arrival_clock_missing_for_requested_as_of:'缺少该时点的数据可知依据。',no_closed_directional_lobe_in_geometry_window:'区间内无完整闭合均线面积。'};
const metricText=m=>m.measured?m.areas.map(number).join(' → ')+'；'+(!m.comparable?'采样或比较基准不适用。':m.weakening?'观察到减弱。':'未减弱。'):'未完成，数值未知。';
function divergenceDetails(row,snapshot,view,options){
 const nodes=snapshot.recursive_structure?.evidence?.dag_nodes||{},known=n=>n&&visible(n.availability,snapshot),groups=[],items=[];
 for(const [key,met] of Object.entries(row.structural_gates||{}))items.push({title:divergenceConditions[key]||'其他结构条件',text:met?'已具备。':'待核。',nodeIds:[]});
 if(row.new_extreme_required)items.push({title:'末段新极值',text:row.structural_gates?.base_named_trend_geometry?'已通过趋势背景检查。':'结合完整趋势核对新高或新低。',nodeIds:[]});
 for(const [i,id] of (row.compared_movement_ids||[]).entries())if(known(nodes[id]))items.push({title:i?'后段':'前段',text:'定位实际来源结构。',nodeIds:[id]});
 if(known(nodes[row.center_id]))items.push({title:'B中枢',text:'定位所属中枢。',nodeIds:[row.center_id]});
 groups.push({title:'结构条件与定位',items});
 const force=row.force||{},ma=force.original_definition_measurement||{},win=force.MA_window_observation||{},aux=force.MACD_auxiliary||{},method=[];
 for(const key of ma.missing||[])method.push({title:'闭合均线面积',text:forceMissing[key]||'闭合测量条件待核。',nodeIds:[]});
 if(view.window.measured){
  method.push({title:'均线区间观察',text:'SMA'+(win.periods||[5,10]).join('/')+'，按结构边界合计同向面积；多组交叉及截断边界均保留，不等于原著完整缠绕面积。',nodeIds:[]});
  if(Array.isArray(win.averages)&&win.averages.every(finite))method.push({title:'区间平均面积 / 根',text:win.averages.map(number).join(' → ')+'；只描述固定区间，不外推最终力度。',nodeIds:[]});
  if(win.parts?.length===2)method.push({title:'后段均线间距',text:win.parts[1].distance_shortening_observed?'最近一根间距缩短，仅作观察。':'最近一根未观察到间距缩短。',nodeIds:[]});
 }
 const zero=aux.B_zero_axis_measurement;
 if(aux.available)method.push({title:'MACD观察',text:'固定12/26/9，柱值为2×(DIF−DEA)；累计区间内全部同向柱组，不重复共享起点。',nodeIds:[]});
 if(zero?.status==='measured_not_a_near_zero_gate')method.push({title:'B段零轴',text:(zero.dif_crosses_zero&&zero.dea_crosses_zero?'DIF、DEA均经过零轴。':'两线未同时过零，是否靠近零轴仍需核对。')+'“附近”没有统一数值阈值，不据此单独确认。',nodeIds:[]});
 if(aux.price_sampling?.macd_context_eligible===false)method.push({title:'特殊采样',text:'比较段含连续单价变化，MACD辅助不适用；未据OHLC认定涨跌停。',nodeIds:[]});
 method.push({title:'原著依据',text:'15讲力度与平均力度；24、25讲辅助工具；37讲趋势资格；43、44讲转折边界；61讲内部定位。弱/强收敛的模糊边界尚需人工核对。',nodeIds:[]});
 groups.push({title:'测量范围与原著',items:method});
 const internal=[],owned=new Set(),stack=[nodes[row.compared_movement_ids?.[1]]];
 while(stack.length){const n=stack.pop();if(!n||owned.has(n.id))continue;owned.add(n.id);for(const id of n.child_ids||[])stack.push(nodes[id]);}
 for(const step of row.internal_force_chain?.steps||[]){
  const n=nodes[step.scope_id],ids=step.compared_ids||[],measurement=row.current_internal_force_measurements?.find(x=>x.scope_id===step.scope_id)?.measurement;
  if(!owned.has(step.scope_id)||!known(n)||n.complete!==true||!visible(step.known_at,snapshot)||n.level!==step.level||ids.length!==2||!ids.every(id=>known(nodes[id])&&nodes[id].complete===true&&n.child_ids?.includes(id)&&nodes[id].level===n.level-1))continue;
  const result=F.evaluate({known_at:step.known_at,structural_comparison_complete:true,force:{original_definition_measurement:measurement,MA_window_observation:measurement?.window_observation,MACD_auxiliary:step.force,auxiliary_weakening_observed:step.auxiliary_weakening_observed}},snapshot);
  internal.push({title:'L'+step.level+' → L'+(step.level-1)+' '+(step.context_kind==='trend'?'趋势':'盘整'),text:(step.new_extreme&&step.terminal_is_scope_extreme?'末段新极值已见；':'新极值待核；')+result.metrics.map(m=>m.label+' '+metricText(m)).join(' ')+' '+result.label+'。',nodeIds:ids});
 }
 if(internal.length)groups.push({title:'末段内部比较',items:internal});
 else groups.push({title:'末段内部比较',items:[{title:'内部定位待核',text:'最低来源为30分钟；尚无完整可比的内部走势。四个显示周期不代替区间套证据。',nodeIds:[]}]});
 const origin=snapshot.pattern_analysis?.patterns?.find(p=>p.id===row.origin_pattern_id&&p.terminal_id===row.compared_movement_ids?.[1]&&visible(p.known_at,snapshot));
 if(origin){
  const ownedProof=nesting(origin,snapshot,'30m',options.timeZone);
  for(const group of ownedProof.groups){const items=group.items.filter(item=>item.title.startsWith('内部 L')||group.title==='小级别转大级别');if(items.length)groups.push({title:group.title,items});}
 }
 return {scope:scope(snapshot,row.level),summary:'结构级别与显示周期分开；内部减弱不自动提升为大级别背驰。',groups,pending:[],strictConfirmation:false};
}
function divergence(row,snapshot,options={}){
 const time=timeFormatter(options.timeZone);
 if(!row||!visible(row.known_at,snapshot))return null;
 const nodes=snapshot.recursive_structure?.evidence?.dag_nodes||{},times=snapshot.recursive_structure?.base_raw_timestamps||[];
 const ma=row.force?.original_definition_measurement||{},view=F.evaluate(row,snapshot);
 const structural=row.structural_comparison_complete===true;
 const weaker=structural&&view.state==='weaker';
 const kind=row.kind==='trend'?'趋势背驰':'盘整背驰',state=weaker?'力度减弱，背驰待确认':view.state==='mixed'?'指标分歧，背驰待核':view.state==='not_weaker'?'未见减弱，背驰待核':'背驰待确认';
 const evidence=(row.compared_movement_ids||[]).map((id,index)=>{const n=nodes[id],known=n&&visible(n.availability,snapshot);return {label:index?'后段':'前段',text:known&&times[n.start_i]&&times[n.end_i]?C.formatRange(times[n.start_i],times[n.end_i],{reference:snapshot.as_of,timeZone:options.timeZone})+'；'+(row.direction==='up'?'向上':'向下')+'，价格 '+price(n.actual_range?.low)+'—'+price(n.actual_range?.high)+'。':'完整结构范围待核。'};});
 const center=nodes[row.center_id];
 evidence.unshift({label:'中枢',text:center&&visible(center.formation_evidence?.availability||center.availability,snapshot)?'L'+center.level+'，区间 '+price(center.zd)+'—'+price(center.zg)+'。':'中枢边界待核。'});
 for(const m of view.metrics)evidence.push({label:m.label,text:metricText(m)});
 if(!view.metrics.length)evidence.push({label:'力度',text:'未完成，数值未知。'});
 const missing=(row.missing_structure||[]).map(k=>(divergenceConditions[k]||'其他结构条件')+'待核。');
 const pending=[...(!structural?(missing.length?missing.slice(0,2):['结构比较条件未齐。']):[]),...(!view.closed.measured?(ma.missing||[]).slice(0,1).map(key=>forceMissing[key]||'闭合均线测量待核。'):[])];
 pending.push('辅助值不等于背驰确认。');
 return {id:row.id,title:kind+' · '+state,scope:scope(snapshot,row.level),summary:(row.kind==='trend'?'同级趋势的前后段比较。':'同枢两段同向比较；盘整减弱不等于一类点。')+(structural?'结构已齐；':'结构待核；')+view.label+'；内部定位'+(row.internal_force_ready?'已具有限测量':'待核')+'。',evidence,pending,next:view.state==='mixed'?'分别核对均线与MACD区间，继续观察内部结构。':'核对内部结构；后续延伸可能否定背驰段。',point:'比较方向 '+(row.direction==='up'?'向上':'向下'),clock:'依据 '+time(row.known_at.observed_at,snapshot.as_of)+' · 截至 '+time(snapshot.as_of),nesting:divergenceDetails(row,snapshot,view,options)};
}
function coverage(snapshot,{level=snapshot?.recursive_structure?.center_level??0,timeZone}={}){
 const time=timeFormatter(timeZone);
 const graph=snapshot?.recursive_structure,analysis=snapshot?.pattern_analysis;
 if(!analysis||!Array.isArray(analysis.patterns)||!Array.isArray(analysis.divergences)||!['source_reconciled','base_context_incomplete'].includes(graph?.status)||snapshot.runtime_guard?.status==='FAIL')return null;
 const all=analysis.patterns.filter(row=>visible(row.formation?.known_at||row.known_at||row.availability,snapshot)),patterns=all.filter(row=>row.level===level),rows=analysis.divergences.filter(row=>row.level===level&&visible(row.known_at,snapshot));
 const state=row=>C.patternFormation(row)?.state||(row.current_validity?.status==='invalidated'&&visible(row.current_validity.invalidated_at,snapshot)?'已失效':row.status==='rejected'||['not_established','rejected_at_initial_knowledge'].includes(row.current_validity?.status)?'未成立':!finite(row.point?.price)?'待定位':row.status==='structure_complete'&&row.initialization_scope!=='minimum_segment_pattern'&&row.current_validity?.status==='no_price_invalidation_observed'?'已形成':'候选');
 const countText=list=>{const counts=new Map();for(const row of list){const s=state(row);counts.set(s,(counts.get(s)||0)+1);}return ['已形成','未形成','形成中','候选','待定位','未成立','已失效'].filter(s=>counts.has(s)).map(s=>s+' '+counts.get(s)).join(' · ');};
 const noRecord={first:'未检出；趋势末段与力度待核。',second:'未检出；前置转折与首次回试待核。',third:'未检出；离开、首次回试及不重入条件待核。'};
 const evidence=[];for(const pattern of ['first','second','third'])for(const side of ['buy','sell']){const selected=patterns.filter(row=>row.pattern===pattern&&row.side===side);evidence.push({label:patternName({pattern,side}),text:selected.length?countText(selected):analysis.pattern_policy==='evidence_formation_separate_price_followup_v18'?'未检出满足本类结构的记录。':noRecord[pattern]});}
 const other=all.filter(row=>row.level!==level&&row.pattern!=='third');
 const v18=all.every(row=>row.formation),pending=v18?['未形成逐项列出原因；形成中仅指当前未完成走势。','二、三类可同点，分别核验。']:['一类点仍为候选；未检出不等于不存在。','二、三类可同点。三类点按中枢、连续离开与首次回试判断。'];
 if(other.length)pending.push('其他级别另有：'+other.map(row=>'L'+row.level+' '+patternName(row)+' · '+state(row)).join('；')+'；不同级别分开显示。');
 if(patterns.length&&patterns.every(row=>row.initialization_scope==='minimum_segment_pattern'))pending.push('当前模型在本级使用最小线段观察，完整次级结构仍待核；这不表示市场没有买卖点，其他级别的记录分别列示。');
 const caption=['first','second','third'].map((kind,index)=>{const selected=patterns.filter(row=>row.pattern===kind),active=selected.filter(row=>['已形成','形成中','候选','待定位'].includes(state(row)));const forming=active.filter(row=>state(row)==='形成中').length,formed=active.filter(row=>state(row)==='已形成').length,candidates=active.filter(row=>state(row)==='候选').length;return ['一类','二类','三类'][index]+(formed?'已形成 '+formed:forming?'形成中 '+forming:candidates?'候选 '+candidates:active.length?'待定位 '+active.length:selected.length?(v18?'未形成 '+selected.length:'暂无有效候选'):'未检出');}).join(' · ');
 const signals={title:scopeLabel(snapshot,level)+'买卖点覆盖',caption,scope:scope(snapshot,level),summary:v18?'六类点分列；结构形成与后续价格分开记录。':'六类点分列；未成立、失效及待定位不计为已形成。',evidence,pending,next:'点选标记看依据；在“更多图层”切换级别。',point:'含当前数据中的图外历史记录。',clock:'截至 '+time(snapshot.as_of)};
 signals.allRecords=all.map(row=>{
  const verdict=C.patternFormation(row);
  return {id:row.id,label:patternName(row),code:badge(row),side:row.side,level:row.level,state:state(row),displayState:formationLabel(row),scopeLabel:scopeLabel(snapshot,row.level),scopeId:row.scope_id,priceState:priceState(row,snapshot),formed:verdict?verdict.formed:state(row)==='已形成',failed:verdict?verdict.failed:['未成立','已失效'].includes(state(row)),
   reason:verdict?.reason||'结构条件与价格状态见依据。',price:finite(row.point?.price)?row.point.price:null,rawIndex:row.point?.raw_i,
   knownAt:(row.formation?.known_at||row.known_at||row.availability)?.observed_at,
   pointTime:graph.base_raw_timestamps?.[row.point?.raw_i]||null,
   localizable:row.chart_scope?.point_in_verified_chart===true&&row.point?.actual_wick_verified===true&&Number.isInteger(row.point?.raw_i)&&finite(row.point?.price)&&Date.parse(row.chart_scope.projection_available_at)<=Date.parse(snapshot.as_of)&&visible(row.formation?.known_at||row.known_at||row.availability,snapshot)};
 }).sort((a,b)=>Date.parse(b.knownAt)-Date.parse(a.knownAt));
 signals.records=signals.allRecords.filter(row=>row.level===level);
 signals.levels=[...new Set(all.map(row=>row.level))].sort((a,b)=>a-b).map(value=>{
  const selected=all.filter(row=>row.level===value);
  return {level:value,formed:selected.filter(row=>state(row)==='已形成').length,forming:selected.filter(row=>['形成中','候选','待定位'].includes(state(row))).length};
 });
 if(v18){signals.patternLinksTitle='历史核验';signals.patternLinks=patterns.filter(r=>finite(r.point?.price)||C.patternFormation(r).failed).slice().sort((a,b)=>Date.parse(b.formation.known_at.observed_at)-Date.parse(a.formation.known_at.observed_at)).map(r=>({id:r.id,label:patternName(r)+' · '+state(r)+' · '+(C.patternFormation(r).formed?'结构依据 ':'判断依据 ')+time(r.formation.known_at.observed_at,snapshot.as_of)}));}
 const count=items=>{const values=items.map(row=>F.evaluate(row,snapshot));return ['weaker','mixed','not_weaker','pending'].map((s,i)=>[values.filter(v=>v.structuralComplete&&v.state===s).length,['减弱','分歧','未减弱','测量待核'][i]]).filter(x=>x[0]).map(x=>x.join('组')).concat(items.some(row=>!row.structural_comparison_complete)?['另有结构待核']:[]).join(' · ');};
 const divEvidence=['trend','consolidation'].map(kind=>{const items=rows.filter(row=>row.kind===kind);return {label:kind==='trend'?'趋势背驰':'盘整背驰',text:items.length?items.length+'组比较；'+count(items)+'。':'当前级别尚无满足记录条件的比较，不能据此判定不存在背驰。'};});
 const weak=rows.filter(row=>row.structural_comparison_complete&&F.evaluate(row,snapshot).state==='weaker').length,mixed=rows.filter(row=>row.structural_comparison_complete&&F.evaluate(row,snapshot).state==='mixed').length;
 const comparisonLinks=rows.slice().sort((a,b)=>Date.parse(b.known_at.observed_at)-Date.parse(a.known_at.observed_at)).map(row=>({id:row.id,label:(row.kind==='trend'?'趋势':'盘整')+' · '+(row.direction==='up'?'向上':'向下')+' · '+F.evaluate(row,snapshot).label+' · '+time(row.known_at.observed_at,snapshot.as_of)}));
 return {signals,divergence:{title:'背驰判断 · L'+level,caption:'待确认 · '+(weak?weak+'组力度减弱':rows.length+'组比较')+(mixed?' · '+mixed+'组分歧':''),scope:scope(snapshot,level),summary:'分别核对趋势与盘整；力度减弱不等于背驰。',evidence:divEvidence,pending:['辅助减弱仅作观察，背驰待确认。'],next:'展开历史比较，可查看依据并定位前后段。',point:'含当前数据中的图外历史比较。',clock:'截至 '+time(snapshot.as_of),comparisonLinks}};
}
function nestingOverview(snapshot,{level=snapshot?.recursive_structure?.center_level??0,chartTimeframe,timeZone}={}){
 const time=timeFormatter(timeZone);
 if(!snapshot?.pattern_analysis||snapshot.runtime_guard?.status==='FAIL')return null;
 const rows=snapshot.pattern_analysis.patterns.filter(r=>r.level===level&&visible(r.formation?.known_at||r.known_at,snapshot)&&finite(r.point?.price)&&(r.formation?C.patternFormation(r).status!=='not_formed':r.status!=='rejected'&&!['not_established','rejected_at_initial_knowledge'].includes(r.current_validity?.status))).sort((a,b)=>Date.parse(b.known_at.observed_at)-Date.parse(a.known_at.observed_at));
 const seen=new Set(),links=rows.filter(r=>{const key=[r.pattern,r.side,r.level,r.point.raw_i,r.point.price].join(':');if(seen.has(key))return false;seen.add(key);return true;}).slice(0,4).map(r=>({id:r.id,label:scopeLabel(snapshot,r.level)+' '+patternName(r)+' · '+price(r.point.price)+' · '+(C.patternFormation(r)?.state||(r.current_validity?.status==='invalidated'&&visible(r.current_validity.invalidated_at,snapshot)?'已失效':r.status==='structure_complete'&&r.initialization_scope!=='minimum_segment_pattern'&&r.current_validity?.status==='no_price_invalidation_observed'?'已形成':'候选'))}));
 return {title:'多周期与结构级别',scope:scope(snapshot,level),summary:snapshot.structure_scope==='primary_model'?'各周期以真实已闭合K线建立各自基准，内部继续递归；跨根关系须另核。':'共同30分钟结构可投影到不同图表，不能称为各图独立确认。',evidence:[{label:'显示周期',text:'主图：'+periodName(chartTimeframe)+'；四种周期不自动对应四个级别。'},{label:'结构级别',text:scopeLabel(snapshot,level)+'，按实际完整组成核验；技术编号L'+level+'。'},{label:'原著核验路径',text:'本级背景 → 末段 → 内部结构。小转大仍需核对末次级中枢，必要条件不保证转折。'}],pending:['最低来源为'+periodName(snapshot.recursive_structure?.source?.base_timeframe)+'；内部证据不足时待核。'],next:'选择具体标记查看父级条件、真实归属路径与有效形成时钟。',point:'原著37、44、61、63讲正文及图61-1。',clock:'截至 '+time(snapshot.as_of),patternLinks:links};
}
// Count evidence records in the actual chart time window, using the same exact
// source-to-chart projection as drawing. This does not change signal validity.
function windowCoverage(records,snapshot,range,count){
 if(!Array.isArray(records)||!range||!finite(range.start)||!finite(range.end)||range.end<range.start||!Number.isInteger(count)||count<1)return null;
 const from=Math.max(0,range.start/100*count),to=Math.min(count-1,range.end/100*count),visibleRecords=[];
 const graph=snapshot?.recursive_structure||{},cutoff=Date.parse(snapshot?.as_of);
 const matches=(graph.source?.matches||[]).filter(row=>Date.parse(row.available_at)<=cutoff);
 for(const row of records){
  if(row.failed||!row.localizable)continue;
  const candidates=matches.filter(match=>match.base_raw_start<=row.rawIndex&&row.rawIndex<=match.base_raw_end);
  if(candidates.length!==1)continue;
  const projected=C.sourceChartSpan({recursive_structure:{source:{matches:candidates}}},row.rawIndex,row.rawIndex,count);
  if(projected&&projected.start>=from-1e-7&&projected.start<=to+1e-7)visibleRecords.push(row);
 }
 return {formed:visibleRecords.filter(row=>row.formed).length,forming:visibleRecords.filter(row=>!row.formed).length,
  recordIds:visibleRecords.map(row=>row.id),from,to};
}
return {build,detail,badge,divergence,coverage,nesting,nestingOverview,scopeLabel,formationLabel,windowCoverage};
});
