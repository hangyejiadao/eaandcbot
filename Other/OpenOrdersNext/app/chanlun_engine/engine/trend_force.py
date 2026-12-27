"""A declared, finite SMA-crossing subset of lesson 15's MA-area method.

Default SMA5/10, equal bar-index spacing and linear separation interpolation
are explicit engineering conventions, not a unique author-specified algorithm.
Only observed zero/crossing bounded lobes are closed. A lobe cut by the left
input boundary or still open at the right remains provisional. No epsilon
"near kiss", MACD threshold, structure-ready flag or trading authority is used.

Arithmetic uses the exact decimal rationals Fraction(str(input_number)).
Returned floats are display values; exact numerator/denominator strings bind
the integrals. A mathematical weakening result never certifies a Chan trend,
consolidation, third point, nested divergence, or global original fidelity.
"""
from __future__ import annotations

from collections.abc import Mapping
import datetime as dt
from fractions import Fraction
import hashlib
import json
import math
import re
from types import MappingProxyType


SCHEMA = 'chanlun.ma-area-subset.v1'
SOURCE_URL = 'https://blog.sina.com.cn/s/blog_486e105c010007j8.html'
UTC = dt.timezone.utc
_ISO = re.compile(r'\d{4}-\d{2}-\d{2}[Tt ]\d{2}:\d{2}'
                  r'(?::\d{2}(?:[.,]\d{1,6})?)?(?:Z|[+-]\d{2}:\d{2})\Z')
_PREPARED_TOKEN = object()


def _digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=True,
        allow_nan=False, separators=(',', ':')).encode()).hexdigest()


def _freeze(value):
    if isinstance(value, Mapping):
        return MappingProxyType({key: _freeze(item) for key, item in value.items()})
    if isinstance(value, (list, tuple)):
        return tuple(_freeze(item) for item in value)
    return value


def _plain(value):
    if isinstance(value, Mapping):
        return {key: _plain(item) for key, item in value.items()}
    if isinstance(value, (list, tuple)):
        return [_plain(item) for item in value]
    return value


def _periods(fast, slow):
    if (type(fast) is not int or type(slow) is not int
            or not 1 <= fast < slow):
        raise ValueError('integer SMA periods must satisfy 1 <= fast < slow')


def _price(value):
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise ValueError('finite numeric closes required')
    try:
        if not math.isfinite(value):
            raise ValueError('finite numeric closes required')
        return Fraction(str(value))
    except (OverflowError, ValueError) as exc:
        raise ValueError('finite numeric closes required') from exc


def _exact(value):
    return {'numerator': str(value.numerator), 'denominator': str(value.denominator)}


def _fraction(value):
    return Fraction(int(value['numerator']), int(value['denominator']))


def _number(value):
    try:
        result = float(value)
    except OverflowError:
        return None
    return result if math.isfinite(result) else None


def _boundary(position, left, right):
    return {'position': _number(position), 'position_exact': _exact(position),
            'raw_bracket': [left, right], 'known_at_raw_i': right}


def _start(sign, index, left=None):
    return {'direction': 'up' if sign > 0 else 'down', 'left': left,
            'visible_start_i': left['raw_bracket'][0] if left else index,
            'area': Fraction(0)}


def _lobe(value, end_i, periods, right=None):
    left = value['left']
    complete = left is not None and right is not None
    position = _fraction(right['position_exact']) if right else Fraction(end_i)
    duration = position - _fraction(left['position_exact']) if left else None
    average = value['area'] / duration if duration else None
    status = ('closed' if right else 'active') if left else (
        'left_censored_closed' if right else 'left_censored_active')
    identity = [periods, value['direction'], left, value['visible_start_i']]
    return {'id': 'ma-lobe:' + _digest(identity)[:24], 'direction': value['direction'],
            'status': status, 'complete': complete,
            'left_boundary': left, 'right_boundary': right,
            'visible_start_i': value['visible_start_i'], 'visible_end_i': end_i,
            'closure_known_at_raw_i': right['known_at_raw_i'] if right else None,
            'observed_area': _number(value['area']), 'observed_area_exact': _exact(value['area']),
            'area': _number(value['area']) if complete else None,
            'area_exact': _exact(value['area']) if complete else None,
            'duration': _number(duration) if duration is not None else None,
            'duration_exact': _exact(duration) if duration is not None else None,
            'average_force': _number(average) if average is not None else None,
            'average_force_exact': _exact(average) if average is not None else None,
            'average_is_provisional': not complete,
            'strict_force_proof': False}


