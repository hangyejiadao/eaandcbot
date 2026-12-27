"""Validate the declared integrity and availability of a supplied bar sequence.

This does not select an as-of prefix, change bars, infer a trading calendar, or
assign a theoretical Chan level.  Callers choose the visible sequence first.
The optional CN check verifies observed intraday slots, not unobserved days.
"""
from __future__ import annotations

from collections.abc import Mapping
import datetime as dt
import hashlib
import json
import re


UTC = dt.timezone.utc
CN_TZ = dt.timezone(dt.timedelta(hours=8))
INTRADAY_MINUTES = {'1m': 1, '5m': 5, '15m': 15, '30m': 30, '60m': 60}
CN_SESSIONS = ((570, 690), (780, 900))
SOURCE_SCHEMA = 'chanlun.source-evidence.v1'
SOURCE_HASH_FIELDS = ('raw_source_sha256', 'revision_sha256', 'dataset_sha256', 'factor_sha256')
_SOURCE_KEYS = set(SOURCE_HASH_FIELDS) | {'schema', 'adjustment_anchor', 'observed_at'}
_SHA256 = re.compile(r'^[0-9a-fA-F]{64}$')
_SOURCE_CLOCK = re.compile(r'^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,6})?(?:Z|[+-]\d{2}:\d{2})$')


def source_evidence_receipt(meta):
    """Bind declared input vintages without treating them as configuration.

    Digests and clocks remain declarations, not provider authentication or PIT
    proof. No paths, account identifiers or arbitrary metadata are returned.
    """
    if not isinstance(meta, dict):
        raise ValueError('source metadata object required')
    source = meta.get('source_evidence')
    if source is None:
        return None
    if (not isinstance(source, dict) or set(source) - _SOURCE_KEYS
            or source.get('schema') != SOURCE_SCHEMA):
        raise ValueError('supported source_evidence object and fields required')
    declared = {'schema': SOURCE_SCHEMA}
    for field in SOURCE_HASH_FIELDS:
        value = source.get(field)
        if value is None:
            continue
        if not isinstance(value, str) or not _SHA256.fullmatch(value):
            raise ValueError('source_evidence requires a SHA256 for ' + field)
        declared[field] = value.lower()
    anchor = source.get('adjustment_anchor')
    if anchor is not None:
        if not isinstance(anchor, str) or not re.fullmatch(r'\d{4}-\d{2}-\d{2}', anchor):
            raise ValueError('source_evidence adjustment_anchor requires an ISO date only')
        try:
            declared['adjustment_anchor'] = dt.date.fromisoformat(anchor).isoformat()
        except ValueError as exc:
            raise ValueError('invalid source_evidence adjustment_anchor') from exc
    clock = source.get('observed_at')
    if clock is not None:
        if not isinstance(clock, str) or not _SOURCE_CLOCK.fullmatch(clock):
            raise ValueError('source_evidence observed_at requires an aware ISO clock')
        if clock[-1] != 'Z' and (int(clock[-5:-3]) > 23 or int(clock[-2:]) > 59):
            raise ValueError('invalid source_evidence observed_at offset')
        try:
            stamp = dt.datetime.fromisoformat(clock.replace('Z', '+00:00'))
            declared['observed_at'] = stamp.astimezone(UTC).isoformat()
        except (ValueError, OverflowError) as exc:
            raise ValueError('invalid source_evidence observed_at') from exc
    if len(declared) == 1:
        return None
    encoded = json.dumps(declared, sort_keys=True, ensure_ascii=False,
                         allow_nan=False, separators=(',', ':')).encode()
    return {'schema': SOURCE_SCHEMA, 'status': 'declared_unverified',
            'declared': declared,
            'fields': sorted(set(declared) - {'schema'}),
            'sha256': hashlib.sha256(encoded).hexdigest(),
            'scope': 'mutable_input_evidence_not_configuration_or_authentication'}


def _known_factor(meta, receipt):
    """Keep legacy explicit configuration evidence internally consistent."""
    market = meta.get('market')
    if market is not None and not isinstance(market, dict):
        raise ValueError('declared market adjustment provenance must be an object')
    values = [meta.get('factor_sha256'), (market or {}).get('factor_sha256')]
    values.append((receipt or {}).get('declared', {}).get('factor_sha256'))
    factors = []
    for value in values:
        if value is None:
            continue
        if not isinstance(value, str) or not _SHA256.fullmatch(value):
            raise ValueError('valid declared factor_sha256 required')
        factors.append(value.lower())
    if len(set(factors)) > 1:
        raise ValueError('conflicting declared factor_sha256 within source metadata')
    return factors[0] if factors else None


