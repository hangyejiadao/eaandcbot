"""Versioned product adapter for standard roles and source-linked recursion.

Only closed contiguous observation prefixes enter the active pipeline. Daily
bars use declared close times; unknown volume and calendar proof stay explicit.
"""
import datetime as dt
import hashlib
import json
import math
import re
from bisect import bisect_left, bisect_right
from chanlun_pipeline import primary_structure, recursive_structure, product_scope
from bar_integrity import validate_bar_sequence,input_source_receipts
from original_audit import assessment

VERSION = 'local-0.21.1'
POLICY = 'original_stroke_spacing_first_right_and_effective_clocks_v21_1'


class UnknownVolume:
    """Propagate missing sums without presenting a fabricated zero."""
    def __add__(self, other):
        return self
    def __radd__(self, other):
        return self


UNKNOWN = UnknownVolume()


def aware(value):
    if not isinstance(value, str):
        raise ValueError('timezone-aware ISO timestamp required')
    parsed = dt.datetime.fromisoformat(value.replace('Z', '+00:00'))
    if parsed.tzinfo is None:
        raise ValueError('timezone-aware ISO timestamp required')
    return parsed.astimezone(dt.timezone.utc)


def snapshot(payload):
    return _snapshot(payload)


def compare_strokes(payload, geometries):
    """Compare two observed, completed chart strokes; no trend certificate.

    The windows are their plotted raw extrema, with a shared starting vertex
    excluded. This is a declared MACD helper on the current chart period, not
    a replacement for the separately sourced 30m recursive structure.
    """
    if not isinstance(geometries, list) or len(geometries) != 2:
        raise ValueError('two completed stroke geometries required')
    for geometry in geometries:
        if (not isinstance(geometry, list) or len(geometry) != 5
                or any(type(geometry[i]) is not int for i in (0, 2))
                or any(isinstance(geometry[i], bool) or not isinstance(geometry[i], (int, float))
                       or not math.isfinite(geometry[i]) for i in (1, 3))
                or geometry[4] not in ('up', 'down')):
            raise ValueError('valid stroke geometry required')
    if geometries[0] == geometries[1]:
        raise ValueError('choose two different strokes')
    observed = snapshot(payload)
    records = []
    for geometry in geometries:
        found = [row for row in observed['stroke_records']
                 if list(row.get('geometry', ())) == geometry and row.get('status') == 'completed_standard_role']
        if len(found) != 1:
            raise ValueError('stroke is not completed in the current observation prefix')
        records.append(found[0])
    if geometries[0][4] != geometries[1][4]:
        raise ValueError('two strokes in the same direction required')
    from pattern_analysis import macd, _ordered_float_sum
    bars = payload['bars']
    series = macd([bar['close'] for bar in bars])
    direction = geometries[0][4]
    sign = 1 if direction == 'up' else -1

    def extreme_index(merged_i, value, field):
        group = observed['merged'][merged_i]
        return next(i for i in range(group['ri0'], group['ri1'] + 1)
                    if bars[i][field] == value)

    powers = []
    for record in records:
        g = record['geometry']
        first = extreme_index(g[0], g[1], 'low' if direction == 'up' else 'high')
        last = extreme_index(g[2], g[3], 'high' if direction == 'up' else 'low')
        if first >= last:
            raise ValueError('ordered raw stroke extrema required')
        indices = range(first + 1, last + 1)
        area = _ordered_float_sum(max(0.0, sign * series[i]['histogram']) for i in indices)
        volumes = [bars[i].get('volume') for i in indices]
        difs = [series[i]['dif'] for i in indices]
        powers.append({'geometry': list(g), 'start_raw_i': first, 'end_raw_i': last,
                       'start_time': bars[first]['timestamp'], 'end_time': bars[last]['timestamp'],
                       'start_price': g[1], 'end_price': g[3],
                       'price_move': abs(g[3] - g[1]),
                       'percent_move': (g[3] - g[1]) / abs(g[1]) * 100 if g[1] else None,
                       'bars': last - first, 'macd_area': area,
                       'volume': None if any(v is None for v in volumes) else _ordered_float_sum(volumes),
                       'dif_extreme': max(difs) if direction == 'up' else min(difs),
                       'stroke_completed_at_raw_prefix': record.get('completed_at_raw_prefix'),
                       'endpoints_enclose_actual_range': record['actual_range']['endpoints_enclose_actual_range']})
    powers.sort(key=lambda row: row['start_raw_i'])
    first, second = powers
    if first['end_raw_i'] >= second['start_raw_i']:
        raise ValueError('nonoverlapping same-direction strokes required')
    new_extreme = (second['end_price'] > first['end_price'] if direction == 'up'
                   else second['end_price'] < first['end_price'])
    ratio = second['macd_area'] / first['macd_area'] if first['macd_area'] > 0 else None
    verdict = ('no_new_endpoint_extreme' if not new_extreme else 'area_unavailable' if ratio is None
               else 'weaker_only' if ratio < 1 else 'not_weaker')
    return {'schema': 'chanlun.manual-stroke-force.v1', 'engine_version': VERSION,
            'input_sha256': observed['input_sha256'], 'as_of': observed['as_of'],
            'source_timeframe': payload['meta']['timeframe'], 'direction': direction,
            'ordered_chronologically': True, 'first': first, 'second': second,
            'endpoint_new_extreme': new_extreme, 'area_ratio': ratio, 'verdict': verdict,
            'window_convention': '(plotted_start_raw_i, plotted_end_raw_i]; shared vertex excluded',
            'endpoint_policy': 'first_matching_extreme_inside_engine_merged_group',
            'macd_parameters': [12, 26, 9], 'histogram_factor': 2,
            'ema_seed': 'first_visible_close_adjust_false', 'position_context_verified': False,
            'strict_force_proof': False, 'strict_original': False, 'order_authorized': False,
            'source_refs': ['https://blog.sina.com.cn/s/blog_486e105c0100087y.html',
                            'https://blog.sina.com.cn/s/blog_486e105c010008ak.html']}