def measure_force(closes, *, fast_period=5, slow_period=10):
    """Return detached SMA samples, closed lobes and the provisional active lobe.

    A first nonzero separation has no observed left kiss. Its visible partial
    area is retained, but its full area and average are not manufactured.
    Exact zero plateaus have zero area and produce no artificial zero lobes.
    """
    _periods(fast_period, slow_period)
    if not isinstance(closes, (list, tuple)):
        raise ValueError('closes must be a list or tuple')
    values = [_price(x) for x in closes]
    sums = [Fraction(0)]
    for value in values:
        sums.append(sums[-1] + value)
    series, lobes = [], []
    prior = None
    current = None
    periods = [fast_period, slow_period]
    for index in range(len(values)):
        fast = ((sums[index + 1] - sums[index + 1 - fast_period]) / fast_period
                if index + 1 >= fast_period else None)
        slow = ((sums[index + 1] - sums[index + 1 - slow_period]) / slow_period
                if index + 1 >= slow_period else None)
        separation = fast - slow if slow is not None else None
        series.append({'raw_i': index, 'fast_sma': _number(fast) if fast is not None else None,
                       'slow_sma': _number(slow) if slow is not None else None,
                       'separation': _number(separation) if separation is not None else None,
                       'separation_exact': _exact(separation) if separation is not None else None})
        if separation is None:
            continue
        if prior is None:
            if separation:
                current = _start(separation, index)
        elif not prior:
            if separation:
                current = _start(separation, index, _boundary(Fraction(index - 1), index - 1, index - 1))
                current['area'] += abs(separation) / 2
        elif not separation:
            current['area'] += abs(prior) / 2
            lobes.append(_lobe(current, index, periods,
                               _boundary(Fraction(index), index, index)))
            current = None
        elif (prior > 0) == (separation > 0):
            current['area'] += (abs(prior) + abs(separation)) / 2
        else:
            width = abs(prior) / (abs(prior) + abs(separation))
            cross = _boundary(Fraction(index - 1) + width, index - 1, index)
            current['area'] += abs(prior) * width / 2
            lobes.append(_lobe(current, index, periods, cross))
            current = _start(separation, index, cross)
            current['area'] += abs(separation) * (1 - width) / 2
        prior = separation
    active = _lobe(current, len(values) - 1, periods) if current is not None else None
    all_lobes = lobes + ([active] if active else [])
    return {'schema': SCHEMA, 'source_lesson': 15, 'source_url': SOURCE_URL,
            'method': 'explicit_SMA_linear_zero_crossing_lobe_subset',
            'periods': periods, 'periods_are_declared_engineering_choices': True,
            'x_axis': 'equal_width_raw_bar_index_not_elapsed_calendar_time',
            'numeric_basis': 'exact_decimal_rationals_from_str_input',
            'interpolation': 'linear_between_fully_warmed_SMA_separations',
            'near_kiss_epsilon': None, 'close_count': len(values),
            'close_input_sha256': _digest(list(closes)),
            'warmup_required': slow_period,
            'first_fully_warmed_raw_i': slow_period - 1 if len(values) >= slow_period else None,
            'status': 'measured_subset' if len(values) >= slow_period else 'insufficient_warmup',
            'series': series, 'lobes': all_lobes,
            'closed_lobes': [x for x in lobes if x['complete']], 'active_lobe': active,
            'strict_force_proof': False, 'structural_divergence_proof': False}


def _instant(value):
    if not isinstance(value, str) or not _ISO.fullmatch(value):
        raise ValueError('aware ISO observation clock required, at most microsecond precision')
    try:
        stamp = dt.datetime.fromisoformat(value.replace('Z', '+00:00'))
        if stamp.tzinfo is None or stamp.utcoffset() is None:
            raise ValueError('timezone required')
        return stamp.astimezone(UTC)
    except (OverflowError, ValueError) as exc:
        raise ValueError('supported aware ISO observation clock required') from exc


