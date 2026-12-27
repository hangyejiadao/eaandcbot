"""Lightweight fail-closed source/geometry guards; stdlib only.

These checks validate observable invariants, not original-theory completeness
or investment outcomes. Empty history remains explicitly non-evidentiary.
"""
import datetime as dt
import hashlib
import json
import math


def _need(value, reason):
    if not value:
        raise ValueError("runtime guard: " + reason)


def _integer(value):
    return isinstance(value, int) and not isinstance(value, bool)


def _number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def _equal(a, b):
    return _number(a) and _number(b) and math.isclose(a, b, rel_tol=1e-11, abs_tol=1e-11)


def _stamp(value):
    value = dt.datetime.fromisoformat(value.replace("Z", "+00:00"))
    _need(value.tzinfo is not None, "naive source/observation timestamp")
    return value.astimezone(dt.timezone.utc)


def _digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=False,
                                    allow_nan=False, separators=(",", ":")).encode()).hexdigest()


def _raw(raw):
    _need(isinstance(raw, list), "raw must be a list")
    stamps = []
    for b in raw:
        _need(all(_number(b.get(k)) for k in ("o", "h", "l", "c")), "nonfinite raw OHLC")
        _need(b["l"] <= min(b["o"], b["c"]) <= max(b["o"], b["c"]) <= b["h"], "invalid raw OHLC range")
        stamp = _stamp(b["date"])
        _need(not stamps or stamp > stamps[-1], "raw timestamps unordered or duplicated")
        stamps.append(stamp)
    return stamps


def _span(value, size, *, half_open=False):
    _need(isinstance(value, (list, tuple)) and len(value) == 2, "missing source span")
    a, b = value
    _need(_integer(a) and _integer(b) and 0 <= a <= b, "invalid source span indexes")
    _need(b <= size if half_open else b < size, "source span outside visible input")
    _need(not half_open or a < b, "empty primitive ownership span")
    return a, b


def _price_range(value):
    _need(isinstance(value, dict) and all(_number(value.get(k)) for k in ("low", "high")), "nonfinite actual range")
    _need(value["low"] <= value["high"], "reversed actual range")
    return value


def _union(nodes):
    return {"low": min(n["actual_range"]["low"] for n in nodes),
            "high": max(n["actual_range"]["high"] for n in nodes)}


def _same_range(actual, expected, reason):
    _price_range(actual)
    _need(_equal(actual["low"], expected["low"]) and _equal(actual["high"], expected["high"]), reason)


def _raw_range(raw, span):
    a, b = _span(span, len(raw))
    return {"low": min(x["l"] for x in raw[a:b + 1]), "high": max(x["h"] for x in raw[a:b + 1])}


def _contains(a, b):
    return a["h"] >= b["h"] and a["l"] <= b["l"] or b["h"] >= a["h"] and b["l"] <= a["l"]


def _source_groups(raw):
    """Reconcile direction-evidenced groups without importing discovery code."""
    first = next((i for i in range(1, len(raw)) if not _contains(raw[i - 1], raw[i])), None)
    if first is None:
        return [], None
    anchor = first - 1; direction = "up" if raw[first]["h"] > raw[anchor]["h"] else "down"
    groups = [{"h": raw[anchor]["h"], "l": raw[anchor]["l"], "ri0": anchor, "ri1": anchor}]
    for i in range(first, len(raw)):
        b, last = raw[i], groups[-1]
        if _contains(last, b):
            operation = max if direction == "up" else min
            last["h"] = operation(last["h"], b["h"]); last["l"] = operation(last["l"], b["l"])
            last["ri1"] = i
        else:
            direction = "up" if b["h"] > last["h"] else "down"
            groups.append({"h": b["h"], "l": b["l"], "ri0": i, "ri1": i})
    return groups, anchor


def _geometry(value, size):
    _need(isinstance(value, (list, tuple)) and len(value) == 5, "invalid polyline geometry")
    a, p, b, q, direction = value
    _need(_integer(a) and _integer(b) and 0 <= a < b < size and _number(p) and _number(q), "geometry outside source")
    _need(direction in ("up", "down") and (q > p if direction == "up" else q < p), "geometry direction/price conflict")
    return a, p, b, q, direction


def _fractal(value, groups, raw):
    i, kind, price = value["i"], value["kind"], value["price"]
    _need(_integer(i) and 1 <= i < len(groups) - 1 and kind in ("top", "bottom"), "fractal support outside observed input")
    left, center, right = groups[i - 1:i + 2]
    valid = (center["h"] > max(left["h"], right["h"]) and center["l"] > max(left["l"], right["l"])) if kind == "top" else (
        center["h"] < min(left["h"], right["h"]) and center["l"] < min(left["l"], right["l"]))
    _need(valid and _equal(price, center["h" if kind == "top" else "l"]), "fractal inequalities or wick mismatch")
    _need(_equal(value["center_high"], center["h"]) and _equal(value["center_low"], center["l"]), "fractal center range mismatch")
    _need(list(value["support"]) == [i - 1, i, i + 1], "fractal support indexes changed")
    ri = right["ri0"]; first = raw[ri]
    _need(value["support_raw_spans"] == [[left["ri0"], left["ri1"]],
          [center["ri0"], center["ri1"]], [ri, ri]], "fractal original support time mismatch")
    _need(value['initial_right_wing'] == {'raw_i': ri, 'high': first['h'], 'low': first['l']},
          'fractal first right witness differs from original source')
    initial = (center['h'] > first['h'] and center['l'] > first['l']) if kind == 'top' else (
               center['h'] < first['h'] and center['l'] < first['l'])
    _need(initial, 'fractal unavailable at its claimed first right witness')
    prefix = ri + 1
    _need(value["first_observed_raw_prefix"] == prefix <= len(raw)
          and 'first_sealed_raw_prefix' not in value, "fractal first observed prefix mismatch")
    positions = [j for j in range(center['ri0'], center['ri1'] + 1)
                 if raw[j]['h' if kind == 'top' else 'l'] == price]
    claimed = value['extremum_raw_positions']; selected = value['extremum_raw_i']
    _need(positions and isinstance(claimed, list) and all(_integer(j) for j in claimed)
          and claimed == positions, 'fractal original extremum positions missing or changed')
    _need(_integer(selected) and selected == positions[0], 'fractal endpoint must use first original extremum')
    return prefix


def _pair(a, b):
    _need(a["kind"] != b["kind"] and b["i"] - a["i"] >= 3, "stroke disjoint fractal support violated")
    _need(b['extremum_raw_i'] - a['extremum_raw_i'] - 1 >= 3,
          'stroke requires at least three original interior bars')
    top, bottom = (a, b) if a["kind"] == "top" else (b, a)
    _need(top["center_high"] > bottom["center_high"] and top["center_low"] > bottom["center_low"], "standard role center ranges unordered")


