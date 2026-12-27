"""Stateless complete-stroke segmentation with author-body boundary contexts.

Isolated candidate implementation. It does not read market data, clocks, files,
the shared engine, or future prefixes. Lower-level stroke availability and
recursive movement types remain responsibilities of their callers.
"""
from __future__ import annotations

from copy import deepcopy
import math


def _interval(stroke):
    return max(stroke[1], stroke[3]), min(stroke[1], stroke[3])


def _validate(bi):
    for k, b in enumerate(bi):
        if len(b) != 5:
            raise ValueError('five fields per stroke required')
        i0,p0,i1,p1,direction=b
        if (any(isinstance(i,bool) or not isinstance(i,int) for i in (i0,i1))
                or not 0 <= i0 < i1):
            raise ValueError('increasing nonnegative endpoint indexes required')
        if (any(isinstance(p,bool) or not isinstance(p,(int,float)) or not math.isfinite(p)
                for p in (p0,p1)) or p0==p1):
            raise ValueError('finite distinct prices required')
        if direction != ('up' if p1>p0 else 'down'):
            raise ValueError('direction disagrees with prices')
        if k and (tuple(bi[k-1][2:4])!=tuple(b[:2]) or bi[k-1][4]==direction):
            raise ValueError('contiguous alternating strokes required')


def _overlap(bi,start):
    items=bi[start:start+3]
    return (len(items)==3 and
            max(_interval(b)[1] for b in items)<=min(_interval(b)[0] for b in items))


def _fractal(a,b,c,direction):
    if direction=='up':
        return b['hi']>max(a['hi'],c['hi']) and b['lo']>max(a['lo'],c['lo'])
    return b['hi']<min(a['hi'],c['hi']) and b['lo']<min(a['lo'],c['lo'])


class FeatureSequence:
    """Sequential inclusion within one specified context, with raw provenance."""
    def __init__(self,direction):
        self.direction=direction
        self.merge_direction=direction
        self.raw=[]
        self.standard=[]

    def add(self,stroke,k):
        hi,lo=_interval(stroke)
        item={'hi':hi,'lo':lo,'bi':k,'source_bis':[k],
              'peak_bi':k,'peak_price':hi if self.direction=='up' else lo}
        self.raw.append({'hi':hi,'lo':lo,'bi':k})
        if not self.standard:
            self.standard.append(item)
            return
        last=self.standard[-1]
        included=((last['hi']>=hi and last['lo']<=lo) or
                  (hi>=last['hi'] and lo<=last['lo']))
        if not included:
            self.merge_direction='up' if hi>last['hi'] else 'down'
            self.standard.append(item)
            return
        last['source_bis'].append(k)
        peak=item['peak_price']
        if (peak>last['peak_price'] if self.direction=='up' else peak<last['peak_price']):
            last['peak_bi'],last['peak_price']=k,peak
        if self.merge_direction=='up':
            last['hi'],last['lo']=max(last['hi'],hi),max(last['lo'],lo)
        else:
            last['hi'],last['lo']=min(last['hi'],hi),min(last['lo'],lo)


def _feature_snapshot(seq):
    return {'raw':deepcopy(seq.raw),'standard':deepcopy(seq.standard)}


def _composite_context(first,inner):
    """77's internally proved first break + inner A + rebound ownership.

    This is evidence, not a caller flag or a waiver of feature confirmation.
    The rebound can be formed by A's completed break, or itself completed by
    the inherited second sequence; those two claims remain distinct.
    """
    body_end=inner['successor_end']
    if body_end is None:
        body_end=inner['confirmed_at_bi']
        if (body_end-first)%2:
            body_end-=1
    return {'source_rule':'77.first_break_inner_movement_and_rebound',
            'body_start_bi':first,'body_end_bi':body_end,
            'first_break_bi':first,'inner_start_bi':inner['proof']['segment_start_bi'],
            'inner_end_bi':inner['turn'],'rebound_start_bi':inner['turn']+1,
            'rebound_end_bi':inner['successor_end'],
            'formed_at_bi':inner['confirmed_at_bi'],
            'rebound_complete':inner['successor_end'] is not None,
            'inner_completion':deepcopy(inner)}