def _visibility(count, observation_times, cutoff, as_of):
    if cutoff is None:
        cutoff = count - 1
    if type(cutoff) is not int or not -1 <= cutoff < count:
        if not (count == 0 and cutoff == -1):
            raise ValueError('as_of_raw_i outside supplied closes')
    bound = _instant(as_of) if as_of is not None else None
    if observation_times is None:
        return {'visible_count': 0 if bound is not None else cutoff + 1,
                'status': 'arrival_clock_missing' if bound is not None else 'declared_raw_prefix_only',
                'clocks': None, 'batch_ends': None}
    if (not isinstance(observation_times, (list, tuple))
            or len(observation_times) != count):
        raise ValueError('one cumulative observation time per supplied close required')
    stamps = [_instant(x) for x in observation_times]
    if any(a > b for a, b in zip(stamps, stamps[1:])):
        raise ValueError('observation_times must be cumulative nondecreasing watermarks')
    ends = [0] * count
    for index in range(count - 1, -1, -1):
        ends[index] = ends[index + 1] if index + 1 < count and stamps[index] == stamps[index + 1] else index + 1
    visible = cutoff + 1
    while visible and (ends[visible - 1] > cutoff + 1
                       or bound is not None and stamps[visible - 1] > bound):
        visible -= 1
    return {'visible_count': visible, 'status': 'whole_observation_batches',
            'clocks': [x.isoformat() for x in stamps], 'batch_ends': ends}


def _windows(value):
    if not isinstance(value, (list, tuple)) or len(value) != 2:
        raise ValueError('two geometry windows required')
    result = []
    for row in value:
        if (not isinstance(row, (list, tuple)) or len(row) != 2
                or any(type(index) is not int or index < 0 for index in row)):
            raise ValueError('windows require nonnegative integer raw endpoints')
        result.append(list(row))
    return result


def _mapping(measured, window, direction):
    lo, hi = window
    if lo >= hi:
        return {'status': 'pending', 'reason': 'empty_or_reversed_geometry_window'}
    if hi >= measured['close_count']:
        return {'status': 'pending', 'reason': 'movement_window_not_visible'}
    if measured['status'] == 'insufficient_warmup':
        return {'status': 'pending', 'reason': 'insufficient_SMA_warmup'}
    candidates = []
    overlapping = []
    for lobe in measured['lobes']:
        if lobe['direction'] != direction:
            continue
        left, right = lobe['left_boundary'], lobe['right_boundary']
        start = _fraction(left['position_exact']) if left else Fraction(lobe['visible_start_i'])
        end = _fraction(right['position_exact']) if right else Fraction(lobe['visible_end_i'])
        if end > lo and start < hi:
            overlapping.append(lobe)
            if (lobe['complete'] and left['raw_bracket'][0] >= lo
                    and right['raw_bracket'][1] <= hi):
                candidates.append(lobe)
    if len(candidates) == 1 and len(overlapping) == 1:
        return {'status': 'mapped_closed_lobe', 'lobe': candidates[0]}
    reason = ('multiple_directional_lobes_in_geometry_window' if len(overlapping) > 1
              else 'unclosed_directional_lobe' if overlapping and overlapping[0]['right_boundary'] is None
              else 'left_kiss_not_observed' if overlapping and overlapping[0]['left_boundary'] is None
              else 'geometry_window_cuts_kiss_boundary_or_has_no_unique_directional_lobe')
    return {'status': 'pending', 'reason': reason,
            'overlapping_lobe_ids': [x['id'] for x in overlapping]}


