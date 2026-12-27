"""Track observed structural facts without backdating their first visibility.

Each observe call supplies the COMPLETE current mapping of stable identity to
JSON object.  An absent prior identity is withdrawn, not silently forgotten.
State hashes describe records; identities are supplied separately by the caller.
This module neither decides Chan structure validity nor certifies completion.

Clocks are timezone-aware ISO strings, compared as instants and stored in UTC.
Consecutive equal-clock/equal-state retries are idempotent.  Other observations,
including unchanged later observations and equal-clock revisions, get a new
observation_seq.  context_id is caller-defined (for example a configuration/data
fingerprint); changing an established context requires explicit reset().

Hashes use UTF-8 JSON with sorted keys, compact separators, ensure_ascii=True,
and allow_nan=False.  Each event_sha256 hashes the entire event except that field,
including previous_event_sha256; the initial predecessor is 64 zeroes.  This
provides a reproducible change chain, not a signature or proof of source truth.
No event/observation retention is silently truncated.  All public returns are
detached copies, and failed validation commits no state.
"""
from __future__ import annotations

from collections.abc import Mapping
import datetime as dt
import hashlib
import json
import math
import re


SCHEMA = 'chanlun.observation-ledger.v1'
GENESIS_SHA256 = '0' * 64
UTC = dt.timezone.utc
_ISO_CLOCK = re.compile(
    r'\d{4}-\d{2}-\d{2}[Tt ]\d{2}:\d{2}'
    r'(?::\d{2}(?:[.,]\d{1,6})?)?(?:Z|[+-]\d{2}:\d{2})\Z'
)


def _canonical(value):
    return json.dumps(value, sort_keys=True, separators=(',', ':'),
                      ensure_ascii=True, allow_nan=False)


def _digest(value):
    return hashlib.sha256(_canonical(value).encode('utf-8')).hexdigest()


def _detached(value):
    return json.loads(_canonical(value))


def _context(value):
    if value is not None and (not isinstance(value, str) or not value.strip()):
        raise ValueError('context_id must be a nonempty string or None')
    return value


def _clock(value):
    if not isinstance(value, str) or not _ISO_CLOCK.fullmatch(value):
        raise ValueError('observed_at must be a timezone-aware ISO timestamp')
    try:
        instant = dt.datetime.fromisoformat(value.replace('Z', '+00:00'))
        if instant.tzinfo is None or instant.utcoffset() is None:
            raise ValueError('timezone required')
        instant = instant.astimezone(UTC)
    except (OverflowError, ValueError) as exc:
        raise ValueError('observed_at must be a supported timezone-aware ISO timestamp') from exc
    return instant, instant.isoformat()


def _json_copy(value, stack):
    if value is None or isinstance(value, (str, bool, int)):
        return value
    if isinstance(value, float):
        if not math.isfinite(value):
            raise ValueError('facts must contain finite JSON numbers')
        return value
    if isinstance(value, (Mapping, list)):
        marker = id(value)
        if marker in stack:
            raise ValueError('facts must not contain cyclic containers')
        stack.add(marker)
        try:
            if isinstance(value, Mapping):
                result = {}
                for key, item in value.items():
                    if not isinstance(key, str):
                        raise ValueError('JSON object keys must be strings')
                    result[key] = _json_copy(item, stack)
                return result
            return [_json_copy(item, stack) for item in value]
        finally:
            stack.remove(marker)
    raise ValueError('facts must contain only JSON objects, arrays, and scalar values')


def _facts_copy(facts):
    if not isinstance(facts, Mapping):
        raise ValueError('facts must map stable string identities to JSON objects')
    result = {}
    try:
        for identity, record in facts.items():
            if not isinstance(identity, str) or not identity.strip():
                raise ValueError('fact identity must be a nonempty string')
            if not isinstance(record, Mapping):
                raise ValueError('each fact record must be a JSON object')
            result[identity] = _json_copy(record, set())
        # Encoding now also rejects unsupported numeric ranges before a commit.
        _canonical(result)
    except RecursionError as exc:
        raise ValueError('facts exceed the supported JSON nesting depth') from exc
    return result