class SearchContext:
    """Memoized interior completions, computed without recursive call stacks.

    The input is exactly the caller's observed prefix. A cached interior witness
    can be used at an outer observation only after its own confirming position.
    Descending start positions ensure every dependency starts strictly later.
    """
    def __init__(self,bi):
        self.bi=bi
        self.memo={}

    def get(self,start):
        if len(self.bi)-start<6 or not _overlap(self.bi,start):
            return None
        if start not in self.memo:
            for child in range(len(self.bi)-6,start-1,-1):
                if child in self.memo:
                    continue
                if not _overlap(self.bi,child):
                    self.memo[child]=None
                    continue
                found=_search(self.bi,child,child,
                              {'kind':'interior_associative_hypothesis','source_rule':'77.inner_movement'},
                              context=self,collect=False)
                if found['turn'] is None:
                    self.memo[child]=None
                    continue
                keep=('segment_start_bi','turn_bi','confirmation_case','first_second_gap',
                      'rule_decision_at_bi','published_at_bi','left_element','first_reversal',
                      'original_fractal','reverse_fractal','successor_end_bi','inner_completion',
                      'rule_profile','associative_context','successor_associative_context',
                      'earlier_gap_contexts','publication_basis')
                self.memo[child]={k:found[k] for k in ('turn','confirmed_at_bi','case','successor_end')}
                self.memo[child]['proof']={k:deepcopy(found['proof'][k])
                                           for k in keep if k in found['proof']}
        return self.memo[start]


