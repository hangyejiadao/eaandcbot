"""Direction-evidenced inclusion; uncertain left history is never guessed.

Lesson 65 defines an inclusion direction using a non-contained predecessor.
When the supplied origin lacks it, retain that raw prefix as unclassified and
start at the first actual non-contained raw pair. Raw indexes stay unchanged.
"""
from __future__ import annotations

import math


def _contains(a, b):
    return (a['h'] >= b['h'] and a['l'] <= b['l']
            or b['h'] >= a['h'] and b['l'] <= a['l'])


def merge_with_context(bars):
    for b in bars:
        if (any(isinstance(b[k],bool) or not isinstance(b[k],(int,float)) or not math.isfinite(b[k]) for k in ('h','l'))
                or b['l'] > b['h']):
            raise ValueError('finite ordered high/low required')
    first_pair = next((k for k in range(1,len(bars)) if not _contains(bars[k-1],bars[k])), None)
    context = {'policy':'first_observed_noncontained_raw_pair','source_lesson':65,
               'input_raw_count':len(bars),'status':'direction_pending',
               'effective_raw_start':None,'unclassified_initial_raw_count':len(bars),
               'direction_established_at_raw_index':None,'initial_direction':None,'witness':None}
    if first_pair is None:
        return {'merged':[],'context':context}
    anchor = first_pair-1
    direction = 'up' if bars[first_pair]['h'] > bars[anchor]['h'] else 'down'
    context.update(status='direction_observed',effective_raw_start=anchor,
                   unclassified_initial_raw_count=anchor,
                   direction_established_at_raw_index=first_pair,initial_direction=direction,
                   witness={'raw_indexes':[anchor,first_pair],
                            'ranges':[[bars[i]['l'],bars[i]['h']] for i in (anchor,first_pair)],
                            'noncontained':True})
    merged = [{**bars[anchor],'ri0':anchor,'ri1':anchor}]
    for ri in range(first_pair,len(bars)):
        b,last=bars[ri],merged[-1]
        if _contains(last,b):
            if direction=='up':
                last['h'],last['l']=max(last['h'],b['h']),max(last['l'],b['l'])
            else:
                last['h'],last['l']=min(last['h'],b['h']),min(last['l'],b['l'])
            last['date']=b['date'];last['c']=b.get('c');last['ri1']=ri
            left,right=last.get('v'),b.get('v')
            last['v']=None if left is None or right is None else left+right
        else:
            direction='up' if b['h']>last['h'] else 'down'
            merged.append({**b,'ri0':ri,'ri1':ri})
    return {'merged':merged,'context':context}