class ObservationLedger:
    """An in-memory, single-context observation and revision ledger.

    observe returns only that call's new events plus observation metadata.
    export returns all events, observation summaries, active record wrappers and
    identity first_seen clocks.  reset deliberately clears the entire context.
    Concurrent writers must be serialized by the caller.
    """

    def __init__(self, context_id=None):
        self.reset(context_id)

    def reset(self, context_id=None):
        """Explicitly discard this context's state and start an empty ledger."""
        context_id = _context(context_id)
        self._context_id = context_id
        self._observation_seq = 0
        self._last_instant = None
        self._observed_at = None
        self._facts_sha256 = None
        self._active = {}
        self._first_seen = {}
        self._events = []
        self._observations = []
        self._event_chain_sha256 = GENESIS_SHA256
        return self.export()

    def observe(self, facts, observed_at, context_id=None):
        """Observe a complete state atomically; never infer an earlier clock."""
        context_id = _context(context_id)
        effective_context = self._context_id if context_id is None else context_id
        if (effective_context != self._context_id
                and (self._observation_seq or self._context_id is not None)):
            raise ValueError('context change requires explicit reset()')
        instant, clock = _clock(observed_at)
        if self._last_instant is not None and instant < self._last_instant:
            raise ValueError('observed_at must be nondecreasing within a context')
        current = _facts_copy(facts)
        facts_sha256 = _digest(current)
        if instant == self._last_instant and facts_sha256 == self._facts_sha256:
            return _detached({
                'schema': SCHEMA, 'context_id': self._context_id,
                'observation_seq': self._observation_seq, 'observed_at': clock,
                'facts_sha256': facts_sha256, 'active_count': len(self._active),
                'events': [], 'event_chain_sha256': self._event_chain_sha256,
                'idempotent': True,
            })

        sequence = self._observation_seq + 1
        first_seen = dict(self._first_seen)
        active = {}
        state_hashes = {identity: _digest(record) for identity, record in current.items()}
        for identity, record in current.items():
            if identity not in first_seen:
                first_seen[identity] = clock
            active[identity] = {
                'identity': identity, 'record': record,
                'state_sha256': state_hashes[identity],
                'first_seen_at': first_seen[identity], 'observed_at': clock,
            }

        events = []
        head = self._event_chain_sha256
        for identity in sorted(set(self._active) | set(current)):
            prior = self._active.get(identity)
            after = active.get(identity)
            if prior is not None and after is not None:
                if prior['state_sha256'] == after['state_sha256']:
                    continue
                kind = 'revised'
            else:
                kind = 'appeared' if after is not None else 'withdrawn'
            event = {
                'event_seq': len(self._events) + len(events) + 1,
                'observation_seq': sequence, 'context_id': effective_context,
                'type': kind, 'identity': identity,
                'before': prior['record'] if prior is not None else None,
                'after': after['record'] if after is not None else None,
                'before_state_sha256': prior['state_sha256'] if prior is not None else None,
                'after_state_sha256': after['state_sha256'] if after is not None else None,
                'first_seen_at': first_seen[identity],
                'prior_observed_at': prior['observed_at'] if prior is not None else None,
                'observed_at': clock,
                'reappeared': kind == 'appeared' and identity in self._first_seen,
                'previous_event_sha256': head,
            }
            head = _digest(event)
            event['event_sha256'] = head
            events.append(event)

        observation = {
            'observation_seq': sequence, 'observed_at': clock,
            'facts_sha256': facts_sha256, 'active_count': len(active),
            'event_count': len(events),
            'first_event_seq': events[0]['event_seq'] if events else None,
            'last_event_seq': events[-1]['event_seq'] if events else None,
            'event_chain_sha256': head,
        }
        result = _detached({
            'schema': SCHEMA, 'context_id': effective_context,
            'observation_seq': sequence, 'observed_at': clock,
            'facts_sha256': facts_sha256, 'active_count': len(active),
            'events': events, 'event_chain_sha256': head, 'idempotent': False,
        })
        # Validation, hashing and response detachment finish before any state
        # changes, so a rejected observation cannot consume a clock or sequence.
        self._context_id = effective_context
        self._observation_seq = sequence
        self._last_instant = instant
        self._observed_at = clock
        self._facts_sha256 = facts_sha256
        self._active = active
        self._first_seen = first_seen
        self._events.extend(events)
        self._observations.append(observation)
        self._event_chain_sha256 = head
        return result

    def export(self):
        """Return a detached complete snapshot of the current context."""
        return _detached({
            'schema': SCHEMA, 'context_id': self._context_id,
            'observation_seq': self._observation_seq, 'observed_at': self._observed_at,
            'facts_sha256': self._facts_sha256, 'active_count': len(self._active),
            'event_count': len(self._events),
            'event_chain_sha256': self._event_chain_sha256,
            'active': self._active, 'first_seen': self._first_seen,
            'events': self._events, 'observations': self._observations,
        })