def _compare_prepared(prepared, windows, direction):
    """Compare only uniquely mapped closed same-direction lobes, conservatively.

    Geometry windows are closed integer [start_i,end_i] ranges. Both crossing
    brackets must lie inside the mapped window; no nearest-lobe matching or
    partial-area extrapolation can establish a completed comparison.
    """
    _require_prepared(prepared)
    if direction not in ('up', 'down'):
        raise ValueError('up or down comparison direction required')
    windows = _windows(windows)
    measured, visible = prepared._measurement, prepared._visibility
    mapping = [_mapping(measured, window, direction) for window in windows]
    missing = []
    if visible['status'] == 'arrival_clock_missing':
        missing.append('arrival_clock_missing_for_requested_as_of')
    if windows[0][1] > windows[1][0]:
        missing.append('comparison_geometry_windows_overlap_or_are_out_of_order')
    missing.extend(row['reason'] for row in mapping if row['status'] == 'pending')
    ready = not missing
    lobes = [row['lobe'] for row in mapping] if ready else []
    areas = [_fraction(row['area_exact']) for row in lobes]
    known = None
    if ready:
        # Closure fixes each lobe's area, but the unique mapping also requires
        # observing the rest of both windows: a later in-window crossing can
        # introduce another directional lobe and disqualify this comparison.
        required = max(hi for _, hi in windows)
        known = {'required_raw_i': required,
                 'complete_prefix_count': visible['batch_ends'][required] if visible['batch_ends'] else required + 1,
                 'observed_at': visible['clocks'][required] if visible['clocks'] else None}
    dependency_count = known['required_raw_i'] + 1 if ready else visible['visible_count']
    dependency_hash = (prepared._dependency_hashes[known['required_raw_i']] if ready
                       else measured['close_input_sha256'])
    return _plain({'schema': 'chanlun.ma-area-comparison.v1',
            'method': measured['method'], 'source_lesson': 15, 'source_url': SOURCE_URL,
            'periods': list(prepared._periods), 'direction': direction,
            'windows_inclusive': windows,
            'mapping_policy': 'unique_fully_closed_directional_lobe_and_both_crossing_brackets_inside_geometry_window',
            'status': 'mathematically_comparable_subset' if ready else 'pending',
            'available': ready, 'missing': list(dict.fromkeys(missing)), 'mapping': mapping,
            'visible_raw_prefix_count': visible['visible_count'],
            'observation_policy': visible['status'], 'known_at': known,
            'areas': [_number(x) for x in areas] if ready else None,
            'areas_exact': [_exact(x) for x in areas] if ready else None,
            'area_ratio': _number(areas[1] / areas[0]) if ready and areas[0] else None,
            'mathematical_weakening': areas[1] < areas[0] if ready else None,
            'strict_force_proof': False, 'structural_divergence_proof': False,
            'proof_scope': 'declared_SMA_crossing_area_subset_not_original_divergence_certificate',
            'close_input_sha256': dependency_hash,
            'measurement_dependency_prefix_count': dependency_count,
            'dependency_hash_convention': ('sha256_newline_delimited_JSON_closes_raw0_through_comparison_geometry_end'
                                           if ready else 'sha256_JSON_array_of_evaluated_visible_closes'),
            'near_kiss_epsilon': None, 'order_authorized': False})


