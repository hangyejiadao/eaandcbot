"""Separate measured weakening from trend/oscillation and first-point proof.

This module consumes the already selected, verified typed evidence. It adds no
trade or readiness input. In particular a one-center oscillation can weaken
without a new price extreme, and an internal geometry chain is not a force
chain. The declared SMA-area subset remains distinct from full Chan doctrine.
"""

def reference_basis(e,owner,previous,center,b,c):
    """A lower b needs an actual complete connector path, not just level <= c."""
    from pattern_analysis import clock_union
    if b['level']==c['level']:
        return {'status':'same_declared_sublevel','verified':True,'connector_owner_ids':[],
                'known_at':e.available(b)}
    if b['level']>c['level']:
        return {'status':'reference_above_terminal','verified':False,'connector_owner_ids':[],
                'known_at':None}
    bridge=[previous['source_primitive_span'][1],center['source_primitive_span'][0]]
    exact=b['source_primitive_span']==bridge
    pending=list(owner.get('child_ids',[]));seen=set();witnesses=[]
    while pending:
        ident=pending.pop()
        if ident in seen or ident not in e.nodes:continue
        seen.add(ident);node=e.nodes[ident];proof=node.get('completion_evidence',{})
        if (proof.get('rule')=='lesson35_associative_lower_connector_absorption'
                and b['id'] in proof.get('source_lower_connector_ids',[]) and e.complete(node)):
            witnesses.append(node['id'])
        pending.extend(node.get('child_ids',[]))
    return {'status':'verified_lower_connector' if exact and witnesses else 'lower_reference_connection_basis_pending',
            'verified':bool(exact and witnesses),'source_bridge_primitive_span':bridge,
            'reference_primitive_span':b['source_primitive_span'],
            'connector_owner_ids':witnesses,
            'known_at':clock_union([e.available(e.nodes[k]) for k in witnesses]),
            'source_rule':'lesson35_37_actual_lower_connector_not_level_flag'}


def terminal_context(e,owner,center,b,c,third_rows):
    from pattern_analysis import clock_union,leg_has_direction,connected
    direction='up' if owner['kind']=='uptrend' else 'down'
    centers=[e.nodes[k] for k in c.get('owned_center_ids',[])
             if k in e.nodes and e.center(e.nodes[k]) and e.nodes[k]['level']==c['level']]
    witnesses=[]
    center_keys={str(value) for value in (center['id'],center.get('structural_key')) if value is not None}
    for row in third_rows:
        if (str(row.get('center_id')) not in center_keys or row.get('level')!=center['level']
                or row.get('side')!=('buy' if direction=='up' else 'sell')
                or row.get('status')!='structure_complete' or not row.get('price_condition')):
            continue
        departure=e.nodes.get(row.get('departure_id'));returned=e.nodes.get(row.get('return_id'))
        if not departure or not returned or not all(e.complete(x) for x in (departure,returned)):
            continue
        #37 requires the POINT in c, not both entire preceding leave/return
        # types. At a shared vertex, the confirmed return end is also c start.
        point=row.get('point') or {}; index=point.get('raw_i')
        inside=isinstance(index,int) and c['start_i']<=index<=c['end_i']
        shared=connected(returned,c) and point.get('price')==c['start_price']
        if not row.get('center_break_price_proof') or not (inside or shared):
            continue
        witnesses.append({'pattern_id':row['id'],'departure_id':departure['id'],
                          'return_id':returned['id'],'known_at':row['known_at'],
                          'membership':'shared_return_end_terminal_start' if shared else 'actual_point_inside_terminal',
                          'point_raw_i':index,'terminal_raw_span':[c['start_i'],c['end_i']]})
    gates={'terminal_is_complete_sublevel_type':c['kind']!='primitive_segment' and
                c['level']==owner['level']-1 and e.complete(c),
           'reference_level_not_above_terminal':b['level']<=c['level'],
           'same_direction':leg_has_direction(b,direction) and leg_has_direction(c,direction),
           'terminal_has_two_named_own_level_centers':len(centers)>=2,
           'B_third_point_inside_terminal_verified':bool(witnesses)}
    parent_centers=[e.nodes[k] for k in owner.get('owned_center_ids',[]) if k in e.nodes and e.center(e.nodes[k])]
    basis=({'verified':True,'status':'same_declared_sublevel','connector_owner_ids':[], 'known_at':e.available(b)} if b['level']==c['level'] else
           reference_basis(e,owner,parent_centers[-2],center,b,c) if len(parent_centers)>=2 else
           {'verified':False,'status':'previous_trend_center_missing'})
    gates['reference_connection_basis_verified']=basis['verified']
    return {'schema':'chanlun.lesson37-terminal-context.v1','gates':gates,
            'status':'source_conditions_present' if all(gates.values()) else 'pending',
            'compared_levels':[b['level'],c['level']],
            'reference_may_be_below_sublevel':True,'terminal_center_ids':[x['id'] for x in centers],
            'third_point_witnesses':witnesses,
            'reference_connection_basis':basis,
            'known_at':clock_union([x['known_at'] for x in witnesses]),
            'missing':[key for key,value in gates.items() if not value],
            'scope':'requires_actual_named_B_third_point_contained_in_c_not_a_caller_flag',
            'strict_original':False}


