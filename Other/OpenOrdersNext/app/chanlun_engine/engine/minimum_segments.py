"""Lesson83 finite initializer from actual closed source standard-stroke segments.

Only computed, feature-confirmed segments become primitives. These atoms are
not mislabeled as centered movement types; three of them may seed the minimum
center. Geometry, original-price range and source availability remain distinct.
"""
from __future__ import annotations

import datetime as dt
import hashlib
import json
from copy import deepcopy

import chanlun_structure as local_fx
from chanlun_inclusion import merge_with_context
from standard_stroke_machine import StandardStrokeMachine
from context_segments import segment_analysis


def digest(value):
    return hashlib.sha256(json.dumps(value,sort_keys=True,ensure_ascii=False,
                                     separators=(',',':'),allow_nan=False).encode()).hexdigest()


def _instant(value):
    stamp=dt.datetime.fromisoformat(value.replace('Z','+00:00')) if isinstance(value,str) else value
    if stamp.tzinfo is None:raise ValueError('aware source observation clock required')
    return stamp.astimezone(dt.timezone.utc)


def availability(clock,required_raw_i):
    assert 0<=required_raw_i<len(clock)
    stamp=_instant(clock[required_raw_i]);end=required_raw_i+1
    while end<len(clock) and _instant(clock[end])==stamp:end+=1
    return {'required_raw_i':required_raw_i,'complete_prefix_count':end,'observed_at':stamp.isoformat()}


