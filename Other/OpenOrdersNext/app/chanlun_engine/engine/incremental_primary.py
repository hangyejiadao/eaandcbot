"""Append/revise the mutable raw tail without changing the batch definitions.

Only a following non-contained group seals a merged bar. Its first original
bar can already witness the preceding local fractal. The mutable raw tail is
undoable; segment searches and recursive decomposition remain conservative.
"""
from copy import deepcopy
import math

from chanlun_inclusion import _contains, merge_with_context
from chanlun_structure import fractals as local_fractals
from standard_stroke_machine import StandardStrokeMachine


def raw_key(bar):
    # Python equality aliases bool/int, int/float and signed zero.  Reuse must
    # preserve the actual representation used by the deterministic batch path.
    return tuple((k, type(bar.get(k)).__name__, repr(bar.get(k)))
                 for k in ('date', 'o', 'h', 'l', 'c', 'v'))


class IncrementalPrimary:
    def __init__(self):
        self.raw = []
        self.keys = []
        self.groups = []
        self.direction = None
        self.anchor = None
        self.witness = None
        self.fractals = []
        self.machine = StandardStrokeMachine(self.groups, raw=self.raw)
        self.undo = None
        self.last_operation = 'empty'
        self.work = {'raw_bars_fed': 0, 'local_fractals_fed': 0,
                     'tail_rollbacks': 0, 'full_rebuilds': 0}

    def _checkpoint(self):
        m = self.machine
        return {'raw_count': len(self.raw), 'groups_count': len(self.groups),
                'last_group': deepcopy(self.groups[-1]) if self.groups else None,
                'fx_count': len(self.fractals),
                'direction': self.direction, 'anchor': self.anchor,
                'witness': deepcopy(self.witness),
                'points_count': len(m.points), 'points_tail': deepcopy(m.points[-2:]),
                'locals_count': len(m.locals), 'events_count': len(m.events),
                'completed_count': len(m.completed), 'last_i': m.last_i,
                'available_count': m.available_count, 'max_read_i': m.max_read_i,
                'first_pair_origin': deepcopy(m.first_pair_origin)}

    def _restore(self, checkpoint):
        c, m = checkpoint, self.machine
        del self.raw[c['raw_count']:]
        del self.keys[c['raw_count']:]
        del self.groups[c['groups_count']:]
        if self.groups:
            self.groups[-1] = deepcopy(c['last_group'])
        del self.fractals[c['fx_count']:]
        self.direction, self.anchor = c['direction'], c['anchor']
        self.witness = deepcopy(c['witness'])
        del m.points[c['points_count']:]
        if c['points_tail']:
            m.points[max(0, c['points_count']-2):] = deepcopy(c['points_tail'])
        del m.locals[c['locals_count']:]
        del m.events[c['events_count']:]
        del m.completed[c['completed_count']:]
        m.last_i, m.available_count = c['last_i'], c['available_count']
        m.max_read_i = c['max_read_i']
        m.first_pair_origin = deepcopy(c['first_pair_origin'])

    def _observe(self):
        self.machine.m, self.machine.raw = self.groups, self.raw
        self.machine.observe_prefix(len(self.groups))
        if len(self.groups) < 3 or len(self.groups)-2 <= self.machine.last_i:
            return
        a, b, c = self.groups[-3:]
        kind = ('top' if b['h'] > max(a['h'], c['h']) and b['l'] > max(a['l'], c['l'])
                else 'bottom' if b['h'] < min(a['h'], c['h']) and b['l'] < min(a['l'], c['l'])
                else None)
        if kind:
            f = (len(self.groups)-2, kind, b['h' if kind == 'top' else 'l'])
            self.fractals.append(f)
            self.machine.push(f, available_count=len(self.groups))
            self.work['local_fractals_fed'] += 1

    def _feed(self, value):
        if (any(isinstance(value[k], bool) or not isinstance(value[k], (int, float))
                or not math.isfinite(value[k]) for k in ('h', 'l'))
                or value['l'] > value['h']):
            raise ValueError('finite ordered high/low required')
        self.undo = self._checkpoint()
        ri = len(self.raw)
        b = deepcopy(value)
        self.raw.append(b)
        self.keys.append(raw_key(b))
        if self.direction is None:
            if ri and not _contains(self.raw[-2], b):
                self.anchor = ri-1
                first = self.raw[-2]
                self.direction = 'up' if b['h'] > first['h'] else 'down'
                self.witness = {'raw_indexes': [ri-1, ri],
                                'ranges': [[first['l'], first['h']], [b['l'], b['h']]],
                                'noncontained': True}
                self.groups = [{**first, 'ri0': ri-1, 'ri1': ri-1},
                               {**b, 'ri0': ri, 'ri1': ri}]
        else:
            last = self.groups[-1]
            if _contains(last, b):
                last = dict(last)
                fn = max if self.direction == 'up' else min
                last['h'], last['l'] = fn(last['h'], b['h']), fn(last['l'], b['l'])
                last['date'], last['c'], last['ri1'] = b['date'], b.get('c'), ri
                left, right = last.get('v'), b.get('v')
                last['v'] = None if left is None or right is None else left+right
                self.groups[-1] = last
            else:
                self.direction = 'up' if b['h'] > last['h'] else 'down'
                self.groups.append({**b, 'ri0': ri, 'ri1': ri})
        self._observe()
        self.work['raw_bars_fed'] += 1

    def _bootstrap(self, raw):
        """Cold input uses one batch prefix, then records the last raw undo.

        Keeping undo checkpoints for every bar of a first large snapshot would
        add work that can never be used: only its final raw bar is revisable.
        """
        prefix = raw[:-1]
        self.raw = deepcopy(prefix)
        self.keys = [raw_key(b) for b in prefix]
        inclusion = merge_with_context(prefix)
        self.groups = inclusion['merged']
        context = inclusion['context']
        self.anchor, self.witness = context['effective_raw_start'], context['witness']
        self.direction = (('up' if self.groups[-1]['h'] > self.groups[-2]['h'] else 'down')
                          if len(self.groups) >= 2 else None)
        self.fractals = local_fractals(self.groups, clean=False)
        self.machine = StandardStrokeMachine(self.groups, raw=self.raw)
        self.machine.observe_prefix(len(self.groups))
        for f in self.fractals:
            self.machine.push(f, available_count=len(self.groups))
        self.work['raw_bars_fed'] += len(prefix)
        self.work['local_fractals_fed'] += len(self.fractals)
        self._feed(raw[-1])

    def sync(self, raw):
        """A full checked input guards prefix reuse; no caller-ready shortcuts."""
        for bar in raw:
            if (any(isinstance(bar[k], bool) or not isinstance(bar[k], (int, float))
                    or not math.isfinite(bar[k]) for k in ('h', 'l'))
                    or bar['l'] > bar['h']):
                raise ValueError('finite ordered high/low required')
        keys = [raw_key(b) for b in raw]
        common = 0
        while common < min(len(keys), len(self.keys)) and keys[common] == self.keys[common]:
            common += 1
        before = len(self.raw)
        if common == len(self.keys) and len(keys) >= len(self.keys):
            self.last_operation = 'unchanged' if len(keys) == len(self.keys) else 'append'
            if not self.raw and len(raw) > 1:
                self._bootstrap(raw)
            else:
                for b in raw[common:]:
                    self._feed(b)
        elif (len(keys) == len(self.keys) and common == len(keys)-1 and self.undo is not None):
            self._restore(self.undo)
            self.work['tail_rollbacks'] += 1
            self._feed(raw[-1])
            self.last_operation = 'replace_last'
        else:
            old_work = dict(self.work)
            self.__init__()
            self.work = old_work
            self.work['full_rebuilds'] += 1
            if len(raw) > 1:
                self._bootstrap(raw)
            else:
                for b in raw:
                    self._feed(b)
            self.last_operation = 'rebuild'
        return {'operation': self.last_operation, 'previous_raw_count': before,
                'raw_count': len(self.raw), 'common_raw_prefix': common,
                'work': dict(self.work)}

    def prepared(self, *, detach=True):
        context = {'policy': 'first_observed_noncontained_raw_pair', 'source_lesson': 65,
                   'input_raw_count': len(self.raw),
                   'status': 'direction_observed' if self.direction else 'direction_pending',
                   'effective_raw_start': self.anchor,
                   'unclassified_initial_raw_count': self.anchor if self.direction else len(self.raw),
                   'direction_established_at_raw_index': self.anchor+1 if self.direction else None,
                   'initial_direction': ('up' if self.witness['ranges'][1][1] > self.witness['ranges'][0][1]
                                         else 'down') if self.direction else None,
                   'witness': deepcopy(self.witness)}
        value = {'inclusion': {'merged': self.groups, 'context': context},
                 'merged': self.groups, 'fractals': list(self.fractals),
                 'roles': self.machine.snapshot()}
        # Internal formatters make one output-boundary copy. Public callers get
        # a detached value; sealed cached groups are never exposed to consumers.
        return deepcopy(value) if detach else value
