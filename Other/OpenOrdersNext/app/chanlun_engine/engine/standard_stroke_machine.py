#!/usr/bin/env python3
"""Isolated lesson-77 standard-role stroke candidate; no shared-engine mutation.

Local three-bar fractals and accepted stroke endpoint roles are different objects.
Before the first completed stroke exists, the initial pair can still change as
lesson69's second top/bottom becomes known. A published completed role is never
reanchored by this initial-boundary rule. Actual OHLC ranges are retained independently
of the endpoint polyline, including every out-of-endpoint-range excursion.

Raw-backed callers apply the author's 2007-09-18 spacing supplement. Equal
original extrema retain the project's first-occurrence endpoint convention;
the author has not been shown to specify this tie choice. Merged-only research
callers retain the old spacing because original positions cannot be inferred.
This implements one explicit reading of lessons 62/65/77. It does NOT prove the
unique author-intended partition for every rejected short overshoot. In particular
it does not present all-price endpoint-extremum conservation as an author axiom.
"""
from __future__ import annotations

import math

RULES={
    'local_three_bar_support':'lesson62 body child5; lesson65 body children19-21',
    'disjoint_support_and_old_gap':'lesson62 body children8-9; lesson77 body child19',
    'disjoint_support_and_original_gap_20070918':'author 2007-09-18 supplement; https://blog.sina.com.cn/s/blog_486e105c01000cnh.html',
    'central_ranges_ordered':'lesson77 body child22 plus price-reflection symmetry',
    'same_kind_extreme':'lesson77 body children25-26,32,34',
    'opposite_accepted_role':'lesson77 body children31-34; lesson65 body children25-33',
    'local_can_be_relay':'lesson79 body child45; lesson82 body child17',
    'finite_origin_first_pair':'finite f1: first admissible end with the extreme eligible retained start',
    'lesson69_uncompleted_initial_pair':'author lesson69 body: initial unfinished pair can replace its first top/bottom; https://blog.sina.com.cn/s/blog_486e105c01000c5b.html',
}


def _extreme(kind,p,q):
    return p>q if kind=='top' else p<q


def geometry(a,b):
    return (a['i'],a['price'],b['i'],b['price'],'up' if a['kind']=='bottom' else 'down')