class BoundaryCandidate:
    def __init__(self,bi,start,turn,left,identity,context):
        self.start,self.turn=start,turn
        self.direction=bi[start][4]
        self.opposite='down' if self.direction=='up' else 'up'
        self.left=deepcopy(left)
        self.first=turn+1
        self.start_price,self.end_price=bi[self.first][1],bi[self.first][3]
        hi,lo=_interval(bi[self.first])
        self.first_range={'hi':hi,'lo':lo,'bi':self.first,
                          'start_price':self.start_price,'end_price':self.end_price}
        self.gap=left['hi']<lo if self.direction=='up' else left['lo']>hi
        self.right=FeatureSequence(self.direction)
        self.reverse=FeatureSequence(self.opposite)
        self.identity=deepcopy(identity)
        self.status='pending'
        self.reason='waiting_original_and_reverse_fractals' if self.gap else 'waiting_first_endpoint_break'
        self.decided_at=None
        self.original_fractal=None
        self.reverse_fractal=None
        self.successor_end=None
        self.source_case=None
        self.context=context
        self.inner_completion=None

    def _original(self):
        if len(self.right.standard)<2:
            return None
        triple=[self.left,*self.right.standard[:2]]
        if _fractal(*triple,self.direction):
            return deepcopy(triple)
        return None

    def _reverse(self,bi):
        for k in range(1,len(self.reverse.standard)-1):
            triple=self.reverse.standard[k-1:k+2]
            if not _fractal(*triple,self.opposite):
                continue
            end=triple[1]['peak_bi']-1
            successor_start=self.first
            if end<successor_start+2 or (end-successor_start)%2:
                continue
            if not _overlap(bi,successor_start):
                continue
            end_price=bi[end][3]
            if not (end_price<bi[successor_start][1] if self.opposite=='down'
                    else end_price>bi[successor_start][1]):
                continue
            return deepcopy(triple),end
        return None,None

    def observe(self,bi,k,*,ordinary_allowed=True):
        if self.status!='pending':
            return
        stroke=bi[k]
        if stroke[4]!=self.direction:
            self.right.add(stroke,k)
        elif k>self.first:
            self.reverse.add(stroke,k)
        self.original_fractal=self._original()
        breaks_start=(stroke[3]>self.start_price if self.direction=='up'
                      else stroke[3]<self.start_price)
        breaks_end=(stroke[3]<self.end_price if self.direction=='up'
                    else stroke[3]>self.end_price)
        if not self.gap:
            # 79: after the first reversal is reduced with contained followers,
            # the resulting standard feature fractal can finish the old segment
            # before the ORIGINAL first reversal's far endpoint is crossed.
            # Keep this separate from 77's formed interior movement: if its
            # features have left a single inclusion group, a lone rebound does
            # not prove that interior movement complete.
            if (ordinary_allowed and not breaks_end and stroke[4]!=self.direction
                    and self.original_fractal is not None
                    and len(self.right.standard)==2
                    and len(self.right.standard[0]['source_bis'])>1
                    and self.right.standard[1]['source_bis']==[k]
                    and len(self.reverse.standard)==1 and _overlap(bi,self.first)):
                self.status,self.reason='confirmed','contained_first_reversal_standard_fractal'
                self.decided_at=k
                self.source_case='lesson79_contained_first_reversal'
                return
            if k>=self.first+2 and stroke[4]!=self.direction and breaks_end:
                if _overlap(bi,self.first) and ordinary_allowed:
                    self.status,self.reason='confirmed','first_end_broken_before_first_start'
                    self.decided_at=k
                    self.source_case='lesson71_first_break'
                    return
                if _overlap(bi,self.first) and not ordinary_allowed:
                    self.reason='waiting_earlier_gap_context'
            # 77's completed inner down/up movement and genuine rebound segment
            # can establish the reverse composite before the first stroke's
            # far endpoint is crossed. A ONE-STROKE rebound is insufficient.
            # Raw flattening of the first reversal with its contained followers
            # would manufacture a fractal in precisely that false-positive case.
            inner=(self.context.get(self.first+1)
                   if k>=self.first+6 and self.context is not None else None)
            if inner is not None and inner['confirmed_at_bi']<=k and _overlap(bi,self.first):
                self.status,self.reason='confirmed','completed_inner_movement_broken_by_rebound_segment'
                self.decided_at=k
                self.source_case='lesson77_completed_inner_reversal'
                self.inner_completion=deepcopy(inner)
                # If the inner second-sequence proof completes its rebound too,
                # the enclosing composite inherits that completion; asking for
                # another reverse sequence would reintroduce a third recursion.
                self.successor_end=inner['successor_end']
                return
            if stroke[4]==self.direction and breaks_start:
                self.status,self.reason='rejected','first_start_broken_before_first_end'
                self.decided_at=k
            return
        # The second feature sequence always uses ordinary within-sequence
        # inclusion. Its own first/second-element gap adds no third recursion.
        reverse,end=self._reverse(bi)
        self.reverse_fractal=reverse
        if self.original_fractal is not None and reverse is not None:
            if ordinary_allowed:
                self.status,self.reason='confirmed','second_feature_fractal_observed'
                self.decided_at=k
                self.successor_end=end
                self.source_case='gap_reverse_fractal'
                return
            self.reason='waiting_earlier_gap_context'
        # Confirm-before-invalidate at the SAME complete-stroke observation is
        # required by lesson 81's 5 > 7 three-segment case. Earlier new extremes
        # still permanently reject an unresolved old boundary.
        if stroke[4]==self.direction and breaks_start:
            self.status,self.reason='rejected','new_extreme_before_reverse_fractal'
            self.decided_at=k
        elif self.original_fractal is None:
            self.reason='waiting_original_feature_fractal'
        else:
            self.reason='waiting_second_feature_fractal'

    def proof(self,observed_at):
        result={
            'segment_start_bi':self.start,'turn_bi':self.turn,
            'status':self.status,'reason':self.reason,
            'first_second_gap':self.gap,'discovered_at_bi':self.first,
            'rule_decision_at_bi':self.decided_at,'observed_at_bi':observed_at,
            'confirmation_case':self.source_case,
            'left_element':deepcopy(self.left),'first_reversal':deepcopy(self.first_range),
            'cross_boundary_merge_allowed':False,
            'right_sequence':_feature_snapshot(self.right),
            'reverse_sequence':_feature_snapshot(self.reverse),
            'original_fractal':deepcopy(self.original_fractal),
            'original_fractal_observed':self.original_fractal is not None,
            'reverse_fractal':deepcopy(self.reverse_fractal),
            'reverse_fractal_observed':self.reverse_fractal is not None,
            'successor_end_bi':self.successor_end,
            'inner_completion':deepcopy(self.inner_completion),
            'predecessor_identity':deepcopy(self.identity),
            'source_rules':['67','71','77','78','81'],
        }
        if self.source_case=='lesson79_contained_first_reversal':
            result['source_rules'].append('79')
        associative=self.identity.get('associative_context')
        if associative is not None:
            result['rule_profile']='source77_associative_context'
            result['associative_context']=deepcopy(associative)
        if self.inner_completion is not None:
            result['confirmation_rule_profile']='source77_inner_composite_confirmation'
            result['successor_associative_context']=_composite_context(self.first,self.inner_completion)
        return result