def _force(e,a,c,direction,series,center,*,auxiliary=None):
    from pattern_analysis import force_comparison
    aux=auxiliary if auxiliary is not None else force_comparison(a,c,direction,e.raw,series,
            context=center,allow_lower_reference=True)
    measured=e.ma_force(a,c,direction)
    point=e.point(c,'sell' if direction=='up' else 'buy')
    mapped=(point['raw_i'] is not None and c['start_i']<point['raw_i']<=c['end_i'])
    return {'original_definition_measurement':measured,
            'MA_window_observation':measured.get('window_observation',{}),'MACD_auxiliary':aux,
            'terminal_actual_extreme_inside_measurement_geometry':mapped,
            'closed_MA_weakening_observed':bool(mapped and measured.get('available') and measured.get('mathematical_weakening')),
            'auxiliary_weakening_observed':bool(mapped and aux.get('auxiliary_support_usable')),
            'strict_force_proof':False}


def _record(e,kind,owner,center,a,c,direction,force,gates,*,extra=None,required_clocks=()):
    from pattern_analysis import digest,clock_union,source_refs
    structural=all(gates.values())
    measured=force['original_definition_measurement']
    window=force.get('MA_window_observation',{})
    ma_weak=(bool(measured.get('mathematical_weakening')) if measured.get('available') else
             window.get('mathematical_weakening') if window.get('comparable') else None)
    aux=force.get('MACD_auxiliary') or {}
    aux_known=(aux.get('available') and (aux.get('signed_histogram_areas') or [0])[0]>0
               and aux.get('price_sampling',{}).get('macd_context_eligible') is not False)
    if force.get('terminal_actual_extreme_inside_measurement_geometry') is False:
        ma_weak=None;aux_known=False
    aux_weak=bool(force.get('auxiliary_weakening_observed')) if aux_known else None
    if not structural:status='structural_conditions_pending'
    elif ma_weak is not None and aux_weak is not None and ma_weak!=aux_weak:status='indicator_disagreement'
    elif force['closed_MA_weakening_observed']:status='closed_MA_weakening_observed'
    elif measured.get('available'):status='no_MA_weakening_in_declared_subset'
    elif force['auxiliary_weakening_observed']:status='auxiliary_weakening_observed'
    elif ma_weak is True:status='window_MA_weakening_observed'
    elif ma_weak is False or aux_weak is False:status='no_auxiliary_weakening_observed'
    else:status='force_measurement_pending'
    clocks=[e.available(x) for x in (center,a,c)]
    clocks.extend(clock for clock in required_clocks if clock and clock.get('observed_at'))
    if owner.get('complete'):
        clocks.append(e.available(owner))
    if (measured.get('known_at') or {}).get('observed_at'):
        clocks.append(measured['known_at'])
    if (window.get('known_at') or {}).get('observed_at'):
        clocks.append(window['known_at'])
    key=center.get('structural_key',center['id'])
    value={'id':'divergence:'+digest([kind,owner['level'],key,a['id'],c['id'],direction])[:24],
           'schema':'chanlun.divergence-research.v1','kind':kind,'level':owner['level'],
           'context_id':owner['id'],'center_id':center['id'],'center_key':key,
           'direction':direction,'side':'sell' if direction=='up' else 'buy',
           'compared_movement_ids':[a['id'],c['id']],
           'compared_levels':[a['level'],c['level']],
           'component_primitive_spans':[a['source_primitive_span'],c['source_primitive_span']],
           'component_actual_ranges':[a['actual_range'],c['actual_range']],
           'status':status,'structural_comparison_complete':structural,'structural_gates':gates,
           'missing_structure':[k for k,v in gates.items() if not v],
           'force':force,'known_at':clock_union(clocks),
           'known_at_semantics':'structure_and_each_available_measurement_dependency_clock',
           'first_point_created_by_this_record':False,'strict_divergence_certificate':False,
           'strict_original':False,'order_authorized':False,
           'source_refs':source_refs([15,24,25,37,43]),
           'claim':'measured_weakening_and_source_conditions_are_separate_from_original_first_point_certification'}
    if extra:value.update(extra)
    return value