def _window_observation(prepared, windows, direction):
    """Observe all directional SMA area inside fixed geometry windows.

    This is deliberately separate from the single crossing-bounded lesson15
    subset. Multiple lobes and cut boundaries are retained, not guessed into
    one author's 'kiss'. Average is per raw bar, not calendar time; it is an
    observation, never an extrapolated final area or a divergence certificate.
    """
    measured, visible = prepared._measurement, prepared._visibility
    missing=[]; parts=[]
    comparison_end=max(hi for _,hi in windows)
    for lo,hi in windows:
        if lo>=hi or hi>=visible['visible_count']:
            missing.append('movement_window_not_visible');continue
        series=measured['series']
        if series[lo]['separation_exact'] is None:
            missing.append('insufficient_SMA_warmup');continue
        area=prepared._integrals[direction][hi]-prepared._integrals[direction][lo]
        duration=Fraction(hi-lo)
        overlapping=[]
        for lobe in measured['lobes']:
            if lobe['direction']!=direction:continue
            left,right=lobe['left_boundary'],lobe['right_boundary']
            start=_fraction(left['position_exact']) if left else Fraction(lobe['visible_start_i'])
            end=_fraction(right['position_exact']) if right else Fraction(lobe['visible_end_i'])
            if end>lo and start<hi:
                # The receipt below is known at the comparison's final raw
                # endpoint. A later suffix may close this lobe in the current
                # snapshot, but cannot backdate that fact into this receipt.
                complete=bool(lobe['complete'] and right['known_at_raw_i']<=comparison_end)
                overlapping.append({'id':lobe['id'],'complete':complete,
                    'cut_by_geometry':not(left and right and start>=lo and end<=hi)})
        end=abs(_fraction(series[hi]['separation_exact']))
        prior=abs(_fraction(series[hi-1]['separation_exact']))
        parts.append({'area':_number(area),'area_exact':_exact(area),
            'duration_raw_bars':hi-lo,'average_force':_number(area/duration),
            'average_force_exact':_exact(area/duration),'directional_lobes':overlapping,
            'boundary_cut':any(x['cut_by_geometry'] for x in overlapping),
            'end_separation':_number(end),'prior_separation':_number(prior),
            'distance_shortening_observed':end<prior})
    if visible['status']=='arrival_clock_missing':missing.append('arrival_clock_missing_for_requested_as_of')
    if windows[0][1]>windows[1][0]:missing.append('comparison_geometry_windows_overlap_or_are_out_of_order')
    ready=not missing and len(parts)==2
    areas=[x['area'] for x in parts] if ready else None
    exact=[_fraction(x['area_exact']) for x in parts] if ready else []
    required=max(x[1] for x in windows) if ready else None
    known=({'required_raw_i':required,'complete_prefix_count':visible['batch_ends'][required] if visible['batch_ends'] else required+1,
            'observed_at':visible['clocks'][required] if visible['clocks'] else None} if ready else None)
    return {'schema':'chanlun.ma-window-observation.v1','method':'directional_SMA_linear_area_inside_fixed_geometry',
        'periods':list(prepared._periods),'direction':direction,'windows_inclusive':windows,
        'available':ready,'comparable':bool(ready and exact[0]>0),'missing':list(dict.fromkeys(missing)),
        'areas':areas,'averages':[x['average_force'] for x in parts] if ready else None,
        'mathematical_weakening':exact[1]<exact[0] if ready and exact[0]>0 else None,
        'average_weakening':(_fraction(parts[1]['average_force_exact'])<_fraction(parts[0]['average_force_exact'])) if ready and exact[0]>0 else None,
        'parts':parts,'known_at':known,'x_axis':'raw_bar_index',
        'original_kiss_boundaries_verified':False,'strict_force_proof':False,
        'scope':'auxiliary_fixed_geometry_observation_not_original_closed_kiss_or_final_force'}


def _require_prepared(value):
    if type(value) is not _PreparedForce or value._token is not _PREPARED_TOKEN:
        raise ValueError('opaque in-process prepared force evaluation required')


class _PreparedForce:
    """Immutable in-process cache; JSON/ready dictionaries are not capabilities.

    Methods take only windows/named movements. Price, period and clock inputs
    cannot be substituted while reusing the object. Construct a new evaluation
    after a source revision, cutoff/clock change or period change. No cache
    object is accepted from JSON, and it is not a cryptographic trust boundary
    against arbitrary code already executing inside this Python process.
    """
    __slots__ = ('_measurement', '_visibility', '_dependency_hashes', '_periods', '_token', '_integrals')

    def __init__(self, token=None, *, measured=None, visible=None, dependencies=None, periods=None):
        if token is not _PREPARED_TOKEN:
            raise ValueError('use prepare_force() to construct an evaluation')
        # Keep only immutable comparison facts, not the full per-bar series.
        compact = {key: measured[key] for key in
                   ('method', 'status', 'close_count', 'close_input_sha256', 'lobes', 'series')}
        integrals={'up':[Fraction(0)],'down':[Fraction(0)]}
        for previous,current in zip(measured['series'],measured['series'][1:]):
            a,b=previous['separation_exact'],current['separation_exact']
            for name,sign in (('up',1),('down',-1)):
                area=Fraction(0)
                if a is not None and b is not None:
                    x,y=sign*_fraction(a),sign*_fraction(b)
                    if x>=0 and y>=0:area=(x+y)/2
                    elif x>0:area=x*x/(2*(x-y))
                    elif y>0:area=y*y/(2*(y-x))
                integrals[name].append(integrals[name][-1]+area)
        object.__setattr__(self, '_integrals', _freeze(integrals))
        object.__setattr__(self, '_measurement', _freeze(compact))
        object.__setattr__(self, '_visibility', _freeze(visible))
        object.__setattr__(self, '_dependency_hashes', _freeze(dependencies))
        object.__setattr__(self, '_periods', tuple(periods))
        object.__setattr__(self, '_token', token)

    def __setattr__(self, name, value):
        raise AttributeError('prepared force evaluations are read-only')

    def compare_windows(self, windows, direction):
        return _compare_prepared(self, windows, direction)

    def compare_movements(self, a, c, direction):
        _require_prepared(self)
        return _compare_movements_prepared(self, a, c, direction)


