"""Reuse the pure recursive skeleton when complete atom certificates agree.

This is a dependency cache, not a raw-input or observation-result cache. An
unfinished raw tail, arrival cutoff, MACD and present price conditions are still
handled by the current caller. Origin and tail are output context only in the
pure decompose_primitives contract; every returned container is detached.
"""
from copy import deepcopy

from recursive_types import decompose_primitives, digest


class DecompositionSession:
    def __init__(self):
        self._key = None
        self._skeleton = None
        self.computations = 0
        self.reuses = 0

    def sync(self, primitives, *, max_level=8, origin=None, tail=None):
        # Bind the entire certificates, not just their claimed IDs/digests.
        # Forged/revised clocks and source ranges cannot alias an old result.
        key = digest({'primitives': primitives, 'max_level': max_level})
        reuse = self._skeleton is not None and key == self._key
        if reuse:
            skeleton = self._skeleton
        else:
            skeleton = decompose_primitives(primitives, max_level=max_level)
        result = deepcopy(skeleton)
        result['origin'] = deepcopy(origin)
        result['tail'] = deepcopy(tail)
        # Publish cache state only after every computation/copy succeeded.
        if reuse:
            self.reuses += 1
        else:
            self._key = key
            self._skeleton = skeleton
            self.computations += 1
        return {'graph': result,
                'operation': 'reuse_complete_atom_skeleton' if reuse else 'rebuild_complete_atom_skeleton',
                'work': {'decomposition_runs': self.computations, 'skeleton_reuses': self.reuses,
                         'complete_atoms': len(primitives),
                         'context_only_fields_refreshed': ['origin', 'tail']}}