def input_source_receipts(payload):
    """Validate source claims and compare known chart/base adjustment bases.

    Different period packets naturally have different raw and dataset digests;
    only a known shared factor/anchor is required to agree. Missing evidence is
    retained as unknown. Revision digests do not reset an observation context.
    """
    chart_meta = payload['meta']
    chart = source_evidence_receipt(chart_meta)
    base_payload = payload.get('base_context')
    if base_payload is not None and (not isinstance(base_payload, dict)
                                     or not isinstance(base_payload.get('meta'), dict)):
        raise ValueError('source base_context metadata object required')
    base_meta = base_payload['meta'] if base_payload is not None else None
    base = source_evidence_receipt(base_meta) if base_meta is not None else None
    chart_factor = _known_factor(chart_meta, chart)
    base_factor = _known_factor(base_meta, base) if base_meta is not None else None
    if chart_factor is not None and base_factor is not None and chart_factor != base_factor:
        raise ValueError('base and chart declared adjustment provenance conflict: factor_sha256')
    left = (chart or {}).get('declared', {}).get('adjustment_anchor')
    right = (base or {}).get('declared', {}).get('adjustment_anchor')
    if left is not None and right is not None and left != right:
        raise ValueError('base and chart declared adjustment provenance conflict: adjustment_anchor')
    return {'schema': SOURCE_SCHEMA, 'chart': chart, 'base_context': base,
            'scope': 'declared_current_input_vintages_not_provider_or_historical_truth'}


def _instant(value, field, index):
    if isinstance(value, dt.datetime):
        result = value
    elif isinstance(value, str):
        try:
            result = dt.datetime.fromisoformat(value.replace('Z', '+00:00'))
        except ValueError as exc:
            raise ValueError(f'bar {index}: invalid {field} timestamp') from exc
    else:
        raise ValueError(f'bar {index}: {field} must be a timezone-aware timestamp')
    if result.tzinfo is None or result.utcoffset() is None:
        raise ValueError(f'bar {index}: {field} must be timezone-aware')
    try:
        return result.astimezone(UTC)
    except (OverflowError, ValueError) as exc:
        raise ValueError(f'bar {index}: {field} is outside the supported clock range') from exc


def _cn_start(close, minutes, index):
    try:
        start = (close - dt.timedelta(minutes=minutes)).astimezone(CN_TZ)
    except (OverflowError, ValueError) as exc:
        raise ValueError(f'bar {index}: CN session clock is outside the supported range') from exc
    minute = start.hour * 60 + start.minute
    if start.weekday()>4:
        raise ValueError(f'bar {index}: outside regular CN weekday sessions')
    session = next(((a, b) for a, b in CN_SESSIONS if a <= minute < b), None)
    if (start.second or start.microsecond or session is None
            or (minute - session[0]) % minutes or minute + minutes > session[1]):
        raise ValueError(f'bar {index}: outside declared CN session slots')
    return start