def prepare_force(closes, *, fast_period=5, slow_period=10, observation_times=None,
                  as_of_raw_i=None, as_of=None):
    """Compute one immutable visible-prefix evaluation for many comparisons.

    The object owns its copied arithmetic and normalized clock facts. Mutating
    the original inputs cannot change it. Use its methods without supplying a
    second raw sequence, so reuse cannot silently borrow a different source.
    Closed comparisons hash through the last geometry endpoint, including the
    postclosure prices needed to establish unique mapping. Unrelated later
    prices do not change that hash.
    """
    _periods(fast_period, slow_period)
    if not isinstance(closes, (list, tuple)):
        raise ValueError('closes must be a list or tuple')
    visible = _visibility(len(closes), observation_times, as_of_raw_i, as_of)
    used = list(closes[:visible['visible_count']])
    measured = measure_force(used, fast_period=fast_period, slow_period=slow_period)
    dependencies = {}
    hasher = hashlib.sha256()
    for index, value in enumerate(used):
        hasher.update(json.dumps(value, ensure_ascii=True, allow_nan=False,
                                 separators=(',', ':')).encode())
        hasher.update(b'\n')
        dependencies[index] = hasher.copy().hexdigest()
    return _PreparedForce(_PREPARED_TOKEN, measured=measured, visible=visible,
                          dependencies=dependencies, periods=(fast_period, slow_period))


def compare_windows(closes, windows, direction, *, fast_period=5, slow_period=10,
                    observation_times=None, as_of_raw_i=None, as_of=None):
    """One-shot equivalent of prepare_force(...).compare_windows(...)."""
    evaluation = prepare_force(closes, fast_period=fast_period, slow_period=slow_period,
        observation_times=observation_times, as_of_raw_i=as_of_raw_i, as_of=as_of)
    return evaluation.compare_windows(windows, direction)


def _compare_movements_prepared(evaluation, a, c, direction):
    """Bind arithmetic to named structure windows without authenticating a DAG.

    The declared level relation is reported rather than silently requiring b
    and c to have identical levels: lesson 37 permits b below c's sublevel.
    The caller must independently establish the relevant structural contract.
    """
    for node in (a, c):
        if (not isinstance(node, Mapping) or not isinstance(node.get('id'), str)
                or not node['id'] or 'start_i' not in node or 'end_i' not in node):
            raise ValueError('named movement with geometry endpoints required')
        if node.get('level') is not None and type(node['level']) is not int:
            raise ValueError('declared movement level must be an integer or None')
    result = evaluation.compare_windows([[a['start_i'], a['end_i']], [c['start_i'], c['end_i']]], direction)
    levels = [a.get('level'), c.get('level')]
    relation = ('unknown' if None in levels else 'same_declared_level' if levels[0] == levels[1]
                else 'reference_below_terminal' if levels[0] < levels[1] else 'reference_above_terminal')
    return {**result, 'window_observation':_window_observation(evaluation,[[a['start_i'],a['end_i']],[c['start_i'],c['end_i']]],direction),
            'compared_movement_ids': [a['id'], c['id']],
            'declared_movement_levels': levels, 'declared_level_relation': relation,
            'movement_completion_and_structure_verified': False,
            'structural_contract': 'caller_must_verify_trend_or_consolidation_and_lesson37_c_third_point',
            'caller_readiness_flags_used': False}


def compare_movements(a, c, direction, raw, *, fast_period=5, slow_period=10,
                      observation_times=None, as_of_raw_i=None, as_of=None):
    """One-shot bound arithmetic; structure and completeness are not certified."""
    if not isinstance(raw, (list, tuple)):
        raise ValueError('raw sequence required')
    closes = [row.get('c') if isinstance(row, Mapping) else None for row in raw]
    evaluation = prepare_force(closes, fast_period=fast_period, slow_period=slow_period,
        observation_times=observation_times, as_of_raw_i=as_of_raw_i, as_of=as_of)
    return evaluation.compare_movements(a, c, direction)
