"""Active product pipeline; local roles, segment ownership and level evidence.

The legacy structure module is used only for its local three-bar inequalities.
Timeframe labels never stand in for theoretical levels.  Recursive centers use
an independently reconciled actual 30m input, with its own index and arrival clock.
"""
import copy
import datetime as dt
import hashlib
import json
import re
import chanlun_structure as local_fractals
from chanlun_inclusion import merge_with_context
from standard_stroke_machine import StandardStrokeMachine
from context_segments import segment_analysis
from chanlun_data_context import reconcile_context, aware, _calendar
from recursive_types import recursion_from_chart_bars
from pattern_analysis import pattern_analysis
from runtime_guards import validate_primary, validate_recursive
from bar_integrity import validate_bar_sequence


def primary_structure(raw, *, _prepared=None, _segment_provider=None):
    inclusion=(merge_with_context(raw) if _prepared is None else
               {'merged':[dict(b) for b in _prepared['inclusion']['merged']],
                'context':copy.deepcopy(_prepared['inclusion']['context'])})
    # The first right bar seals a fractal's center. Directional inclusion in
    # that right group preserves the predicate; retain its original witness.
    merged=inclusion['merged']
    if _prepared is None:
        fx=local_fractals.fractals(merged,clean=False)
        machine=StandardStrokeMachine(merged,raw=raw)
        machine.observe_prefix(len(merged))
        for f in fx:machine.push(f,available_count=len(merged))
        roles=machine.snapshot()
    else:
        fx=list(_prepared['fractals'])
        roles=copy.deepcopy(_prepared['roles'])
    records=roles['completed_strokes']
    def original_range(value):
        lo,hi=value['merged_start_i'],value['merged_end_i']
        start,end=merged[lo]['ri0'],merged[hi]['ri1']
        part=raw[start:end+1]
        result={**value,'raw_start_i':start,'raw_end_i':end,
                'low':min(b['l'] for b in part),'high':max(b['h'] for b in part),
                'basis':'all_original_ohlc_in_constituent_merged_spans'}
        if 'endpoint_low' in result:
            result.pop('outside_endpoint_range_bars',None)
            result['endpoints_enclose_actual_range']=result['low']>=result['endpoint_low'] and result['high']<=result['endpoint_high']
            result['outside_endpoint_raw_bars']=[k for k in range(start,end+1)
                                                if raw[k]['l']<result['endpoint_low'] or raw[k]['h']>result['endpoint_high']]
        return result
    for r in records+roles['current_candidate']:
        r['merged_range']=r['actual_range']
        r['merged_fractal_support_range']=r['complete_fractal_support_range']
        r['actual_range']=original_range(r['merged_range'])
        r['complete_fractal_support_range']=original_range(r['merged_fractal_support_range'])
    endpoints=roles['standard_endpoints']
    first=endpoints[0]['i'] if endpoints else len(merged)
    initial=(original_range({'merged_start_i':0,'merged_end_i':first-1}) if first else None)
    tail=roles['unresolved_tail_range']
    if tail is None and merged:
        tail={'merged_start_i':0,'merged_end_i':len(merged)-1}
    if tail:tail=original_range(tail)
    strokes=[r['geometry'] for r in records]
    segment_provider=segment_analysis if _segment_provider is None else _segment_provider
    segments=segment_provider(strokes,stroke_ranges=[r['actual_range'] for r in records])
    for r in segments['records']:
        r['confirmation_scope']='owned_feature_context_on_completed_standard_role_strokes'
        r['immutable']=False
        if r['confirmed_at_bi'] is not None:
            k=r['confirmed_at_bi']
            r['confirmed_at_raw_prefix']=max(x['completed_at_raw_prefix'] for x in records[:k+1])
        r['boundary_guard']=None
        if r['status']=='open' and roles['current_candidate']:
            candidate=roles['current_candidate'][0]
            g=candidate['geometry'];old=r['segment'];direction=old[4]
            if (g[4]==direction and g[2]>old[2] and
                    (g[3]>old[3] if direction=='up' else g[3]<old[3])):
                # Only the open geometry may use the unfinished standard role.
                # Complete segment records and center atoms keep their witnesses.
                r['preview_geometry']=(old[0],old[1],g[2],g[3],direction)
                r['preview_evidence']={
                    'basis':'unfinished_standard_stroke_endpoint_not_a_confirmation',
                    'pending_stroke_i':len(records),'geometry':g,
                    'required_raw_prefix':candidate['end_fractal']['first_observed_raw_prefix'],
                    'center_component_eligible':False}
    result={
        'merged':merged,'fractals':fx,'strokes':strokes,
        'stroke_records':records,'pending_strokes':[r['geometry'] for r in roles['current_candidate']],
        'stroke_role_evidence':roles,'inclusion_context':inclusion['context'],
        'stroke_coverage':{'complete_count':len(records),'candidate_count':len(roles['current_candidate']),
                           'unassigned_initial_range':initial,
                           'unresolved_tail_range':tail,
                           'no_standard_endpoint_yet':not bool(endpoints),
                           'unsealed_tail_raw_span':([inclusion['merged'][-1]['ri0'],inclusion['merged'][-1]['ri1']] if inclusion['merged'] else None),
                           'coverage_basis':'shared_endpoint_spans_with_explicit_initial_and_unsealed_tail',
                           'current_candidate_observed_context_range':roles['current_candidate_observed_context_range']},
        'segment_records':segments['records'],
        'confirmed_segments':[r for r in segments['records'] if r['status']=='confirmed'],
        'segment_coverage':segments['coverage'],'segment_analysis':segments,
    }
    result['runtime_validation']=validate_primary(raw,result)
    return result


