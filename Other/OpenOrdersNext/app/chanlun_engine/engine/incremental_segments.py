"""Resume only an exact completed-stroke prefix; preserve the batch definition.

An unchanged boundary input reuses its pure result. On an exact append, the
last unconfirmed search is rebuilt against a fresh SearchContext; no positive
or negative interior memo is carried across calls. Source clocks, raw support,
pending-stroke previews and outer guards remain the caller's responsibility.
"""
from copy import deepcopy

from context_segments import segment_analysis, _input_keys, _validate_inputs


class SegmentSession:
    def __init__(self):
        self._keys=None
        self._analysis=None
        self._checkpoint=None
        self._ever_built=False
        self.work={'sync_calls':0,'batch_builds':0,'tail_resumes':0,'cache_hits':0,
                   'input_strokes_validated':0,'top_level_search_calls':0,
                   'top_level_stroke_visits':0,'completed_records_reused':0,
                   'discarded_states':0}

    def discard(self):
        """Discard speculative caller state after a later pipeline failure."""
        if self._analysis is not None:
            self.work['discarded_states']+=1
        self._keys=self._analysis=self._checkpoint=None

    def sync(self,bi,*,stroke_ranges=None):
        # Even a cache hit validates the complete current input. Validation,
        # output detachment and candidate checkpoint construction precede every
        # commit, so an exception preserves the last successful state.
        _validate_inputs(bi,stroke_ranges,None)
        keys=_input_keys(bi,stroke_ranges)
        work=dict(self.work)
        work['sync_calls']+=1
        work['input_strokes_validated']+=len(bi)
        checkpoint=self._checkpoint
        if self._analysis is not None and keys==self._keys:
            operation='unchanged'
            analysis=self._analysis
            work['cache_hits']+=1
        else:
            append=False
            if self._keys is not None:
                geometry,ranges,origin=keys
                old_geometry,old_ranges,old_origin=self._keys
                count=len(old_geometry)
                append=(len(geometry)>count and geometry[:count]==old_geometry and origin==old_origin
                        and (ranges is None)==(old_ranges is None)
                        and (ranges is None or ranges[:count]==old_ranges))
            resume=checkpoint if append and checkpoint is not None and checkpoint.seed is not None else None
            operation=('append_tail' if resume is not None else
                       'rebuild' if self._ever_built else 'bootstrap')
            captured=[]
            analysis=segment_analysis(bi,stroke_ranges=stroke_ranges,
                                      _resume=resume,_checkpoint=captured.append)
            if len(captured)!=1:
                raise ValueError('segment computation did not produce one internal checkpoint')
            checkpoint=captured[0]
            work['top_level_search_calls']+=checkpoint.search_calls
            work['top_level_stroke_visits']+=checkpoint.stroke_visits
            if resume is not None:
                work['tail_resumes']+=1
                work['completed_records_reused']+=len(resume.records)
            else:
                work['batch_builds']+=1
        output={'analysis':deepcopy(analysis),'operation':operation,'work':dict(work)}
        self._keys,self._analysis,self._checkpoint=keys,analysis,checkpoint
        self._ever_built=True
        self.work=work
        return output