def _search(bi,start,available_from,identity,*,context=None,collect=True):
    context=context if context is not None else SearchContext(bi)
    direction=bi[start][4]
    left=FeatureSequence(direction)
    candidates=[]
    events=[]
    eligible_previous=False
    for k in range(start,len(bi)):
        stroke=bi[k]
        if stroke[4]==direction:
            price=stroke[3]
            eligible_previous=(k>=start+2 and
                               (price>bi[start][1] if direction=='up' else price<bi[start][1]))
        else:
            turn=k-1
            qualifies=(eligible_previous and left.standard and
                       (bi[turn][3]>=left.standard[-1]['hi'] if direction=='up'
                        else bi[turn][3]<=left.standard[-1]['lo']))
            if qualifies:
                candidate=BoundaryCandidate(bi,start,turn,left.standard[-1],identity,context)
                candidates.append(candidate)
                if collect:
                    events.append({'event':'candidate_created','turn_bi':turn,'at_bi':k,
                                   'first_second_gap':candidate.gap})
            left.add(stroke,k)
        ready=[]
        for candidate in candidates:
            if candidate.first>k or candidate.status=='rejected':
                continue
            before=(candidate.status,candidate.reason)
            # A later local turn is still inside an earlier unresolved second-
            # case hypothesis. It cannot use an ordinary 67/71 break to close
            # that older context at a lower high/higher low. Keep observing it:
            # the earlier gap may resolve, or a strict new extreme may cancel
            # both hypotheses (78). Do not latch a conditional confirmation.
            # 77's completed interior composition remains a separate witness.
            earlier_gap_pending=any(previous.turn<candidate.turn and previous.gap and
                                    previous.status=='pending' for previous in candidates)
            candidate.observe(bi,k,ordinary_allowed=not earlier_gap_pending)
            after=(candidate.status,candidate.reason)
            if collect and before!=after:
                events.append({'event':candidate.status,'turn_bi':candidate.turn,
                               'at_bi':k,'reason':candidate.reason})
            if candidate.status=='confirmed' and k>=available_from:
                ready.append(candidate)
        if ready:
            chosen=min(ready,key=lambda candidate:candidate.turn)
            proof=chosen.proof(k)
            proof['published_at_bi']=k
            proof['rule_index_basis']='full_input_stroke_positions'
            proof['publication_basis']=('source77_completed_inner_composite'
                                        if chosen.source_case=='lesson77_completed_inner_reversal'
                                        else 'ordinary67_71_owned_features')
            proof['earlier_gap_contexts']=[{
                'turn_bi':previous.turn,'status':previous.status,'reason':previous.reason,
                'first_second_gap':previous.gap,'discovered_at_bi':previous.first,
                'rule_decision_at_bi':previous.decided_at,
                'left_element':deepcopy(previous.left),
                'first_reversal':deepcopy(previous.first_range),
                'original_fractal':deepcopy(previous.original_fractal),
                'reverse_fractal':deepcopy(previous.reverse_fractal),
                'right_sequence':_feature_snapshot(previous.right),
                'reverse_sequence':_feature_snapshot(previous.reverse)}
                for previous in candidates if previous.turn<chosen.turn and previous.gap]
            return {'turn':chosen.turn,'confirmed_at_bi':k,'case':chosen.source_case,
                    'successor_end':chosen.successor_end,'proof':proof,
                    'candidate_events':events,
                    'candidates':[candidate.proof(k) for candidate in candidates] if collect else []}
    return {'turn':None,'confirmed_at_bi':None,'case':None,'successor_end':None,
            'proof':None,'candidate_events':events,
            'candidates':[candidate.proof(len(bi)-1) for candidate in candidates] if collect else []}