def _snapshot(payload, *, _primary_compute=None, _minimum_provider=None,_decompose_provider=None,
              _pattern_provider=None):
    scope=product_scope(payload)
    source_receipts=input_source_receipts(payload)
    meta, bars = payload['meta'], payload['bars']
    if not isinstance(bars, list) or not 1 <= len(bars) <= 50000:
        raise ValueError('one to 50000 bars required')
    period, semantics = meta['timeframe'], meta['timestamp_semantics']
    if period not in ('30m','60m','1d','1w') or semantics not in ('bar_open','bar_close'):
        raise ValueError('supported frequency and known timestamp semantics required')
    if period in ('1d','1w') and semantics != 'bar_close':
        raise ValueError('daily and weekly bars require explicit close timestamps')
    integrity=validate_bar_sequence(bars,timeframe=period,timestamp_semantics=semantics,
        cn_sessions=period in ('30m','60m') and bool(re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',meta.get('instrument_id',''))))
    if period in ('1d','1w') and re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',meta.get('instrument_id','')):
        for index,bar in enumerate(bars):
            close=aware(bar['timestamp']).astimezone(dt.timezone(dt.timedelta(hours=8)))
            if close.weekday()>4 or (close.hour,close.minute,close.second,close.microsecond)!=(15,0,0,0):
                raise ValueError(f'bar {index}: declared CN day/week close must be a weekday at 15:00')
    cutoff = aware(payload['as_of'])
    frequency = {'30m':30,'60m':60}.get(period)
    closed, arrivals = [], []
    previous = None
    for index, raw in enumerate(bars):
        stamp = aware(raw['timestamp'])
        if previous is not None and stamp <= previous:
            raise ValueError('unique increasing timestamps required')
        previous = stamp
        end = stamp + dt.timedelta(minutes=frequency) if semantics=='bar_open' else stamp
        arrival = aware(raw['available_at']) if raw.get('available_at') else end
        if arrival < end:
            raise ValueError('arrival cannot precede close')
        if end > cutoff or arrival > cutoff:
            break
        b = {'date':raw['timestamp']}
        for target, source in (('o','open'),('h','high'),('l','low'),('c','close')):
            value = raw[source]
            if isinstance(value,bool) or not isinstance(value,(float,int)) or not math.isfinite(value):
                raise ValueError('finite numeric OHLC required')
            b[target] = value
        if b['l']>min(b['o'],b['h'],b['c']) or b['h']<max(b['o'],b['l'],b['c']):
            raise ValueError('invalid OHLC range')
        volume = raw.get('volume')
        if volume is not None and (isinstance(volume,bool) or not isinstance(volume,(int,float)) or not math.isfinite(volume) or volume<0):
            raise ValueError('nonnegative volume or null required')
        b['v'] = volume
        closed.append(b)
        arrivals.append(arrival)
    if len(closed) != len(bars):
        raise ValueError('requested prefix contains unavailable bars')
    result = primary_structure(closed) if _primary_compute is None else _primary_compute(closed)
    recursion = recursive_structure(payload,_minimum_provider=_minimum_provider,
                                    _decompose_provider=_decompose_provider,_pattern_provider=_pattern_provider)
    output = {
        'schema':'chanlun.product-snapshot.v2', 'engine_version':VERSION,
        'structure_scope':scope,
        'segment_profile':'owned_original_contexts','confirmation_policy':POLICY,
        'stroke_policy':'lesson69_initial_pair_lesson77_roles_20070918_spacing_v5',
        'prefix_immutability_proven':False,
        'fractal_policy':'all_local_fractals_on_original_first_right_witness',
        'stroke_confirmation':'completed_standard_role_with_successor_witness',
        'center_policy':'explicit_minimum_observation_roots_same_recursive_rules_v21',
        'minimum_resolution':recursion.get('minimum_resolution','30m'),'supported_timeframes':['30m','60m','1d','1w'],
        'definition_mode':'source_licensed_recursive_views','structural_rule_profile':'source_linked_structural_rules',
        'strict_original':False,'order_authorized':False,
        'as_of':payload['as_of'],'closed_bar_count':len(closed),
        'bar_integrity':integrity,
        'input_source_evidence':source_receipts,
        'input_sha256':hashlib.sha256(json.dumps(payload,sort_keys=True,separators=(',',':'),ensure_ascii=False,allow_nan=False).encode()).hexdigest(),
        **result,'centers':recursion['centers'],'recursive_structure':recursion,
        'pattern_analysis':recursion.get('pattern_analysis'),
        'arrival_assumed':any(not b.get('available_at') for b in bars),
        'volume_missing_count':sum(b.get('volume') is None for b in bars),
        'daily_calendar_verified':False,
        'limits':['truncated_history_origin_not_authenticated',
                  'lesson62_old_stroke_spacing',
                  'original_permits_multiple_associative_decomposition_views',
                  'minimum_resolution_and_selected_view_explicit',
                  'macd_is_auxiliary_strength_evidence_not_a_structural_substitute',
                  'calendar_and_vendor_latency_not_verified']
    }
    output['original_audit']=assessment(payload,output)
    from engine_profile import profile_for
    output['engine_profile']=profile_for(payload)
    return output


def _unique_json_object(pairs):
    value={}
    for key,item in pairs:
        if key in value:raise ValueError('duplicate JSON key: '+key)
        value[key]=item
    return value


def _nonfinite_json_number(value):
    raise ValueError('nonfinite JSON number is not permitted: '+value)


def _strict_json(text):
    """Validate the entire wire before dispatch can touch session state."""
    value=json.loads(text,object_pairs_hook=_unique_json_object,
                     parse_constant=_nonfinite_json_number)
    # A legal numeric token such as 1e400 overflows Python's float parser.
    # Reject it even in an unused extension field, before an action executes.
    try:
        json.dumps(value,allow_nan=False)
    except ValueError as exc:
        # CPython versions describe overflowed JSON literals differently.
        # Keep the fixed Worker error protocol identical across runtimes.
        raise ValueError('finite JSON numbers required') from exc
    return value


def compute_json(text):
    payload=_strict_json(text)
    if not isinstance(payload,dict):raise ValueError('payload JSON object required')
    return json.dumps(snapshot(payload), ensure_ascii=False, allow_nan=False, separators=(',',':'))


def observation_steps(payload):
    """Whole chart/base30 arrival events; a chart count can stay unchanged.

    Higher-period geometry and source visibility have separate clocks. A late
    30m batch can expose a structure after its chart candle already closed.
    """
    product_scope(payload)
    meta, bars = payload['meta'], payload['bars']
    if not isinstance(bars,list) or not bars:
        raise ValueError('nonempty chart bars required for observation steps')
    period=meta['timeframe'];semantics=meta['timestamp_semantics']
    validate_bar_sequence(bars,timeframe=period,timestamp_semantics=semantics,
        cn_sessions=period in ('30m','60m') and bool(re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',meta.get('instrument_id',''))))
    def events(rows,source_meta):
        duration={'30m':30,'60m':60}.get(source_meta['timeframe'],0)
        values=[];watermark=None
        for count,bar in enumerate(rows,1):
            close=aware(bar['timestamp'])+dt.timedelta(minutes=duration if source_meta['timestamp_semantics']=='bar_open' else 0)
            arrival=aware(bar['available_at']) if bar.get('available_at') else close
            if arrival<close:raise ValueError('arrival cannot precede close')
            watermark=max(watermark,arrival) if watermark is not None else arrival
            if values and values[-1][0]==watermark:values[-1]=(watermark,count)
            else:values.append((watermark,count))
        return values
    chart=events(bars,meta)
    base=payload.get('base_context')
    if base is None:
        return [{'count':count,'as_of':stamp.isoformat()} for stamp,count in chart]
    # Only the source prefix visible in the requested observation participates.
    # Future source rows remain private to a later replay event.
    limit=aware(payload['as_of']) if payload.get('as_of') else chart[-1][0]
    from chanlun_data_context import closed_prefix
    chart_duration={'30m':30,'60m':60}.get(period,0)
    chart_closes=[aware(b['timestamp'])+dt.timedelta(minutes=chart_duration if semantics=='bar_open' else 0) for b in bars]
    source=closed_prefix(base,limit,close_cutoff=chart_closes[-1])
    source_closes=[aware(b['timestamp'])+dt.timedelta(minutes=30 if base['meta']['timestamp_semantics']=='bar_open' else 0) for b in source]
    basis=events(source,base['meta'])
    chart_events=dict(chart);base_events=dict(basis)
    chart_count=base_count=0;steps=[]
    for stamp in sorted(set(chart_events)|set(base_events)):
        chart_count=chart_events.get(stamp,chart_count)
        base_count=base_events.get(stamp,base_count)
        if not chart_count:continue
        eligible=min(base_count,bisect_right(source_closes,chart_closes[chart_count-1]))
        if steps and steps[-1]['count']==chart_count and steps[-1]['base_count']==eligible:continue
        steps.append({'count':chart_count,'as_of':stamp.isoformat(),'base_count':eligible})
    return steps


def _validate_observation_plan(payload, steps):
    if not isinstance(steps,list) or not steps or len(steps)>100000:
        raise ValueError('invalid observation query')
    expected = observation_steps(payload)
    if len(steps) != len(expected):
        raise ValueError('all complete arrival prefixes required')
    for actual, wanted in zip(steps, expected):
        if (not isinstance(actual,dict) or not {'count','as_of'}<=set(actual)
                or isinstance(actual['count'],bool) or not isinstance(actual['count'],int)
                or actual['count'] != wanted['count'] or aware(actual['as_of']) != aware(wanted['as_of'])
                or actual.get('base_count') != wanted.get('base_count')
                or ('base_count' in wanted and type(actual.get('base_count')) is not int)):
            raise ValueError('all complete arrival prefixes required')
    if aware(payload['as_of']) < aware(steps[-1]['as_of']):
        raise ValueError('requested observation precedes the complete input arrival')


def first_observation(request):
    """Find first matching complete-prefix observation, not earliest theory proof."""
    payload, kind, target = request['payload'], request['kind'], request['geometry']
    steps = request['steps']
    if kind not in ('fractal','stroke','segment','center'):
        raise ValueError('invalid observation query')
    _validate_observation_plan(payload,steps)
    # A later caller cutoff has the same geometry, but a different input hash.
    # The cached final step must identify the actual reported watermark.
    final = snapshot({**payload,'as_of':steps[-1]['as_of']})
    def items(result):
        if kind=='center':return [[c['start_i'],c.get('seed_end_i',c['end_i']),c['zd'],c['zg']] for c in result['centers']]
        if kind=='segment':return [r['segment'] for r in result['confirmed_segments']]
        return result['fractals' if kind=='fractal' else 'strokes']
    def contains(result):
        return target in json.loads(json.dumps(items(result)))
    if not contains(final):
        raise ValueError('structure not visible in requested prefix')
    if kind=='fractal':
        record=next(f for f in final['stroke_role_evidence']['local_fractals']
                    if [f['i'],f['kind'],f['price']]==target)
        raw_count=record['first_observed_raw_prefix']
        at=bisect_left([s['count'] for s in steps],raw_count)
        witness={'first_right_raw_prefix':raw_count,'initial_right_wing':record['initial_right_wing']}
    elif kind in ('stroke','segment'):
        records=final['stroke_records'] if kind=='stroke' else final['confirmed_segments']
        record=next(r for r in records if list(r['geometry'] if kind=='stroke' else r['segment'])==target)
        raw_count=record['completed_at_raw_prefix' if kind=='stroke' else 'confirmed_at_raw_prefix']
        at=bisect_left([s['count'] for s in steps],raw_count)
        witness={'completion_raw_prefix':raw_count}
    else:
        center=next(c for c in final['centers'] if [c['start_i'],c.get('seed_end_i',c['end_i']),c['zd'],c['zg']]==target)
        stamp=center.get('projection_seed_observed_at') or center.get('formation_observed_at')
        if not stamp:raise ValueError('center has no source-bound formation clock')
        at=bisect_left([aware(s['as_of']) for s in steps],aware(stamp))
        witness={'formation_observed_at':center.get('formation_observed_at'),'projection_observed_at':stamp,
                 'base_raw_prefix':center.get('complete_observation_prefix_count'),
                 'coordinate_basis':'actual_30m_source'}
    if at>=len(steps):raise ValueError('completion witness is later than selected observation')
    def at_step(index):
        st=steps[index]
        return snapshot({**payload,'bars':payload['bars'][:st['count']],'as_of':st['as_of']})
    observed=final if at==len(steps)-1 else at_step(at)
    evaluated=1;selection_search=False
    if not contains(observed) and kind=='center':
        # Seed formation and first visibility in the selected decomposition can
        # differ: a later 33/35 regrouping may expose an already formed core.
        # The full primitive-event sequence is exhaustive for this recursion;
        # inspect events in order rather than assuming monotone visibility or
        # silently backdating the selected view to its geometric seed.
        selection_search=True;times=[aware(s['as_of']) for s in steps]
        evidence=final['recursive_structure']['evidence']
        candidates={bisect_left(times,aware(p['availability']['observed_at']))
                    for p in evidence['base_primitives']}
        candidates.update(bisect_left(times,aware(m['available_at']))
                          for m in final['recursive_structure'].get('source',{}).get('matches',[])
                          if m.get('period_complete') is not False and not m.get('partial_initial_week')
                          and m['base_raw_start']<=center['end_i'] and m['base_raw_end']>=center['start_i'])
        candidates.add(len(steps)-1)
        found=False
        for index in sorted(i for i in candidates if at<i<len(steps)):
            probe=final if index==len(steps)-1 else at_step(index);evaluated+=1
            if contains(probe):
                at,observed,found=index,probe,True;break
        if not found:raise ValueError('no selected decomposition event reproduced requested center')
        witness['selection_first_visible_at']=steps[at]['as_of']
        witness['selection_changes_after_seed_formation']=True
    elif not contains(observed):
        raise ValueError('completion witness did not reproduce requested structure')
    if at>0:
        previous=at_step(at-1);evaluated+=1
        if contains(previous):raise ValueError('completion witness is later than first visibility')
    found=steps[at]
    return {'schema':'chanlun.first-observation.v2','as_of':found['as_of'],
            'raw_prefix_count':found['count'],
            'base_raw_prefix_count':observed['recursive_structure'].get('source',{}).get('base_closed_count'),
            'observation_index':at,'input_sha256':observed['input_sha256'],
            'confirmation_policy':POLICY,'strict_original':False,
            'evaluated_prefixes':evaluated,'completion_witness':witness,
            'search_policy':('source_primitive_event_scan_after_formation_then_independent_neighbor_recompute' if selection_search else
                             'source_witness_mapped_to_whole_arrival_prefix_then_independent_neighbor_recompute'),
            'meaning':'first_product_visibility_of_the_rule_witness_not_universal_original_certification'}


def _pattern_trace_events(payload, final, target, steps):
    """Observe every segment-membership change from the entire stroke stream.

    Completed source roles are append-only for a fixed raw input. Re-run the
    segment search at each whole stroke-publication batch: using only final
    segments would silently assume their historical membership was monotone.
    Third-point formation uses complete atoms; subsequent raw price survival
    is separate. Other classes and independent finer-source readiness use the
    full arrival plan until a corresponding skip proof exists.
    """
    graph=final['recursive_structure']; source=graph['source']; evidence=graph['evidence']
    times=[aware(s['as_of']) for s in steps]
    primary=(final['structure_scope']=='primary_model' and
             graph['minimum_resolution']==payload['meta']['timeframe'])
    if primary:
        mapping={m['base_raw_end']:m['primary_index']+1 for m in source['matches']
                 if m.get('period_complete') is not False and not m.get('partial_initial_week')}
        counts=[s['count'] for s in steps]
    else:
        mapping=None
        counts=[s.get('base_count',s['count']) for s in steps]
    def index_for(count,stamp):
        required=mapping[count-1] if mapping is not None else count
        index=max(bisect_left(counts,required),bisect_left(times,aware(stamp)))
        if index>=len(steps):raise ValueError('source observation is outside the trace plan')
        return index
    point_i=target['point']['raw_i']
    start=index_for(point_i+1,evidence['observation_clock']['watermarks'][point_i])
    finer=payload.get('base_context')
    independent_finer=primary and finer is not None and not (
        payload['meta']['timeframe']=='30m' and all(finer.get(k)==payload.get(k)
            for k in ('meta','bars','trading_dates','calendar_coverage')))
    # Only the same 30m chart/source axis can omit unchanged segment batches.
    # Other charts may expose a source point on a later chart-bar arrival.
    if target['pattern']!='third' or independent_finer or payload['meta']['timeframe']!='30m':
        return list(range(start,len(steps))),'all_complete_arrival_prefixes'
    from context_segments import segment_analysis
    strokes=sorted(evidence['source_strokes'].values(),key=lambda s:(s['start_i'],s['end_i']))
    geometry=[];ranges=[];previous=[];indices=set()
    for i,stroke in enumerate(strokes):
        geometry.append(stroke['geometry']);ranges.append(stroke['actual_range'])
        clock=stroke['availability']
        if i+1<len(strokes) and strokes[i+1]['availability']['complete_prefix_count']==clock['complete_prefix_count']:
            continue
        analysis=segment_analysis(geometry,stroke_ranges=ranges)
        confirmed=[r for r in analysis['records'] if r['status']=='confirmed']
        if confirmed!=previous:
            indices.add(index_for(clock['complete_prefix_count'],clock['observed_at']))
            previous=confirmed
    # A higher chart can make an already computed source point visible on a
    # later whole arrival. Mapping source counts above includes that delay.
    indices.add(len(steps)-1)
    return sorted(i for i in indices if i>=start),'complete_source_stroke_batches_with_recomputed_segment_membership'


def _pattern_trace(request):
    """Pure, cancellable-by-consumer trace; never touches the session ledger."""
    payload=request['payload'];steps=request['steps'];ident=request['pattern_id']
    _validate_observation_plan(payload,steps)
    yield {'type':'progress','phase':'validating','completed':0,'total':None}
    final=snapshot(payload)
    if final['input_sha256']!=request['input_sha256']:
        raise ValueError('pattern trace input snapshot changed')
    def chartable(row, result):
        point=row.get('point',{})
        scope=row.get('chart_scope',{})
        known=row.get('formation',{}).get('known_at',{})
        return (row.get('formation',{}).get('status')=='formed' and
                point.get('actual_wick_verified') is True and type(point.get('raw_i')) is int and
                scope.get('point_in_verified_chart') is True and
                scope.get('projection_available_at') and known.get('observed_at') and
                max(aware(scope['projection_available_at']),aware(known['observed_at']))<=aware(result['as_of']) and
                (row['pattern']!='third' or row.get('price_condition') is True))

    target=next((r for r in (final.get('pattern_analysis') or {}).get('patterns',[]) if r['id']==ident),None)
    if target is None or not chartable(target,final):
        raise ValueError('pattern trace requires a formed record with a verified chart projection')
    def point_key(row):
        point=row.get('point') or {}
        return [row['pattern'],row['side'],row['level'],point.get('raw_i'),point.get('price')]
    key=point_key(target);indices,policy=_pattern_trace_events(payload,final,target,steps)
    evaluated=0;first_record=first_point=None
    def at(index):
        st=steps[index]
        if index==len(steps)-1 and aware(st['as_of'])==aware(payload['as_of']):return final
        prefix={**payload,'bars':payload['bars'][:st['count']],'as_of':st['as_of']}
        if 'base_count' in st:
            base=payload['base_context']
            prefix['base_context']={**base,'bars':base['bars'][:st['base_count']]}
        return snapshot(prefix)
    def matches(result,exact):
        return [r for r in (result.get('pattern_analysis') or {}).get('patterns',[])
                if chartable(r,result) and
                (r['id']==ident if exact else point_key(r)==key)]
    def receipt(index,result,rows):
        return {'observation_index':index,'raw_prefix_count':steps[index]['count'],
                'as_of':steps[index]['as_of'],'input_sha256':result['input_sha256'],
                'source_raw_prefix_count':result['recursive_structure']['source']['base_closed_count'],
                'pattern_ids':sorted(r['id'] for r in rows),
                'price_states':sorted({r.get('current_validity',{}).get('status','unknown') for r in rows})}
    for index in indices:
        observed=at(index);evaluated+=1
        exact=matches(observed,True);same=matches(observed,False)
        if exact and first_record is None:first_record=receipt(index,observed,exact)
        if same and first_point is None:first_point=receipt(index,observed,same)
        yield {'type':'progress','phase':'observing','completed':evaluated,'total':len(indices),
               'as_of':steps[index]['as_of'],'search_policy':policy}
        if first_record is not None and first_point is not None:break
    if first_record is None or first_point is None:
        raise ValueError('no complete arrival reproduced the current formed pattern')
    for found,exact in ((first_record,True),(first_point,False)):
        index=found['observation_index']
        if index:
            previous=at(index-1);evaluated+=1
            if matches(previous,exact):
                raise ValueError('pattern event search is later than first record visibility')
        found['preceding_whole_arrival_absence_verified']=True
    yield {'type':'result','result':{'schema':'chanlun.pattern-first-observation.v1',
        'pattern_id':ident,'point_key':key,'source_input_sha256':final['input_sha256'],
        'source_as_of':final['as_of'],'scope_id':target.get('scope_id'),
        'first_record':first_record,'first_same_point':first_point,
        'same_point_has_earlier_record':first_point['observation_index']<first_record['observation_index'],
        'evaluated_prefixes':evaluated,'candidate_observations':len(indices),'search_policy':policy,
        'confirmation_policy':POLICY,'strict_original':False,'order_authorized':False,
        'meaning':'first_chartable_formed_record_in_current_source_model_not_historical_feed_certificate'}}


def first_pattern_observation(request):
    for event in _pattern_trace(request):
        if event['type']=='result':return event['result']
    raise ValueError('pattern trace ended without a result')


def pattern_trace_json(text):
    request=_validated_request(text)
    if request['action']!='trace_pattern':raise ValueError('pattern trace action required')
    for event in _pattern_trace(request):
        yield json.dumps(event,ensure_ascii=False,allow_nan=False,separators=(',',':'))


def _validated_request(text):
    req=_strict_json(text)
    if not isinstance(req,dict):raise ValueError('request JSON object required')
    action=req.get('action')
    fields={
        'snapshot':{'action','payload'},
        'incremental_snapshot':{'action','payload'},
        'trace':{'action','payload','kind','geometry','steps'},
        'trace_pattern':{'action','payload','pattern_id','input_sha256','steps'},
        'compare_strokes':{'action','payload','geometries'},
        'session_ledger':{'action'},
        'reset_session':{'action'},
    }
    if not isinstance(action,str) or action not in fields:
        raise ValueError('supported explicit request action required')
    if set(req)!=fields[action]:raise ValueError('request envelope fields do not match action: '+action)
    if 'payload' in req and not isinstance(req['payload'],dict):raise ValueError('request payload object required')
    if action=='trace' and (req['kind'] not in ('fractal','stroke','segment','center')
            or not isinstance(req['geometry'],list) or not isinstance(req['steps'],list)):
        raise ValueError('trace kind, geometry array and steps array required')
    if action=='trace_pattern' and (not isinstance(req['pattern_id'],str)
            or not re.fullmatch(r'pattern:[a-f0-9]{24}',req['pattern_id'])
            or not isinstance(req['input_sha256'],str) or not re.fullmatch(r'[a-f0-9]{64}',req['input_sha256'])
            or not isinstance(req['steps'],list)):
        raise ValueError('pattern trace identity, input hash and complete steps required')
    return req


def request_json(text):
    req=_validated_request(text);action=req['action']
    if action in ('incremental_snapshot','session_ledger','reset_session'):
        from engine_session import session_request
        result=session_request(req)
    else:
        result=(first_pattern_observation(req) if action=='trace_pattern' else
                first_observation(req) if action=='trace' else
                compare_strokes(req['payload'], req['geometries']) if action=='compare_strokes' else
                snapshot(req['payload']))
    return json.dumps(result,ensure_ascii=False,allow_nan=False,separators=(',',':'))