def _stroke(record, groups, raw, *, original_ranges, completed=True):
    a, p, b, q, direction = _geometry(record["geometry"], len(groups))
    start, end = record["start_fractal"], record["end_fractal"]
    _fractal(start, groups, raw); _fractal(end, groups, raw); _pair(start, end)
    spacing = record['spacing_evidence']
    _need(isinstance(spacing, dict) and _integer(spacing.get('merged_center_gap'))
          and _integer(spacing.get('interior_raw_count'))
          and isinstance(spacing.get('raw_endpoint_indices'), list)
          and all(_integer(j) for j in spacing['raw_endpoint_indices']), 'invalid stroke spacing evidence')
    _need(spacing == {'rule':'disjoint_support_and_original_gap_20070918',
          'merged_center_gap':b-a, 'raw_endpoint_indices':[start['extremum_raw_i'],end['extremum_raw_i']],
          'interior_raw_count':end['extremum_raw_i']-start['extremum_raw_i']-1,
          'extremum_tie_policy':'first_original_occurrence'}, 'stroke spacing differs from original source')
    _need((start["i"], start["price"], end["i"], end["price"]) == (a, p, b, q), "stroke and endpoint role disagree")
    _need(start["kind"] == ("bottom" if direction == "up" else "top"), "stroke role direction mismatch")
    for key, lo, hi in (("actual_range", a, b), ("complete_fractal_support_range", a - 1, b + 1)):
        r = record[key]
        _need((r["merged_start_i"], r["merged_end_i"]) == (lo, hi), "stroke actual/support merged span mismatch")
        if original_ranges:
            span = [groups[lo]["ri0"], groups[hi]["ri1"]]
            _need([r["raw_start_i"], r["raw_end_i"]] == span, "stroke actual/support original span mismatch")
            expected = _raw_range(raw, span)
        else:
            expected = {"low": min(x["l"] for x in groups[lo:hi + 1]), "high": max(x["h"] for x in groups[lo:hi + 1])}
        _same_range(r, expected, "stroke actual/support range mismatch")
    if completed:
        _need(record["status"] == "completed_standard_role", "completed stroke state mismatch")
        witness = record["completion_witness"]
        prefix = _fractal(witness, groups, raw); _pair(end, witness)
        _need(record["completed_at_raw_prefix"] == prefix and prefix > groups[b]["ri1"] + 1, "stroke confirmation prefix mismatch")
        return prefix
    _need(record["status"] == "unfinished_candidate", "pending stroke marked complete")
    return None


def _chain(children):
    for a, b in zip(children, children[1:]):
        _need(a["source_primitive_span"][1] == b["source_primitive_span"][0]
              and a["end_i"] == b["start_i"] and _equal(a["end_price"], b["start_price"]), "gapped or duplicated component chain")


def _publication_context(proof,strokes,lo,hi,at):
    """Ordinary boundaries cannot borrow an unresolved earlier gap context.

    Later77 interior compositions have an explicit completed witness; they are
    not a general exception to be asserted by a caller ready flag.
    """
    basis=proof['publication_basis'];prior=proof['earlier_gap_contexts']
    _need(isinstance(prior,list),'earlier gap contexts must be actual records')
    turns=[]
    for context in prior:
        turn=context['turn_bi'];discovered=context['discovered_at_bi'];turns.append(turn)
        _need(_integer(turn) and lo<=turn<hi and discovered==turn+1<=at,
              'earlier gap context outside its observed predecessor')
        _need(context['first_second_gap'] is True and context['first_reversal']['bi']==discovered,
              'earlier context lacks an actual gap first reversal')
        g=strokes[discovered]['geometry'];first=context['first_reversal'];left=context['left_element']
        _need(_equal(first['hi'],max(g[1],g[3])) and _equal(first['lo'],min(g[1],g[3])),
              'earlier gap first reversal price differs from actual stroke')
        direction=strokes[lo]['geometry'][4]
        _need(left['hi']<first['lo'] if direction=='up' else left['lo']>first['hi'],
              'earlier gap context has no price gap')
        _need(context['status'] in ('pending','rejected','confirmed'),'unknown earlier boundary state')
        if context['status']=='rejected':
            decision=context['rule_decision_at_bi']
            _need(_integer(decision) and discovered<=decision<=at,'earlier gap rejection uses future evidence')
            p=strokes[decision]['geometry'][3];old=strokes[turn]['geometry'][3]
            _need(p>old if direction=='up' else p<old,'earlier gap rejected without actual strict new extreme')
    _need(turns==sorted(set(turns)),'earlier gap contexts duplicated or unordered')
    if basis=='ordinary67_71_owned_features':
        _need(not any(x['status']=='pending' for x in prior),
              'ordinary boundary bypasses earlier pending gap context')
        return
    _need(basis=='source77_completed_inner_composite'
          and proof['confirmation_case']=='lesson77_completed_inner_reversal',
          'unknown boundary publication basis')
    inner=proof['inner_completion'];piece=proof['successor_associative_context']
    _need(isinstance(inner,dict) and piece['inner_completion']==inner,
          '77 composition lacks its actual completed interior witness')
    _need(inner['proof']['segment_start_bi']==hi+2 and inner['turn']>=hi+4
          and hi+4<=inner['confirmed_at_bi']<=at,
          '77 interior movement is not inside the first-reversal context')
    _need(piece['first_break_bi']==piece['body_start_bi']==hi+1
          and piece['inner_start_bi']==hi+2 and piece['inner_end_bi']==inner['turn']
          and piece['rebound_start_bi']==inner['turn']+1
          and piece['formed_at_bi']==inner['confirmed_at_bi'],
          '77 owned first stroke/interior/rebound mapping differs from witness')
    body_end=inner['successor_end']
    if body_end is None:
        # The inner completion proves a formed opposite rebound, not that
        # rebound's own completion. Keep the last same-direction observed
        # endpoint, rather than truncating the composition at the inner turn.
        body_end=inner['confirmed_at_bi']
        if (body_end-(hi+1))%2:body_end-=1
    _need(piece['body_end_bi']==body_end<=at
          and piece['rebound_complete']==(inner['successor_end'] is not None),
          '77 composition body includes unproved rebound or future strokes')
    if inner['successor_end'] is not None:
        _need(piece['rebound_complete'] is True
              and piece['rebound_end_bi']==piece['body_end_bi']==inner['successor_end']<at,
              '77 inherited rebound completion differs from interior second sequence')


def _observed_feature_sequence(strokes, indices, direction):
    """Rebuild a published feature witness from its actual stroke geometry."""
    raw,standard=[],[]
    merge=direction
    for k in indices:
        g=strokes[k]['geometry'];hi,lo=max(g[1],g[3]),min(g[1],g[3])
        raw.append({'hi':hi,'lo':lo,'bi':k})
        peak=hi if direction=='up' else lo
        item={'hi':hi,'lo':lo,'bi':k,'source_bis':[k],'peak_bi':k,'peak_price':peak}
        if not standard:
            standard.append(item);continue
        last=standard[-1]
        if not ((last['hi']>=hi and last['lo']<=lo) or (hi>=last['hi'] and lo<=last['lo'])):
            merge='up' if hi>last['hi'] else 'down'
            standard.append(item);continue
        last['source_bis'].append(k)
        if (peak>last['peak_price'] if direction=='up' else peak<last['peak_price']):
            last['peak_price'],last['peak_bi']=peak,k
        operation=max if merge=='up' else min
        last['hi'],last['lo']=operation(last['hi'],hi),operation(last['lo'],lo)
    return {'raw':raw,'standard':standard}


