"""Reconcile a chart with actual closed 30m inputs before level recursion.

This validates values and intervals, not a caller-supplied readiness flag.
CN-stock regular sessions are the data contract of this product's quote bridge.
"""
from __future__ import annotations

import datetime as dt
import hashlib
import json
import math
import re
from bisect import bisect_left
from bar_integrity import validate_bar_sequence,input_source_receipts

TZ=dt.timezone(dt.timedelta(hours=8))
MINUTES={'30m':30,'60m':60}


def aware(value):
    if not isinstance(value,str):raise ValueError('timezone-aware context clock required')
    parsed=dt.datetime.fromisoformat(value.replace('Z','+00:00'))
    if parsed.tzinfo is None:raise ValueError('timezone-aware context clock required')
    return parsed.astimezone(TZ)


def closed_prefix(payload,cutoff,*,close_cutoff=None):
    period=payload['meta']['timeframe'];semantics=payload['meta']['timestamp_semantics']
    if period not in MINUTES and period not in ('1d','1w'):raise ValueError('unsupported context period')
    if semantics not in ('bar_open','bar_close') or period in ('1d','1w') and semantics!='bar_close':
        raise ValueError('explicit context timestamp semantics required')
    out=[];prior=None
    for b in payload['bars']:
        stamp=aware(b['timestamp'])
        if prior is not None and stamp<=prior:raise ValueError('unique increasing context timestamps required')
        prior=stamp
        end=stamp+dt.timedelta(minutes=MINUTES[period]) if semantics=='bar_open' else stamp
        if end>cutoff or close_cutoff is not None and end>close_cutoff:break
        arrival=aware(b['available_at']) if b.get('available_at') else end
        if arrival<end:raise ValueError('context arrival precedes close')
        if max(end,arrival)>cutoff:break
        for field in ('complete','gap_before'):
            if field in b and not isinstance(b[field],bool):raise ValueError('bar completeness and gap flags must be boolean')
        if b.get('complete') is False or b.get('gap_before') is True:break
        for field in ('open','high','low','close'):
            value=b[field]
            if isinstance(value,bool) or not isinstance(value,(int,float)) or not math.isfinite(value):
                raise ValueError('finite context OHLC required')
        if b['low']>min(b['open'],b['high'],b['close']) or b['high']<max(b['open'],b['low'],b['close']):
            raise ValueError('invalid context OHLC')
        volume=b.get('volume')
        if volume is not None and (isinstance(volume,bool) or not isinstance(volume,(int,float)) or not math.isfinite(volume) or volume<0):
            raise ValueError('nonnegative context volume or unknown required')
        out.append({**b,'_start':end-dt.timedelta(minutes=MINUTES[period]) if period in MINUTES else None,
                    '_end':end,'_available':arrival,'_index':len(out)})
    validate_bar_sequence(out,timeframe=period,timestamp_semantics=semantics,
                          cn_sessions=period in MINUTES and bool(re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',payload['meta'].get('instrument_id',''))))
    return out


def _same(a,b):
    return abs(a-b)<=max(1,abs(a),abs(b))*1e-10


def _trading_date(value):
    # Calendar DTOs contain date literals, never timestamps or prefix strings.
    # In particular bool/float coercion and suffix truncation cannot enlarge a
    # declared week or turn malformed evidence into the clean calendar hash.
    if type(value) is int:
        text=str(value)
    elif type(value) is str:
        text=value
    else:
        raise ValueError('calendar date must be an integer or exact date-only string')
    if re.fullmatch(r'[0-9]{8}',text):
        return dt.date.fromisoformat(text[:4]+'-'+text[4:6]+'-'+text[6:])
    if type(value) is str and re.fullmatch(r'[0-9]{4}-[0-9]{2}-[0-9]{2}',text):
        return dt.date.fromisoformat(text)
    raise ValueError('calendar date requires exact YYYYMMDD or YYYY-MM-DD without whitespace or suffix')


def _calendar(base):
    """An actual declared date set and its coverage, never a ready switch."""
    dates=base.get('trading_dates');coverage=base.get('calendar_coverage')
    if dates is None:
        if coverage is not None:raise ValueError('calendar coverage requires actual trading dates')
        return None,None
    if not isinstance(dates,list) or not 1<=len(dates)<=50000:raise ValueError('one to 50000 trading dates required')
    converted=[_trading_date(x) for x in dates]
    if len(set(converted))!=len(converted) or any(x.weekday()>4 for x in converted):
        raise ValueError('unique regular CN weekday trading dates required')
    if coverage is None:
        bounds=(min(converted),max(converted))
    else:
        if not isinstance(coverage,dict) or not {'start','end'}<=coverage.keys():
            raise ValueError('calendar coverage requires start and end dates')
        bounds=(_trading_date(coverage['start']),_trading_date(coverage['end']))
        if bounds[0]>bounds[1] or any(not bounds[0]<=x<=bounds[1] for x in converted):
            raise ValueError('trading dates outside declared calendar coverage')
    return set(converted),bounds


def _source_date_edges(bars,calendar):
    """Keep a finite left/right edge; never bridge a known session omission."""
    by_date={}
    for bar in bars:by_date.setdefault(bar['_start'].date(),[]).append(bar)
    days=sorted(by_date)
    if not days:return
    for day in days:
        members=by_date[day]
        if day!=days[0] and (members[0]['_start'].hour,members[0]['_start'].minute)!=(9,30):
            raise ValueError('missing 30m source bar at observed CN session date start')
        if day!=days[-1] and (members[-1]['_start'].hour,members[-1]['_start'].minute)!=(14,30):
            raise ValueError('missing 30m source bar at observed CN session date end')
    if calendar is not None and any(days[0]<day<days[-1] and day not in by_date for day in calendar):
        raise ValueError('missing 30m source bars on a declared interior trading date')


def _period_completion(period,key,end,members,calendar,bounds,first_base_date):
    """Check the represented period, not just the prices of observed members."""
    if end!=members[-1]['_end']:
        return False,'declared_period_close_differs_from_last_component',True
    if period!='1w':return True,'complete_declared_session_components',False
    friday=key+dt.timedelta(days=4)
    days=sorted({b['_start'].date() for b in members})
    if calendar is not None and bounds[0]<=key and bounds[1]>=friday:
        return True,'declared_calendar_covers_entire_week',False
    expected=[key+dt.timedelta(days=i) for i in range(5)]
    if days==expected:
        return True,'all_five_regular_weekdays_observed',False
    if key<first_base_date:
        return False,'initial_week_calendar_coverage_unknown',False
    return False,'whole_week_calendar_coverage_unknown',False


def reconcile_context(primary,base,*,_truncate_known_gap=True):
    cutoff=aware(primary['as_of']);meta=primary['meta'];base_meta=base['meta']
    if not isinstance(base.get('bars'),list) or len(base['bars'])>50000:
        raise ValueError('zero to 50000 actual 30m source bars required')
    if base_meta['timeframe']!='30m':raise ValueError('actual 30m base context required; 5m is unsupported in this product')
    if not meta.get('instrument_id') or meta['instrument_id']!=base_meta.get('instrument_id'):
        raise ValueError('base and chart security identity must match')
    if meta.get('adjustment') not in ('none','forward','backward') or meta.get('adjustment')!=base_meta.get('adjustment'):
        raise ValueError('base and chart adjustment must be the same known basis')
    if meta['timeframe'] not in ('30m','60m','1d','1w'):
        raise ValueError('supported product chart period required; 5m is unsupported')
    # Known, contradictory source vintages remain conflicts even when all
    # sampled prices happen to be equal. The receipt itself belongs to the
    # input/observation envelope, not the immutable consumed recursive DAG.
    input_source_receipts({**primary,'base_context':base})
    for declared in (meta,base_meta):
        if declared.get('market') is not None and not isinstance(declared['market'],dict):
            raise ValueError('declared market adjustment provenance must be an object')
    for field in ('adjustment_method','source_version'):
        left=meta.get(field,(meta.get('market') or {}).get(field))
        right=base_meta.get(field,(base_meta.get('market') or {}).get(field))
        if left is not None and right is not None and left!=right:
            raise ValueError('base and chart declared adjustment provenance conflict: '+field)
    chart=closed_prefix(primary,cutoff)
    if len(chart)!=len(primary['bars']):raise ValueError('chart contains unavailable bars')
    bars=closed_prefix(base,cutoff,close_cutoff=chart[-1]['_end'] if chart else cutoff)
    if meta['timeframe']!='30m':
        # Higher-period reconciliation declares regular CN session membership,
        # also for synthetic identities used by the pure computation fixture.
        # A removed whole bucket must not reconnect raw indices across a gap.
        validate_bar_sequence(bars,timeframe='30m',timestamp_semantics=base_meta['timestamp_semantics'],cn_sessions=True)
    if not bars:
        invalid_closes=[{'primary_index':i,'fields':['declared_CN_period_close']}
            for i,p in enumerate(chart) if meta['timeframe'] in ('1d','1w')
            and (p['_end'].weekday()>4 or (p['_end'].hour,p['_end'].minute,p['_end'].second,p['_end'].microsecond)!=(15,0,0,0))]
        if invalid_closes:
            return {'status':'source_conflict','base_timeframe':'30m','base_closed_count':0,
                    'base_bars':[],'matches':[],'pending':[],'conflicts':invalid_closes,
                    'strict_source_ready':False}
        return {'status':'base_context_pending','base_timeframe':'30m','base_closed_count':0,
                'base_bars':[], 'matches':[], 'pending':['no_closed_available_30m_prefix'],
                'strict_source_ready':False}
    calendar,calendar_bounds=_calendar(base)
    calendar_hash=(hashlib.sha256(json.dumps({
        'trading_dates':sorted(day.isoformat() for day in calendar),
        'calendar_coverage':{'start':calendar_bounds[0].isoformat(),'end':calendar_bounds[1].isoformat()}},
        sort_keys=True,ensure_ascii=False,separators=(',',':')).encode()).hexdigest()
        if calendar is not None else None)
    if meta['timeframe']!='30m' or re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',meta.get('instrument_id','')):
        _source_date_edges(bars,calendar)
    groups={}
    period=meta['timeframe']
    for b in bars:
        t=b['_start'];minute=t.hour*60+t.minute
        if t.second or t.microsecond or not any(a<=minute<b and (minute-a)%30==0 for a,b in ((570,690),(780,900))):
            if period!='30m' or re.fullmatch(r'\d{6}\.(SH|SZ|BJ)',meta.get('instrument_id','')):
                raise ValueError('30m base is outside declared CN stock sessions')
        if calendar is not None and t.date() not in calendar:raise ValueError('30m base conflicts with its source calendar')
        if period in MINUTES:
            minutes=MINUTES[period];session=570 if minute<690 else 780
            start=(t if period=='30m' else dt.datetime.combine(t.date(),dt.time(),TZ)+dt.timedelta(minutes=session+(minute-session)//minutes*minutes))
            key=start
        elif period=='1d':key=t.date()
        else:key=t.date()-dt.timedelta(days=t.weekday())
        groups.setdefault(key,[]).append(b)
    matches=[];pending=[];mismatches=[]
    for i,p in enumerate(chart):
        end=p['_end']
        if period in ('1d','1w') and (end.weekday()>4 or (end.hour,end.minute,end.second,end.microsecond)!=(15,0,0,0)):
            mismatches.append({'primary_index':i,'fields':['declared_CN_period_close']});continue
        if period in MINUTES:
            start=p['_start'];key=start;expected_dates=[start+dt.timedelta(minutes=n) for n in range(0,MINUTES[period],30)]
        elif period=='1d':
            key=end.date();expected_dates=[dt.datetime.combine(key,dt.time(),TZ)+dt.timedelta(minutes=session+n)
                                          for session in (570,780) for n in range(0,120,30)]
        else:
            key=end.date()-dt.timedelta(days=end.weekday())
            days=sorted(d for d in calendar if key<=d<=key+dt.timedelta(days=4)) if calendar is not None else sorted({b['_start'].date() for b in groups.get(key,[])})
            expected_dates=[dt.datetime.combine(day,dt.time(),TZ)+dt.timedelta(minutes=session+n)
                            for day in days for session in (570,780) for n in range(0,120,30)]
        members=groups.get(key,[])
        if not members or [b['_start'] for b in members]!=expected_dates:
            pending.append({'primary_index':i,'reason':'incomplete_30m_coverage','member_count':len(members),'expected_count':len(expected_dates)})
            continue
        complete,completion_basis,close_conflict=_period_completion(
            period,key,end,members,calendar,calendar_bounds,bars[0]['_start'].date())
        if close_conflict:
            mismatches.append({'primary_index':i,'fields':['declared_CN_period_close']});continue
        partial_week=period=='1w' and not complete and key<bars[0]['_start'].date()
        values={'open':members[0]['open'],'high':max(b['high'] for b in members),
                'low':min(b['low'] for b in members),'close':members[-1]['close']}
        wrong=[field for field in values if not _same(values[field],p[field])]
        known_volume=all(b.get('volume') is not None for b in members)
        volume=sum(b['volume'] for b in members) if known_volume else None
        if known_volume and p.get('volume') is not None and not _same(volume,p['volume']):wrong.append('volume')
        if wrong:
            mismatches.append({'primary_index':i,'fields':wrong});continue
        if not complete:
            pending.append({'primary_index':i,'reason':completion_basis,
                            'member_count':len(members),'expected_count':None})
        matches.append({'primary_index':i,'base_raw_start':members[0]['_index'],'base_raw_end':members[-1]['_index'],
                        'members':len(members),'ohlc_match':True,'volume_match':True if known_volume and p.get('volume') is not None else None,
                        'partial_initial_week':partial_week,'period_complete':complete,
                        'period_completion_basis':completion_basis,
                        'available_at':max([p['_available']]+[b['_available'] for b in members]).isoformat()})
    raw=[{k:v for k,v in b.items() if not k.startswith('_')} for b in bars]
    if mismatches:status='source_conflict'
    elif pending:status='base_context_incomplete'
    else:status='source_reconciled'
    result={'status':status,'as_of':primary['as_of'],'instrument_id':meta['instrument_id'],'adjustment':meta['adjustment'],
            'base_timeframe':'30m','base_bars':raw,'base_closed_count':len(raw),'matches':matches,'pending':pending,'conflicts':mismatches,
            'strict_source_ready':status=='source_reconciled' and bool(matches),
            'source_calendar_supplied':calendar is not None,
            'source_calendar_coverage':[d.isoformat() for d in calendar_bounds] if calendar_bounds else None,
            'source_calendar_sha256':calendar_hash,
            'partial_initial_week':any(m['partial_initial_week'] for m in matches),
            'used_base_sha256':hashlib.sha256(json.dumps(raw,sort_keys=True,ensure_ascii=False,separators=(',',':')).encode()).hexdigest(),
            'numeric_tolerance':'1e-10 relative_or_absolute_floor_1','availability_basis':'explicit_arrival_or_nominal_close_assumption',
            'source_close_scope':'source_bar_close_at_or_before_visible_chart_last_close',
            'late_arrivals_retained_within_as_of':True}
    if _truncate_known_gap and not mismatches and pending and matches:
        indexes=[match['primary_index'] for match in matches]
        for missing in pending:
            if missing['reason']!='incomplete_30m_coverage':continue
            index=missing['primary_index'];position=bisect_left(indexes,index)
            if not 0<position<len(matches):continue
            left,right=matches[position-1],matches[position]
            count=left['base_raw_end']+1
            # A chart period with observations on both sides proves an inner
            # source hole. It cannot be treated as an unknown exchange holiday
            # or stitched into one recursion merely by renumbering raw bars.
            consumed=reconcile_context(primary,{**base,'bars':raw[:count]},_truncate_known_gap=False)
            consumed['status']='base_context_incomplete';consumed['strict_source_ready']=False
            consumed['source_gap']={
                'status':'known_interior_chart_period_missing_from_30m_source',
                'policy':'complete_consumable_prefix_stops_before_first_known_gap',
                'first_missing_primary_index':index,
                'first_missing_primary_timestamp':primary['bars'][index]['timestamp'],
                'prior_matched_primary_index':left['primary_index'],
                'next_matched_primary_index':right['primary_index'],
                'original_base_closed_count':len(raw),'consumed_base_prefix_count':count,
                'unconsumed_suffix_count':len(raw)-count,
                'requested_chart_close_cutoff':chart[-1]['_end'].isoformat(),
                'original_source_last_close':bars[-1]['_end'].isoformat(),
                'consumed_source_last_close':bars[count-1]['_end'].isoformat(),
                'missing_coverage':dict(missing)}
            return consumed
    return result
