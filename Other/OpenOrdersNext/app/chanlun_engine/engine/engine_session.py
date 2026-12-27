"""Single-context computation session, with a separate observation ledger.

The deterministic batch snapshot remains the reference API.  Session outputs
wrap that identical snapshot with operational work counters and observed deltas;
those deltas never substitute for a structure's own completion certificate.
"""
from copy import deepcopy
import hashlib
import json

from incremental_primary import IncrementalPrimary, raw_key
from observation_ledger import ObservationLedger
from minimum_segments import build_minimum_segments
from chanlun_pipeline import primary_structure
from incremental_segments import SegmentSession
from incremental_decomposition import DecompositionSession
from pattern_analysis import IndicatorSession,pattern_analysis


def _copy(value):
    return json.loads(json.dumps(value, sort_keys=True, separators=(',', ':'),
                                 ensure_ascii=False, allow_nan=False))


def _hash(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(',', ':'),
                                    ensure_ascii=False, allow_nan=False).encode()).hexdigest()


def facts_for_snapshot(snapshot, payload):
    """Small semantic facts; stable logical identity is not the changing state ID."""
    facts = {}
    raw = payload['bars']
    merged = snapshot['merged']
    origin = raw[0]['timestamp']

    def anchor(i):
        return raw[merged[i]['ri0']]['timestamp']

    def put(kind, identity, record):
        key = kind+':'+_hash(identity)[:32]
        if key in facts:
            raise ValueError('observation identity collision')
        facts[key] = _copy({'kind': kind, **record})

    receipts=snapshot.get('input_source_evidence') or {}
    for slot in ('chart','base_context'):
        receipt=receipts.get(slot)
        if receipt is not None:
            put('input_source',[origin,slot],
                {key:receipt.get(key) for key in ('sha256','fields','declared')})

    for i, kind, price in snapshot['fractals']:
        put('fractal', [origin, anchor(i), kind],
            {'geometry': [i, kind, price], 'raw_support': [merged[i-1]['ri0'], merged[i+1]['ri1']]})
    roles = snapshot['stroke_role_evidence']
    for r in snapshot['stroke_records']+roles['current_candidate']:
        g = r['geometry']
        put('stroke', [origin, anchor(g[0]), g[4]],
            {'geometry': g, 'status': r['status'], 'actual_range': r['actual_range'],
             'completion_prefix': r.get('completed_at_raw_prefix')})
    for r in snapshot['segment_records']:
        g = r['segment']
        put('segment', [origin, anchor(g[0]), g[4]],
            {'geometry': g, 'status': r['status'], 'preview_geometry': r.get('preview_geometry'),
             'price_range': r.get('price_range'), 'confirmation_case': r.get('confirmation_case'),
             'completion_prefix': r.get('confirmed_at_raw_prefix'),
             'confirmation_evidence_sha256': _hash(r.get('confirmation_evidence'))})
    graph = snapshot.get('recursive_structure') or {}
    source=graph.get('source') or {}
    if source.get('source_calendar_sha256'):
        base_origin=(graph.get('base_raw_timestamps') or [None])[0]
        put('source_calendar',[payload['meta'].get('instrument_id'),payload['meta']['timeframe'],origin,base_origin],
            {'sha256':source['source_calendar_sha256'],'coverage':source.get('source_calendar_coverage')})
    for level in graph.get('levels', []):
        for c in level.get('centers', []):
            put('center', [c['level'], c['structural_key']],
                {k: c.get(k) for k in ('level', 'structural_key', 'state_id', 'seed_child_ids',
                    'child_ids', 'zd', 'zg', 'dd', 'gg', 'start_i', 'end_i', 'status', 'complete',
                    'actual_range', 'availability', 'evidence_sha256')})
        for unit in level.get('units', []):
            put('movement', [unit['level'], unit.get('structural_key', unit.get('geometry_key', unit['id']))],
                {k: unit.get(k) for k in ('level', 'kind', 'orientation', 'structural_key', 'state_id',
                    'start_i', 'end_i', 'start_price', 'end_price', 'complete', 'status',
                    'actual_range', 'availability', 'evidence_sha256')})
    for p in (snapshot.get('pattern_analysis') or {}).get('patterns', []):
        # Use source pattern identity, not a current-validity state digest.
        validity = p.get('current_validity') or {}
        put('pattern', [p['id']],
            {'pattern': p['pattern'], 'side': p['side'], 'level': p['level'], 'status': p['status'],
             'point': p['point'], 'known_at': p.get('known_at'), 'missing': p.get('missing'),
             'current_validity': {k: v for k, v in validity.items()
                                  if k not in ('evaluated_raw_i', 'as_of', 'as_of_raw_i')}})
    for row in (snapshot.get('pattern_analysis') or {}).get('divergences',[]):
        force=row['force'];measured=force['original_definition_measurement']
        put('divergence',[row['id']],
            {'divergence_kind':row['kind'],'level':row['level'],'center_key':row['center_key'],
             'direction':row['direction'],'compared_movement_ids':row['compared_movement_ids'],
             'status':row['status'],'structural_gates':row['structural_gates'],
             'known_at':row['known_at'],
             'force':{'closed_MA_weakening_observed':force['closed_MA_weakening_observed'],
                      'auxiliary_weakening_observed':force['auxiliary_weakening_observed'],
                      'MA_areas_exact':measured.get('areas_exact'),
                      'MA_known_at':measured.get('known_at'),
                      'MA_missing':measured.get('missing'),
                      'strict_force_proof':False},
             'strict_divergence_certificate':False})
    return facts