def _contained_reversal_boundary(proof,strokes,lo,hi,at):
    """79's bounded inclusion case is a computed witness, never a ready flag."""
    decision=proof['rule_decision_at_bi'];first=hi+1
    _need(_integer(decision) and first+4<=decision<=at and (decision-first)%2==0,
          'contained reversal uses missing or future feature observations')
    direction=strokes[lo]['geometry'][4]
    opposite='down' if direction=='up' else 'up'
    left=_observed_feature_sequence(strokes,range(lo+1,hi,2),direction)['standard']
    right=_observed_feature_sequence(strokes,range(first,decision+1,2),direction)
    reverse=_observed_feature_sequence(strokes,range(first+1,decision,2),opposite)
    _need(bool(left) and proof['left_element']==left[-1]
          and proof['right_sequence']==right and proof['reverse_sequence']==reverse,
          'contained reversal feature witness differs from actual completed strokes')
    _need(len(right['standard'])==2 and len(right['standard'][0]['source_bis'])>1
          and right['standard'][1]['source_bis']==[decision] and len(reverse['standard'])==1,
          'contained reversal lacks one contained body and a new standard feature')
    triple=[left[-1],*right['standard']];a,b,c=triple
    _need(proof['original_fractal']==triple and proof['original_fractal_observed'] is True,
          'contained reversal original fractal detached from its feature sequence')
    _need((b['hi']>max(a['hi'],c['hi']) and b['lo']>max(a['lo'],c['lo']))
          if direction=='up' else (b['hi']<min(a['hi'],c['hi']) and b['lo']<min(a['lo'],c['lo'])),
          'contained reversal lacks strict original feature fractal inequalities')
    g=strokes[first]['geometry'];first_hi,first_lo=max(g[1],g[3]),min(g[1],g[3])
    _need(proof['first_second_gap'] is False
          and not (a['hi']<first_lo if direction=='up' else a['lo']>first_hi),
          'contained reversal cannot waive a first/second feature gap')
    _need(proof['first_reversal']=={'hi':first_hi,'lo':first_lo,'bi':first,
                                   'start_price':g[1],'end_price':g[3]}
          and proof['discovered_at_bi']==first,
          'contained reversal first stroke differs from actual boundary')
    endpoint=strokes[decision]['geometry'][3]
    _need(not (endpoint<g[3] if direction=='up' else endpoint>g[3]),
          'contained reversal must precede the ordinary first endpoint break')
    _need(all(not (strokes[k]['geometry'][3]>g[1] if direction=='up'
                   else strokes[k]['geometry'][3]<g[1]) for k in range(first+1,decision,2)),
          'contained reversal reuses an already rejected first start')
    initial=[x['geometry'] for x in strokes[first:first+3]]
    _need(max(min(x[1],x[3]) for x in initial)<=min(max(x[1],x[3]) for x in initial),
          'contained reversal first three strokes do not overlap')
    _need(proof['inner_completion'] is None and proof['successor_end_bi'] is None
          and proof['reverse_fractal'] is None and proof['reverse_fractal_observed'] is False,
          'contained reversal cannot assert an unproved completed successor')


def _segment(record, strokes, raw_count, *, records=None, record_index=None):
    lo, hi = record["start_bi"], record["end_bi"]
    _need(_integer(lo) and _integer(hi) and 0 <= lo <= hi < len(strokes), "segment components outside complete strokes")
    children = strokes[lo:hi + 1]
    if record["status"] == "confirmed":
        _need(len(children) >= 3, "segment lacks three completed strokes")
    geometry = _geometry(record["segment"], strokes[-1]["geometry"][2] + 1)
    _need(list(geometry[:2]) == list(children[0]["geometry"][:2]) and list(geometry[2:4]) == list(children[-1]["geometry"][2:4]), "segment component endpoints disagree")
    _need(geometry[4] == ("up" if geometry[3] > geometry[1] else "down") and geometry[1] != geometry[3], "segment price direction mismatch")
    _same_range(record["price_range"], _union(children), "segment actual range omits a constituent")
    if record["status"] == "confirmed":
        at = record["confirmed_at_bi"]
        _need(_integer(at) and hi < at < len(strokes), "segment confirmed without later complete-stroke witness")
        proof = record["confirmation_evidence"]
        if proof.get("basis") in ("parent_second_feature_fractal", "completed_interior_composite"):
            parent_i = proof["parent_record_index"]
            _need(records is not None and _integer(parent_i) and _integer(record_index)
                  and 0 <= parent_i < record_index, "inherited segment lacks an earlier parent record")
            parent = records[parent_i]; parent_proof = parent["confirmation_evidence"]
            _need(parent["status"] == "confirmed" and parent["end_bi"] + 1 == lo
                  and parent["confirmed_at_bi"] == at and parent_proof["successor_end_bi"] == hi,
                  "inherited segment differs from jointly completed parent witness")
            _need(proof["source_rule"] == "67.77.no_third_recursion" and proof["published_at_bi"] == at
                  and proof["rule_decision_at_bi"] == parent_proof["rule_decision_at_bi"], "inherited segment publication/rule witness mismatch")
            _need(proof["reverse_fractal"] == parent_proof["reverse_fractal"]
                  and proof["inner_completion"] == parent_proof["inner_completion"], "inherited segment feature evidence detached from parent")
            identity = proof["predecessor_identity"]
            _need(identity["previous_record_index"] == parent_i and identity["previous_confirmed_at_bi"] == at,
                  "inherited segment predecessor identity mismatch")
            if proof["basis"] == "parent_second_feature_fractal":
                feature = proof["reverse_fractal"]
                _need(parent_proof["reverse_fractal_observed"] is True and isinstance(feature, list) and len(feature) == 3,
                      "inherited second sequence has no actual reverse fractal")
                a, b, c = feature
                _need((b["hi"] > max(a["hi"], c["hi"]) and b["lo"] > max(a["lo"], c["lo"]))
                      if geometry[4] == "up" else (b["hi"] < min(a["hi"], c["hi"]) and b["lo"] < min(a["lo"], c["lo"])),
                      "inherited reverse feature fractal inequality mismatch")
                _need(all(_integer(k) and lo <= k <= at for element in feature for k in element["source_bis"]), "inherited reverse fractal uses unavailable strokes")
            else:
                inner = proof["inner_completion"]
                _need(isinstance(inner, dict) and inner["successor_end"] == hi
                      and inner["confirmed_at_bi"] <= at, "inherited interior composite has no completed successor")
            keys = ("rule_decision_at_bi",)
        else:
            _need(proof["segment_start_bi"] == lo and proof["turn_bi"] == hi and proof["status"] == "confirmed", "segment confirmation scope mismatch")
            _need(proof["observed_at_bi"] == at and proof["published_at_bi"] == at, "segment publication prefix mismatch")
            _publication_context(proof,strokes,lo,hi,at)
            if proof['confirmation_case']=='lesson79_contained_first_reversal':
                _contained_reversal_boundary(proof,strokes,lo,hi,at)
            keys = ("discovered_at_bi", "rule_decision_at_bi")
        for key in keys:
            _need(_integer(proof[key]) and hi <= proof[key] <= at, "segment uses future rule evidence")
        _need(not proof.get("original_fractal_observed") or proof.get("original_fractal") is not None, "segment falsely claims an observed original fractal")
        expected = max(x["completed_at_raw_prefix"] for x in strokes[:at + 1])
        _need(expected <= raw_count, "segment requires unavailable raw prefix")
        if "confirmed_at_raw_prefix" in record:
            _need(record["confirmed_at_raw_prefix"] == expected, "segment raw confirmation prefix mismatch")
        if "confirmed_at_raw_i" in record:
            _need(record["confirmed_at_raw_i"] == expected - 1, "primitive segment raw confirmation index mismatch")
        return expected
    _need(record["status"] == "open" and record["confirmed_at_bi"] is None, "unknown or inconsistent segment state")
    _need(record.get("confirmation_case") is None and record.get("confirmation_evidence") is None
          and record.get("confirmed_at_raw_prefix") is None and record.get("confirmed_at_raw_i") is None,
          "open candidate cannot carry a confirmation proof or clock")
    if "observed_span" in record:
        observed = record["observed_span"]
        _need(observed["start_bi"] == lo and _integer(observed["end_bi"])
              and hi <= observed["end_bi"] == len(strokes) - 1, "open observed tail span hides or adds strokes")
        _same_range(observed, _union(strokes[lo:observed["end_bi"] + 1]), "open observed tail range differs from complete strokes")
        _need(max(x["completed_at_raw_prefix"] for x in strokes[lo:]) <= raw_count,
              "open observed tail uses unavailable raw prefix")
    return None