def product_scope(payload):
    """Explicit observation model; omitted/legacy scope keeps its 30m meaning."""
    period=payload['meta']['timeframe']
    if period not in ('30m','60m','1d','1w'):
        raise ValueError('product supports 30m, 60m, 1d and 1w; 5m is unsupported')
    scope=payload.get('structure_scope','base30m')
    if scope not in ('base30m','chart','primary_model'):
        raise ValueError('structure_scope must be base30m or primary_model; base5m is unsupported')
    if scope=='chart' and period!='30m':
        raise ValueError('chart scope is only a 30m compatibility alias; higher charts require actual 30m base_context')
    base=payload.get('base_context')
    if base is not None:
        if not isinstance(base,dict) or not isinstance(base.get('meta'),dict):
            raise ValueError('actual 30m base_context object and metadata required')
        if not isinstance(base.get('bars'),list) or len(base['bars'])>50000:
            raise ValueError('zero to 50000 actual 30m source bars required')
        if base['meta'].get('timeframe')!='30m':
            raise ValueError('actual 30m base_context required; 5m cannot be relabeled or ignored')
    return 'primary_model' if scope=='primary_model' else 'base30m'


def recursive_structure(payload, *, _minimum_provider=None, _decompose_provider=None,_pattern_provider=None):
    scope=product_scope(payload)
    if scope=='primary_model':
        return primary_model_structure(payload,_minimum_provider=_minimum_provider,
            _decompose_provider=_decompose_provider,_pattern_provider=_pattern_provider)
    base=payload.get('base_context')
    if not payload['meta'].get('instrument_id') or payload['meta'].get('adjustment') not in ('none','forward','backward'):
        return {'status':'base_identity_or_adjustment_missing','structure_scope':'base30m',
                'centers':[],'levels':[],'center_level':None,'minimum_resolution':'30m',
                'pending':['same_security_and_known_adjustment_required_for_level_evidence']}
    if base is None and payload['meta']['timeframe']=='30m':
        base={key:payload[key] for key in ('meta','bars','as_of','trading_dates','calendar_coverage')
              if key in payload}
    if base is None:
        return {'status':'base_context_missing','structure_scope':'base30m','centers':[], 'levels':[],
                'center_level':None,'minimum_resolution':'30m',
                'pending':['actual_same_security_adjustment_30m_context_required']}
    reconciled=reconcile_context(payload,base)
    compact_source={k:v for k,v in reconciled.items() if k!='base_bars'}
    # A genuine cross-source conflict cannot be repaired with interpolation or
    # a caller-supplied ready flag. Incomplete coverage is separately observable.
    if reconciled['status'] in ('source_conflict','base_context_pending'):
        return {'status':reconciled['status'],'structure_scope':'base30m','source':compact_source,'centers':[],
                'levels':[],'center_level':None,'minimum_resolution':'30m'}
    return _analyze_root(payload,base['meta'],reconciled,scope,
        _minimum_provider=_minimum_provider,_decompose_provider=_decompose_provider,
        _pattern_provider=_pattern_provider)