class EngineSession:
    """One in-memory input context; no accounts, storage, providers or network."""
    def __init__(self):
        self.primary = IncrementalPrimary()
        self.base = IncrementalPrimary()
        self.primary_segments = SegmentSession()
        self.base_segments = SegmentSession()
        self.decomposition = DecompositionSession()
        self.indicators = IndicatorSession()
        self.ledger = ObservationLedger()
        self.context_id = None
        self.last_as_of = None
        self.last_profile = None
        self.last_input_sha256 = None
        self.generation = 0

    def _reset(self, context_id):
        self.primary = IncrementalPrimary()
        self.base = IncrementalPrimary()
        self.primary_segments = SegmentSession()
        self.base_segments = SegmentSession()
        self.decomposition = DecompositionSession()
        self.indicators = IndicatorSession()
        self.ledger = ObservationLedger(context_id)
        self.context_id = context_id
        self.last_as_of = None
        self.last_profile = None
        self.last_input_sha256 = None
        self.generation += 1

    def observe(self, payload):
        from product_adapter import _snapshot, aware
        from engine_profile import profile_for
        if not isinstance(payload.get('bars'), list) or not payload['bars']:
            return _snapshot(payload)  # The shared input validator rejects it.
        profile = profile_for(payload)
        # A price revision in the same window remains observable as a revision.
        # A new source origin or a rewind starts a declared new observation run.
        base = payload.get('base_context')
        if base is None and payload['meta']['timeframe']=='30m':base=payload
        base_rows = (base or {}).get('bars') or []
        proposed = _hash([profile['profile_fingerprint'], payload['bars'][0]['timestamp'],
                          base_rows[0].get('timestamp') if base_rows else None])
        rewind = self.last_as_of is not None and aware(payload['as_of']) < aware(self.last_as_of)
        reset_reason = ('input_context_changed' if proposed != self.context_id else
                        'observation_rewind' if rewind else None)
        # Keep the prior successful ledger until the whole proposed snapshot is
        # validated.  A failed computation may discard caches, never facts.
        if reset_reason:
            primary, basis = IncrementalPrimary(), IncrementalPrimary()
            primary_segments,base_segments=SegmentSession(),SegmentSession()
            decomposition=DecompositionSession()
            indicators=IndicatorSession()
        else:
            primary, basis = self.primary, self.base
            primary_segments,base_segments=self.primary_segments,self.base_segments
            decomposition=self.decomposition
            indicators=self.indicators
        operations = []

        def segments_compute(session,source):
            def compute(strokes,*,stroke_ranges=None):
                value=session.sync(strokes,stroke_ranges=stroke_ranges)
                operations.append({'stage':'segments','source':source,
                                   'operation':value['operation'],'work':value['work']})
                return value['analysis']
            return compute

        def primary_compute(raw):
            operations.append({'stage': 'primary', **primary.sync(raw)})
            return primary_structure(raw, _prepared=primary.prepared(detach=False),
                                     _segment_provider=segments_compute(primary_segments,'primary'))

        def minimum_provider(raw, clock):
            if len(raw) == len(primary.keys) and all(raw_key(b) == key for b, key in zip(raw, primary.keys)):
                state = primary
                operations.append({'stage': 'minimum_atoms', 'operation': 'reuse_same_raw_primary'})
            else:
                state = basis
                operations.append({'stage': 'base30m', **state.sync(raw)})
            segment_state=primary_segments if state is primary else base_segments
            return build_minimum_segments(raw, clock, _prepared=state.prepared(detach=False),
                _segment_provider=segments_compute(segment_state,'primary' if state is primary else 'base30m'))

        def decompose_compute(primitives,**context):
            value=decomposition.sync(primitives,**context)
            operations.append({'stage':'recursive_decomposition','operation':value['operation'],
                               'work':value['work']})
            return value['graph']

        def pattern_compute(graph,raw,**context):
            indicators.begin_observation()
            result=pattern_analysis(graph,raw,_indicator_session=indicators,**context)
            operations.extend(indicators.operations())
            return result

        try:
            snap = _snapshot(payload, _primary_compute=primary_compute, _minimum_provider=minimum_provider,
                             _decompose_provider=decompose_compute,_pattern_provider=pattern_compute)
            facts = facts_for_snapshot(snap, payload)
            ledger = ObservationLedger(proposed) if reset_reason else self.ledger
            observed = ledger.observe(facts, payload['as_of'], context_id=proposed)
        except Exception:
            # Rebuild on the next request after a partially prepared failure.
            self.primary, self.base = IncrementalPrimary(), IncrementalPrimary()
            self.primary_segments,self.base_segments=SegmentSession(),SegmentSession()
            self.decomposition=DecompositionSession()
            self.indicators=IndicatorSession()
            raise
        self.primary, self.base = primary, basis
        self.primary_segments,self.base_segments=primary_segments,base_segments
        self.decomposition=decomposition
        self.indicators=indicators
        self.ledger = ledger
        self.context_id = proposed
        self.last_as_of = payload['as_of']
        self.last_profile = deepcopy(profile)
        self.last_input_sha256 = snap['input_sha256']
        if reset_reason:
            self.generation += 1
        audit = {'schema': 'chanlun.engine-session.v1', 'context_id': proposed,
                 'generation': self.generation, 'reset_reason': reset_reason,
                 'profile_fingerprint': profile['profile_fingerprint'],
                 'input_sha256': snap['input_sha256'], 'observed': observed,
                 'execution': {'operations': operations,
                    'incremental_stages': ['inclusion', 'observed_fractals', 'standard_roles',
                                          'segment_confirmed_prefix_and_active_tail',
                                          'recursive_skeleton_when_complete_atoms_unchanged',
                                          'MACD_exact_close_recurrence',
                                          'MA_prepared_evaluator_only_for_exact_input_key'],
                    'recomputed_stages': ['minimum_segment_certificates',
                                          'recursive_source_context', 'patterns', 'guards']},
                 'first_seen_meaning': 'first_seen_in_this_observation_run_not_theoretical_completion',
                 'order_authorized': False}
        return {'snapshot': snap, 'audit': audit}

    def export(self):
        return {'schema': 'chanlun.session-export.v1', 'context_id': self.context_id,
                'input_sha256': self.last_input_sha256,
                'profile': deepcopy(self.last_profile), 'ledger': self.ledger.export(),
                'scope': 'complete_current_in_memory_observation_run_only', 'order_authorized': False}

    def reset(self):
        self._reset(None)
        return {'schema': 'chanlun.engine-session-reset.v1', 'generation': self.generation, 'reset': True}


_session = None


def session_request(request):
    global _session
    if _session is None:
        _session = EngineSession()
    if request['action'] == 'session_ledger':
        return _session.export()
    if request['action'] == 'reset_session':
        return _session.reset()
    return _session.observe(request['payload'])