def validate_primary(raw, structure):
    """Validate primary invariants, or raise ValueError for engineError handling."""
    try:
        _raw(raw); groups, anchor = _source_groups(raw)
        merged = structure["merged"]; context = structure["inclusion_context"]
        _need(len(merged) == len(groups), "observed inclusion groups missing or added")
        _need(context["input_raw_count"] == len(raw) and context["effective_raw_start"] == anchor, "inclusion origin/input context mismatch")
        _need(context["unclassified_initial_raw_count"] == (len(raw) if anchor is None else anchor), "unknown initial raw prefix hidden")
        for actual, expected in zip(merged, groups):
            _need(all(actual[k] == expected[k] for k in ("ri0", "ri1")), "merged original spans changed")
            _need(_equal(actual["h"], expected["h"]) and _equal(actual["l"], expected["l"]), "merged range inconsistent with original inclusion")
            _need(actual["date"] == raw[expected["ri1"]]["date"], "merged source timestamp changed")
        local = []
        for i in range(1, len(groups) - 1):
            a, b, c = groups[i - 1:i + 2]
            if b["h"] > max(a["h"], c["h"]) and b["l"] > max(a["l"], c["l"]): local.append([i, "top", b["h"]])
            if b["h"] < min(a["h"], c["h"]) and b["l"] < min(a["l"], c["l"]): local.append([i, "bottom", b["l"]])
        _need([list(x) for x in structure["fractals"]] == local, "local fractal inventory differs from raw source")
        roles = structure["stroke_role_evidence"]; strokes = structure["stroke_records"]
        _need([list(x) for x in structure["strokes"]] == [list(r["geometry"]) for r in strokes], "stroke presentation differs from completed records")
        _need(roles["completed_strokes"] == strokes, "stroke role evidence differs from records")
        pending = roles["current_candidate"]
        _need(len(pending) <= 1 and [list(x) for x in structure["pending_strokes"]] == [list(r["geometry"]) for r in pending], "pending stroke inventory mismatch")
        previous = None
        for index, r in enumerate(strokes + pending):
            _stroke(r, groups, raw, original_ranges=True, completed=index < len(strokes))
            if previous is not None:
                _need(list(previous[2:4]) == list(r["geometry"][:2]) and previous[4] != r["geometry"][4], "stroke chain disconnected")
            previous = r["geometry"]
        points = roles["standard_endpoints"]
        _need([[x["i"], x["kind"], x["price"]] for x in roles["local_fractals"]] == local, "local role evidence inventory mismatch")
        for f in roles["local_fractals"]: _fractal(f, groups, raw)
        if strokes or pending:
            first=(strokes or pending)[0];start,end=first['start_fractal'],first['end_fractal']
            # Independent source condition for the initial, still revisable
            # pair in lesson69. This is deliberately NOT a global stroke box
            # or permission to retract a previously completed role.
            for f in roles['local_fractals']:
                if not (start['i']<f['i']<end['i'] and f['kind']==start['kind']):continue
                more=f['price']>start['price'] if f['kind']=='top' else f['price']<start['price']
                if not more:continue
                try:_pair(f,end)
                except ValueError:continue
                raise ValueError('initial stroke ignores a more extreme admissible starting fractal')
        _need(not local or bool(points), "observed fractals silently cleared into empty roles")
        _need(len(points) == len(strokes) + 2 if pending else len(points) <= 1 and not strokes, "standard endpoint count mismatch")
        for f in points: _fractal(f, groups, raw)
        for a, b in zip(points, points[1:]): _pair(a, b)
        if pending:
            expected = [(points[i]["i"], points[i]["price"], points[i + 1]["i"], points[i + 1]["price"])
                        for i in range(len(points) - 1)]
            _need(expected == [tuple(r["geometry"][:4]) for r in strokes + pending], "standard endpoint roles disconnected from strokes")
        records = structure["segment_records"]
        for index, r in enumerate(records):
            _segment(r, strokes, len(raw), records=records, record_index=index)
            g=pending[0]['geometry'] if pending else None;old=r['segment']
            needs_preview=(r['status']=='open' and g is not None and g[4]==old[4] and g[2]>old[2]
                           and (g[3]>old[3] if g[4]=='up' else g[3]<old[3]))
            _need(('preview_geometry' in r)==needs_preview,'open segment omits its available candidate endpoint')
            if 'preview_geometry' in r:
                _need(r['status']=='open' and len(pending)==1,'only an open segment may preview a pending stroke')
                g=pending[0]['geometry'];old=r['segment'];preview=r['preview_geometry'];proof=r['preview_evidence']
                _need(g[4]==old[4] and g[2]>old[2] and (g[3]>old[3] if g[4]=='up' else g[3]<old[3]),
                      'pending stroke is not a same-direction open extension')
                _need(list(preview)==[old[0],old[1],g[2],g[3],old[4]],'open preview detached from actual unfinished role')
                _need(proof['basis']=='unfinished_standard_stroke_endpoint_not_a_confirmation'
                      and proof['pending_stroke_i']==len(strokes) and list(proof['geometry'])==list(g)
                      and proof['center_component_eligible'] is False,'open preview cannot enter completed center atoms')
                _need(proof['required_raw_prefix']==pending[0]['end_fractal']['first_observed_raw_prefix']<=len(raw),
                      'open preview uses unavailable source endpoint')
        _need(structure["confirmed_segments"] == [r for r in records if r["status"] == "confirmed"], "confirmed segment inventory mismatch")
        coverage = structure["segment_coverage"]
        _need(coverage["input_stroke_count"] == len(strokes), "segment coverage input count mismatch")
        assigned = [i for r in records for i in range(r["start_bi"], r["end_bi"] + 1)]
        assigned += coverage["unassigned_prefix_bis"] + coverage["unassigned_tail_bis"]
        _need(sorted(assigned) == list(range(len(strokes))), "segment ownership hides or duplicates complete strokes")
        sc = structure["stroke_coverage"]
        _need(sc["complete_count"] == len(strokes) and sc["candidate_count"] == len(pending), "stroke coverage count mismatch")
        _need(sc["unsealed_tail_raw_span"] == ([groups[-1]["ri0"], groups[-1]["ri1"]] if groups else None), "unsealed raw tail omitted")
        present = bool(local or strokes or records)
        return {"status": "validated_nonempty" if present else "no_observed_structure", "nonempty": present,
                "has_completed_structure": bool(strokes or structure["confirmed_segments"]),
                "counts": {"raw": len(raw), "merged": len(merged), "fractals": len(local),
                           "completed_strokes": len(strokes), "pending_strokes": len(pending),
                           "confirmed_segments": len(structure["confirmed_segments"])},
                "scope": "source_geometry_and_prefix_invariants_not_original_completeness", "order_authorized": False}
    except (KeyError, TypeError, IndexError, AttributeError, OverflowError, RecursionError) as exc:
        raise ValueError("runtime guard: malformed primary evidence: " + type(exc).__name__) from exc