def _scope_identity(meta,period,source_sha256=None,origin_timestamp=None):
    identity={k:meta.get(k) for k in ('instrument_id','adjustment','source','source_version',
        'factor_sha256','adjustment_method','synthetic')}
    # Mutable acquisition/vintage receipts belong to input_source_evidence, not
    # the rule/root identity. Explicit configuration and actual prices remain.
    if not identity.get('source_version'):
        identity['history_prefix_sha256']=source_sha256
    basis={'basis_timeframe':period,'initialization':'lesson83_minimum_segments',
           'policy':'explicit_minimum_observation_v1','source_identity':identity,
           'observation_origin':origin_timestamp}
    digest=hashlib.sha256(json.dumps(basis,sort_keys=True,separators=(',',':'),
        ensure_ascii=False,allow_nan=False).encode()).hexdigest()
    return {'schema':'chanlun.observation-root.v1','id':'root:'+digest[:24],**basis,
            'timeframe_grade_equivalence_claimed':False,'strict_original':False}


def _analyze_root(payload,basis_meta,reconciled,scope,*,_minimum_provider=None,
                  _decompose_provider=None,_pattern_provider=None):
    period=basis_meta['timeframe'];raw=[];clocks=[]
    compact_source={k:v for k,v in reconciled.items() if k!='base_bars'}
    semantics=basis_meta['timestamp_semantics']
    for b in reconciled['base_bars']:
        raw.append({'date':b['timestamp'],'o':b['open'],'h':b['high'],'l':b['low'],
                    'c':b['close'],'v':b.get('volume'),
                    **{k:b[k] for k in ('complete','gap_before','completed_at','available_at') if k in b}})
        end=aware(b['timestamp'])+(dt.timedelta(minutes={'30m':30,'60m':60}.get(period,0)) if semantics=='bar_open' else dt.timedelta())
        clocks.append((aware(b['available_at']) if b.get('available_at') else end).isoformat())
    recursive=recursion_from_chart_bars(raw,observation_times=clocks,timeframe=period,max_level=8,
                                 timestamp_semantics=semantics,_minimum_provider=_minimum_provider,
                                 _decompose_provider=_decompose_provider)
    recursive['observation_clock']['arrival_at_close_assumed']=any(not b.get('available_at') for b in reconciled['base_bars'])
    recursive['scope_identity']=_scope_identity(basis_meta,period,recursive['source_sha256'],raw[0]['date'])
    recursive['runtime_validation']=validate_recursive(raw,recursive,timeframe=period)
    # Presentation aliases must never mutate the hashed proof DAG or the facts
    # held inside completed movement certificates.
    levels=copy.deepcopy(recursive['levels'])
    matched_runs=[];previous_primary=None
    for m in reconciled['matches']:
        if m['partial_initial_week'] or m.get('period_complete') is False:
            previous_primary=None
            continue
        lo,hi=m['base_raw_start'],m['base_raw_end']
        if (matched_runs and previous_primary is not None and m['primary_index']==previous_primary+1
                and lo==matched_runs[-1][1]+1):matched_runs[-1][1]=hi
        else:matched_runs.append([lo,hi])
        previous_primary=m['primary_index']
    for level in levels:
        observations={ident:event for event in level['events'] if event.get('event')=='natural_center_view'
                      for ident in event['center_ids']}
        for c in level['centers']+level.get('natural_centers',[]):
            nodes=recursive['dag_nodes']
            seed=[nodes[k] for k in c['seed_child_ids']]
            c['index_basis']='raw_'+period+'_input_position'
            c['input_timeframe']=period
            c['basis_scope']=scope
            c['seed_end_i']=seed[-1]['end_i']
            formation=c['formation_evidence']['availability']
            c['formation_observed_at_raw_i']=formation['required_raw_i']
            c['formation_observed_at']=formation['observed_at']
            c['complete_observation_prefix_count']=formation['complete_prefix_count']
            c['source_child_ids']=c['seed_child_ids']
            c['start_timestamp']=raw[c['start_i']]['date']
            c['end_timestamp']=raw[c['end_i']]['date']
            c['source_link_verified']=any(lo<=c['start_i']<=c['end_i']<=hi for lo,hi in matched_runs)
            covered=[m for m in reconciled['matches'] if not m['partial_initial_week']
                     and m.get('period_complete') is not False
                     and m['base_raw_start']<=c['end_i'] and m['base_raw_end']>=c['start_i']]
            c['projection_observed_at']=(max([aware(c['availability']['observed_at'])]+
                [aware(m['available_at']) for m in covered]).isoformat() if c['source_link_verified'] else None)
            seed_covered=[m for m in covered if m['base_raw_start']<=c['seed_end_i']]
            c['projection_seed_observed_at']=(max([aware(c['formation_observed_at'])]+
                [aware(m['available_at']) for m in seed_covered]).isoformat() if c['source_link_verified'] else None)
            c['level_label']='L'+str(level['level'])+(' · 已完成线段构成的最小中枢' if level['level']==0 else ' · 连续次级别走势')
        for c in level.get('natural_centers',[]):
            event=observations[c['id']]
            c['center_view']='natural_extension'
            c['partition_center_ids']=list(event['partition_center_ids'][c['id']])
            c['natural_status']='promoted' if event.get('promotion') and c['status']=='active' else c['status']
            if event.get('promotion'):c['promotion']=copy.deepcopy(event['promotion'])
    available=[l['level'] for l in levels if l.get('natural_centers',l['centers'])]
    chosen=payload.get('center_level')
    if chosen is None:chosen=0
    if isinstance(chosen,bool) or not isinstance(chosen,int) or not 0<=chosen<=8:
        raise ValueError('center_level must be a theoretical level from 0 to 8')
    centers=next(([c for c in l.get('natural_centers',l['centers']) if c['source_link_verified']]
                  for l in levels if l['level']==chosen),[])
    pattern_provider=pattern_analysis if _pattern_provider is None else _pattern_provider
    patterns=pattern_provider(recursive,raw,as_of_raw_i=len(raw)-1,as_of=payload['as_of'])
    scope_counts={'inside_verified_chart_scope':0,'background_30m_context':0,'point_not_yet_localized':0}
    for pattern in patterns['patterns']:
        index=(pattern.get('point') or {}).get('raw_i')
        localized=isinstance(index,int) and not isinstance(index,bool)
        inside=localized and any(lo<=index<=hi for lo,hi in matched_runs)
        status=('inside_verified_chart_scope' if inside else
                'background_30m_context' if localized else 'point_not_yet_localized')
        pattern['scope_id']=recursive['scope_identity']['id']
        pattern['chart_scope']={'status':status,'point_in_verified_chart':bool(inside),
                                'point_basis':'raw_'+period+'_source','verified_raw_runs':matched_runs,
                                'projection_available_at':next((m['available_at'] for m in reconciled['matches']
                                    if inside and m['base_raw_start']<=index<=m['base_raw_end']
                                    and not m['partial_initial_week'] and m.get('period_complete') is not False),None)}
        scope_counts[status]+=1
    patterns['chart_scope_counts']=scope_counts
    patterns['display_scope']='verified_chart_point_or_explicit_unlocalized_candidate'
    patterns['minimum_resolution']=period
    patterns['point_index_basis']='raw_'+period+'_source'
    return {'status':reconciled['status'],'structure_scope':scope,'source':compact_source,
            'centers':centers,'levels':levels,'center_level':chosen,'center_view':'natural_extension',
            'minimum_resolution':period,'scope_identity':recursive['scope_identity'],
            'evidence':{k:v for k,v in recursive.items() if k!='levels'},
            'base_raw_timestamps':[r['date'] for r in raw],'pattern_analysis':patterns}