def _record(bi,start,end,status,confirmed_at,case,proof,stroke_ranges=None):
    direction=bi[start][4]
    members=bi[start:end+1]
    return {
        'segment':(bi[start][0],bi[start][1],bi[end][2],bi[end][3],direction),
        'start_bi':start,'end_bi':end,'status':status,
        'confirmed_at_bi':confirmed_at,'confirmation_case':case,
        'price_range':{'high':max(stroke_ranges[k]['high'] for k in range(start,end+1)) if stroke_ranges is not None else max(_interval(b)[0] for b in members),
                       'low':min(stroke_ranges[k]['low'] for k in range(start,end+1)) if stroke_ranges is not None else min(_interval(b)[1] for b in members),
                       'start_bi':start,'end_bi':end,
                       'basis':'all_constituent_stroke_price_ranges' if stroke_ranges is not None else 'all_constituent_stroke_endpoint_extrema'},
        'structural_interval_basis':'completed_stroke_center_endpoints',
        'confirmation_evidence':proof,
        'immutable':False,'confirmation_scope':'current_complete_stroke_partition',
    }


def _validate_inputs(bi,stroke_ranges,start_bi):
    _validate(bi)
    if stroke_ranges is not None:
        if len(stroke_ranges)!=len(bi):
            raise ValueError('one observed actual range per complete stroke required')
        for b,actual in zip(bi,stroke_ranges):
            hi,lo=actual['high'],actual['low']
            if (any(isinstance(v,bool) or not isinstance(v,(int,float)) or not math.isfinite(v)
                    for v in (hi,lo)) or hi<max(b[1],b[3]) or lo>min(b[1],b[3])):
                raise ValueError('actual stroke range must contain its endpoints')
    if start_bi is not None and (isinstance(start_bi,bool) or not isinstance(start_bi,int)
                                 or not 0<=start_bi<=len(bi)):
        raise ValueError('valid start_bi required')


def _input_keys(bi,stroke_ranges,start_bi=None):
    """Exact consumed scalar representations, including int/float distinction."""
    def typed(value):
        kind=type(value)
        return (kind.__module__,kind.__qualname__,repr(value))
    geometry=tuple(tuple(typed(value) for value in stroke) for stroke in bi)
    ranges=(None if stroke_ranges is None else
            tuple((typed(value['low']),typed(value['high'])) for value in stroke_ranges))
    return geometry,ranges,typed(start_bi)


_CHECKPOINT_TOKEN=object()


class _SegmentCheckpoint:
    """Opaque in-process state; never a JSON caller readiness assertion."""
    __slots__=('token','keys','seed','start','available_from','identity','records',
               'events','candidates','search_calls','stroke_visits')

    def __init__(self,keys,seed,state,records,events,candidates,search_calls,stroke_visits):
        self.token=_CHECKPOINT_TOKEN
        self.keys=keys
        self.seed=seed
        (self.start,self.available_from,identity,nrecords,nevents,ncandidates)=state
        self.identity=deepcopy(identity)
        self.records=deepcopy(records[:nrecords])
        self.events=deepcopy(events[:nevents])
        self.candidates=deepcopy(candidates[:ncandidates])
        self.search_calls=search_calls
        self.stroke_visits=stroke_visits