def _orientation(node):
    return node.get("trend_direction") or node.get("formation_orientation") or node.get("orientation")


def _normalized(children, orientation):
    a, b, c = children[:3]; ar, br, cr = (x["actual_range"] for x in (a, b, c))
    if orientation == "up":
        seed = ar["high"] == br["high"] and br["low"] == cr["low"]
    elif orientation == "down":
        seed = ar["low"] == br["low"] and br["high"] == cr["high"]
    else: return False
    if not (seed and _orientation(a) == _orientation(c) == orientation and _orientation(b) != orientation): return False
    for left, right in zip(children, children[1:]):
        directions = (_orientation(left), _orientation(right))
        if directions == ("up", "down"): key = "high"
        elif directions == ("down", "up"): key = "low"
        else: return False
        if not left["actual_range"][key] == right["actual_range"][key] == left["end_price"] == right["start_price"]: return False
    return True


def _selected_publications(graph,nodes,clock):
    """Check causal cursor/child dependencies without changing intrinsic facts."""
    if 'selected_publications' not in graph and 'availability_semantics' not in graph:
        return 0,False
    table=graph['selected_publications'];semantics=graph['availability_semantics']
    _need(isinstance(table,dict) and semantics['schema']=='chanlun.selected-publication.v1',
          'selected publication ledger contract missing')
    _need(semantics['center_seed']=='dependency_lower_bound_not_product_first_visibility',
          'center seed dependency bound mislabeled as exact first visibility')
    completed={};predecessors={};centers={}
    for layer in graph['levels']:
        previous=None
        for node in layer['units']:
            if node.get('complete') is not True:continue
            completed[node['id']]=node;predecessors[node['id']]=previous;previous=node['id']
        for key in ('centers','natural_centers'):
            centers.update({c['id']:c for c in layer.get(key,[])})
    centers.update({p['center_id']:nodes[p['center_id']] for p in graph['promotion_certificates']})
    _need(set(table)==set(completed)|set(centers),'selected publication inventory differs from actual chosen view')
    for ident,row in table.items():
        node=nodes[ident]
        _need(row['evidence_sha256']==_digest({k:v for k,v in row.items() if k!='evidence_sha256'}),
              'selected publication receipt checksum changed')
        children=[nodes[k] for k in row['witness_child_ids']]
        _need(children and all(c.get('complete') is True and c['level']==node['level']-1 for c in children),
              'selected publication requires actual complete lower-level witnesses')
        _chain(children)
        support=[k for k in row['witness_child_ids'] if k in completed]
        _need(row['supporting_publication_ids']==support,'selected child publication support omitted or forged')
        actual=clock(row['availability'])
        previous=row['preceding_selected_id']
        needed=[clock(table[k]['availability']) if k in completed else clock(nodes[k]['availability'])
                for k in row['witness_child_ids']]
        if previous is not None:
            boundary=node['source_primitive_span'][0] if ident in completed else children[0]['source_primitive_span'][0]
            _need(previous in completed and completed[previous]['source_primitive_span'][1]<=boundary,
                  'selected publication cursor predecessor crosses or follows its witness')
            needed.append(clock(table[previous]['availability']))
        if ident in completed:
            _need(row['kind']=='completed_movement' and row['certainty']=='exact_selected_partition_publication'
                  and row['preceding_selected_id']==predecessors[ident],
                  'completed type publication has no exact preceding selected partition')
            _need(row['structural_availability']==node['availability']
                  and row['selection_witness_availability']==node['completion_evidence']['availability'],
                  'selected publication rewrites intrinsic completion evidence')
            _need(set(node['child_ids']).issubset(row['witness_child_ids']),
                  'selected publication does not cover the chosen type children')
            needed+=[clock(node['availability']),clock(row['selection_witness_availability'])]
        else:
            _need(row['kind']=='center_seed' and row['certainty']=='dependency_lower_bound'
                  and row['not_product_first_visibility'] is True,
                  'center publication falsely claims an exact product observation')
            _need(row['witness_child_ids']==node['seed_child_ids']
                  and row['structural_availability']==node['formation_evidence']['availability']
                  and row['state_availability']==node['availability']
                  and row['seed_structural_key']==node['structural_key'],
                  'center seed publication conflates seed/extent/current state')
            needed.append(clock(node['formation_evidence']['availability']))
        _need(actual==max(needed),'selected publication precedes or delays its actual required dependencies')
    return len(table),True


