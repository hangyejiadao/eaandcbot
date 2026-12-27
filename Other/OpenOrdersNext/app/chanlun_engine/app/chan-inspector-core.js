(function () {
  'use strict';
  const finite=value=>typeof value==='number'&&Number.isFinite(value);
  const geometry=item=>item?.geometry||item?.value?.geometry||item?.value?.segment||[];
  function title(item) {
    const g=geometry(item),value=item?.value||{};
    if(item?.kind==='fractal')return g[1]==='top'?'顶分型':g[1]==='bottom'?'底分型':'分型';
    if(item?.kind==='center')return (Number.isInteger(value.level)?'L'+value.level+' ':'')+'中枢核心';
    const name=item?.kind==='stroke'?'笔':item?.kind==='segment'?'线段':'结构';
    return (g[4]==='up'?'上行':g[4]==='down'?'下行':'')+name;
  }
  function range(dataset,start,end=start) {
    return Number.isInteger(start)&&Number.isInteger(end)&&start>=0&&end>=start&&dataset?.bars?.[start]&&dataset.bars[end]
      ? {start:dataset.bars[start].timestamp,end:dataset.bars[end].timestamp,timeframe:dataset.timeframe,semantics:dataset.timestamp_semantics} : null;
  }
  function chartRange(item,dataset) { return range(dataset,item?.start?.span?.[0]??item?.start?.index,item?.end?.span?.[1]??item?.end?.index); }
  function knownPrefix(prefix,steps) { return Number.isInteger(prefix)&&prefix>0 ? (steps||[]).find(row=>row.count>=prefix)?.as_of||null : null; }
  function fractalRecord(tuple,snapshot) {
    const local=(snapshot?.stroke_role_evidence?.local_fractals||[]).find(f=>f.i===tuple[0]&&f.kind===tuple[1]&&f.price===tuple[2]);
    if(local)return local;
    for(const record of [...(snapshot?.stroke_records||[]),...(snapshot?.stroke_role_evidence?.current_candidate||[])]) for(const key of ['start_fractal','end_fractal']) {
      const f=record[key];if(f&&f.i===tuple[0]&&f.kind===tuple[1]&&f.price===tuple[2])return f;
    }
    return null;
  }
  function describe(item,{snapshot,dataset,sourceDataset,groups={},observationSteps=[]}={}) {
    const value=item?.value||{},g=geometry(item),result={title:title(item),range:chartRange(item,dataset),knownAt:null,summary:'',parts:[],checks:[],missing:[],notes:[]};
    if(!item||!snapshot||!dataset){result.missing.push('当前尚未取得可核对的结构数据。');return result;}
    if(item.kind==='fractal'){
      const m=snapshot.merged||[],i=g[0],triple=[m[i-1],m[i],m[i+1]],f=fractalRecord(g,snapshot);
      result.summary='由左、中、右三根相邻的处理K线判断；包含关系已按当前引擎规则整理。';
      if(triple.every(Boolean)){
        result.parts=triple.map((row,index)=>({label:['左侧处理K线','中间处理K线','右侧处理K线'][index],range:range(dataset,row.ri0,row.ri1),low:row.l,high:row.h,status:row.ri1>row.ri0?'包含合并后的K线':'未发生包含合并'}));
        const [a,b,c]=triple,top=g[1]==='top';
        result.checks=[{text:top?'中间最高价高于左右两侧':'中间最低价低于左右两侧',met:top?b.h>a.h&&b.h>c.h:b.l<a.l&&b.l<c.l},
          {text:top?'中间最低价也高于左右两侧':'中间最高价也低于左右两侧',met:top?b.l>a.l&&b.l>c.l:b.h<a.h&&b.h<c.h}];
        result.notes.push('价格按显示精度呈现，高低关系使用未四舍五入的原始数值比较。');
      }else result.missing.push('三根处理K线的完整资料尚未取得，不能补写高低比较。');
      result.knownAt=knownPrefix(f?.first_observed_raw_prefix??f?.first_sealed_raw_prefix,observationSteps);
      if(f?.initial_right_wing)result.notes.push('首次可知时刻使用右侧首根原始K线的证据；右侧处理K线仍可能继续包含合并。');
      if(!result.knownAt)result.notes.push('当前输出未单列该分型的首次可知时刻，可用“查看首次出现”核对，不能把中间K线的时间当成确认时刻。');
    }else if(item.kind==='stroke'){
      result.summary='连接下列两个相反类型的端点分型；端点所在K线与这笔完成的时刻分别显示。';
      for(const [key,label] of [['start_fractal','起点分型'],['end_fractal','终点分型']]){
        const f=value[key],row=(groups.fractal||[]).find(x=>geometry(x)[0]===f?.i&&geometry(x)[1]===f?.kind&&geometry(x)[2]===f?.price),merged=snapshot.merged?.[f?.i];
        if(f&&merged)result.parts.push({label:label+' · '+(f.kind==='top'?'顶分型':'底分型'),range:range(dataset,merged.ri0,merged.ri1),price:f.price,relatedId:row?.id,kind:'fractal'});
        else result.missing.push(label+'的完整来源尚未取得。');
      }
      const spacing=value.spacing_evidence,ends=spacing?.raw_endpoint_indices,spacingTime=Array.isArray(ends)&&ends.length===2&&ends.every(Number.isInteger)?range(dataset,ends[0],ends[1]):null;
      if(spacing?.rule==='disjoint_support_and_original_gap_20070918'&&spacing.extremum_tie_policy==='first_original_occurrence'&&spacingTime&&
         spacing.merged_center_gap===g[2]-g[0]&&spacing.merged_center_gap>=3&&spacing.interior_raw_count===ends[1]-ends[0]-1&&spacing.interior_raw_count>=3&&
         value.start_fractal?.extremum_raw_i===ends[0]&&value.end_fractal?.extremum_raw_i===ends[1]){
        result.parts.push({label:'两端原始极值之间',range:spacingTime,valueText:spacing.interior_raw_count+'根原始K线（不含两端）',status:'顶底分型不共用处理后的K线（2007年9月18日补充定义）。'});
        if([value.start_fractal,value.end_fractal].some(f=>f.extremum_raw_positions?.length>1))result.notes.push('同价极值采用最早出现的原始K线。这是当前实现口径，尚未找到原文对这一取法的明确规定。');
      }else result.missing.push('两端原始极值的间隔证据尚未取得或不完整。');
      const actual=value.actual_range,actualTime=Number.isInteger(actual?.raw_start_i)&&Number.isInteger(actual?.raw_end_i)?range(dataset,actual.raw_start_i,actual.raw_end_i):null;
      if(actual?.basis==='all_original_ohlc_in_constituent_merged_spans'&&finite(actual.low)&&finite(actual.high)&&actual.low<=actual.high&&actualTime){
        result.parts.push({label:'区间实际价格',range:actualTime,low:actual.low,high:actual.high,status:'端点所在处理K线之间的全部原始K线，含两端'});
        if(finite(g[1])&&finite(g[3])&&(actual.low<Math.min(g[1],g[3])||actual.high>Math.max(g[1],g[3])))result.notes.push('区间内存在超出连线端点的价格。连线表示当前选取的分型端点，实际行情范围仍完整保留。');
      }else result.missing.push('区间实际价格范围或原始K线来源尚未取得，不能用连线端点代替。');
      const events=snapshot.stroke_role_evidence?.role_events;
      if(Array.isArray(events))for(const event of events){
        const f=event?.local_fractal;
        if(event?.action!=='relay_local_fractal'||event.reason!=='opposite_not_admissible'||!Number.isInteger(f?.i)||f.i<=g[0]||f.i>=g[2]||f.kind!==value.end_fractal?.kind)continue;
        const merged=snapshot.merged?.[f.i],when=range(dataset,merged?.ri0,merged?.ri1);
        if(!when||!finite(f.price)){result.missing.push('区间内未采用的局部分型来源不完整，不能补写时间或价格。');continue;}
        const issues=Array.isArray(event.issues)?event.issues:[],reasons={fractal_support_shares_kline:'与当时待配对分型共用K线',no_independent_kline_between_fractals:'与当时待配对分型之间没有独立K线',fewer_than_three_original_interior_bars:'两端原始极值之间不足3根K线（不含两端）',central_k_ranges_not_strictly_ordered:'两分型中间K线的高低关系不满足当前规则'};
        result.parts.push({label:'未采用的局部'+(f.kind==='top'?'顶':'底')+'分型',range:when,price:f.price,status:'当时未采用：'+(issues.length?issues.map(issue=>reasons[issue]||'具体条件待核').join('；'):'具体条件待核')});
      }else result.missing.push('当前资料未单列区间内局部分型的取舍记录。');
      result.knownAt=knownPrefix(value.completed_at_raw_prefix,observationSteps);
      result.checks.push({text:value.status==='completed_standard_role'?'这笔已取得标准角色的完成依据':'这笔仍在形成，后续端点可能变化',met:value.status==='completed_standard_role'});
    }else if(item.kind==='segment'){
      result.summary='按时间顺序由下列笔组成。线段几何端点先出现，结束确认还需要后续破坏条件。';
      if(Number.isInteger(value.start_bi)&&Number.isInteger(value.end_bi)&&value.start_bi>=0&&value.end_bi>=value.start_bi&&value.end_bi<(snapshot.stroke_records||[]).length){
        for(let i=value.start_bi;i<=value.end_bi;i++){
          const record=snapshot.stroke_records[i],row=(groups.stroke||[]).find(x=>JSON.stringify(x.value)===JSON.stringify(record)),p=record.geometry,a=snapshot.merged?.[p?.[0]],b=snapshot.merged?.[p?.[2]];
          result.parts.push({label:p?.[4]==='up'?'上行笔':'下行笔',range:a&&b?range(dataset,a.ri0,b.ri1):null,low:record.actual_range?.low,high:record.actual_range?.high,status:record.status==='completed_standard_role'?'已完成':'完成依据待核',relatedId:row?.id,kind:'stroke'});
        }
      }else result.missing.push('当前输出未提供完整的组成笔清单。');
      const witness=value.status==='confirmed'?snapshot.stroke_records?.[value.confirmed_at_bi]:null;result.knownAt=knownPrefix(witness?.completed_at_raw_prefix,observationSteps);
      const reason={
        lesson71_first_break:'后续反向笔已突破反向首笔的结束价，原线段结束已确认（第71课）',
        gap_reverse_fractal:'前后特征元素存在缺口；反向特征序列已形成分型，原线段结束已确认（第67课）',
        lesson77_completed_inner_reversal:'内部走势已被线段破坏，已取得反向组合的形成依据，原线段结束已确认（第77课）',
        inherited_second_feature_fractal:'前段的反向特征分型同时确认本段结束，无需再等待第三重确认（第67、77课）',
        inherited_completed_interior_composite:'内部走势及其后继段的完成依据同时确认本段结束（第77课）',
        lesson79_contained_first_reversal:'反向首笔经过包含处理后，已与前后特征元素形成无缺口的标准分型，原线段结束已确认（第79课）'
      }[value.confirmation_case];
      if(reason&&value.status==='confirmed')result.checks.push({text:reason,met:true});
      else result.notes.push(value.status==='confirmed'?'引擎记录此线段已确认；具体破坏条件未在当前资料中单列，可查看首次出现。':'线段尚未确认，当前端点不能当成最终结束。');
      if(value.status==='open'){
        const candidates=snapshot.segment_analysis?.candidates,eligible=[],records=snapshot.stroke_records||[];
        if(!Array.isArray(candidates))result.missing.push('当前资料未单列本段转折候选的判断依据。');
        else for(const candidate of candidates){
          const turn=candidate?.turn_bi,at=candidate?.status==='rejected'?candidate.rule_decision_at_bi:candidate?.observed_at_bi;
          if(candidate?.segment_start_bi!==value.start_bi||!['pending','rejected'].includes(candidate.status)||!Number.isInteger(turn)||turn<value.start_bi+2||(turn-value.start_bi)%2||!Number.isInteger(at)||at<=turn||at>=records.length||!Number.isInteger(candidate.observed_at_bi)||at>candidate.observed_at_bi||candidate.observed_at_bi>=records.length)continue;
          const p=records[turn]?.geometry,bar=snapshot.merged?.[p?.[2]],when=range(dataset,bar?.ri0,bar?.ri1),known=knownPrefix(records[at]?.completed_at_raw_prefix,observationSteps);
          if(p?.[4]!==g[4]||!finite(p?.[3])||!when)continue;
          if(!known){result.missing.push('转折候选的判断可知时间尚未取得。');continue;}
          if(!(Date.parse(known)<=Date.parse(snapshot.as_of))){result.missing.push('转折候选依据晚于当前观察时点，不能作为当前判断。');continue;}
          eligible.push({candidate,when,known,price:p[3],at});
        }
        const pending=eligible.filter(row=>row.candidate.status==='pending').sort((a,b)=>a.candidate.turn_bi-b.candidate.turn_bi),rejected=eligible.filter(row=>row.candidate.status==='rejected').sort((a,b)=>b.at-a.at||b.candidate.turn_bi-a.candidate.turn_bi),chosen=pending[0]||rejected[0];
        if(chosen){
          const c=chosen.candidate,extreme=g[4]==='up'?'高点':'低点',reasons={
            waiting_first_endpoint_break:'反向首笔的远端尚未突破，也未取得其他结束依据。',
            waiting_original_feature_fractal:'尚未形成所需的标准特征分型。',
            waiting_original_and_reverse_fractals:'仍需核对原方向和反向特征序列的分型。',
            waiting_second_feature_fractal:'前后特征元素存在缺口，仍需反向特征序列的分型确认。',
            waiting_earlier_gap_context:'更早的缺口转折尚未解决，当前转折暂不能确认。',
            first_start_broken_before_first_end:'反向结构确认前，价格已越过该转折'+extreme+'；此次转折未成立。',
            new_extreme_before_reverse_fractal:'反向特征分型形成前，价格已越过该转折'+extreme+'；此次转折未成立。'
          };
          result.parts.unshift({label:c.status==='pending'?'待确认的转折':'最近未成立的转折',range:chosen.when,price:chosen.price,knownAt:chosen.known,knownLabel:'判断依据可用',status:reasons[c.reason]||'具体判断条件未单列，不能补写确认依据。'});
          result.summary='线段尚未完成。下方列出转折判断及连线覆盖的组成笔；当前端点仍可能变化。';
        }
      }
    }else if(item.kind==='center'){
      const recursive=snapshot.recursive_structure||{},nodes=recursive.evidence?.dag_nodes||{},ids=value.formation_evidence?.seed_child_ids||value.seed_child_ids||[];
      const minimum=ids.length===3&&ids.every(id=>nodes[id]?.kind==='primitive_segment');
      result.summary='核心取'+(minimum?'三条已完成最低观察线段':'三段已完成次级走势')+'价格区间的共同重叠；后续延伸不会直接改写原核心边界。';
      result.knownAt=value.formation_observed_at||value.formation_evidence?.availability?.observed_at||null;
      for(const [seedIndex,id] of ids.entries()){
        const node=nodes[id],span=node?.source_raw_span||[node?.start_i,node?.end_i],p=value.formation_evidence?.seed_ranges?.[seedIndex]||node?.price_range||node?.full_component_range||node?.source_segment_record?.price_range||node?.actual_range||{},g=node?.geometry||node?.source_segment_record?.segment||[];
        if(!node){result.missing.push('有一段构成走势的原始证据尚未取得。');continue;}
        const known=node.availability?.observed_at,available=known&&Date.parse(known)<=Date.parse(snapshot.as_of),completed=['complete','completed','confirmed'].includes(node.status);
        result.parts.push({label:(g[4]==='up'?'向上':g[4]==='down'?'向下':'')+(node.kind==='primitive_segment'?'最低观察线段':'次级走势'),range:range(sourceDataset,span[0],span[1]),low:finite(p.low)?p.low:null,high:finite(p.high)?p.high:null,status:available&&completed?'已完成且在当前时点可知':'完成或可知条件待核',knownAt:known||null});
      }
      if(ids.length!==3)result.missing.push('当前输出没有完整的三段种子，不能补造形成过程。');
      result.checks.push({text:'共同价格区间：ZD 为下边界，ZG 为上边界；GG、DD 是外围极值，不是核心的上下沿。',met:finite(value.zd)&&finite(value.zg)&&value.zd<=value.zg});
      if(snapshot.structure_scope==='primary_model')result.notes.push('这些构件属于明示的本图基准模型；更细内部结构另核，图表周期与递归层级不是同一个概念。');
      else if(dataset.timeframe!=='30m')result.notes.push('这些构件来自同证券、同复权的30分钟来源；本图周期与L层级不是同一个概念。');
      result.notes.push('框的起止K线表示结构覆盖区间；只有到形成确认时间之后，才能把它当作已知中枢。');
    }
    if(result.knownAt&&Date.parse(result.knownAt)>Date.parse(snapshot.as_of)){result.missing.push('形成确认晚于当前观察时点，不能作为当前已知依据。');result.knownAt=null;}
    return result;
  }
  const api=Object.freeze({title,range,chartRange,describe});
  if(typeof module==='object'&&module.exports)module.exports=api;
  if(typeof window==='object')window.ChanInspector=api;
})();