def build_minimum_segments(raw,clock,*,_prepared=None,_segment_provider=None):
    if not raw or len(raw)!=len(clock):raise ValueError('one observation clock per source bar required')
    clock=[_instant(x) for x in clock]
    if any(a>b for a,b in zip(clock,clock[1:])):raise ValueError('canonical cumulative observation clock required')
    batch_stop={stamp:i+1 for i,stamp in enumerate(clock)}
    def at(index):
        return {'required_raw_i':index,'complete_prefix_count':batch_stop[clock[index]],
                'observed_at':clock[index].isoformat()}
    inclusion=(merge_with_context(raw) if _prepared is None else
               {**_prepared['inclusion'],'context':deepcopy(_prepared['inclusion']['context'])})
    merged=inclusion['merged']
    if _prepared is None:
        machine=StandardStrokeMachine(merged,raw=raw);machine.observe_prefix(len(merged))
        for f in local_fx.fractals(merged,clean=False):machine.push(f,available_count=len(merged))
        strokes=machine.snapshot()['completed_strokes']
    else:
        strokes=deepcopy(_prepared['roles']['completed_strokes'])
    stroke_ranges=[];stroke_ids=[];source_strokes={}
    def point(i,price,side):
        b=merged[i]
        positions=[j for j in range(b['ri0'],b['ri1']+1) if raw[j][side]==price]
        if not positions:raise ValueError('primitive endpoint has no actual source wick')
        return positions[0],[b['ri0'],b['ri1']]
    for stroke in strokes:
        a,p,b,q,d=stroke['geometry']
        lo,hi=merged[a]['ri0'],merged[b]['ri1'];part=raw[lo:hi+1]
        value={'low':min(x['l'] for x in part),'high':max(x['h'] for x in part)}
        stroke_ranges.append(value)
        first,first_support=point(a,p,'l' if d=='up' else 'h')
        last,last_support=point(b,q,'h' if d=='up' else 'l')
        ident='stroke83:'+digest([raw[0]['date'],first,p,last,q,d])[:24]
        stroke_ids.append(ident)
        source_strokes[ident]={'id':ident,'geometry':stroke['geometry'],
                              'start_i':first,'end_i':last,'start_price':p,'end_price':q,
                              'start_support_raw_span':first_support,'end_support_raw_span':last_support,
                              'source_raw_span':[lo,hi],'actual_range':value,
                              'standard_role_evidence':stroke,
                              'availability':at(stroke['completed_at_raw_prefix']-1)}
        source_strokes[ident]['evidence_sha256']=digest(source_strokes[ident])
    segment_provider=segment_analysis if _segment_provider is None else _segment_provider
    analysis=segment_provider([s['geometry'] for s in strokes],stroke_ranges=stroke_ranges)
    primitives=[]
    for record in analysis['records']:
        if record['status']!='confirmed':continue
        start,stop=record['start_bi'],record['end_bi']+1
        a,p,b,q,d=record['segment']
        first,first_support=point(a,p,'l' if d=='up' else 'h')
        last,last_support=point(b,q,'h' if d=='up' else 'l')
        required=max(s['completed_at_raw_prefix'] for s in strokes[:record['confirmed_at_bi']+1])-1
        ids=stroke_ids[start:stop]
        source_evidence=[{'id':sid,'evidence_sha256':source_strokes[sid]['evidence_sha256']} for sid in ids]
        record={**record,'confirmed_at_raw_i':required,
                'source_stroke_ids':ids,'source_stroke_evidence':source_evidence,'stroke_confirmation_scope':'successor_standard_roles_then_owned_features'}
        geometry_key='segment83-geometry:'+digest([raw[0]['date'],first,p,last,q,d])[:24]
        # Identity follows the ordered, actually confirmed stroke composition and
        # its source proof. It never hashes a growing whole-input suffix.
        ident='segment83:'+digest([geometry_key,ids,source_evidence,record,at(required)])[:24]
        primitive={'id':ident,'primitive_id':ident,'movement_id':ident,'kind':'primitive_segment','level':-1,
                   'source_primitive_span':[len(primitives),len(primitives)+1],
                   'complete':True,'status':'complete','orientation':d,'formation_orientation':d,
                   'net_direction':'up' if q>p else 'down' if q<p else 'flat',
                   'start_i':first,'end_i':last,'start_price':p,'end_price':q,
                   'start_support_raw_span':first_support,'end_support_raw_span':last_support,
                   'source_raw_span':[merged[a]['ri0'],merged[b]['ri1']],
                   'actual_range':{'low':min(stroke_ranges[k]['low'] for k in range(start,stop)),
                                   'high':max(stroke_ranges[k]['high'] for k in range(start,stop))},
                   'range_basis':'all_original_ohlc_in_constituent_standard_stroke_spans',
                   'source_stroke_ids':ids,'source_stroke_evidence':source_evidence,'source_segment_record':record,
                   'geometry_key':geometry_key,'structural_key':ident,'state_id':ident,
                   'availability':at(required),
                   'completion_evidence':{'rule':'lesson67_71_77_78_81_owned_segment_features',
                                          'observed_at_raw_i':required,'observed_at':clock[required].isoformat(),
                                          'complete_observation_prefix_count':batch_stop[clock[required]]},
                   'initialization_rule':'lesson83_minimum_center_segment_atom',
                   'is_centered_type':False,'order_authorized':False}
        primitive['low']=primitive['actual_range']['low'];primitive['high']=primitive['actual_range']['high']
        primitive['evidence_sha256']=digest(primitive)
        primitives.append(primitive)
    initial_end=primitives[0]['source_raw_span'][0]-1 if primitives else len(raw)-1
    final_start=primitives[-1]['end_i'] if primitives else 0
    return {'initialization':'lesson83_minimum_segments','minimum_resolution':'5m',
            'base_primitives':primitives,'source_strokes':source_strokes,
            'inclusion_context':inclusion['context'],'segment_coverage':analysis['coverage'],
            'left_context':{'source_raw_span':[0,initial_end] if initial_end>=0 else None,
                            'full_history_origin_authenticated':False,
                            'reason':'truncated_source_before_first_local_complete_segment'},
            'active_raw_tail':{'source_raw_span':[final_start,len(raw)-1],
                               'open_segment_records':[r for r in analysis['records'] if r['status']=='open'],
                               'reason':'observed_unfinished_segment_and_raw_tail'},
            'computed_from_actual_raw':True,'caller_readiness_flags_used':False}