def validate_bar_sequence(bars, *, timeframe, timestamp_semantics,
                          timestamp_key='timestamp', cn_sessions=False):
    """Return a compact integrity summary or raise ValueError.

    Optional complete/gap_before fields must be actual booleans.  An explicit
    incomplete bar or gap is rejected, never skipped.  Optional completed_at
    and available_at may be absent/null; non-null values must be aware clocks.
    completed_at must equal the declared close, and EACH available_at must be
    at/after its own close before any cumulative arrival watermark is computed.

    Arrival order may be nonmonotonic.  Equal cumulative watermarks describe
    one batch; the summary never manufactures an order within that batch.
    With cn_sessions, adjacent bars on an observed date must occupy consecutive
    regular CN slots (lunch excluded).  Cross-date gaps, finite left edges and
    unobserved days do not establish a missing bar or a verified calendar.
    """
    if not isinstance(bars, (list, tuple)):
        raise ValueError('bar sequence must be a list or tuple')
    if not isinstance(timestamp_key, str) or not timestamp_key:
        raise ValueError('nonempty timestamp_key required')
    if not isinstance(cn_sessions, bool):
        raise ValueError('cn_sessions must be boolean')
    if timeframe not in (*INTRADAY_MINUTES, '1d', '1w'):
        raise ValueError('unsupported bar timeframe')
    if timestamp_semantics not in ('bar_open', 'bar_close'):
        raise ValueError('explicit timestamp semantics required')
    minutes = INTRADAY_MINUTES.get(timeframe)
    if minutes is None and timestamp_semantics != 'bar_close':
        raise ValueError('daily and weekly bars require explicit close timestamps')
    if cn_sessions and minutes is None:
        raise ValueError('CN slot validation requires an intraday timeframe')

    prior_stamp = prior_start = first_stamp = last_close = None
    watermark = None
    assumed = completed = complete_flags = gap_flags = session_edges = 0
    batches = current_batch = largest_batch = 0
    for index, bar in enumerate(bars):
        if not isinstance(bar, Mapping):
            raise ValueError(f'bar {index}: mapping required')
        for field in ('complete', 'gap_before'):
            if field in bar and not isinstance(bar[field], bool):
                raise ValueError(f'bar {index}: {field} must be boolean')
        if 'complete' in bar:
            complete_flags += 1
            if not bar['complete']:
                raise ValueError(f'bar {index}: explicit complete=False')
        if 'gap_before' in bar:
            gap_flags += 1
            if bar['gap_before']:
                raise ValueError(f'bar {index}: explicit gap_before=True')
        if timestamp_key not in bar:
            raise ValueError(f'bar {index}: missing {timestamp_key}')
        stamp = _instant(bar[timestamp_key], timestamp_key, index)
        if prior_stamp is not None and stamp <= prior_stamp:
            raise ValueError(f'bar {index}: unique increasing timestamps required')
        try:
            close = (stamp + dt.timedelta(minutes=minutes)
                     if timestamp_semantics == 'bar_open' else stamp)
        except OverflowError as exc:
            raise ValueError(f'bar {index}: declared close is outside the supported clock range') from exc
        if bar.get('completed_at') is not None:
            declared = _instant(bar['completed_at'], 'completed_at', index)
            if declared != close:
                raise ValueError(f'bar {index}: completed_at does not equal declared close')
            completed += 1
        if bar.get('available_at') is None:
            arrived = close
            assumed += 1
        else:
            arrived = _instant(bar['available_at'], 'available_at', index)
        if arrived < close:
            raise ValueError(f'bar {index}: available_at precedes declared close')

        if cn_sessions:
            start = _cn_start(close, minutes, index)
            if prior_start is not None and start.date() == prior_start.date():
                expected = prior_start + dt.timedelta(minutes=minutes)
                if expected.hour * 60 + expected.minute == CN_SESSIONS[0][1]:
                    expected = expected.replace(hour=13, minute=0)
                if start != expected:
                    raise ValueError(f'bar {index}: missing bar inside observed CN session interval')
                session_edges += 1
            prior_start = start

        if watermark is None or arrived > watermark:
            largest_batch = max(largest_batch, current_batch)
            watermark = arrived
            batches += 1
            current_batch = 1
        else:
            current_batch += 1
        if first_stamp is None:
            first_stamp = stamp
        prior_stamp, last_close = stamp, close
    largest_batch = max(largest_batch, current_batch)
    return {
        'schema': 'chanlun.bar-integrity.v1', 'status': 'valid',
        'bar_count': len(bars), 'timeframe': timeframe,
        'timestamp_semantics': timestamp_semantics, 'timestamp_key': timestamp_key,
        'first_timestamp': first_stamp.isoformat() if first_stamp else None,
        'last_timestamp': prior_stamp.isoformat() if prior_stamp else None,
        'last_close': last_close.isoformat() if last_close else None,
        'last_observation_watermark': watermark.isoformat() if watermark else None,
        'arrival_assumed_count': assumed, 'completed_at_verified_count': completed,
        'explicit_complete_flags_checked': complete_flags,
        'explicit_gap_flags_checked': gap_flags,
        'observation_batch_count': batches, 'largest_observation_batch': largest_batch,
        'last_observation_prefix_count': len(bars) if bars else 0,
        'cn_sessions_checked': cn_sessions,
        'observed_cn_adjacencies_checked': session_edges,
        'calendar_complete_proven': False,
        'finite_left_boundary_not_backfilled': True,
        'scope': 'declared_bar_integrity_not_asof_selection_or_theoretical_level',
    }