def _last_center_scope(e,owner,center,direction):
    """Independently locate the complete legs directly around B's owned body.

    The final DAG can describe an extent not yet visible at a queried cutoff.
    Its final membership/adjacent endpoint must not become an early comparison.
    This is a bounded selected-view comparison, not a new consolidation type.
    """
    from pattern_analysis import TYPES,connected,leg_has_direction,clock_union
    ids=center.get('child_ids',[])
    seed=center.get('seed_child_ids',[])
    if (len(ids)<3 or len(set(ids))!=len(ids) or len(seed)!=3
            or not set(seed).issubset(ids) or any(k not in e.nodes for k in ids)):
        return None,['last_center_owned_components_missing']
    owned=[e.nodes[k] for k in ids]
    extent=center.get('extent_evidence',{}).get('availability')
    if (not extent or not e.visible(e.available(center,extent))
            or not all(e.complete(x) for x in owned)):
        return None,['last_center_owned_extent_not_yet_visible']
    stream=e.sequence(center['level']-1)
    positions={}
    for i,node in enumerate(stream):positions.setdefault(node['id'],[]).append(i)
    if any(len(positions.get(k,[]))!=1 for k in ids):
        return None,['last_center_components_not_unique_in_selected_sublevel']
    indexes=[positions[k][0] for k in ids]
    if indexes!=list(range(indexes[0],indexes[0]+len(ids))):
        return None,['last_center_components_not_contiguous_in_selected_sublevel']
    first,last=indexes[0],indexes[-1]
    if first==0 or last+1>=len(stream):
        return None,['completed_entry_or_exit_not_observed']
    chain=[stream[first-1],*owned,stream[last+1]]
    a,c=chain[0],chain[-1]
    if not all(e.complete(x) for x in chain):
        return None,['comparison_component_not_completed_or_not_visible']
    if not all(x.get('kind') in TYPES and x['level']==center['level']-1 for x in chain):
        return None,['comparison_requires_complete_same_sublevel_types']
    if not all(connected(x,y) for x,y in zip(chain,chain[1:])):
        return None,['comparison_chain_not_contiguous']
    if not all(leg_has_direction(x,direction) for x in (a,c)):
        return None,['entry_and_exit_not_same_direction']
    if (center['level']!=owner['level']
            or center['source_primitive_span']!=[owned[0]['source_primitive_span'][0],owned[-1]['source_primitive_span'][1]]
            or center['source_raw_span']!=[owned[0]['start_i'],owned[-1]['end_i']]):
        return None,['last_center_scope_does_not_match_owned_components']
    lo,hi=a['source_primitive_span'][0],c['source_primitive_span'][1]
    # A shared endpoint with the preceding center is harmless. Positive span
    # overlap with any other selected center at this level is not a single-B
    # comparison; no caller's owner label can waive this geometry.
    for node in e.nodes.values():
        if (node.get('kind')=='center' and node['id']!=center['id']
                and node['id'] in e.selected_centers and node.get('level')==center['level']
                and e.center(node) and node.get('structural_key',node['id'])!=center.get('structural_key',center['id'])):
            span=node['source_primitive_span']
            if max(lo,span[0])<min(hi,span[1]):
                return None,['comparison_spans_another_center']
    known=clock_union([e.available(center,extent),*[e.available(x) for x in chain]])
    if not e.visible(known):return None,['comparison_dependency_clock_not_visible']
    return {'a':a,'c':c,'chain':chain,'known_at':known},[]