def segment_analysis(bi,*,start_bi=None,stroke_ranges=None,_resume=None,_checkpoint=None):
    """Complete observed-prefix result with confirmation dependencies and tail.

    The default batch path has no persistent state. An internal SegmentSession
    may supply an opaque exact-prefix checkpoint; only completed searches are
    retained, while its entire unconfirmed search is rebuilt on current input.
    `start_bi` fixes an explicit local origin; otherwise the first overlapping
    triple is used. Neither mode authenticates a truncated history's origin.
    """
    _validate_inputs(bi,stroke_ranges,start_bi)
    if _checkpoint is not None and not callable(_checkpoint):
        raise TypeError('internal checkpoint receiver must be callable')
    if _resume is not None and (type(_resume) is not _SegmentCheckpoint or
                                _resume.token is not _CHECKPOINT_TOKEN):
        raise TypeError('internal segment checkpoint required')
    seed=(start_bi if start_bi is not None and _overlap(bi,start_bi) else
          None if start_bi is not None else
          next((k for k in range(len(bi)-2) if _overlap(bi,k)),None))
    records,events,candidate_snapshots=[],[],[]
    coverage={'input_stroke_count':len(bi),'initial_seed_bi':seed,
              'skipped_initial_strokes':seed if seed is not None else 0,
              'pending_seed_strokes':len(bi) if seed is None else 0,
              'unassigned_prefix_bis':list(range(seed)) if seed is not None else [],
              'unassigned_tail_bis':list(range(len(bi))) if seed is None else [],
              'blocked_continuation_at_bi':None,'strict_original_partition':False,
              'seed_policy':'explicit_start' if start_bi is not None else 'first_overlapping_triple_closed_intervals'}
    if seed is None:
        if _resume is not None:
            raise ValueError('a pending initial seed cannot resume a completed history')
        if _checkpoint is not None:
            _checkpoint(_SegmentCheckpoint(_input_keys(bi,stroke_ranges,start_bi),None,
                (0,0,None,0,0,0),records,events,candidate_snapshots,0,0))
        return {'records':records,'coverage':coverage,'candidate_events':events,
                'candidates':candidate_snapshots,'tail':{'status':'waiting_seed','bis':list(range(len(bi)))},
                'strict_original':False,'definition_mode':'structure_proxy'}
    start,available_from=seed,seed
    search_context=SearchContext(bi)
    identity={'kind':'explicit_local_origin','at_bi':seed,'source_rule':'78.recent_extreme_origin',
              'full_history_origin_authenticated':False}
    if _resume is not None:
        keys=_input_keys(bi,stroke_ranges,start_bi)
        old_geometry,old_ranges,old_start=_resume.keys
        geometry,ranges,current_start=keys
        count=len(old_geometry)
        if (len(geometry)<=count or geometry[:count]!=old_geometry or current_start!=old_start
                or (ranges is None)!=(old_ranges is None)
                or ranges is not None and ranges[:count]!=old_ranges
                or _resume.seed!=seed or not 0<=_resume.start<=count
                or any(row['status']!='confirmed' for row in _resume.records)):
            raise ValueError('segment resume requires an exact complete-stroke/range append')
        records=deepcopy(_resume.records)
        events=deepcopy(_resume.events)
        candidate_snapshots=deepcopy(_resume.candidates)
        start,available_from=_resume.start,_resume.available_from
        identity=deepcopy(_resume.identity)
    tail={'status':'complete','bis':[]}
    checkpoint_state=(start,available_from,identity,len(records),len(events),len(candidate_snapshots))
    search_calls=stroke_visits=0
    while start<len(bi):
        checkpoint_state=(start,available_from,identity,len(records),len(events),len(candidate_snapshots))
        if not _overlap(bi,start):
            coverage['blocked_continuation_at_bi']=start if len(bi)-start>=3 else None
            tail={'status':'waiting_overlapping_seed','bis':list(range(start,len(bi)))}
            coverage['unassigned_tail_bis']=tail['bis']
            break
        result=_search(bi,start,available_from,identity,context=search_context)
        search_calls+=1
        stroke_visits+=(len(bi) if result['confirmed_at_bi'] is None else result['confirmed_at_bi']+1)-start
        events.extend(result['candidate_events'])
        candidate_snapshots.extend(result['candidates'])
        if result['turn'] is None:
            direction=bi[start][4]
            same=[k for k in range(start,len(bi)) if bi[k][4]==direction]
            end=(max if direction=='up' else min)(same,key=lambda k:bi[k][3])
            record=_record(bi,start,end,'open',None,None,None,stroke_ranges)
            record['observed_span']={'start_bi':start,'end_bi':len(bi)-1,
                                     'high':max(r['high'] for r in stroke_ranges[start:]) if stroke_ranges is not None else max(_interval(b)[0] for b in bi[start:]),
                                     'low':min(r['low'] for r in stroke_ranges[start:]) if stroke_ranges is not None else min(_interval(b)[1] for b in bi[start:])}
            records.append(record)
            tail={'status':'unresolved_continuation','bis':list(range(end+1,len(bi))),
                  'belongs_to_open_hypothesis_start_bi':start}
            coverage['unassigned_tail_bis']=tail['bis']
            break
        end,confirmed_at=result['turn'],result['confirmed_at_bi']
        proof=result['proof']
        records.append(_record(bi,start,end,'confirmed',confirmed_at,result['case'],proof,stroke_ranges))
        previous_index=len(records)-1
        start=end+1
        available_from=confirmed_at
        identity={'kind':'successor_of_confirmed_segment','previous_record_index':previous_index,
                  'previous_confirmed_at_bi':confirmed_at,'source_rule':'78.predecessor_identity'}
        associative=proof.get('successor_associative_context')
        if associative is not None:
            identity['associative_context']=deepcopy(associative)
        if result['successor_end'] is not None:
            # 67/77's second-sequence fractal proves BOTH A and B complete.
            # Passing this witness avoids an illicit third gap recursion for B.
            successor_end=result['successor_end']
            second_sequence=result['case']=='gap_reverse_fractal'
            inherited={'basis':'parent_second_feature_fractal' if second_sequence else 'completed_interior_composite',
                       'parent_record_index':previous_index,'source_rule':'67.77.no_third_recursion',
                       'reverse_fractal':deepcopy(proof['reverse_fractal']),
                       'inner_completion':deepcopy(proof['inner_completion']),
                       'rule_decision_at_bi':proof['rule_decision_at_bi'],
                       'published_at_bi':confirmed_at,
                       'publication_basis':('inherited_parent_second_feature_fractal' if second_sequence
                                            else 'inherited_source77_completed_composite'),
                       'predecessor_identity':deepcopy(identity)}
            if associative is not None:
                inherited['rule_profile']='source77_associative_context'
                inherited['associative_context']=deepcopy(associative)
            records.append(_record(bi,start,successor_end,'confirmed',confirmed_at,
                                   'inherited_second_feature_fractal' if second_sequence else
                                   'inherited_completed_interior_composite',inherited,stroke_ranges))
            start=successor_end+1
            identity={'kind':'successor_of_confirmed_segment','previous_record_index':len(records)-1,
                      'previous_confirmed_at_bi':confirmed_at,'source_rule':'78.predecessor_identity'}
        # Both records of an inherited second-sequence completion are already
        # committed here. The next cursor/identity is captured as actually used,
        # including the non-inherited 77 associative-context distinction.
        checkpoint_state=(start,available_from,identity,len(records),len(events),len(candidate_snapshots))
    if _checkpoint is not None:
        _checkpoint(_SegmentCheckpoint(_input_keys(bi,stroke_ranges,start_bi),seed,
            checkpoint_state,records,events,candidate_snapshots,search_calls,stroke_visits))
    return {'schema':'chanlun.context-segment-analysis.v1','policy':'author_body_boundary_contexts_v1',
            'definition_mode':'structure_proxy','strict_original':False,'order_authorized':False,
            'records':records,'coverage':coverage,'candidate_events':events,
            'candidates':candidate_snapshots,'tail':tail,
            'input_layer':'assumed_complete_strokes',
            'structural_interval_basis':'completed_stroke_center_endpoints',
            'actual_range_supplied':stroke_ranges is not None,
            'qualification_policy':'owned_opposite_strokes_without_unsupported_new_high_deletion',
            'unverified_rules':['raw_bar_stroke_availability_and_theoretical_level',
                                'full_history_origin_of_truncated_inputs',
                                'all_original_figures_have_independent_numeric_oracles']}