def validate_recursive(raw, graph, *, timeframe='5m'):
    """Validate the actual raw-wrapper v5 DAG, not an unclocked readiness payload."""
    try:
        stamps = _raw(raw)
        _need(graph["schema"] == "chanlun.recursive-v5.v1" and graph["initialization"] == "lesson83_minimum_segments", "unsupported recursive schema/initializer")
        _need(graph["source_sha256"] == _digest(raw), "recursive raw source checksum changed")
        receipt = graph["observation_clock"]; semantics = receipt["timestamp_semantics"]
        _need(semantics in ("bar_open", "bar_close"), "known source close semantics required")
        times = [_stamp(x) for x in receipt["watermarks"]]
        _need(len(times) == len(raw), "observation clock length differs from raw")
        period=graph['minimum_resolution'];durations={'5m':5,'30m':30,'60m':60,'1d':0,'1w':0}
        _need(period==timeframe,'recursive source period differs from the requested input')
        _need(period in durations and (period not in ('1d','1w') or semantics=='bar_close'),'unsupported chart source clock')
        for i, value in enumerate(times):
            _need((not i or value >= times[i - 1]) and value >= stamps[i] + dt.timedelta(minutes=durations[period] if semantics == "bar_open" else 0), "observation before source close or prior watermark")
        batch_end = {value: i + 1 for i, value in enumerate(times)}
        def clock(value, lower=0):
            i = value["required_raw_i"]
            _need(_integer(i) and lower <= i < len(raw), "availability before required raw evidence")
            _need(_integer(value["complete_prefix_count"]) and value["complete_prefix_count"] == batch_end[times[i]], "availability splits complete observation batch")
            _need(_stamp(value["observed_at"]) == times[i], "availability differs from actual source watermark")
            return i
        def max_clock(nodes):
            return max(clock(n["availability"]) for n in nodes)
        nodes = graph["dag_nodes"]; primitives = graph["base_primitives"]
        _need(isinstance(nodes, dict) and isinstance(primitives, list), "DAG and primitive inventory required")
        ids = [p["id"] for p in primitives]
        _need(len(ids) == len(set(ids)), "duplicate primitive identity")
        primitive_ids = set(ids)
        references = {}
        for ident, node in nodes.items():
            _need(node["id"] == ident and node["evidence_sha256"] == _digest({k: v for k, v in node.items() if k != "evidence_sha256"}), "DAG proof checksum or identity changed")
            refs = []
            for key in ("child_ids", "seed_child_ids", "z_child_ids", "owned_center_ids", "head_connector_ids", "tail_connector_ids"):
                values = node.get(key, [])
                _need(len(values) == len(set(values)), "duplicated DAG reference")
                refs.extend(values)
            proof = node.get("completion_evidence", {})
            refs.extend(proof.get("witness_child_ids", [])); refs.extend(proof.get("source_lower_connector_ids", []))
            refs.extend([proof[k] for k in ("blocking_center_id", "source_type_id") if proof.get(k)])
            witness=node.get("extent_evidence", {}).get("return_witness_id")
            if witness: refs.append(witness)
            for key in ("break_evidence", "closed_break_evidence"):
                proof = node.get(key, {}); refs.extend(proof.get("departure_ids", []))
                if proof.get("return_child_id"): refs.append(proof["return_child_id"])
            _need(all(k in nodes for k in refs), "dangling DAG reference")
            references[ident] = set(refs)
        visited = set(); active = set()
        def visit(ident):
            if ident in visited: return
            _need(ident not in active, "cyclic DAG reference")
            active.add(ident)
            for child in references[ident]: visit(child)
            active.remove(ident); visited.add(ident)
        for ident in nodes: visit(ident)
        groups, _ = _source_groups(raw)
        source = graph["source_strokes"]
        _need(isinstance(source, dict), "source stroke map required")
        strokes = sorted(source.values(), key=lambda s: (s["geometry"][0], s["geometry"][2]))
        stroke_position = {s["id"]: i for i, s in enumerate(strokes)}
        for i, s in enumerate(strokes):
            _need(s["id"] in source and source[s["id"]] == s, "source stroke identity mismatch")
            _need(s["evidence_sha256"] == _digest({k: v for k, v in s.items() if k != "evidence_sha256"}), "source stroke proof checksum changed")
            prefix = _stroke(s["standard_role_evidence"], groups, raw, original_ranges=False)
            _need(list(s["geometry"]) == list(s["standard_role_evidence"]["geometry"]), "source stroke geometry differs from role proof")
            ga, gp, gb, gq, gd = s["geometry"]
            _need(s["source_raw_span"] == [groups[ga]["ri0"], groups[gb]["ri1"]], "source stroke original time span differs from its geometry")
            _same_range(s["actual_range"], _raw_range(raw, s["source_raw_span"]), "source stroke omits original range")
            _need(clock(s["availability"], s["end_i"]) == prefix - 1, "source stroke completion clock mismatch")
            for end, side in (("start", "l" if s["geometry"][4] == "up" else "h"), ("end", "h" if s["geometry"][4] == "up" else "l")):
                index = s[end + "_i"]; _need(_integer(index) and 0 <= index < len(raw), "source stroke wick index outside raw")
                _need(index == s['standard_role_evidence'][end + '_fractal']['extremum_raw_i'],
                      'source stroke endpoint differs from selected original extremum')
                _need(_equal(raw[index][side], s[end + "_price"]), "source stroke endpoint not original wick")
                a, b = _span(s[end + "_support_raw_span"], len(raw)); _need(a <= index <= b, "source stroke wick time outside own support")
                group = groups[ga if end == "start" else gb]
                _need([a, b] == [group["ri0"], group["ri1"]] and _equal(s[end + "_price"], gp if end == "start" else gq), "source stroke endpoint support or price differs from geometry")
            if i:
                previous = strokes[i - 1]
                _need(previous["end_i"] == s["start_i"] and _equal(previous["end_price"], s["start_price"]), "source stroke chain disconnected")
        range_strokes = [{"geometry": s["geometry"], "actual_range": s["actual_range"],
                          "completed_at_raw_prefix": s["standard_role_evidence"]["completed_at_raw_prefix"]} for s in strokes]
        counts = {"primitives": 0, "centers": 0, "complete_types": 0, "active_nodes": 0}
        for index, p in enumerate(primitives):
            _need(p["id"] in nodes and p == nodes[p["id"]], "primitive differs from hashed DAG")
            _need(p["kind"] == "primitive_segment" and p["level"] == -1 and p["complete"] is True
                  and p["source_primitive_span"] == [index, index + 1], "primitive identity/level/ownership mismatch")
            if index: _chain([primitives[index - 1], p])
        for ident, node in nodes.items():
            _need(_integer(node["level"]) and node["level"] >= -1, "invalid theoretical level")
            lo, stop = _span(node["source_primitive_span"], len(ids), half_open=True)
            _span(node["source_raw_span"], len(raw)); value = _price_range(node["actual_range"])
            observed = clock(node["availability"], node.get("end_i", 0))
            children = [nodes[k] for k in node.get("child_ids", [])]
            if children:
                _chain(children)
                _need(children[0]["source_primitive_span"][0] == lo and children[-1]["source_primitive_span"][1] == stop, "child ownership does not fill parent span")
                _same_range(value, _union(children), "parent actual range differs from complete component union")
                _need(observed >= max_clock(children), "parent available before its component proofs")
                _need(node["source_raw_span"] == [children[0]["start_i"], children[-1]["end_i"]], "parent source time span differs from child endpoints")
                if "start_i" in node:
                    _need(node["start_i"] == children[0]["start_i"] and node["end_i"] == children[-1]["end_i"], "parent geometry times differ from child chain")
                if "start_price" in node:
                    _need(_equal(node["start_price"], children[0]["start_price"]) and _equal(node["end_price"], children[-1]["end_price"]), "parent geometry prices differ from child chain")
            if "start_price" in node:
                _need(value["low"] <= node["start_price"] <= value["high"] and value["low"] <= node["end_price"] <= value["high"], "actual range omits a geometry endpoint")
                _need(node["net_direction"] == ("up" if node["end_price"] > node["start_price"] else "down" if node["end_price"] < node["start_price"] else "flat"), "net direction mislabeled")
            kind = node["kind"]
            if kind == "primitive_segment":
                _need(ident in primitive_ids, "unowned primitive in DAG")
                _same_range(value, _raw_range(raw, node["source_raw_span"]), "primitive actual range omits raw prices")
                members = [source[k] for k in node["source_stroke_ids"]]
                _need(members and [stroke_position[s["id"]] for s in members] == list(range(node["source_segment_record"]["start_bi"], node["source_segment_record"]["end_bi"] + 1)), "primitive stroke ownership is gapped or duplicated")
                for end in ("start", "end"):
                    m = members[0 if end == "start" else -1]
                    _need(node[end + "_i"] == m[end + "_i"] and _equal(node[end + "_price"], m[end + "_price"]), "primitive endpoint differs from actual constituent wick")
                    a, b = _span(node[end + "_support_raw_span"], len(raw)); _need(a <= node[end + "_i"] <= b, "primitive endpoint time outside support")
                    _need(node[end + "_support_raw_span"] == m[end + "_support_raw_span"], "primitive support differs from constituent wick support")
                proof = node["source_segment_record"]
                _need(node["source_raw_span"] == [members[0]["source_raw_span"][0], members[-1]["source_raw_span"][1]], "primitive original span differs from complete strokes")
                _need(node["orientation"] == proof["segment"][4], "primitive direction differs from source segment")
                binding = [{"id": s["id"], "evidence_sha256": s["evidence_sha256"]} for s in members]
                _need(node["source_stroke_evidence"] == binding == proof["source_stroke_evidence"]
                      and proof["source_stroke_ids"] == node["source_stroke_ids"], "primitive composition detached from source stroke hashes")
                expected = _segment(proof, range_strokes, len(raw),
                                    records=[p["source_segment_record"] for p in primitives], record_index=lo)
                _need(proof["status"] == "confirmed" and expected - 1 == observed, "primitive segment is not confirmed at actual raw prefix")
                cp = node["completion_evidence"]
                _need(cp["observed_at_raw_i"] == observed and cp["complete_observation_prefix_count"] == node["availability"]["complete_prefix_count"]
                      and _stamp(cp["observed_at"]) == times[observed], "primitive completion receipt mismatch")
                counts["primitives"] += 1; continue
            _need(children, "recursive node without actual components")
            if kind == "center":
                _need(node["complete"] is False, "a center is not a completed movement type")
                seed = [nodes[k] for k in node["seed_child_ids"]]
                _need(len(seed) == 3 and len(set(node["seed_child_ids"])) == 3 and all(x["complete"] is True and x["level"] == node["level"] - 1 for x in seed), "center lacks three complete same-level seed components")
                _need(all(x["kind"] == "primitive_segment" if node["level"] == 0 else x["kind"] in ("consolidation", "uptrend", "downtrend") for x in seed), "center seed is not the licensed primitive/type hierarchy")
                _chain(seed); _need(node["seed_child_ids"] == node["child_ids"][:3], "center seed not first owned components")
                _need(all(x["complete"] is True and x["level"] == node["level"] - 1 for x in children), "center extent contains incomplete or wrong-level types")
                _need(_equal(node["zd"], max(x["actual_range"]["low"] for x in seed)) and _equal(node["zg"], min(x["actual_range"]["high"] for x in seed)) and node["zd"] <= node["zg"], "center general core is not exact three-type intersection")
                _same_range(node["full_component_range"], _union(children), "center full range omits owned components")
                formation = _orientation(seed[0]) if _orientation(seed[0]) == _orientation(seed[2]) else "mixed"
                _need(node["formation_orientation"] == formation, "center formation orientation mismatch")
                _need(node["normalization"]["applicable"] == _normalized(children, formation), "center normalization flag lacks all-owned boundary proof")
                z = [x for x in children if _orientation(x) == formation] if formation != "mixed" else []
                _need(node["z_child_ids"] == [x["id"] for x in z], "Z membership outside correct owned direction domain")
                _need((_equal(node["dd"], min(x["actual_range"]["low"] for x in z)) and _equal(node["gg"], max(x["actual_range"]["high"] for x in z))) if z else node["dd"] is None and node["gg"] is None, "Z DD/GG contaminated by non-Z prices")
                _need(clock(node["formation_evidence"]["availability"]) == max_clock(seed), "center formation clock differs from actual completed seeds")
                extent = clock(node["extent_evidence"]["availability"])
                extent_support=list(children)
                witness_id=node["extent_evidence"].get("return_witness_id")
                if witness_id:
                    witness=nodes[witness_id]
                    _need(witness["complete"] is True and witness["level"] == node["level"]-1,
                          "center return witness is incomplete or wrong-level")
                    _chain([children[-1],witness])
                    _need((children[-1]["end_price"] < node["zd"] and witness["end_price"] > node["zg"])
                          or (children[-1]["end_price"] > node["zg"] and witness["end_price"] < node["zd"]),
                          "center return witness does not cross to the opposite side")
                    _need(node["extent_evidence"].get("return_witness_evidence") ==
                          [{"id":witness_id,"evidence_sha256":witness["evidence_sha256"]}],
                          "center return witness composition mismatch")
                    extent_support.append(witness)
                _need(extent == max_clock(extent_support), "center extent clock mismatch")
                _need(node["formation_evidence"]["seed_child_ids"] == node["seed_child_ids"] and node["formation_evidence"]["seed_ranges"] == [x["actual_range"] for x in seed], "center formation proof components changed")
                expected_clock = extent
                if node["status"] == "closed":
                    proof = node["closed_break_evidence"]
                    _need(proof == node["break_evidence"], "center break evidence aliases differ")
                    departure = [nodes[k] for k in proof["departure_ids"]]; ret = nodes[proof["return_child_id"]]
                    _need(departure and all(x["complete"] is True and x["level"] == node["level"] - 1 for x in departure + [ret]), "center break uses incomplete/wrong-level types")
                    _chain(departure + [ret]); _need(departure[0]["source_primitive_span"][0] == stop, "center break skips owned departure boundary")
                    side = "up" if departure[-1]["end_price"] > node["zg"] else "down" if departure[-1]["end_price"] < node["zd"] else None
                    _need(side is not None and (ret["actual_range"]["low"] > node["zg"] if side == "up" else ret["actual_range"]["high"] < node["zd"]), "closed center return touches or reenters core")
                    expected_clock = max(extent, max_clock(departure + [ret]))
                    _need(clock(proof["availability"]) == max_clock(departure + [ret]), "center break clock mismatch")
                else: _need(node["status"] == "active", "unknown center state")
                _need(observed == expected_clock, "center common clock confuses formation/extent/complete state")
                counts["centers"] += 1; continue
            if node.get("complete") is True:
                _need(node["status"] == "complete", "completed type status mismatch")
                _need(kind in ("consolidation", "uptrend", "downtrend") and all(x["complete"] is True and x["level"] == node["level"] - 1 for x in children), "completed type has incomplete/mixed-level components")
                centers = [nodes[k] for k in node["owned_center_ids"]]
                _need(centers and all(c["kind"] == "center" and c["level"] == node["level"] and set(c["seed_child_ids"]).issubset(node["child_ids"]) for c in centers), "completed type lacks owned same-level centers")
                _need(len(centers) == 1 if kind == "consolidation" else len(centers) >= 2, "type center cardinality mismatch")
                _need(node["owned_centers"] == centers, "embedded owned centers differ from hashed DAG")
                if kind != "consolidation":
                    for left, right in zip(centers, centers[1:]):
                        if left["normalization"]["applicable"] and right["normalization"]["applicable"]:
                            valid = right["dd"] > left["gg"] if kind == "uptrend" else right["gg"] < left["dd"]
                        else:
                            valid = right["full_component_range"]["low"] > left["full_component_range"]["high"] if kind == "uptrend" else right["full_component_range"]["high"] < left["full_component_range"]["low"]
                        _need(valid, "trend centers lack a strict same-direction relation")
                proof = node["completion_evidence"]; support = list(children)
                if proof.get("blocking_center_id"):
                    blocker = nodes[proof["blocking_center_id"]]
                    _need(blocker["kind"] == "center" and blocker["status"] == "closed", "type closure lacks actual completed blocking center")
                    support.append(blocker)
                elif proof.get("witness_child_ids"):
                    witness = [nodes[k] for k in proof["witness_child_ids"]]
                    _need(len(witness) >= 9 and all(x["complete"] is True and x["level"] == node["level"] - 1 for x in witness), "reassociation closure lacks complete context")
                    _chain(witness); _need(set(node["child_ids"]).issubset(proof["witness_child_ids"]), "reassociated type outside its closure context")
                    support.extend(witness)
                elif proof.get("source_type_id"):
                    original = nodes[proof["source_type_id"]]; connectors = [nodes[k] for k in proof["source_lower_connector_ids"]]
                    _need(original["complete"] is True and original["level"] == node["level"] and all(x["complete"] is True and x["level"] < node["level"] for x in connectors), "association closure has no complete source type/connectors")
                    support += [original] + connectors
                else: _need(False, "completed type has no actual closure witness")
                _need(clock(proof["availability"]) == observed == max_clock(support), "completed type closure clock mismatch")
                counts["complete_types"] += 1
            else:
                _need(node.get("complete") is False and node["status"] == "active" and observed == max_clock(children), "active node clock or complete state mismatch")
                counts["active_nodes"] += 1
        selected = [u["id"] for layer in graph["levels"] for u in layer["units"]]
        _need(graph["selected_movement_ids"] == selected and len(selected) == len(set(selected)), "selected movement inventory mismatch")
        for layer in graph["levels"]:
            units = layer["units"]
            for u in units: _need(u == nodes[u["id"]] and u["level"] == layer["level"], "selected type aliases differ from DAG")
            if units: _chain(units)
            for key in ("centers","natural_centers"):
                for c in layer.get(key,[]):
                    _need(c == nodes[c["id"]] and c["kind"] == "center" and c['level']==layer['level'],
                          "selected center aliases differ from DAG")
            if 'natural_centers' in layer:
                observed={c['id']:c for c in layer['natural_centers']}
                partition={c['id']:c for c in layer['centers']}
                published=set()
                for event in layer['events']:
                    if event.get('event')!='natural_center_view':continue
                    view_ids=event['center_ids'];links=event['partition_center_ids']
                    _need(event['level']==layer['level'] and len(view_ids)==len(set(view_ids))
                          and set(links)==set(view_ids) and set(view_ids).issubset(observed),
                          'natural center observation inventory mismatch')
                    published.update(view_ids)
                    for ident in view_ids:
                        start,stop=observed[ident]['source_primitive_span']
                        _need(all(cid in partition and start<=partition[cid]['source_primitive_span'][0]<stop
                                  for cid in links[ident]), 'partition center is not a member of this natural observation')
                    transition=event.get('promotion')
                    if transition:
                        cert=next((c for c in graph['promotion_certificates']
                                   if c['promotion_id']==transition['promotion_id']),None)
                        _need(cert is not None and all(transition[k]==cert[k] for k in
                              ('center_id','target_level','availability','rule'))
                              and cert['target_level']==layer['level']+1,
                              'natural observation promotion differs from actual certificate')
                        lo,hi=cert['source_primitive_span']
                        _need(all(lo<=observed[ident]['source_primitive_span'][0]
                                  <observed[ident]['source_primitive_span'][1]<=hi for ident in view_ids),
                              'natural observation exceeds its promotion boundary')
                _need(published==set(observed),'natural center observation has no provenance event')
        partition = graph["history_partition"]; cursor = 0
        for item in partition:
            _need(item["node_id"] in nodes, "history references missing type")
            node = nodes[item["node_id"]]; a, b = _span(item["source_primitive_span"], len(ids), half_open=True)
            _need(a == cursor and node["source_primitive_span"] == [a, b], "history primitive ownership has hole or duplicate")
            cursor = b
        _need(cursor == len(ids) and (bool(partition) if ids else not nodes and not graph["levels"]), "history silently omits primitive tail")
        for cert in graph["promotion_certificates"]:
            center = nodes[cert["center_id"]]
            _need(cert["target_level"] == center["level"] and cert["seed_child_ids"] == center["seed_child_ids"], "promotion references different level/core seed")
            _need(cert["seed_ranges"] == [nodes[k]["actual_range"] for k in cert["seed_child_ids"]], "promotion uses child core instead of whole type range")
            _need(clock(cert["availability"]) == clock(center["formation_evidence"]["availability"]), "promotion formation clock mismatch")
        for cert in graph["absorption_certificates"]:
            owner = nodes[cert["owner_id"]]
            _need(cert["result_child_ids"] == owner["child_ids"] and all(k in owner["child_ids"] for k in cert["connector_child_ids"]), "absorbed connector ownership mismatch")
            _same_range(cert["updated_actual_range"], owner["actual_range"], "absorption range mismatch")
            if owner["complete"]:
                connectors = [nodes[k] for k in cert["connector_child_ids"]]
                has_center = any(max(x["actual_range"]["low"] for x in connectors[i:i + 3]) <=
                                 min(x["actual_range"]["high"] for x in connectors[i:i + 3]) for i in range(len(connectors) - 2))
                _need(connectors and not has_center and cert["proof_no_owner_level_center_in_connector"] is True, "absorbed connector hides an owner-level center")
        publication_count,publication_checked=_selected_publications(graph,nodes,clock)
        present = bool(ids)
        return {"status": "validated_nonempty" if present else "no_observed_structure", "nonempty": present,
                "has_centers": counts["centers"] > 0, "counts": {**counts, "raw": len(raw), "dag_nodes": len(nodes),
                "history_items": len(partition), "selected_movements": len(selected),
                "selected_publication_records":publication_count},
                "selection_publication_checked":publication_checked,
                "scope": "hashed_source_DAG_geometry_ownership_and_actual_arrival_clocks_not_original_completeness", "order_authorized": False}
    except (KeyError, TypeError, IndexError, AttributeError, OverflowError, RecursionError) as exc:
        raise ValueError("runtime guard: malformed recursive evidence: " + type(exc).__name__) from exc