def _consolidation_fallbacks(e,series,first_rows,third_rows,result):
    """37 permits a separate B-oscillation view when trend conditions fail.

    Discover from B and the selected lower sequence, including when a rejected
    first-point row has no comparison object (for example no new extreme).
    Never relabel or borrow the force of that first-point/trend record.
    """
    from pattern_analysis import clock_union
    seen={row['id']:row for row in result if row['kind']=='consolidation'}
    for owner in e.nodes.values():
        if owner['id'] not in e.selected_units or owner.get('kind') not in ('uptrend','downtrend'):continue
        if owner.get('complete') and not e.complete(owner):continue
        centers=[e.nodes[k] for k in owner.get('owned_center_ids',[]) if k in e.nodes and e.center(e.nodes[k])]
        if len(centers)<2:continue
        center=max(centers,key=lambda n:(n['source_primitive_span'][0],n['source_primitive_span'][1]))
        direction='up' if owner['kind']=='uptrend' else 'down'
        trends=[row for row in result if row['kind']=='trend' and row['context_id']==owner['id']]
        scope,missing=_last_center_scope(e,owner,center,direction)
        if scope is None:
            for row in trends:row['consolidation_fallback']={'status':'unavailable','missing':missing}
            continue
        a,c,chain=scope['a'],scope['c'],scope['chain']
        terminal=terminal_context(e,owner,center,a,c,third_rows)
        key='high' if direction=='up' else 'low'
        new=c['actual_range'][key]>a['actual_range'][key] if direction=='up' else c['actual_range'][key]<a['actual_range'][key]
        failed=list(terminal['missing'])
        if not new:failed.append('terminal_did_not_make_new_price_extreme')
        for row in trends:failed.extend(row['missing_structure'])
        failed=list(dict.fromkeys(failed))
        if not failed:continue
        origins=[row for row in first_rows if row.get('trend_id')==owner['id'] and e.visible(row.get('known_at'))]
        source={'trend_id':owner['id'],'trend_divergence_id':trends[0]['id'] if trends else None,
                'origin_pattern_ids':list(dict.fromkeys(row['id'] for row in origins)),
                'failed_trend_conditions':failed}
        known=clock_union([scope['known_at'],*[r['known_at'] for r in trends],*[r['known_at'] for r in origins]])
        if not e.visible(known):
            for row in trends:row['consolidation_fallback']={'status':'unavailable','missing':['comparison_dependency_clock_not_visible']}
            continue
        force=_force(e,a,c,direction,series,center)
        outside=c['end_price']>center['zg'] if direction=='up' else c['end_price']<center['zd']
        gates={'single_named_center':True,'complete_same_sublevel_legs':True,
               'contiguous_observed_oscillation':True,'same_center_scope':True,
               'owned_B_extent_and_comparison_clock_visible':e.visible(known)}
        row=_record(e,'consolidation',owner,center,a,c,direction,force,gates,required_clocks=[known],
                extra={'comparison_scope':'last_center_oscillation_fallback','fallback_from':source,
                       'scope_evidence':{'center_id':center['id'],'center_seed_child_ids':list(center['seed_child_ids']),
                           'center_owned_child_ids':list(center['child_ids']),'chain_ids':[x['id'] for x in chain],
                           'entry_id':a['id'],'exit_id':c['id'],
                           'source_primitive_span':[a['source_primitive_span'][0],c['source_primitive_span'][1]],
                           'known_at':scope['known_at']},
                       'new_extreme_required':False,'new_extreme_observed':new,
                       'terminal_endpoint_outside_core':outside,
                       'price_scope':'attempt_outside_core' if outside else 'inside_or_touching_core',
                       'comparison_kind':'independent_last_B_oscillation_not_a_same_level_first_point'})
        if row['id'] in seen:
            prior=seen[row['id']]
            prior.setdefault('fallback_from',source)
            sources=prior.setdefault('fallback_sources',[])
            if source not in sources:sources.append(source)
        else:
            seen[row['id']]=row;result.append(row)
        for trend in trends:trend['consolidation_fallback']={'status':'observed','comparison_id':row['id']}