class StandardStrokeMachine:
    """Known-direction merged bars are supplied by the caller.

    With original ``raw`` bars, ``available_count`` includes the mutable right
    group. Its first raw bar already seals the left and center groups and is
    frozen as the local-fractal witness. Later directional inclusion preserves
    that predicate. Merged-only research callers retain the sealed-group clock.
    """
    def __init__(self,merged,min_gap=4,*,raw=None):
        if min_gap!=4:
            raise ValueError('custom merged gaps are unsupported; merged-only research uses gap four')
        self.m=merged
        self.raw=raw
        self.spacing_rule=('disjoint_support_and_original_gap_20070918' if raw is not None
                           else 'disjoint_support_and_old_gap')
        self.clock_key='first_observed_raw_prefix' if raw is not None else 'first_sealed_raw_prefix'
        self.points=[]
        self.locals=[]
        self.events=[]
        self.completed=[]
        self.last_i=-1
        self.available_count=0
        self.max_read_i=-1
        self.first_pair_origin=None

    def observe_prefix(self,available_count):
        """Advance informational pending-range evidence even without a new FX.

        This does not promote a role or complete a stroke. Callers must supply
        the count of observed merged groups, not a raw-bar count.
        """
        if not self.available_count<=available_count<=len(self.m):
            raise ValueError('observed merged prefix cannot shrink or exceed input')
        self.available_count=available_count

    def _record(self,f,available_count):
        i,kind,price=f
        if isinstance(i,bool) or not isinstance(i,int) or i<=self.last_i:
            raise ValueError('strictly increasing local-fractal indexes required')
        if kind not in ('top','bottom') or isinstance(price,bool) or not isinstance(price,(int,float)) or not math.isfinite(price):
            raise ValueError('finite top/bottom local fractal required')
        if not 1<=i<available_count-1 or available_count>len(self.m):
            raise ValueError('both fractal wings must already be observed and available')
        a,b,c=self.m[i-1:i+2]
        top=b['h']>max(a['h'],c['h']) and b['l']>max(a['l'],c['l'])
        bottom=b['h']<min(a['h'],c['h']) and b['l']<min(a['l'],c['l'])
        if not (top if kind=='top' else bottom) or price!=b['h' if kind=='top' else 'l']:
            raise ValueError('local fractal must satisfy both high/low three-bar inequalities')
        self.max_read_i=max(self.max_read_i,i+1)
        record={'i':i,'kind':kind,'price':price,'center_high':b['h'],'center_low':b['l'],
                'support':[i-1,i,i+1],
                'support_raw_spans':[[x.get('ri0',j),x.get('ri1',j)]
                                     for j,x in enumerate(self.m[i-1:i+2],i-1)],
                'rule':'local_three_bar_support'}
        if self.raw is None:
            record[self.clock_key]=c.get('ri1',i+1)+2
        else:
            ri=c['ri0'];first=self.raw[ri]
            valid=(b['h']>first['h'] and b['l']>first['l']) if kind=='top' else (
                   b['h']<first['h'] and b['l']<first['l'])
            if not valid:
                raise ValueError('first original right bar must already witness the local fractal')
            record['support_raw_spans'][-1]=[ri,ri]
            record[self.clock_key]=ri+1
            record['initial_right_wing']={'raw_i':ri,'high':first['h'],'low':first['l']}
            side='h' if kind=='top' else 'l'
            positions=[j for j in range(b['ri0'],b['ri1']+1) if self.raw[j][side]==price]
            if not positions:raise ValueError('fractal extremum has no original source wick')
            record['extremum_raw_positions']=positions
            record['extremum_raw_i']=positions[0]
        return record

    @staticmethod
    def _pair(a,b):
        issues=[]
        if a['kind']==b['kind']:issues.append('same_kind')
        gap=b['i']-a['i']
        if gap<3:issues.append('fractal_support_shares_kline')
        if 'extremum_raw_i' in a or 'extremum_raw_i' in b:
            if 'extremum_raw_i' not in a or 'extremum_raw_i' not in b:
                raise ValueError('cannot mix original-backed and merged-only endpoint records')
            if b['extremum_raw_i']-a['extremum_raw_i']-1<3:
                issues.append('fewer_than_three_original_interior_bars')
        elif 3<=gap<4:issues.append('no_independent_kline_between_fractals')
        top,bottom=(a,b) if a['kind']=='top' else (b,a)
        # The source rejects a top wholly inside/below the bottom center bar.
        # The reflected rejection supplies the symmetric other containment case;
        # both high and low must therefore be strictly ordered. This is a stated
        # geometrical inference, not a verbatim two-inequality author quotation.
        if not (top['center_high']>bottom['center_high'] and top['center_low']>bottom['center_low']):
            issues.append('central_k_ranges_not_strictly_ordered')
        return not issues,issues

    def _actual_range(self,a,b,*,wings=False):
        lo=max(0,a['i']-int(wings));hi=b['i']+1+int(wings)
        if hi>self.available_count:
            raise ValueError('actual-range query exceeds visible sealed prefix')
        part=self.m[lo:hi]
        self.max_read_i=max(self.max_read_i,hi-1)
        low=min(x['l'] for x in part);high=max(x['h'] for x in part)
        endpoint_low,endpoint_high=sorted((a['price'],b['price']))
        return {'merged_start_i':lo,'merged_end_i':hi-1,'low':low,'high':high,
                'endpoint_low':endpoint_low,'endpoint_high':endpoint_high,
                'endpoints_enclose_actual_range':low>=endpoint_low and high<=endpoint_high,
                'outside_endpoint_range_bars':[j for j in range(lo,hi)
                                               if self.m[j]['l']<endpoint_low or self.m[j]['h']>endpoint_high]}

    def _stroke(self,a,b,status,witness=None):
        actual=self._actual_range(a,b)
        full=self._actual_range(a,b,wings=True)
        record={'geometry':geometry(a,b),'status':status,
                'start_fractal':dict(a),'end_fractal':dict(b),
                'actual_range':actual,'complete_fractal_support_range':full,
                'endpoint_extremum_assumption':False,'strict_original':False,
                'completion_scope':'adjacent_accepted_standard_roles_under_lesson77_reading',
                'rule_ids':[self.spacing_rule,'central_ranges_ordered','opposite_accepted_role']}
        if self.raw is not None:
            record['spacing_evidence']={'rule':self.spacing_rule,'merged_center_gap':b['i']-a['i'],
                'raw_endpoint_indices':[a['extremum_raw_i'],b['extremum_raw_i']],
                'interior_raw_count':b['extremum_raw_i']-a['extremum_raw_i']-1,
                'extremum_tie_policy':'first_original_occurrence'}
        if witness is not None:
            record['completion_witness']=dict(witness)
            record['completed_at_raw_prefix']=witness[self.clock_key]
        return record

    def push(self,f,*,available_count=None):
        count=len(self.m) if available_count is None else available_count
        if count<self.available_count:
            raise ValueError('sealed merged prefix cannot shrink')
        self.available_count=count
        local=self._record(f,count);self.last_i=local['i'];self.locals.append(local)
        event={'local_fractal':dict(local),'action':None,'reason':None,'standard_role':False}
        if len(self.points)==1:
            # f1 concerns only the finite left boundary. An unformed leading
            # endpoint cannot suppress a fully observed admissible later pair.
            # Retained records are actual local fractals, never invented pivots;
            # the same gap/support/center-range gate applies without a global
            # all-price endpoint box. Keep the extreme eligible starting role;
            # an obsolete same-kind local must not displace it (lesson69).
            eligible=[candidate for candidate in self.locals[:-1] if self._pair(candidate,local)[0]]
            first=min(eligible,key=lambda c:(-c['price'] if c['kind']=='top' else c['price'],c['i']),default=None)
            if first is not None:
                discarded=self.points[0]['i'] if self.points[0]['i']!=first['i'] else None
                self.points=[first,local]
                self.first_pair_origin={
                    'policy':'finite_origin_first_admissible_pair',
                    'start_local_i':first['i'],'end_local_i':local['i'],
                    'discarded_unformed_anchor_i':discarded,
                    self.clock_key:local[self.clock_key],
                    'full_history_origin_authenticated':False}
                event.update(action='initialize_first_admissible_pair',standard_role=True,
                             starting_local_i=first['i'],discarded_unformed_anchor_i=discarded,
                             rule_ids=['finite_origin_first_pair',self.spacing_rule,
                                       'central_ranges_ordered'])
                self.events.append(event)
                return event
        if (len(self.points)==2 and not self.completed and local['kind']==self.points[-1]['kind']
                and _extreme(local['kind'],local['price'],self.points[-1]['price'])):
            start,end=self.points
            eligible=[candidate for candidate in self.locals[:-1]
                      if start['i']<candidate['i'] and candidate['kind']==start['kind']
                      and _extreme(start['kind'],candidate['price'],start['price'])
                      and self._pair(candidate,local)[0]]
            first=min(eligible,key=lambda c:(-c['price'] if c['kind']=='top' else c['price'],c['i']),default=None)
            if first is not None:
                self.points=[first,local]
                self.first_pair_origin={'policy':'lesson69_uncompleted_initial_pair',
                    'start_local_i':first['i'],'end_local_i':local['i'],
                    'discarded_unformed_anchor_i':start['i'],'discarded_unformed_end_i':end['i'],
                    self.clock_key:local[self.clock_key],'full_history_origin_authenticated':False}
                event.update(action='reanchor_uncompleted_initial_pair',standard_role=True,
                             starting_local_i=first['i'],discarded_unformed_anchor_i=start['i'],
                             discarded_unformed_end_i=end['i'],
                             rule_ids=['lesson69_uncompleted_initial_pair',self.spacing_rule,'central_ranges_ordered'])
                self.events.append(event)
                return event
        if not self.points:
            self.points.append(local);event.update(action='initialize_unfinished_endpoint',standard_role=True)
        elif local['kind']==self.points[-1]['kind']:
            last=self.points[-1]
            if not _extreme(local['kind'],local['price'],last['price']):
                event.update(action='relay_local_fractal',reason='same_kind_not_more_extreme',
                             rule_ids=['same_kind_extreme'])
            else:
                valid,issues=(True,[]) if len(self.points)==1 else self._pair(self.points[-2],local)
                if valid:
                    self.points[-1]=local
                    event.update(action='extend_last_unfinished_endpoint',standard_role=True,
                                 replaces_endpoint_i=last['i'],rule_ids=['same_kind_extreme'])
                else:
                    event.update(action='relay_local_fractal',reason='replacement_not_admissible',
                                 issues=issues,rule_ids=['central_ranges_ordered'])
        else:
            valid,issues=self._pair(self.points[-1],local)
            if valid:
                if len(self.points)>=2:
                    self.completed.append(self._stroke(self.points[-2],self.points[-1],
                                                        'completed_standard_role',witness=local))
                self.points.append(local)
                event.update(action='advance_opposite_standard_role',standard_role=True,
                             rule_ids=[self.spacing_rule,'central_ranges_ordered','opposite_accepted_role'])
            else:
                event.update(action='relay_local_fractal',reason='opposite_not_admissible',issues=issues,
                             rule_ids=[self.spacing_rule,'central_ranges_ordered'])
                if len(self.points)>=2:
                    start=self.points[-2]
                    crosses=_extreme(local['kind'],local['price'],start['price'])
                    event['crosses_active_stroke_start']=crosses
                    event['crossed_start_i']=start['i'] if crosses else None
                    if crosses:
                        event['interpretation_conflict']='short_local_overshoot_is_not_a_standard_endpoint; global_extrema_reading_would_disagree'
        self.events.append(event)
        return event

    def snapshot(self):
        active=[] if len(self.points)<2 else [self._stroke(self.points[-2],self.points[-1],'unfinished_candidate')]
        def interval(start):
            if start is None or start>=self.available_count:return None
            end=self.available_count-1;part=self.m[start:self.available_count]
            self.max_read_i=max(self.max_read_i,end)
            return {'merged_start_i':start,'merged_end_i':end,
                    'low':min(x['l'] for x in part),'high':max(x['h'] for x in part),
                    'raw_start_i':part[0].get('ri0',start),'raw_end_i':part[-1].get('ri1',end)}
        tail=interval(self.points[-1]['i'] if self.points else None)
        context=interval(self.points[-2]['i'] if len(self.points)>=2 else None)
        return {'schema':'chanlun.lesson77-role-strokes.candidate.v1',
                'definition_mode':'lesson77_standard_role_candidate','strict_original':False,
                'completed_strokes':[dict(x) for x in self.completed],
                'current_candidate':active,'standard_endpoints':[dict(x) for x in self.points],
                'local_fractals':[dict(x) for x in self.locals],
                'role_events':[dict(x) for x in self.events],
                'first_pair_origin':dict(self.first_pair_origin) if self.first_pair_origin else None,
                'unresolved_tail_range':tail,'current_candidate_observed_context_range':context,
                'max_read_merged_i':self.max_read_i,
                ('available_observed_merged_count' if self.raw is not None else 'available_sealed_merged_count'):self.available_count,
                'rules':RULES,
                'limits':['unique_original_partition_for_short_overshoots_not_proven',
                          'completed_means_standard_role_successor_witness_not_recursive_trend_type',
                          'endpoint_polyline_must_not_replace_actual_ohlc_range']}


def analyze_strokes(merged,fx):
    machine=StandardStrokeMachine(merged)
    for f in fx:machine.push(f)
    return machine.snapshot()