def feature_destruction_audit(bi,*,turn_bi=None,predecessor_confirmed=True):
    """Explain one explicit boundary without claiming an unknown predecessor."""
    _validate(bi)
    if not bi or not _overlap(bi,0):
        return {'confirmed':False,'status':'seed_missing','strict_original':False}
    result=_search(bi,0,0,{'kind':'explicit_local_origin' if predecessor_confirmed else 'unconfirmed_predecessor'})
    candidates=result['candidates']
    if turn_bi is not None:
        selected=[candidate for candidate in candidates if candidate['turn_bi']==turn_bi]
        if not selected:
            return {'confirmed':False,'status':'not_yet_eligible','strict_original':False,
                    'turn_bi':turn_bi,'candidates':candidates}
        proof=selected[-1]
    elif result['proof'] is not None:
        proof=result['proof']
    elif candidates:
        proof=candidates[-1]
    else:
        return {'confirmed':False,'status':'waiting_boundary','strict_original':False,
                'candidates':[]}
    confirmed=proof['status']=='confirmed' and predecessor_confirmed
    return {'confirmed':confirmed,'status':proof['status'] if predecessor_confirmed else
            'conditional_'+proof['status'],'strict_original':False,
            'confirmed_at_bi':proof['rule_decision_at_bi'] if confirmed else None,
            'original_fractal_observed':proof['original_fractal_observed'],
            'reverse_fractal_observed':proof['reverse_fractal_observed'],
            'evidence':proof,'predecessor_identity_verified':predecessor_confirmed}