def analyze_divergences(e,series,first_rows,third_rows):
    from pattern_analysis import TYPES,connected,leg_has_direction
    result=[]
    for first in first_rows:
        owner=e.nodes.get(first.get('trend_id'));a_id=(first.get('comparison') or {}).get('compared_movement_ids',[None])[0]
        a=e.nodes.get(a_id);c=e.nodes.get(first.get('terminal_id'))
        if not owner or not a or not c or not e.complete(a) or not e.complete(c):continue
        centers=[e.nodes[k] for k in owner.get('owned_center_ids',[]) if k in e.nodes and e.center(e.nodes[k])]
        if not centers:continue
        center=centers[-1];direction='up' if owner['kind']=='uptrend' else 'down'
        terminal=terminal_context(e,owner,center,a,c,third_rows)
        force=_force(e,a,c,direction,series,center,auxiliary=first.get('comparison'))
        nesting=first.get('interval_nesting') or {}
        internal=[]
        for step in nesting.get('steps',[]):
            ids=step.get('compared_ids',[])
            if len(ids)==2 and all(k in e.nodes for k in ids):
                internal.append({'scope_id':step['scope_id'],'level':step['level'],
                    'compared_ids':ids,'measurement':e.ma_force(e.nodes[ids[0]],e.nodes[ids[1]],direction)})
        gates={'base_named_trend_geometry':bool(first.get('structural_chain_complete')),
               **terminal['gates']}
        required=[first['known_at'],terminal.get('known_at'),
                  terminal.get('reference_connection_basis',{}).get('known_at')]
        required.extend(step.get('known_at') for step in nesting.get('steps',[]))
        required.extend(row['measurement'].get('known_at') for row in internal)
        result.append(_record(e,'trend',owner,center,a,c,direction,force,gates,required_clocks=required,
                extra={'terminal_context':terminal,'origin_pattern_id':first['id'],
                       'new_extreme_required':True,'internal_force_chain':nesting,
                       'internal_force_ready':bool(nesting.get('closed_MA_force_chain_complete')),
                       'internal_force_missing':nesting.get('force_chain_missing',[]),
                       'current_internal_force_measurements':internal}))
    for owner in e.nodes.values():
        if owner['id'] not in e.selected_units or owner.get('kind')!='consolidation':continue
        if owner.get('complete') and not e.complete(owner):continue
        centers=[e.nodes[k] for k in owner.get('owned_center_ids',[]) if k in e.nodes and e.center(e.nodes[k])]
        if len(centers)!=1:continue
        center=centers[0]
        children=[e.nodes[k] for k in owner.get('child_ids',[]) if k in e.nodes]
        for direction in ('up','down'):
            same=[i for i,n in enumerate(children) if e.complete(n) and leg_has_direction(n,direction)]
            for i,j in zip(same,same[1:]):
                chain=children[i:j+1];a,c=chain[0],chain[-1]
                if len(chain)<3 or not all(e.complete(x) for x in chain):continue
                gates={'single_named_center':True,
                       'complete_same_sublevel_legs':all(x['level']==owner['level']-1 for x in chain),
                       'contiguous_observed_oscillation':all(connected(x,y) for x,y in zip(chain,chain[1:])),
                       'same_center_scope':a['source_primitive_span'][0]<center['source_primitive_span'][1]
                              and c['source_primitive_span'][1]>center['source_primitive_span'][0]}
                if not all(gates.values()):continue
                force=_force(e,a,c,direction,series,center)
                key='high' if direction=='up' else 'low'
                new=c['actual_range'][key]>a['actual_range'][key] if direction=='up' else c['actual_range'][key]<a['actual_range'][key]
                outside=c['end_price']>center['zg'] if direction=='up' else c['end_price']<center['zd']
                result.append(_record(e,'consolidation',owner,center,a,c,direction,force,gates,
                    extra={'new_extreme_required':False,'new_extreme_observed':new,
                           'terminal_endpoint_outside_core':outside,
                           'price_scope':'attempt_outside_core' if outside else 'inside_or_touching_core',
                           'comparison_kind':'same_center_oscillation_not_a_same_level_first_point'}))
    _consolidation_fallbacks(e,series,first_rows,third_rows,result)
    return result