def primary_model_structure(payload,*,_minimum_provider=None,_decompose_provider=None,
                            _pattern_provider=None):
    """An explicit f1 observation root, not a renamed base30m grade.

    Finer-source reconciliation and structural ownership are independent facts.
    The common chain is computed without the active root's incremental caches.
    """
    meta=payload['meta'];period=meta['timeframe']
    validate_bar_sequence(payload['bars'],timeframe=period,timestamp_semantics=meta['timestamp_semantics'],
        cn_sessions=period in ('30m','60m') and bool(re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',meta.get('instrument_id',''))))
    cutoff=aware(payload['as_of'])
    duration={'30m':30,'60m':60}.get(period,0) if meta['timestamp_semantics']=='bar_open' else 0
    for bar in payload['bars']:
        close=aware(bar['timestamp'])+dt.timedelta(minutes=duration)
        arrival=aware(bar['available_at']) if bar.get('available_at') else close
        if close>cutoff or arrival>cutoff or arrival<close:
            raise ValueError('primary observation prefix contains unavailable bars')
    identity=_scope_identity(meta,period,origin_timestamp=payload['bars'][0]['timestamp'])
    calendar,bounds=_calendar(payload)
    zone=dt.timezone(dt.timedelta(hours=8))
    if calendar is not None:
        days={aware(b['timestamp']).astimezone(zone).date() for b in payload['bars']}
        # Do not join adjacency across an explicitly declared missing trading day
        # or weekly bucket. Finite source edges are not extended or fabricated.
        bucket=lambda day:day-dt.timedelta(days=day.weekday()) if period=='1w' else day
        observed={bucket(day) for day in days}
        first_bucket,last_bucket=min(observed),max(observed)
        expected={bucket(day) for day in calendar if first_bucket<=bucket(day)<=last_bucket}
        missing=sorted(expected-observed)
        if any(day not in calendar or not bounds[0]<=day<=bounds[1] for day in days):
            return {'status':'source_conflict','structure_scope':'primary_model',
                    'scope_identity':identity,'minimum_resolution':period,'centers':[],
                    'levels':[],'center_level':payload.get('center_level',0),
                    'source':{'strict_source_ready':False},
                    'pending':['primary_bar_date_not_in_declared_calendar']}
        if missing:
            return {'status':'primary_context_incomplete','structure_scope':'primary_model',
                    'scope_identity':identity,'minimum_resolution':period,'centers':[],
                    'levels':[],'center_level':payload.get('center_level',0),
                    'source':{'strict_source_ready':False,'missing_bucket_keys':[str(day) for day in missing]},
                    'pending':['known_primary_calendar_bucket_missing']}
    supplied=payload.get('base_context')
    same_input=(period=='30m' and (supplied is None or
        all(supplied.get(key)==payload.get(key) for key in ('meta','bars','trading_dates','calendar_coverage'))))
    if same_input:
        result=recursive_structure({**payload,'structure_scope':'base30m'},
            _minimum_provider=_minimum_provider,_decompose_provider=_decompose_provider,
            _pattern_provider=_pattern_provider)
        result['structure_scope']='primary_model'
        for level in result.get('levels',[]):
            for center in level['centers']+level.get('natural_centers',[]):center['basis_scope']='primary_model'
        return result
    shared=recursive_structure({**payload,'structure_scope':'base30m','center_level':0})
    fine=shared.get('source') or {}
    def unavailable(status,pending):
        return {'status':status,'structure_scope':'primary_model','scope_identity':identity,
                'minimum_resolution':period,'centers':[],'levels':[],'center_level':payload.get('center_level',0),
                'pending':pending,'refinement_structure':shared}
    if not meta.get('instrument_id') or meta.get('adjustment') not in ('none','forward','backward'):
        return unavailable('base_identity_or_adjustment_missing',['source_identity_and_adjustment_required'])
    if shared['status'] in ('source_conflict','base_context_pending'):
        return unavailable(shared['status'],['supplied_finer_source_conflict_or_pending'])
    cn=bool(re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',meta.get('instrument_id','')))
    if cn and period in ('1d','1w') and (calendar is None or bounds is None):
        return unavailable('calendar_unverified',['actual_trading_dates_and_coverage_required'])
    # Completion belongs to the primary root's own calendar, not an identity-map
    # ready flag. Finer-source pending remains separate from this certificate.
    partial=set();certificates={}
    zone=dt.timezone(dt.timedelta(hours=8))
    for i,b in enumerate(payload['bars']):
        end=aware(b['timestamp']).astimezone(zone);day=end.date()
        if calendar is not None and period in ('1d','1w'):
            if day not in calendar or not bounds[0]<=day<=bounds[1]:
                return unavailable('source_conflict',['primary_bar_date_not_in_declared_calendar'])
            if (end.hour,end.minute,end.second,end.microsecond)!=(15,0,0,0):
                return unavailable('source_conflict',['primary_period_close_not_declared_session_close'])
            if period=='1w':
                monday=day-dt.timedelta(days=day.weekday());friday=monday+dt.timedelta(days=4)
                days=sorted(d for d in calendar if monday<=d<=friday)
                if bounds[0]>monday and i==0 and bounds[1]>=friday and days and day==days[-1]:
                    partial.add(i);continue
                if bounds[0]>monday or bounds[1]<friday or not days or day!=days[-1]:
                    return unavailable('period_incomplete',['complete_week_calendar_and_actual_last_trade_required'])
                certificates[i]='declared_full_week_calendar_and_actual_last_trade'
            else:certificates[i]='declared_trading_date_and_actual_day_close'
        else:certificates[i]='validated_closed_primary_observation'
    indices=[i for i in range(len(payload['bars'])) if i not in partial]
    if not indices:
        return unavailable('period_incomplete',['no_complete_observation_period'])
    bars=[payload['bars'][i] for i in indices]
    matches=[]
    for root_i,primary_i in enumerate(indices):
        b=payload['bars'][primary_i]
        close=aware(b['timestamp'])+dt.timedelta(minutes=duration)
        matches.append({'primary_index':primary_i,'base_raw_start':root_i,'base_raw_end':root_i,
            'members':1,'ohlc_match':True,'volume_match':None,'partial_initial_week':False,
            'period_complete':True,'period_completion_basis':certificates[primary_i],
            'finer_period_complete':next((m.get('period_complete') for m in fine.get('matches',[]) if m['primary_index']==primary_i),None),
            'available_at':(aware(b['available_at']) if b.get('available_at') else close).isoformat()})
    source={'status':'source_reconciled','as_of':payload['as_of'],
        'instrument_id':meta['instrument_id'],'adjustment':meta['adjustment'],
        'base_timeframe':period,'base_bars':bars,'base_closed_count':len(bars),
        'matches':matches,'pending':[],'conflicts':[],'strict_source_ready':True,
        'source_calendar_supplied':calendar is not None,
        'source_calendar_coverage':[d.isoformat() for d in bounds] if bounds else None,
        'source_calendar_sha256':hashlib.sha256(json.dumps(sorted(str(d) for d in calendar)).encode()).hexdigest() if calendar else None,
        'reconciliation_kind':'identity_primary_model_not_finer_structure_proof',
        'excluded_primary_indices':sorted(partial),'finer_source_status':shared['status'],
        'finer_pending':fine.get('pending',[])}
    result=_analyze_root(payload,meta,source,'primary_model',
        _minimum_provider=_minimum_provider,_decompose_provider=_decompose_provider,
        _pattern_provider=_pattern_provider)
    result['refinement_structure']=shared
    result['cross_scope_candidates']=_cross_scope_candidates(result,shared,payload)
    return result


def _cross_scope_candidates(primary,shared,payload):
    """Exact common-source endpoints support a candidate, never parenthood.

    A separate structural re-association certificate would be needed to promote
    a relation between independent f1 roots. Same-root owned links live in the
    authoritative second_first_links ledger instead.
    """
    result={'schema':'chanlun.cross-scope-candidates.v1','records':{},
            'structural_membership_verified':False,'strict_confirmation':False}
    if not primary.get('pattern_analysis') or not shared.get('pattern_analysis'):
        return result
    base=payload.get('base_context')
    if not base:return result
    identities=[(primary.get('scope_identity') or {}).get('source_identity') or {},
                (shared.get('scope_identity') or {}).get('source_identity') or {}]
    for key in ('instrument_id','adjustment'):
        if any(value.get(key)!=payload['meta'].get(key) for value in identities):return result
    for key in ('factor_sha256','adjustment_method'):
        values=[value.get(key) for value in identities if value.get(key) is not None]
        if len(set(values))>1:return result
    source=shared.get('source') or {}
    if source.get('status')=='source_conflict':return result
    fine={m['primary_index']:m for m in source.get('matches',[])
          if m.get('ohlc_match') and m.get('period_complete') and not m.get('partial_initial_week')}
    root_map={m['base_raw_start']:m['primary_index'] for m in primary['source']['matches']}
    source_rows=base.get('bars',[])[:source.get('base_closed_count',0)]
    children=shared['pattern_analysis'].get('patterns',[])
    cutoff=aware(payload['as_of'])
    def formed(row):
        f=row.get('formation') or {};clock=f.get('known_at') or row.get('known_at') or {}
        return f.get('status')=='formed' and clock.get('observed_at') and aware(clock['observed_at'])<=cutoff
    for parent in primary['pattern_analysis'].get('patterns',[]):
        if parent['pattern']!='second' or not formed(parent):continue
        point=parent.get('point') or {};m=fine.get(root_map.get(point.get('raw_i')))
        if not m or not point.get('actual_wick_verified'):continue
        field='low' if parent['side']=='buy' else 'high'
        hits=[i for i in range(m['base_raw_start'],m['base_raw_end']+1)
              if i<len(source_rows) and source_rows[i][field]==point.get('price')]
        if len(hits)!=1:continue
        for child in children:
            p=child.get('point') or {}
            if (child['pattern']!='first' or child['side']!=parent['side'] or not formed(child)
                    or not p.get('actual_wick_verified') or p.get('raw_i')!=hits[0]
                    or p.get('price')!=point.get('price')):continue
            clocks=[(row.get('formation') or {}).get('known_at') or row['known_at'] for row in (parent,child)]
            known=max([aware(c['observed_at']) for c in clocks]+[aware(m['available_at'])])
            if known>cutoff:continue
            result['records'].setdefault(parent['id'],[]).append({
                'parent_scope_id':primary['scope_identity']['id'],'parent_pattern_id':parent['id'],
                'child_scope_id':shared['scope_identity']['id'],'child_pattern_id':child['id'],
                'relation':'source_aligned_same_extreme_candidate','shared_raw_i':hits[0],
                'price':point['price'],'known_at':known.isoformat(),
                'structural_membership_verified':False,'strict_confirmation':False,
                'missing':['cross_root_structural_reassociation_certificate']})
    return result


def chart_recursive_structure(payload, *, _minimum_provider=None, _decompose_provider=None,_pattern_provider=None):
    """Compatibility entry for the chart's actual 30m source only."""
    if payload['meta']['timeframe']!='30m':
        raise ValueError('higher charts require actual 30m base_context')
    return recursive_structure({**payload,'structure_scope':'base30m'},
        _minimum_provider=_minimum_provider,_decompose_provider=_decompose_provider,_pattern_provider=_pattern_provider)
