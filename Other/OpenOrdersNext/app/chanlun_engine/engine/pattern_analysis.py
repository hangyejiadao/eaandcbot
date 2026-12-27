"""Source-linked research patterns on the v5 proof DAG; no order authority.

The DAG is the structure input, not a collection of caller readiness switches.
We recheck center seeds, completed child chains, closure witnesses and clocks.
MACD is calculated here from visible closes and remains explicitly auxiliary.
"""
from __future__ import annotations

import datetime as dt
import hashlib
import json
import math
from copy import deepcopy

SCHEMA = "chanlun.pattern-research.v1"
TYPES = {"consolidation", "uptrend", "downtrend"}
SOURCES = {
    15: ("https://blog.sina.com.cn/s/blog_486e105c010007j8.html", "trend force and running mean force definitions"),
    18: ("https://blog.sina.com.cn/s/blog_486e105c010007t8.html", "45;72-87"),
    20: ("https://blog.sina.com.cn/s/blog_486e105c010007zw.html", "48-54"),
    21: ("https://blog.sina.com.cn/s/blog_486e105c0100082x.html", "38-43"),
    24: ("https://blog.sina.com.cn/s/blog_486e105c0100087y.html", "46-52;61;71"),
    25: ("https://blog.sina.com.cn/s/blog_486e105c010008ak.html", "36-40;50-52"),
    37: ("https://blog.sina.com.cn/s/blog_486e105c01000974.html", "a+A+b+B+c; c sublevel and B third point; b may be lower"),
    43: ("https://blog.sina.com.cn/s/blog_486e105c010009mm.html", "40-57"),
    44: ("https://blog.sina.com.cn/s/blog_486e105c010009oo.html", "46-55"),
    53: ("https://blog.sina.com.cn/s/blog_486e105c01000aqw.html", "39-40;48-54"),
    54: ("urn:chanlun-compiled-2015:lesson-054", "author body spine-063: touching B remains oscillation; strict noncontact third point"),
    61: ("https://blog.sina.com.cn/s/blog_486e105c01000b9n.html", "52-54"),
    63: ("urn:chanlun-compiled-2015:lesson-063", "author body: selected observation basis and recursive structure are distinct"),
    83: ("urn:chanlun-compiled-2015:lesson-083", "author body: confirmed segments initialize the minimum center"),
    84: ("urn:chanlun-compiled-2015:lesson-084", "author body: explicit f1 minimum initialization precedes f2 recursion"),
    101: ("https://blog.sina.com.cn/s/blog_486e105c01008l97.html", "54;70-87"),
}


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=False,
                                    allow_nan=False, separators=(",", ":")).encode()).hexdigest()


def instant(value):
    stamp = dt.datetime.fromisoformat(value.replace("Z", "+00:00"))
    if stamp.tzinfo is None:
        raise ValueError("aware observation time required")
    return stamp.astimezone(dt.timezone.utc)


def orientation(node):
    return node.get("trend_direction") or node.get("formation_orientation") or node.get("orientation")


def opposite(value):
    return "down" if value == "up" else "up" if value == "down" else None


def leg_has_direction(node, direction):
    # A completed consolidation's formation orientation and endpoint net move
    # can differ (53). Neither field alone is a universal direction axiom.
    return orientation(node) == direction or node.get("net_direction") == direction


def connected(a, b):
    return (a["source_primitive_span"][1] == b["source_primitive_span"][0]
            and a["end_i"] == b["start_i"] and a["end_price"] == b["start_price"])


def union(nodes):
    return {"low": min(x["actual_range"]["low"] for x in nodes),
            "high": max(x["actual_range"]["high"] for x in nodes)}


def clock_union(clocks):
    clocks = [x for x in clocks if x]
    if not clocks:
        return None
    return {"required_raw_i": max(x["required_raw_i"] for x in clocks),
            "complete_prefix_count": max(x["complete_prefix_count"] for x in clocks),
            "observed_at": max(clocks, key=lambda x: instant(x["observed_at"]))["observed_at"]}


def pattern_clock(row):
    return (row.get('formation') or {}).get('known_at') or row.get('known_at') or row.get('availability')


def macd(closes):
    """EMA seed=first visible close, adjust=False, histogram=2*(DIF-DEA)."""
    if not closes:
        return []
    fast = slow = float(closes[0]); dea = 0.0; result = []
    for price in closes:
        fast += (float(price) - fast) * (2.0 / 13)
        slow += (float(price) - slow) * (2.0 / 27)
        dif = fast - slow
        dea += (dif - dea) * (2.0 / 10)
        result.append({"dif": dif, "dea": dea, "histogram": 2 * (dif - dea)})
    return result


class IndicatorSession:
    """Private numeric dependencies; never cache a pattern or readiness result.

    The MACD recurrence and first-close seed are identical to macd(). MA reuse
    keeps only the existing opaque prepared evaluator for an exactly identical
    price/clock/cutoff/parameter tuple. Structure windows and current validity
    are evaluated afresh by every pattern_analysis call.
    """
    def __init__(self):
        self._macd_keys=None
        self._series=[]
        self._state=self._before_last=None
        self._ma_key=self._ma_prepared=None
        self._operations=[]
        self.work={'macd_calls':0,'macd_cache_hits':0,'macd_rebuilds':0,
                   'macd_appends':0,'macd_last_replacements':0,
                   'macd_closes_processed':0,'macd_input_closes_validated':0,
                   'ma_calls':0,'ma_preparations':0,'ma_cache_hits':0,
                   'ma_preparation_input_closes':0}

    @staticmethod
    def _keys(values):
        return tuple((type(value).__name__,repr(value)) for value in values)

    def begin_observation(self):
        self._operations=[]

    def operations(self):
        return deepcopy(self._operations)

    def macd(self,closes):
        if not isinstance(closes,(list,tuple)) or not all(
                isinstance(value,(int,float)) and not isinstance(value,bool) and math.isfinite(value)
                for value in closes):
            raise ValueError('finite visible closes required')
        keys=self._keys(closes);old=self._macd_keys
        common=0
        if old is not None:
            while common<min(len(keys),len(old)) and keys[common]==old[common]:common+=1
        work=dict(self.work);work['macd_calls']+=1;work['macd_input_closes_validated']+=len(closes)
        if old is not None and keys==old:
            operation='unchanged';series=self._series;state=self._state;before=self._before_last
            work['macd_cache_hits']+=1;start=len(closes)
        elif old is not None and common==len(old) and len(keys)>len(old):
            operation='append';series=list(self._series);state=self._state;before=self._before_last;start=common
            work['macd_appends']+=1
        elif old is not None and len(keys)==len(old) and common==len(keys)-1:
            operation='replace_last';series=self._series[:-1];start=len(keys)-1
            state=self._before_last if len(keys)>1 else None;before=None
            work['macd_last_replacements']+=1
        else:
            operation='rebuild';series=[];state=before=None;start=0
            work['macd_rebuilds']+=1
        for price in closes[start:]:
            if state is None:
                fast=slow=float(price);dea=0.0
            else:fast,slow,dea=state
            before=(fast,slow,dea)
            # Preserve the batch operation order; no algebraic reassociation.
            fast += (float(price) - fast) * (2.0 / 13)
            slow += (float(price) - slow) * (2.0 / 27)
            dif=fast-slow
            dea += (dif - dea) * (2.0 / 10)
            series.append({'dif':dif,'dea':dea,'histogram':2*(dif-dea)})
            state=(fast,slow,dea)
            work['macd_closes_processed']+=1
        result=[dict(row) for row in series]
        self._macd_keys,self._series,self._state,self._before_last=keys,series,state,before
        self.work=work
        self._operations.append({'stage':'indicator_macd','operation':operation,'work':dict(work)})
        return result

    def prepare_force(self,closes,*,observation_times=None,as_of_raw_i=None,as_of=None,
                      fast_period=5,slow_period=10):
        from trend_force import prepare_force
        if not isinstance(closes,(list,tuple)):
            raise ValueError('closes must be a list or tuple')
        clocks=(None if observation_times is None else self._keys(observation_times)
                if isinstance(observation_times,(list,tuple)) else
                (type(observation_times).__name__,repr(observation_times)))
        key=(self._keys(closes),clocks,self._keys((as_of_raw_i,as_of,fast_period,slow_period)))
        work=dict(self.work);work['ma_calls']+=1
        if self._ma_prepared is not None and key==self._ma_key:
            prepared=self._ma_prepared;operation='reuse_exact_prepared_force';work['ma_cache_hits']+=1
        else:
            prepared=prepare_force(closes,fast_period=fast_period,slow_period=slow_period,
                observation_times=observation_times,as_of_raw_i=as_of_raw_i,as_of=as_of)
            operation='prepare_force';work['ma_preparations']+=1
            work['ma_preparation_input_closes']+=len(closes)
        self._ma_key,self._ma_prepared=key,prepared
        self.work=work
        self._operations.append({'stage':'indicator_MA','operation':operation,'work':dict(work)})
        return prepared


class Evidence:
    def __init__(self, graph, raw, cutoff, as_of, *, _indicator_session=None):
        self.graph = graph; self.nodes = graph.get("dag_nodes", {})
        self.raw = raw; self.cutoff = cutoff; self.as_of = instant(as_of) if as_of else None
        self.cache = {}; self.active = set(); self.issues = []
        self._price_observation_cache = None
        self._force_evaluation = None
        self._indicator_session = _indicator_session
        self._minimum_source_checked = None
        self._minimum_segments = {}
        self.atoms = {x["id"] for x in graph.get("base_primitives", [])}
        displayed = {x["id"] for layer in graph.get("levels", []) for x in layer.get("units", [])
                     if x.get("selected") is not False}
        self.selected_units = displayed & set(graph.get("selected_movement_ids", displayed))
        self.selected_centers = {k for ident in self.selected_units for k in self.nodes.get(ident, {}).get("owned_center_ids", [])}
        self.publications = graph.get("selected_publications")
        if (graph.get("availability_semantics") or {}).get("schema") == "chanlun.selected-publication.v1" and self.publications is None:
            raise ValueError("declared selected publication schema requires selected_publications")
        if "selected_publications" in graph:
            if not isinstance(self.publications, dict):
                raise ValueError("selected_publications must be a mapping")
            centers = {x["id"] for layer in graph.get("levels", []) for x in layer.get("centers", [])}
            completed = {k for k in self.selected_units if self.nodes[k].get("kind") in TYPES
                         and self.nodes[k].get("complete")}
            for ident in completed | centers:
                entry = self.publications.get(ident)
                kind = "center_seed" if ident in centers else "completed_movement"
                if not isinstance(entry, dict) or entry.get("kind") != kind:
                    raise ValueError("selected publication missing for " + ident)
            for ident, entry in self.publications.items():
                try:
                    clock = entry["availability"]
                    required, count = clock["required_raw_i"], clock["complete_prefix_count"]
                    if (not isinstance(required, int) or isinstance(required, bool) or required < 0
                            or not isinstance(count, int) or isinstance(count, bool) or count <= required):
                        raise ValueError("invalid publication prefix")
                    instant(clock["observed_at"])
                except (KeyError, TypeError, ValueError) as exc:
                    raise ValueError("selected publication clock invalid for " + ident) from exc
        # A proof registry can retain alternative completed options. Only the
        # selected displayed units and their owned/turn chains are facts here.
        self.fact_ids = set(self.atoms)
        pending = [x["id"] for layer in graph.get("levels", []) for x in layer.get("units", [])
                   if x.get("selected") is not False]
        while pending:
            ident = pending.pop()
            if ident in self.fact_ids or ident not in self.nodes:
                continue
            self.fact_ids.add(ident); node = self.nodes[ident]
            pending.extend(node.get("child_ids", [])); pending.extend(node.get("owned_center_ids", []))
            if node.get("kind") == "center":
                proof = node.get("closed_break_evidence", node.get("break_evidence", {}))
                pending.extend(proof.get("departure_ids", []))
                if proof.get("return_child_id"):
                    pending.append(proof["return_child_id"])

    def visible(self, clock):
        if not isinstance(clock, dict):
            return False
        try:
            required, count = clock["required_raw_i"], clock["complete_prefix_count"]
            return (isinstance(required, int) and not isinstance(required, bool)
                    and isinstance(count, int) and required >= 0 and count > required
                    and required <= self.cutoff and count <= self.cutoff + 1
                    and (self.as_of is None or instant(clock["observed_at"]) <= self.as_of))
        except (KeyError, ValueError, TypeError):
            return False

    def price_observations(self):
        """Resolve complete visible raw batches once for all price queries."""
        if self._price_observation_cache is not None:
            return self._price_observation_cache
        watermarks=self.graph.get('observation_clock',{}).get('watermarks',[])
        limit=min(self.cutoff+1,len(self.raw));ends=None
        if len(watermarks)==len(self.raw):
            stamps=[instant(x) for x in watermarks]
            if any(a>b for a,b in zip(stamps,stamps[1:])):
                raise ValueError('raw observation watermarks must be cumulative')
            ends=[0]*len(stamps)
            for i in range(len(stamps)-1,-1,-1):
                ends[i]=ends[i+1] if i+1<len(stamps) and stamps[i]==stamps[i+1] else i+1
            while limit and (ends[limit-1]>self.cutoff+1 or self.as_of is not None and stamps[limit-1]>self.as_of):
                limit-=1
        elif self.as_of is not None:
            limit=0
        self._price_observation_cache={'limit':limit,'batch_ends':ends,'watermarks':watermarks}
        return self._price_observation_cache

    def available(self, node, intrinsic=None):
        """Effective consumption clock without editing immutable node proofs.

        A center seed's intrinsic fact is its formation, not the final center
        state's extent/break. Active movement state clocks are not publication
        clocks for earlier pattern facts.
        """
        if intrinsic is None:
            intrinsic = (node["formation_evidence"]["availability"] if node.get("kind") == "center"
                         else node.get("availability"))
        entry = (self.publications or {}).get(node.get("id"))
        clocks = [intrinsic]
        if entry and (node.get("kind") == "center" or node.get("complete")):
            clocks.append(entry["availability"])
        if node.get("kind") == "center":
            clocks.extend(self.available(self.nodes[k]) for k in node.get("seed_child_ids", []) if k in self.nodes)
        return clock_union(clocks)

    def proof_available(self, proof):
        clocks = [proof.get("availability")]
        refs = list(proof.get("departure_ids", [])) + list(proof.get("witness_child_ids", []))
        refs += list(proof.get("source_lower_connector_ids", []))
        refs += [proof[k] for k in ("return_child_id", "blocking_center_id", "source_type_id") if proof.get(k)]
        clocks.extend(self.available(self.nodes[k]) for k in refs if k in self.nodes)
        return clock_union(clocks)

    def center(self, node):
        """Seed formation can be visible before the final state/extent clock."""
        try:
            ids = node["seed_child_ids"]
            children = [self.nodes[k] for k in ids]
            if len(ids) != 3 or len(set(ids)) != 3:
                return False
            if not all(self.complete(x) and x["level"] == node["level"] - 1 for x in children):
                return False
            if not all(connected(a, b) for a, b in zip(children, children[1:])):
                return False
            low = max(x["actual_range"]["low"] for x in children)
            high = min(x["actual_range"]["high"] for x in children)
            clock = node["formation_evidence"]["availability"]
            expected = clock_union([x["availability"] for x in children])
            return (low <= high and low == node["zd"] and high == node["zg"]
                    and self.visible(clock) and clock["required_raw_i"] >= expected["required_raw_i"]
                    and clock["complete_prefix_count"] >= expected["complete_prefix_count"]
                    and self.visible(self.available(node)))
        except (KeyError, TypeError, ValueError, RecursionError):
            return False

    def complete(self, node):
        ident = node.get("id")
        if ident in self.cache:
            return self.cache[ident]
        if ident in self.active:
            return False
        self.active.add(ident)
        valid = False
        try:
            r = node["actual_range"]
            finite = all(isinstance(r[k], (int, float)) and not isinstance(r[k], bool)
                         and math.isfinite(r[k]) for k in ("low", "high"))
            if (not finite or r["low"] > r["high"] or not node.get("complete")
                    or not self.visible(node.get("availability")) or not self.visible(self.available(node))):
                return False
            if not (r["low"] <= node["start_price"] <= r["high"]
                    and r["low"] <= node["end_price"] <= r["high"]):
                return False
            proof = node.get("completion_evidence", {})
            if node["kind"] == "primitive_segment":
                record = node.get("source_segment_record", {})
                valid = (ident in self.atoms and node["level"] == -1 and bool(node.get("source_stroke_ids"))
                         and record.get("status") == "confirmed" and bool(proof.get("rule")))
            elif node["kind"] in TYPES:
                children = [self.nodes[k] for k in node["child_ids"]]
                centers = [self.nodes[k] for k in node["owned_center_ids"]]
                if not children or not centers or not all(self.complete(x) for x in children):
                    return False
                if not all(x["level"] == node["level"] - 1 for x in children):
                    return False
                if not all(connected(a, b) for a, b in zip(children, children[1:])):
                    return False
                if not all(self.center(c) and c["level"] == node["level"]
                           and set(c["seed_child_ids"]).issubset(node["child_ids"]) for c in centers):
                    return False
                if node["kind"] in ("uptrend", "downtrend") and len(centers) < 2:
                    return False
                actual = union(children)
                if actual != r:
                    return False
                close_clock = proof.get("availability")
                blocker = self.nodes.get(proof.get("blocking_center_id"))
                # Natural closure is checked against its actual next center.
                # Explicit decomposition certificates must name their children.
                if blocker is not None:
                    closure = self.center(blocker)
                    witness_clock = blocker["formation_evidence"]["availability"]
                    if proof.get("both_center_states_complete"):
                        witness_clock = blocker.get("closed_break_evidence", {}).get("availability")
                        closure = closure and self.visible(witness_clock)
                elif proof.get("rule") == "lesson35_associative_lower_connector_absorption":
                    old = self.nodes.get(proof.get("source_type_id"))
                    ids = proof.get("source_lower_connector_ids", [])
                    closure = (old is not None and self.complete(old)
                               and all(k in self.nodes and self.complete(self.nodes[k])
                                       and self.nodes[k]["level"] < node["level"] for k in ids))
                    witness_clock = clock_union([old["availability"]] + [self.nodes[k]["availability"] for k in ids]) if closure else None
                else:
                    ids = proof.get("witness_child_ids", [])
                    closure = (bool(ids) and all(k in self.nodes and self.complete(self.nodes[k]) for k in ids)
                               and proof.get("rule", "").startswith(("lesson33_", "lesson38_", "lesson35_36_", "lesson20_35_")))
                    witness_clock = clock_union([self.nodes[k]["availability"] for k in ids]) if closure else None
                last = clock_union([x["availability"] for x in children] + [witness_clock])
                valid = (bool(proof.get("rule")) and closure and self.visible(close_clock)
                         and close_clock["required_raw_i"] >= last["required_raw_i"]
                         and close_clock["complete_prefix_count"] >= last["complete_prefix_count"]
                         and node["availability"]["required_raw_i"] >= close_clock["required_raw_i"])
            return valid
        except (KeyError, TypeError, ValueError):
            return False
        finally:
            self.active.remove(ident); self.cache[ident] = valid

    def sequence(self, level):
        if level == -1:
            return list(self.graph.get("base_primitives", []))
        layer = next((x for x in self.graph.get("levels", []) if x["level"] == level), None)
        if layer is None:
            return []
        return [self.nodes.get(x["id"], x) for x in layer.get("units", []) if x.get("selected") is not False]

    def minimum_segment(self, node, level):
        """A real f1 atom may qualify L0; it never becomes a recursive type."""
        if level != 0 or not isinstance(node, dict):
            return False
        if self._minimum_source_checked is None:
            scope = self.graph.get('scope_identity') or {}
            if scope.get('basis_timeframe') not in (None, self.graph.get('minimum_resolution')):
                raise ValueError('minimum model scope differs from its observation resolution')
            if (self.graph.get('initialization') == 'lesson83_minimum_segments'
                    and self.graph.get('source_sha256') and self.raw
                    and not isinstance(self.graph.get('source_strokes'), dict)):
                raise ValueError('minimum model source stroke provenance is missing')
            self._minimum_source_checked = bool(
                self.graph.get('initialization') == 'lesson83_minimum_segments'
                and self.graph.get('minimum_resolution') in ('5m', '30m', '60m', '1d', '1w')
                and self.raw and isinstance(self.graph.get('source_strokes'), dict)
                and self.graph.get('source_sha256'))
            if self._minimum_source_checked and self.graph['source_sha256'] != digest(self.raw):
                # The product adapter spells unknown volume as v:null; research
                # callers may omit it. This is the same unknown, never v:0. Do
                # not normalize prices, timestamps or arrival/completion flags.
                with_unknown_volume=[{**bar,'v':bar.get('v')} for bar in self.raw]
                omitted_unknown_volume=[{k:v for k,v in bar.items() if not (k=='v' and v is None)} for bar in self.raw]
                if self.graph['source_sha256'] not in (digest(with_unknown_volume),digest(omitted_unknown_volume)):
                    raise ValueError('minimum model source bytes differ from the supplied raw history')
        if not self._minimum_source_checked:
            return False
        ident = node.get('id')
        if ident not in self._minimum_segments:
            record = node.get('source_segment_record') or {}
            ids = node.get('source_stroke_ids') or []
            refs = node.get('source_stroke_evidence') or []
            valid = (node.get('kind') == 'primitive_segment' and node.get('level') == -1
                and ident in self.atoms and ident in self.fact_ids and self.nodes.get(ident) == node
                and self.complete(node)
                and node.get('initialization_rule') == 'lesson83_minimum_center_segment_atom'
                and node.get('is_centered_type') is False
                and record.get('status') == 'confirmed'
                and record.get('source_stroke_ids') == ids and bool(ids)
                and len(ids) == len(set(ids)) and [x.get('id') for x in refs] == ids
                and record.get('source_stroke_evidence') == refs
                and node.get('evidence_sha256') == digest({k:v for k,v in node.items() if k != 'evidence_sha256'}))
            if valid:
                for ref in refs:
                    stroke = self.graph['source_strokes'].get(ref['id'])
                    if not stroke:
                        raise ValueError('minimum model source stroke proof is missing')
                    if (ref.get('evidence_sha256') != stroke.get('evidence_sha256')
                            or stroke['evidence_sha256'] != digest({k:v for k,v in stroke.items() if k != 'evidence_sha256'})):
                        raise ValueError('minimum model source stroke proof is inconsistent')
            self._minimum_segments[ident] = bool(valid)
        return self._minimum_segments[ident]

    def minimum_components(self, nodes, level):
        return bool(nodes) and all(self.minimum_segment(node, level) for node in nodes)

    def ma_force(self,a,c,direction):
        from trend_force import prepare_force
        if self._force_evaluation is None:
            clocks=(self.graph.get('observation_clock') or {}).get('watermarks') if self.raw else None
            if clocks is not None and len(clocks)!=len(self.raw):
                raise ValueError('one force observation watermark per source bar required')
            prepare=prepare_force if self._indicator_session is None else self._indicator_session.prepare_force
            self._force_evaluation=prepare([b.get('c') for b in self.raw],
                observation_times=clocks,as_of_raw_i=min(self.cutoff,len(self.raw)-1),
                as_of=self.as_of.isoformat() if self.as_of else None)
        return self._force_evaluation.compare_movements(a,c,direction)

    def point(self, node, side):
        price = node["actual_range"]["low" if side == "buy" else "high"]
        # Parent source_raw_span can describe geometry vertices while a merged
        # endpoint's original support group extends past its extremum vertex.
        # Follow actual owned primitive supports, not a synthetic endpoint box.
        spans = []; pending = [node]; seen = set()
        while pending:
            part = pending.pop()
            if part["id"] in seen:
                continue
            seen.add(part["id"])
            children = [self.nodes[k] for k in part.get("child_ids", []) if k in self.nodes]
            if children:
                pending.extend(children)
            else:
                spans.append(part.get("source_raw_span", [part["start_i"], part["end_i"]]))
        key = "l" if side == "buy" else "h"
        hits = sorted({i for start, stop in spans
                       for i in range(max(0, start), min(stop, self.cutoff, len(self.raw) - 1) + 1)
                       if self.raw[i].get(key) == price})
        index = hits[0] if hits else node["end_i"] if node["end_price"] == price else None
        return {"raw_i": index, "price": price, "geometry_end_i": node["end_i"],
                "actual_wick_verified": bool(hits), "owned_primitive_raw_spans": spans}


def source_refs(lessons):
    return [{"lesson": x, "url": SOURCES[x][0], "author_body_lines": SOURCES[x][1]} for x in lessons]


def record(pattern, side, level, refs, point, clocks, chain, missing, lessons, **extra):
    known = clock_union(clocks)
    return {"id": "pattern:" + digest([pattern, side, level, refs])[:24],
            "pattern": pattern, "side": side, "level": level,
            "status": "candidate" if missing else "structure_complete",
            "point": point, "availability": known, "known_at": known,
            "evidence_chain": chain, "missing": list(dict.fromkeys(missing)),
            "source_refs": source_refs(lessons), "strict_original": False,
            "order_authorized": False, "definition_mode": "source_linked_structural_research", **extra}


def _ordered_float_sum(values):
    # Python3.12 changed builtin sum(float) to compensated summation. Keep the
    # established raw-index left-to-right arithmetic identical in native/WASM;
    # never round evidence or relax exact wire comparisons to hide that drift.
    total=0
    for value in values:total+=value
    return total


def force_comparison(a, c, direction, raw, series, *, context=None,allow_lower_reference=False):
    """Reproducible auxiliary numbers, never a strict-original strength oracle."""
    windows = [[a["start_i"] + 1, a["end_i"]], [c["start_i"] + 1, c["end_i"]]]
    result = {"compared_movement_ids": [a["id"], c["id"]], "level": a["level"],
              "direction": direction, "windows_inclusive": windows,
              "window_convention": "(geometry_start_i, geometry_end_i]; no shared-vertex double count",
              "macd_parameters": [12, 26, 9], "histogram_factor": 2,
              "ema_seed": "first_visible_close_adjust_false", "strict_force_proof": False}
    if allow_lower_reference:
        result.update(compared_levels=[a['level'],c['level']],
                      level_policy='lesson37_reference_may_be_below_terminal_not_above')
    levels=(a['level']<=c['level'] if allow_lower_reference else a['level']==c['level'])
    if (not levels or not leg_has_direction(a, direction) or not leg_has_direction(c, direction)):
        return {**result, "available": False, "reason": "incomparable_level_or_direction"}
    if not series or any(lo > hi or lo < 0 or hi >= len(series) for lo, hi in windows):
        return {**result, "available": False, "reason": "visible_close_window_missing"}
    sign = 1 if direction == "up" else -1
    areas = [_ordered_float_sum(max(0.0, sign * series[i]["histogram"]) for i in range(lo, hi + 1))
             for lo, hi in windows]
    peaks = [max(max(0.0, sign * series[i]["histogram"]) for i in range(lo, hi + 1))
             for lo, hi in windows]
    rates = [abs(n["end_price"] - n["start_price"]) / (n["end_i"] - n["start_i"])
             if n["end_i"] > n["start_i"] else None for n in (a, c)]
    one_price = all(x.get('o') == x.get('h') == x.get('l') == x.get('c')
                    for x in raw[a['start_i']:c['end_i']+1])
    prices = [x['c'] for x in raw[a['start_i']:c['end_i']+1]]
    monotone = (all(x <= y for x,y in zip(prices,prices[1:])) if direction=='up'
                else all(x >= y for x,y in zip(prices,prices[1:])))
    def single_price_run(lo,hi):
        # Observe each named leg, not only the entire A+B+C span. A varied B
        # must not disguise single-price A/C sampling. This does not infer an
        # exchange limit-up/down designation from OHLC.
        longest=run=repeated=0;prior=None;changed=False;suspect=False;repeat_seen=False
        for bar in raw[lo:hi+1]:
            flat=bar.get('o')==bar.get('h')==bar.get('l')==bar.get('c')
            if flat:
                run+=1;longest=max(longest,run)
                repeated=repeated+1 if prior==bar['c'] else 1
                repeat_seen=repeat_seen or repeated>=2
                changed=changed or prior is not None and bar['c']!=prior
                suspect=suspect or changed and repeat_seen
                prior=bar['c']
            else:run=repeated=0;prior=None;changed=repeat_seen=False
        return {'longest_run':longest,'directional_single_price_run':suspect}
    runs=[single_price_run(n['start_i'],n['end_i']) for n in (a,c)]
    lock_like = one_price and monotone and len(set(prices)) > 1 or any(x['directional_single_price_run'] for x in runs)
    b_measure = {'status':'context_not_supplied','near_zero_threshold':None,
                 'near_zero_certified':False}
    if context is not None:
        span = context.get('source_raw_span')
        if not (isinstance(span, (list, tuple)) and len(span) == 2):
            span = [context.get('start_i'), context.get('end_i')]
        lo, hi = span
        b_measure = {**b_measure, 'status':'center_raw_window_unavailable', 'center_id':context['id']}
        if (all(isinstance(i, int) and not isinstance(i, bool) for i in span)
                and 0 <= lo <= hi < len(series)):
            dif = [x['dif'] for x in series[lo:hi+1]]; dea = [x['dea'] for x in series[lo:hi+1]]
            b_measure = {'status':'measured_not_a_near_zero_gate','center_id':context['id'],
                         'raw_window_inclusive':[lo,hi],'dif_range':[min(dif),max(dif)],
                         'time_window_source':'owned_center_source_raw_span',
                         'dea_range':[min(dea),max(dea)],'min_abs_dif':min(map(abs,dif)),
                         'min_abs_dea':min(map(abs,dea)),
                         'dif_crosses_zero':min(dif)<=0<=max(dif),
                         'dea_crosses_zero':min(dea)<=0<=max(dea),
                         'near_zero_threshold':None,'near_zero_certified':False}
    weaker = areas[0] > 0 and areas[1] < areas[0]
    return {**result, "available": True, "signed_histogram_areas": areas,
            "signed_histogram_peaks": peaks, "price_progress_per_raw_bar": rates,
            "area_ratio": areas[1] / areas[0] if areas[0] > 0 else None,
            "auxiliary_weaker": weaker, "auxiliary_support_usable":weaker and not lock_like,
            "B_zero_axis_measurement":b_measure,
            "price_sampling":{"one_price_monotone_window":bool(one_price and monotone and len(set(prices))>1),
                              'suspect_named_leg_sampling':any(x['directional_single_price_run'] for x in runs),
                              'named_leg_single_price_runs':runs,
                              'exchange_limit_status':'not_inferred_from_OHLC',
                              'macd_context_eligible':not lock_like,
                              'reason':'one_price_directional_sampling_requires_structure_not_MACD' if lock_like else None},
            "warmup_bars_before_reference": a["start_i"],
            "short_warmup": a["start_i"] < 26,
            "close_input_sha256": digest([x["c"] for x in raw[:c["end_i"] + 1]])}


def _raw_clock(e, index):
    observed=e.price_observations()
    if observed['batch_ends'] is not None:
        return {'required_raw_i':index,'complete_prefix_count':observed['batch_ends'][index],
                'observed_at':observed['watermarks'][index]}
    return {'required_raw_i':index,'complete_prefix_count':index+1,'observed_at':None,
            'scope':'supplied_raw_prefix_no_independent_arrival_clock'}


def _price_break(e, side, price, start, stop, *, touch=False):
    for i in range(max(0,start),min(stop,e.price_observations()['limit'])):
        value=e.raw[i]['h' if side=='sell' else 'l']
        if (value>price if side=='sell' else value<price) or touch and value==price:
            return {'raw_i':i,'source_timestamp':e.raw[i].get('date'),'price':e.raw[i]['h' if side=='sell' else 'l'],
                    'known_at':_raw_clock(e,i)}
    return None


def _current_validity(e, side, point, known):
    if known is None or point.get('price') is None:
        return {'status':'not_established','reason':'initial_fact_not_complete'}
    if not e.raw or (e.as_of is not None and len(e.graph.get('observation_clock',{}).get('watermarks',[])) != len(e.raw)):
        return {'status':'not_evaluated','reason':'raw_arrival_clock_unavailable_for_requested_observation',
                'scope':'historical_structural_fact_is_not_rewritten'}
    broken=_price_break(e,side,point['price'],known['complete_prefix_count'],e.cutoff+1)
    if broken:
        return {'status':'invalidated','invalidated_at':broken['known_at'],
                'reason':'later_price_broke_historical_terminal_extreme',**broken}
    return {'status':'no_price_invalidation_observed','evaluated_raw_i':e.price_observations()['limit']-1,
            'scope':'price_continuation_only_not_a_strict_divergence_certificate'}


def _continuation_price(e, row):
    """Observe current prices without rewriting a historical pattern fact.

    A third point uses54's strict noncontact predicate at the center edge;
    crossing a second point's own retest extreme is separate from101's allowed
    crossing of the first point. Neither price observation proves a later
    structure reclassification, a restored center or an outer reversal.
    """
    known=row.get('known_at');point=row.get('point') or {}
    result={'schema':'chanlun.pattern-price-lifecycle.v1',
            'scope':'observed_price_predicate_only_not_structure_reclassification_or_trade',
            'reference_clock':'pattern_dependency_availability_bound_not_exact_product_first_visibility',
            'reference_known_at':known,'equality_is_price_breach':False}
    if not known or point.get('raw_i') is None or point.get('price') is None:
        return {**result,'status':'not_established','reason':'point_or_complete_dependency_clock_missing'}
    if row['pattern']=='third':
        if not row.get('price_condition'):
            return {**result,'status':'not_established','reason':'recorded_first_return_price_condition_failed'}
        boundary=row['invalidation']['boundary']
        basis='third_center_nonreentry_price_condition'
        reason='later_price_reentered_referenced_center'
    else:
        proof=row.get('second_point_candidate') or {}
        base=e.nodes.get(proof.get('base_type_id'));rebound=e.nodes.get(row.get('first_rebound_id'))
        retest=e.nodes.get(row.get('first_return_id'))
        direction='up' if row['side']=='buy' else 'down'
        if (not all(x and e.complete(x) for x in (base,rebound,retest))
                or not connected(base,rebound) or not connected(rebound,retest)
                or not leg_has_direction(rebound,direction)
                or not leg_has_direction(retest,opposite(direction))):
            return {**result,'status':'not_established','reason':'completed_second_sublevel_chain_missing'}
        boundary=point['price']
        basis='second_own_retest_extreme_not_first_point_price'
        reason='later_price_broke_second_retest_extreme'
    result.update(price_boundary=boundary,price_basis=basis,
                  breach_operator='strictly_below' if row['side']=='buy' else 'strictly_above')
    if row['pattern']=='third':
        result.update(equality_is_price_breach=True,breach_operator='at_or_below' if row['side']=='buy' else 'at_or_above')
    if (not e.raw or e.as_of is not None and
            len(e.graph.get('observation_clock',{}).get('watermarks',[]))!=len(e.raw)):
        return {**result,'status':'not_evaluated','reason':'raw_arrival_clock_unavailable_for_requested_observation'}
    broken=_price_break(e,row['side'],boundary,point['raw_i']+1,e.cutoff+1,touch=row['pattern']=='third')
    if broken:
        initial=broken['raw_i']<known['complete_prefix_count']
        return {**result,**broken,
                'status':'rejected_at_initial_knowledge' if initial else 'invalidated',
                'initial_price_condition_holds':not initial,
                'invalidated_at':broken['known_at'],
                'reason':'price_condition_already_broken_within_dependency_batch' if initial else reason}
    return {**result,'status':'no_price_invalidation_observed','initial_price_condition_holds':True,
            'evaluated_raw_i':e.price_observations()['limit']-1,
            'reason':'no_strict_price_breach_in_supplied_visible_prefix'}


def _interval_nesting(e, node, direction, series):
    """An actual decreasing-level comparison ledger; no synthetic ready flags."""
    steps=[];seen=set()
    while node.get('kind') in TYPES and node['id'] not in seen:
        seen.add(node['id'])
        children=[e.nodes[k] for k in node.get('child_ids',[]) if k in e.nodes]
        centers=[e.nodes[k] for k in node.get('owned_center_ids',[]) if k in e.nodes and e.center(e.nodes[k])]
        same=[x for x in children if e.complete(x) and orientation(x)==direction]
        if not centers or len(same)<2:
            steps.append({'level':node['level'],'scope_id':node['id'],'status':'missing_comparable_internal_movements'});break
        if node['kind'] in ('uptrend','downtrend'):
            refs=[]
            for center in centers[-2:]:
                proof=center.get('closed_break_evidence',center.get('break_evidence',{}))
                refs.append(proof.get('departure_ids',[]))
            if (len(refs)!=2 or any(len(x)!=1 for x in refs)
                    or not all(x[0] in node['child_ids'] and e.complete(e.nodes[x[0]]) for x in refs)):
                steps.append({'level':node['level'],'scope_id':node['id'],'status':'missing_named_internal_trend_departures'});break
            a,c=[e.nodes[x[0]] for x in refs]
            role='named_departures_around_last_internal_trend_center'
        else:
            a,c=same[-2:]
            role='same_direction_components_of_owned_center_oscillation'
        if a['level']!=node['level']-1 or c['level']!=a['level']:
            steps.append({'level':node['level'],'scope_id':node['id'],'status':'mixed_or_skipped_internal_level'});break
        center=centers[-1]
        ordered=(a['source_primitive_span'][1]<=c['source_primitive_span'][0])
        surrounds=(a['source_primitive_span'][0]<center['source_primitive_span'][1]
                   and c['source_primitive_span'][1]>center['source_primitive_span'][0])
        if not ordered or not surrounds:
            steps.append({'level':node['level'],'scope_id':node['id'],
                          'status':'comparison_not_ordered_around_owned_center'});break
        newer=c['actual_range']['high']>a['actual_range']['high'] if direction=='up' else c['actual_range']['low']<a['actual_range']['low']
        key='high' if direction=='up' else 'low'
        at_extreme=c['actual_range'][key]==node['actual_range'][key]
        force=force_comparison(a,c,direction,e.raw,series,context=centers[-1])
        measured=e.ma_force(a,c,direction)
        step={'level':node['level'],'comparison_level':c['level'],'scope_id':node['id'],
              'scope_primitive_span':node['source_primitive_span'],'scope_actual_range':node['actual_range'],
              'context_kind':'trend' if len(centers)>=2 and node['kind'] in ('uptrend','downtrend') else 'consolidation',
              'comparison_role':role,
              'center_ids':[x['id'] for x in centers],'compared_ids':[a['id'],c['id']],
              'surrounding_center_evidence':{'center_id':center['id'],
                  'seed_child_ids':center['seed_child_ids'],'owned_child_ids':center['child_ids'],
                  'source_primitive_span':center['source_primitive_span'],'ordered':ordered,'surrounds':surrounds},
              'component_primitive_spans':[a['source_primitive_span'],c['source_primitive_span']],
              'component_actual_ranges':[a['actual_range'],c['actual_range']],
              'new_extreme':newer,'terminal_is_scope_extreme':at_extreme,
              'known_at':clock_union([e.available(node),e.available(a),e.available(c),e.available(center)]),
              'force':force,'strict_force_proof':False,
              'auxiliary_weakening_observed':bool(force.get('auxiliary_support_usable')),
              'closed_MA_weakening_observed':bool(measured.get('available') and measured.get('mathematical_weakening')),
              'status':'candidate_internal_comparison' if newer and at_extreme else 'rejected_internal_terminal'}
        steps.append(step)
        if not newer or not at_extreme:break
        node=c
    reached=node.get('kind')=='primitive_segment'
    complete=reached and bool(steps) and all(x['status']=='candidate_internal_comparison' for x in steps)
    force_complete=complete and all(x.get('closed_MA_weakening_observed') for x in steps)
    auxiliary_complete=complete and all(x.get('auxiliary_weakening_observed') for x in steps)
    return {'steps':steps,'minimum_reached':reached,'candidate_chain_complete':complete,
            'candidate_chain_meaning':'named_geometry_only_not_a_divergence_or_force_certificate',
            'closed_MA_force_chain_complete':force_complete,
            'auxiliary_weakening_chain_complete':auxiliary_complete,
            'force_chain_missing':([{'scope_id':x.get('scope_id'),'level':x.get('level'),
                'missing':['closed_MA_area_not_proved_for_named_internal_windows']}
                for x in steps if not x.get('closed_MA_weakening_observed')]),
            'terminal_atom_id':node.get('id') if node.get('kind')=='primitive_segment' else None,
            'strict_force_proof':False,'status':'source_linked_candidate_chain' if complete else 'internal_comparison_incomplete',
            'scope':'actual_selected_components; consolidation_comparison_is_not_a_same_level_first_point'}


def normalized_extent(center, e):
    """Seed equalities do not license a later non-Z internal price excursion."""
    try:
        children = [e.nodes[k] for k in center["child_ids"]]
        if not all(e.complete(x) for x in children):
            return False
        if not e.visible(e.available(center, center["extent_evidence"]["availability"])):
            return False
        for a, b in zip(children, children[1:]):
            if not connected(a, b) or orientation(b) != opposite(orientation(a)):
                return False
            boundary = "high" if orientation(a) == "up" else "low"
            if a["actual_range"][boundary] != b["actual_range"][boundary]:
                return False
        return bool(center.get("normalization", {}).get("applicable"))
    except (KeyError, TypeError):
        return False


def _third_points(e):
    rows = []; centers = [x for x in e.nodes.values() if x["id"] in e.selected_centers and x.get("kind") == "center" and e.center(x)]
    # A final center state can expose an earlier seed: key by seed, not extent.
    unique = {}
    for center in centers:
        key = center.get("structural_key", tuple(center["seed_child_ids"]))
        unique.setdefault(str(key), center)
    for key, center in unique.items():
        stream = e.sequence(center["level"] - 1)
        positions = {x["id"]: i for i, x in enumerate(stream)}
        seed_end = positions.get(center["seed_child_ids"][-1])
        if seed_end is None:
            continue
        def departure_side(child):
            if child['end_price'] > center['zg'] and leg_has_direction(child, 'up'):
                return 'buy'
            if child['end_price'] < center['zd'] and leg_has_direction(child, 'down'):
                return 'sell'
            return None

        pending = None
        unproved_departure_side = None
        previous = stream[seed_end]
        for child in stream[seed_end + 1:]:
            # A locally valid leave/return cannot bridge a hole after the seed.
            # Recheck the entire selected chain, including theoretical level.
            if child.get('level') != center['level'] - 1 or not connected(previous, child):
                break
            if not e.complete(child):
                if pending is not None:
                    departure, side = pending
                    rows.append(record("third", side, center["level"], [key, departure["id"], child["id"]],
                        {"raw_i": None, "price": None}, [e.available(center), e.available(departure)],
                        [{"stage": "center", "node_ids": center["seed_child_ids"], "center_id": key,
                          "core": [center["zd"], center["zg"]]},
                         {"stage": "completed_departure", "node_ids": [departure["id"]]},
                         {"stage": "first_return_pending", "node_ids": [],
                          "visible_raw_search_span": [departure["end_i"], e.cutoff]}],
                        ["first_return_not_completed_or_not_yet_visible"], [20, 21, 53, 61]))
                break
            previous = child
            if unproved_departure_side:
                if child['actual_range']['high'] < center['zd'] or child['actual_range']['low'] > center['zg']:
                    expected = 'down' if unproved_departure_side == 'buy' else 'up'
                    # A completed outside return ends this attempt. A still
                    # later reentry cannot reopen the old center to create a
                    # replacement first return after its nonreturn event.
                    if leg_has_direction(child, expected):
                        break
                    continue
                unproved_departure_side = None
            if pending is None:
                side = departure_side(child)
                if side:
                    pending = (child, side)
                continue
            departure, side = pending; expected = "down" if side == "buy" else "up"
            if not connected(departure, child) or not leg_has_direction(child, expected):
                rows.append(record("third", side, center["level"], [key, departure["id"], child["id"]],
                    e.point(child, side), [e.available(center), e.available(departure), e.available(child)],
                    [{"stage": "departure", "node_ids": [departure["id"]]},
                     {"stage": "nonreturning_next_component", "node_ids": [child["id"]]}],
                    ["leave_then_first_opposite_subtype_chain_not_proved"], [20, 21, 53, 61]))
                # This pair cannot certify a first return. Later reentry and
                # a new complete leave/return still belong to this center's
                # continuous stream; do not abandon their scan. Do not merge
                # the unproved continuation into a completed departure.
                pending = None
                unproved_departure_side = (side if child['actual_range']['high'] < center['zd']
                                           or child['actual_range']['low'] > center['zg'] else None)
                continue
            price = child["actual_range"]["low" if side == "buy" else "high"]
            boundary = center["zg" if side == "buy" else "zd"]
            # Lesson54's explicit equality example refines20: a touch is
            # still B oscillation, not a third point.
            price_condition = price > boundary if side == "buy" else price < boundary
            strict_outside = price > boundary if side == "buy" else price < boundary
            missing = [] if price_condition else ["first_return_touched_core" if price == boundary else "first_return_reentered_core"]
            primitive_mode = departure["kind"] == "primitive_segment" or child["kind"] == "primitive_segment"
            if primitive_mode:
                missing.append("minimum_segment_atoms_are_not_completed_sublevel_types")
            row = record("third", side, center["level"], [key, departure["id"], child["id"]],
                e.point(child, side), [e.available(center), e.available(departure), e.available(child)],
                [{"stage": "three_completed_center_components", "node_ids": center["seed_child_ids"],
                  "center_id": key, "core": [center["zd"], center["zg"]]},
                 {"stage": "completed_departure", "node_ids": [departure["id"]],
                  "formation_orientation": orientation(departure), "net_direction": departure.get("net_direction")},
                 {"stage": "completed_first_return", "node_ids": [child["id"]],
                  "return_extreme": price, "boundary": boundary, "price_condition": price_condition}],
                missing, [20, 21, 53, 54, 61], center_id=key, departure_id=departure["id"], return_id=child["id"],
                return_is_first=True, price_condition=price_condition,
                center_break_price_proof=strict_outside, boundary_touch=price == boundary,
                center_identity="strict_nonreturn" if strict_outside else "boundary_touch" if price == boundary else "reentered",
                invalidation={"kind": "subsequent_core_reentry", "boundary": boundary},
                initialization_scope="minimum_segment_pattern" if primitive_mode else "completed_sublevel_types")
            if not price_condition:
                row["status"] = "rejected"
            rows.append(row)
            # Only this first return belongs to this departure. A failed test
            # may be followed by a genuinely new departure, never a second test
            # relabeled as the original first return.
            if price_condition:
                break
            # A failed up-leave return can simultaneously leave downward (and
            # vice versa). Reuse that completed component, not a later return.
            reverse = 'sell' if side == 'buy' else 'buy'
            pending = (child, reverse) if departure_side(child) == reverse else None
        else:
            if pending is not None:
                departure, side = pending
                rows.append(record("third", side, center["level"], [key, departure["id"], "pending"],
                    {"raw_i": None, "price": None}, [e.available(center), e.available(departure)],
                    [{"stage": "center", "node_ids": center["seed_child_ids"], "center_id": key,
                      "core": [center["zd"], center["zg"]]},
                     {"stage": "completed_departure", "node_ids": [departure["id"]]},
                     {"stage": "first_return_pending", "node_ids": []}],
                    ["first_return_not_completed_or_not_yet_visible"], [20, 21, 53, 61]))
    return rows


def _owned_first_points(e, series):
    rows = []
    for trend in e.nodes.values():
        if trend["id"] not in e.selected_units or trend.get("kind") not in ("uptrend", "downtrend"):
            continue
        direction = "up" if trend["kind"] == "uptrend" else "down"; side = "sell" if direction == "up" else "buy"
        centers = [e.nodes[k] for k in trend.get("owned_center_ids", []) if k in e.nodes and e.center(e.nodes[k])]
        if len(centers) < 2:
            continue
        missing = []; relations = []
        for a, b in zip(centers, centers[1:]):
            if a["level"] != trend["level"] or b["level"] != trend["level"]:
                missing.append("trend_centers_not_same_level")
            if direction == "up":
                strict = b["zd"] > a["zg"] and b.get("dd") is not None and a.get("gg") is not None and b["dd"] > a["gg"]
            else:
                strict = b["zg"] < a["zd"] and b.get("gg") is not None and a.get("dd") is not None and b["gg"] < a["dd"]
            normalized = normalized_extent(a, e) and normalized_extent(b, e)
            full_gap = (b["actual_range"]["low"] > a["actual_range"]["high"] if direction == "up"
                        else b["actual_range"]["high"] < a["actual_range"]["low"])
            if not (strict and normalized or full_gap):
                missing.append("same_direction_independent_trend_centers_not_proved")
            relations.append({"center_ids": [a["id"], b["id"]], "strict_direction_relation": strict,
                              "Z_normalization": bool(normalized), "full_range_gap_sufficient": full_gap})
        previous, last = centers[-2:]
        pproof = previous.get("closed_break_evidence", previous.get("break_evidence", {}))
        cproof = last.get("closed_break_evidence", last.get("break_evidence", {}))
        prior_ids, terminal_ids = pproof.get("departure_ids", []), cproof.get("departure_ids", [])
        if len(prior_ids) != 1 or len(terminal_ids) != 1:
            # A list is not silently recast as one completed comparable type.
            rows.append(record("first", side, trend["level"], [trend["id"], prior_ids, terminal_ids],
                {"raw_i": None, "price": None}, [e.available(last)],
                [{"stage": "same_level_trend_centers", "relations": relations},
                 {"stage": "unresolved_comparison", "previous_departure_ids": prior_ids, "terminal_departure_ids": terminal_ids}],
                missing + ["unique_completed_previous_and_actual_terminal_same_direction_types_missing"], [24, 25, 53, 61]))
            continue
        a, c = e.nodes.get(prior_ids[0]), e.nodes.get(terminal_ids[0])
        turn = e.nodes.get(cproof.get("return_child_id"))
        if not a or not c:
            continue
        if (not e.complete(a) or not e.complete(c) or not e.visible(e.proof_available(pproof))
                or not e.visible(e.proof_available(cproof))):
            # The final DAG may be queried at an earlier raw cutoff. Do not
            # expose a future terminal endpoint merely as a rejected candidate.
            rows.append(record("first", side, trend["level"],
                [[x.get("structural_key", x["seed_child_ids"]) for x in centers], "terminal_pending"],
                {"raw_i": None, "price": None}, [e.available(last)],
                [{"stage": "visible_same_level_center_seeds", "node_ids": [k for x in centers for k in x["seed_child_ids"]]}],
                ["actual_terminal_and_turn_completion_witness_not_yet_visible"], [24, 25, 53, 61]))
            continue
        if a["level"] > c["level"] or c["level"] != trend["level"] - 1:
            missing.append("comparison_skips_or_mixes_level")
        if a['level']<c['level']:
            from divergence_analysis import reference_basis
            if not reference_basis(e,trend,previous,last,a,c)['verified']:
                missing.append('lower_reference_connection_basis_not_proved')
        if not leg_has_direction(a, direction) or not leg_has_direction(c, direction):
            missing.append("comparison_is_not_same_direction")
        if c["source_primitive_span"][0] < last["source_primitive_span"][1]:
            missing.append("terminal_movement_is_not_after_last_owned_center")
        if not turn or not e.complete(turn) or not connected(c, turn) or not leg_has_direction(turn, opposite(direction)):
            missing.append("completed_lower_level_turn_after_actual_terminal_missing")
        newer = (c["actual_range"]["high"] > a["actual_range"]["high"] if direction == "up"
                 else c["actual_range"]["low"] < a["actual_range"]["low"])
        if not newer:
            missing.append("terminal_did_not_make_new_price_extreme")
        context = [e.nodes[k] for k in trend.get("child_ids", []) if k in e.nodes and e.complete(e.nodes[k])
                   and e.nodes[k]["source_primitive_span"][0] < c["source_primitive_span"][0]]
        context_range = union(context) if context else None
        if context_range is None or (c["actual_range"]["high"] < context_range["high"] if direction == "up"
                else c["actual_range"]["low"] > context_range["low"]):
            missing.append("proposed_terminal_not_extreme_of_prior_trend_context")
        primitive_mode = c["kind"] == "primitive_segment"
        minimum_model = e.minimum_components([a, c, turn], trend['level'])
        if primitive_mode:
            missing.append("comparison_uses_minimum_segment_atoms_not_completed_sublevel_types")
        clocks = [e.available(x) for x in centers]
        clocks += [e.available(x, x["extent_evidence"]["availability"]) for x in centers if x.get("extent_evidence")]
        clocks += [e.proof_available(x) for x in (pproof, cproof) if x.get("availability")]
        clocks += [e.available(x) for x in (a, c, turn) if x and e.complete(x)]
        known = clock_union(clocks)
        point = e.point(c, side)
        invalidating_turn = bool(turn and e.complete(turn) and
            (turn['actual_range']['high'] > c['actual_range']['high'] if side=='sell'
             else turn['actual_range']['low'] < c['actual_range']['low']))
        initial_break = (_price_break(e,side,point['price'],point['raw_i']+1,known['complete_prefix_count'])
                         if point['raw_i'] is not None and known else None)
        initially_invalid = invalidating_turn or initial_break is not None
        if initially_invalid:
            missing.append('terminal_extreme_already_broken_before_initial_confirmation')
        # A later raw price in the same arrival batch does not erase the
        # already completed terminal/turn geometry. A contradictory turn does.
        geometric = not [key for key in missing if key != 'terminal_extreme_already_broken_before_initial_confirmation'
                         and not (minimum_model and key == 'comparison_uses_minimum_segment_atoms_not_completed_sublevel_types')] and not invalidating_turn
        force = force_comparison(a, c, direction, e.raw, series,context=last,
                                 allow_lower_reference=True) if geometric else None
        if force is not None:
            force["terminal_actual_extreme_in_declared_window"] = (point["raw_i"] is not None
                    and c["start_i"] < point["raw_i"] <= c["end_i"])
            force['auxiliary_support_usable'] = (force.get('auxiliary_support_usable',False)
                                                 and force['terminal_actual_extreme_in_declared_window'])
        if geometric:
            if not force["available"]:
                missing.append(force["reason"])
            elif not force["auxiliary_weaker"]:
                missing.append("computed_MACD_area_does_not_support_weaker_terminal")
            elif not force.get('auxiliary_support_usable'):
                missing.append('MACD_context_or_geometry_window_does_not_support_terminal_measurement')
            missing.append("MACD_and_price_rate_are_auxiliary_not_exact_original_strength_proof")
        row = record("first", side, trend["level"], [trend["id"], a["id"], c["id"]],
            point, clocks,
            [{"stage": "same_level_trend_with_at_least_two_independent_centers", "relations": relations,
              "trend_id": trend["id"], "center_ids": [x["id"] for x in centers]},
             {"stage": "previous_comparable", "node_ids": [a["id"]]},
             {"stage": "actual_terminal_and_new_extreme", "node_ids": [c["id"]], "new_extreme": newer},
             {"stage": "completed_lower_level_turn", "node_ids": [turn["id"]] if turn else []}],
            missing, [24, 25, 43, 53, 61], comparison=force, structural_chain_complete=geometric and not primitive_mode,
            minimum_segment_candidate_chain_complete=geometric and minimum_model,
            trend_id=trend["id"], terminal_id=c["id"], turn_id=turn["id"] if turn else None,
            interval_nesting=_interval_nesting(e,c,direction,series),
            invalidation={"kind": "new_continuation_extreme_or_stronger_terminal_measurement",
                          "price": c["actual_range"]["low" if side == "buy" else "high"]})
        if initially_invalid:
            row['status']='rejected'
            row['current_validity']={'status':'rejected_at_initial_knowledge','known_at':known,
                'reason':'confirmation_witness_already_broke_proposed_terminal',
                'invalidating_component_ids':[turn['id']] if invalidating_turn else [],
                'raw_break':initial_break}
        else:
            row['current_validity']=_current_validity(e,side,point,known)
        rows.append(row)
    return rows


def _stream_first_points(e, series, existing):
    """Named first-point candidate views over the selected completed stream.

    A first turn may return into B. Its terminal must not depend on B's later
    nonreturn/third-point state. Scan the prefix BEFORE each proposed terminal,
    preserving that center view and joining the actual selection/turn clocks.
    The view never replaces a completed type or certifies strict divergence.
    """
    if (e.publications is None or
            e.graph.get('dag_scope') != 'selected_view_and_frozen_evidence_dependencies_only'):
        return []
    from recursive_types import Registry, scan_centers, center_relation
    covered=set()
    for row in existing:
        if row.get('point',{}).get('raw_i') is None:
            continue
        proof=next((x for x in row['evidence_chain']
                    if x['stage']=='same_level_trend_with_at_least_two_independent_centers'),None)
        ids=(proof or {}).get('center_ids',[])[-2:]
        if len(ids)==2:
            # A center pair can have several distinct terminal/turn attempts.
            # An owned attempt (including a failed one) covers only that same
            # movement chain, not every later first-point candidate around B.
            covered.add((row['level'],tuple(tuple(e.nodes[k]['seed_child_ids']) for k in ids),
                         row.get('terminal_id'),row.get('turn_id')))
    rows=[]
    for layer in e.graph.get('levels',[]):
        level=layer['level'];stream=[]
        for node in e.sequence(level-1):
            if not e.complete(node):
                break
            stream.append(node)
        for index in range(3,len(stream)-1):
            terminal,turn=stream[index:index+2]
            direction=orientation(terminal)
            if direction not in ('up','down') or not leg_has_direction(terminal,direction):
                continue
            if not connected(terminal,turn) or not leg_has_direction(turn,opposite(direction)):
                continue
            prefix=stream[:index];registry=Registry()
            for node in prefix:registry.add(node)
            centers,_=scan_centers(prefix,level,registry)
            if len(centers)<2:
                continue
            previous,last=centers[-2:]
            relation=center_relation(previous,last)
            if not relation.startswith('newborn_'+direction):
                continue
            seeds=tuple(tuple(c['seed_child_ids']) for c in (previous,last))
            if (level,seeds,terminal['id'],turn['id']) in covered:
                continue
            prior_ids=previous.get('closed_break_evidence',{}).get('departure_ids',[])
            if len(prior_ids)!=1:
                continue
            prior=e.nodes.get(prior_ids[0])
            if (not prior or not e.complete(prior) or prior['level']!=terminal['level']
                    or not leg_has_direction(prior,direction)):
                continue
            boundary=last['zg'] if direction=='up' else last['zd']
            if not (terminal['end_price']>boundary if direction=='up' else terminal['end_price']<boundary):
                continue
            earlier=prefix[previous['_scan']['seed_at']:]
            field='high' if direction=='up' else 'low'
            extreme=terminal['actual_range'][field]
            if not (extreme>max(x['actual_range'][field] for x in earlier) if direction=='up'
                    else extreme<min(x['actual_range'][field] for x in earlier)):
                continue
            side='sell' if direction=='up' else 'buy';point=e.point(terminal,side)
            if point['raw_i'] is None or not terminal['start_i']<point['raw_i']<=terminal['end_i']:
                continue
            force=force_comparison(prior,terminal,direction,e.raw,series,context=last)
            primitive=any(x['kind']=='primitive_segment' for x in (prior,terminal,turn))
            # This is a weakening-supported hypothesis. Merely making a new
            # extreme must not flood the chart with new first-point labels.
            if primitive and not force.get('auxiliary_support_usable'):
                continue
            force['terminal_actual_extreme_in_declared_window']=True
            clocks=[e.available(x) for x in prefix+[terminal,turn]]
            known=clock_union(clocks)
            if not known or not e.visible(known):
                continue
            broken=_price_break(e,side,point['price'],point['raw_i']+1,known['complete_prefix_count'])
            missing=['MACD_and_price_rate_are_auxiliary_not_exact_original_strength_proof']
            if primitive:missing.append('comparison_uses_minimum_segment_atoms_not_completed_sublevel_types')
            if broken is not None:missing.append('terminal_extreme_already_broken_before_initial_confirmation')
            context={'schema':'chanlun.first-point-context.v1','level':level,'direction':direction,
                     'view':'observed_selected_child_prefix_before_terminal',
                     'centers':[{'seed_child_ids':c['seed_child_ids'],'core':[c['zd'],c['zg']],
                                 'z_range':[c['dd'],c['gg']],
                                 'actual_range':c['actual_range'],
                                 'source_raw_span':c['source_raw_span']} for c in (previous,last)],
                     'center_relation':relation,
                     'prefix_child_ids':[x['id'] for x in prefix],
                     'terminal_id':terminal['id'],'turn_id':turn['id'],'known_at':known,
                     'changes_selected_decomposition':False,'strict_divergence_certificate':False}
            key=[level,seeds,prior['id'],terminal['id']]
            row=record('first',side,level,key,point,clocks,
                [{'stage':'observed_same_level_trend_centers','centers':context['centers']},
                 {'stage':'previous_comparable','node_ids':[prior['id']]},
                 {'stage':'actual_terminal_and_new_extreme','node_ids':[terminal['id']],'new_extreme':True},
                 {'stage':'completed_lower_level_turn','node_ids':[turn['id']]}],
                missing,[21,24,25,37,43,53,61],comparison=force,terminal_id=terminal['id'],
                turn_id=turn['id'],trend_context=context,
                structural_chain_complete=not primitive,
                minimum_segment_candidate_chain_complete=primitive,
                initialization_scope='minimum_segment_pattern' if primitive else 'completed_sublevel_types',
                invalidation={'kind':'new_continuation_extreme_or_stronger_terminal_measurement','price':point['price']})
            if broken is not None:
                row['status']='rejected'
                row['current_validity']={'status':'rejected_at_initial_knowledge','known_at':known,
                                         'reason':'confirmation_witness_already_broke_proposed_terminal',
                                         'invalidating_component_ids':[],'raw_break':broken}
            else:row['current_validity']=_current_validity(e,side,point,known)
            rows.append(row)
    return rows


def _first_points(e, series):
    owned=_owned_first_points(e,series)
    observed=_stream_first_points(e,series,owned)
    resolved={(row['level'],row['side'],tuple(tuple(c['seed_child_ids'])
              for c in row['trend_context']['centers'])) for row in observed}
    def unresolved_placeholder(row):
        if row.get('point',{}).get('raw_i') is not None:
            return False
        stage=next((x for x in row['evidence_chain'] if x['stage']=='same_level_trend_centers'),{})
        relations=stage.get('relations',[])
        ids=relations[-1].get('center_ids',[]) if relations else []
        return (len(ids)==2 and (row['level'],row['side'],
                tuple(tuple(e.nodes[k]['seed_child_ids']) for k in ids)) in resolved)
    return [row for row in owned if not unresolved_placeholder(row)]+observed


def _third_after_origin(e, center, origin, side):
    """44's necessary third condition after the lower origin, not an old third.

    The center is a fixed geometric reference from the last completed child
    type. A touch-price predicate does not by itself prove its identity break.
    """
    result = {"status": "not_observed", "necessary_condition_met": False,
              "sufficient_for_outer_reversal": False, "center_id": center["id"],
              "center_structural_key": center.get("structural_key", center["seed_child_ids"]),
              "level": center["level"], "side": side,
              "origin_terminal_id": origin["id"], "known_at": None,
              "core": [center["zd"], center["zg"]], "examined_child_ids": []}
    stream = e.sequence(center["level"] - 1)
    index = next((i for i, x in enumerate(stream) if x["id"] == origin["id"]), None)
    if index is None:
        return {**result, "reason": "origin_not_in_selected_sublevel_sequence"}
    positions = {x["id"]: i for i, x in enumerate(stream)}
    if any(k not in positions or positions[k] > index for k in center["seed_child_ids"]):
        return {**result, "reason": "last_sublevel_center_not_formed_before_origin"}
    direction = "down" if side == "sell" else "up"
    boundary = center["zd" if side == "sell" else "zg"]
    previous = origin; departure = None; unproved_departure = None
    failed_returns = []
    for child in stream[index + 1:]:
        if not e.complete(child):
            break
        if not connected(previous, child):
            return {**result, "reason": "sublevel_chain_has_a_gap_after_origin"}
        result["examined_child_ids"].append(child["id"])
        previous = child
        if unproved_departure is not None:
            outside = (child['actual_range']['high'] < center['zd']
                       or child['actual_range']['low'] > center['zg'])
            if outside:
                # The first complete outside return closes this attempt.
                # A later reentry cannot restart the old center's third test.
                if leg_has_direction(child, opposite(direction)):
                    return {**result, "reason": "first_return_is_not_opposite_completed_type",
                            "departure_id": unproved_departure["id"]}
                continue
            unproved_departure = None
        if departure is None:
            outside = child["end_price"] < boundary if side == "sell" else child["end_price"] > boundary
            if outside and leg_has_direction(child, direction):
                departure = child
            continue
        if not leg_has_direction(child, opposite(direction)):
            # Do not merge this unproved continuation. As in the ordinary
            # third-point scan, a real reentry permits a genuinely new chain.
            unproved_departure = (departure if child['actual_range']['high'] < center['zd']
                                   or child['actual_range']['low'] > center['zg'] else None)
            departure = None
            continue
        price = child["actual_range"]["high" if side == "sell" else "low"]
        predicate = price <= boundary if side == "sell" else price >= boundary
        strict = price < boundary if side == "sell" else price > boundary
        primitive = departure["kind"] == "primitive_segment" or child["kind"] == "primitive_segment"
        known = clock_union([e.available(center), e.available(departure), e.available(child)])
        attempt = {"departure_id": departure["id"], "return_id": child["id"],
                   "return_is_first": True, "price_condition": predicate,
                   "return_extreme": price, "boundary": boundary,
                   "center_break_price_proof": strict, "boundary_touch": price == boundary,
                   "known_at": known}
        # Lesson 20's inclusive price observation is weaker than the third
        # condition required by 44. Lesson 54 keeps an exact touch inside the
        # old center's oscillation; only strict nonreturn establishes this
        # necessary (never sufficient) third-point structure.
        if strict and not primitive:
            return {**result, **attempt, "status": "structure_observed",
                    "necessary_condition_met": True,
                    "failed_return_attempts": failed_returns,
                    "reason": "completed_departure_then_first_completed_subtype_nonreturn"}
        failed_returns.append(attempt)
        departure = None
    if unproved_departure is not None:
        return {**result, "reason": "first_return_is_not_opposite_completed_type",
                "departure_id": unproved_departure["id"]}
    if departure:
        return {**result, "status": "pending_first_return", "departure_id": departure["id"],
                "known_at": clock_union([e.available(center), e.available(departure)]), "failed_return_attempts": failed_returns,
                "reason": "first_opposite_return_not_yet_complete"}
    return {**result, "failed_return_attempts": failed_returns,
            "reason": "no_corresponding_completed_third_chain_after_origin"}


def _outer_reversal(e, parent, side):
    """Observe an actual following outer type; never infer one from two children."""
    result = {"status": "not_observed", "observed": False, "outer_type_id": parent["id"],
              "outer_level": parent["level"], "known_at": None,
              "lower_origin_causality_certified": False}
    stream = e.sequence(parent["level"])
    index = next((i for i, x in enumerate(stream) if x["id"] == parent["id"]), None)
    if not e.complete(parent) or index is None:
        return {**result, "reason": "old_outer_type_not_complete_in_selected_view"}
    if index + 1 >= len(stream):
        return {**result, "reason": "no_completed_following_outer_type"}
    following = stream[index + 1]
    if (following["id"] not in e.selected_units or not e.complete(following)
            or not connected(parent, following)):
        return {**result, "reason": "following_outer_type_not_completed_connected_selected"}
    expected = "downtrend" if side == "sell" else "uptrend"
    transition = following["kind"] == "consolidation"
    reverse = following["kind"] == expected
    centers = [e.nodes[k] for k in parent.get("owned_center_ids", []) if k in e.nodes and e.center(e.nodes[k])]
    last = centers[-1] if centers else None
    reentered = bool(last and following["actual_range"]["low"] <= last["zg"]
                     and following["actual_range"]["high"] >= last["zd"])
    return {**result, "status": "opposite_completed_outer_trend_observed" if reverse
            else "completed_outer_consolidation_observed" if transition else "following_type_not_opposite",
            "observed": reverse, "completed_outer_transition_observed": transition or reverse,
            "following_type_id": following["id"], "following_kind": following["kind"],
            "source_primitive_spans": [parent["source_primitive_span"], following["source_primitive_span"]],
            "following_actual_range": following["actual_range"],
            "returned_to_last_outer_center": reentered,
            "known_at": clock_union([e.available(parent), e.available(following)])}


def _small_to_large_progress(e, anchor, base, parent):
    centers = [e.nodes[k] for k in base.get("owned_center_ids", []) if k in e.nodes and e.center(e.nodes[k])]
    terminal = e.nodes[anchor["terminal_id"]]
    third = (_third_after_origin(e, centers[-1], terminal, anchor["side"]) if centers else
             {"status": "not_observed", "necessary_condition_met": False, "known_at": None,
              "sufficient_for_outer_reversal": False, "reason": "last_sublevel_center_missing"})
    return {"origin_candidate": {"pattern_id": anchor["id"], "level": anchor["level"],
                "point": anchor["point"], "known_at": anchor["known_at"],
                "strict_force_proof": False, "evidence_quality": "MACD_auxiliary_origin_candidate"},
            "operating_type_id": parent["id"], "operating_level": parent["level"],
            "operating_kind": parent["kind"], "terminal_subtype_id": base["id"],
            "necessary_third_condition": third, "outer_reversal": _outer_reversal(e, parent, anchor["side"]),
            "necessary_is_sufficient": False, "strict_original": False,
            "source_refs": source_refs([43, 44, 53])}


def _second_points(e, first_rows, series):
    rows = []
    for anchor in first_rows:
        if not (anchor.get("structural_chain_complete") or
                anchor.get('minimum_segment_candidate_chain_complete')):
            continue
        terminal = e.nodes[anchor["terminal_id"]]
        # Direct 21/101 route, and the explicitly named lower-level 53 route.
        routes = [(anchor["level"], terminal, "same_level_first_point_candidate", None)]
        outer_level = anchor["level"] + 1
        for parent in e.nodes.values():
            if parent["id"] not in e.selected_units or parent.get("kind") not in TYPES or parent.get("level") != outer_level:
                continue
            # An active outer context need not be a completed outer movement.
            # A declared completed context, however, cannot borrow the earlier
            # child clocks while its own completion/publication is unavailable.
            if parent.get('complete') and not e.complete(parent):
                continue
            candidates = [e.nodes[k] for k in parent.get("child_ids", []) if k in e.nodes]
            ending_direction = "down" if anchor["side"] == "buy" else "up"
            terminal_same = next((x for x in reversed(candidates) if orientation(x) == ending_direction), None)
            matches = [x for x in candidates if x.get("level") == outer_level - 1
                       and x["start_i"] <= terminal["start_i"] <= terminal["end_i"] <= x["end_i"]
                       and orientation(x) == ending_direction and x is terminal_same]
            if matches:
                extreme = "low" if anchor["side"] == "buy" else "high"
                own_centers = [e.nodes[k] for k in parent.get("owned_center_ids", []) if k in e.nodes]
                if (own_centers and all(e.center(x) for x in own_centers)
                        and matches[-1]["actual_range"][extreme] == parent["actual_range"][extreme]):
                    routes.append((outer_level, matches[-1], "lesson53_small_to_large_without_same_level_first", parent))
        for level, base, route, parent in routes:
            stream = e.sequence(level - 1); index = next((i for i, x in enumerate(stream) if x["id"] == base["id"]), None)
            if index is None or index + 1 >= len(stream):
                continue
            rebound = stream[index + 1]; pullback = stream[index + 2] if index + 2 < len(stream) else None
            side = anchor["side"]; rebound_direction = "up" if side == "buy" else "down"
            missing = []
            if not e.complete(base) or not e.complete(rebound) or not connected(base, rebound) or not leg_has_direction(rebound, rebound_direction):
                missing.append("first_sublevel_rebound_not_completed_connected_opposite")
            if not pullback or not e.complete(pullback) or not connected(rebound, pullback) or not leg_has_direction(pullback, opposite(rebound_direction)):
                missing.append("first_sublevel_retest_not_completed_connected_opposite")
            point = e.point(pullback, side) if pullback and e.complete(pullback) else {"raw_i": None, "price": None}
            weaker_price = (point["price"] < anchor["point"]["price"] if side == "buy"
                            else point["price"] > anchor["point"]["price"]) if point["price"] is not None else None
            primitive_mode = any(x and x['kind'] == 'primitive_segment' for x in (base, rebound, pullback))
            if primitive_mode:
                missing.append("minimum_segment_atoms_are_not_completed_sublevel_types")
            if not (anchor.get("comparison") or {}).get("auxiliary_support_usable"):
                missing.append("first_point_strength_support_not_established")
            comparison = None
            if route.startswith("lesson53") and weaker_price and pullback and not missing:
                comparison = force_comparison(base, pullback, opposite(rebound_direction), e.raw, series)
                if not comparison.get("available") or not comparison.get("auxiliary_support_usable"):
                    missing.append("small_to_large_new_extreme_requires_comparable_weakness_evidence")
            if not route.startswith("lesson53"):
                # 101 explicitly permits below-first weak second points. Never
                # reject solely on that price inequality; retain anchor quality.
                quality = "same_level_first_point_auxiliary_candidate"
            else:
                quality = "nested_lower_level_first_point_auxiliary_candidate"
            clocks = [anchor["availability"]] + [e.available(x) for x in (base, rebound, pullback)
                                                  if x and e.complete(x)]
            refs=[anchor["id"],route,base["id"],rebound["id"],pullback["id"] if pullback else None]
            if parent:
                refs.append(parent['id'])
                if parent.get('complete'):
                    clocks.append(e.available(parent))
            row = record("second", side, level, refs,
                point, clocks,
                [{"stage": "first_point_origin", "pattern_id": anchor["id"], "route": route,
                  "anchor_level": anchor["level"], "anchor_evidence_quality": quality},
                 {"stage": "first_completed_sublevel_rebound", "node_ids": [rebound["id"]]},
                 {"stage": "first_sublevel_retest", "node_ids": [pullback["id"]] if pullback else [],
                  "lower_than_first_buy_or_higher_than_first_sell": weaker_price}],
                missing, [21, 43, 44, 53, 101] if parent else [21, 53, 101], origin_route=route, anchor_pattern_id=anchor["id"],
                first_rebound_id=rebound["id"], first_return_id=pullback["id"] if pullback else None,
                initialization_scope='minimum_segment_pattern' if primitive_mode else 'completed_sublevel_types',
                weak_price_case=weaker_price, requires_hold_first_point_price=False,
                anchor_evidence_quality=quality, comparison=comparison,
                invalidation={"kind": "retest_type_unfinished_or_origin_chain_replaced", "price": point["price"]})
            row["second_point_candidate"] = {"status": row["status"], "known_at": row["known_at"],
                "base_type_id": base["id"], "rebound_id": rebound["id"],
                "first_retest_id": pullback["id"] if pullback else None,
                "weak_price_case": weaker_price, "strict_force_proof": False,
                "scope": "completed_rebound_and_first_retest_structure_not_outer_reversal"}
            if parent:
                row['operating_context']={'type_id':parent['id'],'kind':parent['kind'],
                    'complete':bool(parent.get('complete')),
                    'clock_policy':'completed_type_publication_required' if parent.get('complete') else
                                   'active_selected_context_not_a_completed_outer_type',
                    'publication_clock':e.available(parent) if parent.get('complete') else None}
                known = row["known_at"]
                at_first = Evidence(e.graph, e.raw, min(e.cutoff, known["complete_prefix_count"] - 1), known["observed_at"])
                row["small_to_large"] = _small_to_large_progress(at_first, anchor, base, parent)
                row["current_small_to_large"] = _small_to_large_progress(e, anchor, base, parent)
            rows.append(row)
    return rows


def _structural_nesting(e, rows):
    """Book37/44/61/63: owned internal evidence, never timeframe voting.

    Kept outside historical pattern facts. Later sublevel publications cannot
    be written into an earlier point's initial evidence or change its clock.
    """
    descendants = {}; known_cache = {}

    def owned(node):
        if node['id'] not in descendants:
            found = {}; pending = [node]
            while pending:
                part = pending.pop()
                if part['id'] in found:
                    continue
                found[part['id']] = part
                pending.extend(e.nodes[k] for k in part.get('child_ids', []) if k in e.nodes)
            descendants[node['id']] = found
        return descendants[node['id']]

    def span(node):
        leaves = [n for n in owned(node).values() if not n.get('child_ids')]
        spans = [n.get('source_raw_span', [n['start_i'], n['end_i']]) for n in leaves]
        return [min(s[0] for s in spans), max(s[1] for s in spans)]

    def visible(clock, bound):
        try:
            return bool(bound and e.visible(clock) and
                        clock['complete_prefix_count'] <= bound['complete_prefix_count'] and
                        instant(clock['observed_at']) <= instant(bound['observed_at']))
        except (KeyError, TypeError, ValueError, AttributeError):
            return False

    def known_tree(node, bound):
        if not node or not bound:
            return False
        key = (node['id'], bound.get('complete_prefix_count'), bound.get('observed_at'))
        if key not in known_cache:
            known_cache[key] = all(part['id'] in e.fact_ids and e.complete(part) and
                visible(e.available(part), bound) and all(k in e.nodes and e.center(e.nodes[k]) and
                    visible(e.available(e.nodes[k]), bound) for k in part.get('owned_center_ids', []))
                for part in owned(node).values())
        return known_cache[key]

    def description(ident, role, expected, bound):
        node = e.nodes.get(ident)
        if not known_tree(node, bound):
            return {'role':role, 'status':'component_not_complete_or_not_known'}
        if node['level'] != expected:
            return {'role':role, 'status':'component_level_mismatch'}
        return {'role':role, 'id':ident, 'level':node['level'], 'kind':node['kind'],
                'status':'minimum_segment_candidate' if node['kind']=='primitive_segment' else 'completed_sublevel_type',
                'source_raw_span':span(node), 'actual_range':deepcopy(node['actual_range']),
                'known_at':e.available(node)}

    def evidence(row, roles, focus, bound):
        parts = [description(ident, role, row['level']-1, bound) for role, ident in roles]
        usable = bool(known_tree(focus, bound) and focus['level']==row['level']-1)
        lower = []; overlaps = []
        if usable:
            inside = owned(focus); outer_span = span(focus)
            for candidate in rows:
                if candidate['level'] >= row['level'] or not visible(pattern_clock(candidate), bound):
                    continue
                point = candidate.get('point') or {}; index = point.get('raw_i')
                if index is None or not outer_span[0] <= index <= outer_span[1]:
                    continue
                ident = candidate.get('terminal_id') if candidate['pattern']=='first' else candidate.get('first_return_id') if candidate['pattern']=='second' else candidate.get('return_id')
                node = e.nodes.get(ident)
                v = candidate.get('current_validity') or {}
                formation=candidate.get('formation')
                failed = (formation['status']=='not_formed' if formation else candidate['status']=='rejected' or v.get('status')=='not_established' or
                          v.get('status') in ('invalidated','rejected_at_initial_knowledge') and
                          visible(v.get('invalidated_at') or v.get('known_at'), bound))
                item = {'pattern_id':candidate['id'], 'pattern':candidate['pattern'],
                        'side':candidate['side'], 'level':candidate['level'],
                        'point':deepcopy(point), 'known_at':pattern_clock(candidate), 'terminal_id':ident}
                if formation:item['formation_status']=formation['status']
                nested = bool(ident in inside and known_tree(node, bound) and
                              outer_span[0] <= span(node)[0] <= span(node)[1] <= outer_span[1])
                checked = point.get('actual_wick_verified') is True and (formation['status']=='formed' if formation else
                    v.get('status') in ('no_price_invalidation_observed','invalidated'))
                if nested and not failed and checked:
                    lower.append({**item, 'relation':'same_direction_candidate' if candidate['side']==row['side'] else 'different_direction_observation',
                                  'strict_confirmation':False})
                elif nested and v.get('status')=='invalidated' and visible(v.get('invalidated_at'), bound):
                    lower.append({**item, 'relation':'invalidated_internal_observation',
                                  'strict_confirmation':False})
                elif nested and not failed:
                    lower.append({**item, 'relation':'unverified_internal_observation',
                                  'strict_confirmation':False})
                elif not nested:
                    overlaps.append({**item, 'relation':'time_overlap_without_owned_terminal_proof'})
        comparisons = []
        for step in (row.get('interval_nesting') or {}).get('steps', []):
            scope = e.nodes.get(step.get('scope_id'))
            if not scope or not usable or scope['id'] not in owned(focus) or not visible(step.get('known_at'), bound):
                continue
            ids = step.get('compared_ids', [])
            if len(ids)!=2 or step.get('level')!=scope['level'] or step.get('comparison_level')!=scope['level']-1 or not all(
                    k in scope.get('child_ids', []) and known_tree(e.nodes[k], bound) for k in ids):
                continue
            comparisons.append({k:deepcopy(step.get(k)) for k in ('level','comparison_level','scope_id','compared_ids','center_ids',
                'context_kind','new_extreme','terminal_is_scope_extreme','known_at','auxiliary_weakening_observed','closed_MA_weakening_observed','status')})
        missing = []
        if not parts or any('id' not in p for p in parts):
            missing.append('completed_same_sublevel_components_missing')
        if any(p.get('kind')=='primitive_segment' for p in parts):
            missing.append('minimum_segments_do_not_certify_internal_completed_types')
        if not any(p['relation']=='same_direction_candidate' for p in lower):
            missing.append('owned_internal_lower_point_not_observed')
        missing.append('strict_original_force_and_trigger_confirmation_not_proved')
        return {'components':parts, 'internal_comparisons':comparisons, 'lower_points':lower,
                'overlap_only_points':overlaps, 'missing':missing,
                'status':'candidate_evidence_only' if usable else 'internal_evidence_incomplete',
                'strict_confirmation':False}

    result = {}
    current = clock_union([{'required_raw_i':e.cutoff, 'complete_prefix_count':e.cutoff+1,
                            'observed_at':e.as_of.isoformat()}]) if e.as_of and e.cutoff>=0 else None
    for row in rows:
        if row['pattern']=='first':
            roles = [('terminal',row.get('terminal_id')),('opposite_turn',row.get('turn_id'))]
            focus_id = row.get('terminal_id')
        elif row['pattern']=='second':
            roles = [('origin',(row.get('second_point_candidate') or {}).get('base_type_id')),
                     ('first_rebound',row.get('first_rebound_id')),('first_retest',row.get('first_return_id'))]
            focus_id = row.get('first_return_id')
        else:
            roles = [('departure',row.get('departure_id')),('first_return',row.get('return_id'))]
            focus_id = row.get('return_id')
        focus = e.nodes.get(focus_id); initial = pattern_clock(row)
        result[row['id']] = {'operating_level':row['level'], 'terminal_role':row['pattern'],
            'focus_node_id':focus_id, 'timeframe_assignment':'not_inferred_from_chart_period',
            'at_initial_knowledge':evidence(row,roles,focus,initial),
            'at_observation':evidence(row,roles,focus,current or initial),
            'initial_known_at':initial, 'observation_at':e.as_of.isoformat() if e.as_of else None,
            'observation_clock_known':bool(current),
            'source_lessons':[37,44,53,61,63], 'strict_confirmation':False}
    return {'schema':'chanlun.structural-nesting.v1', 'records':result,
            'minimum_resolution':e.graph.get('minimum_resolution'),
            'basis':'selected_owned_recursive_structure_not_calendar_timeframe_alignment',
            'strict_confirmation':False}


def _second_first_links(e, rows, nesting):
    """Verify same-root, adjacent-level same-extreme ownership, not a B2 gate."""
    scope_id = (e.graph.get('scope_identity') or {}).get('id')
    by_id = {row['id']:row for row in rows}

    def path(start, target, seen=None):
        seen = set() if seen is None else seen
        if not start or start in seen or start not in e.nodes:
            return None
        if start == target:
            return [start]
        seen.add(start)
        for child in e.nodes[start].get('child_ids', []):
            found = path(child, target, seen)
            if found:
                return [start] + found
        return None

    def visible(clock, bound):
        return bool(clock and bound and e.visible(clock)
            and clock['complete_prefix_count'] <= bound['complete_prefix_count']
            and instant(clock['observed_at']) <= instant(bound['observed_at']))

    records = {}
    for parent in rows:
        if parent['pattern'] != 'second':
            continue
        proof = nesting['records'][parent['id']]
        initial = pattern_clock(parent)
        current = ({'required_raw_i':e.cutoff, 'complete_prefix_count':e.cutoff + 1,
                    'observed_at':e.as_of.isoformat()} if e.as_of and e.cutoff >= 0 else initial)
        record = {'parent_pattern_id':parent['id'], 'parent_level':parent['level'],
                  'scope_id':scope_id, 'initial_known_at':initial,
                  'observation_at':e.as_of.isoformat() if e.as_of else None,
                  'at_initial_knowledge':[], 'at_observation':[]}
        for phase, bound in (('at_initial_knowledge', initial), ('at_observation', current)):
            if ((parent.get('formation') or {}).get('status') != 'formed'
                    or parent.get('scope_id', scope_id) != scope_id or not visible(initial, bound)):
                continue
            for item in proof[phase]['lower_points']:
                child = by_id.get(item['pattern_id'])
                if (not child or child['pattern'] != 'first' or child['side'] != parent['side']
                        or child['level'] != parent['level'] - 1
                        or child.get('scope_id', scope_id) != scope_id
                        or (child.get('formation') or {}).get('status') != 'formed'):
                    continue
                a, b = parent.get('point') or {}, child.get('point') or {}
                if (not a.get('actual_wick_verified') or not b.get('actual_wick_verified')
                        or a.get('raw_i') is None or a.get('raw_i') != b.get('raw_i')
                        or a.get('price') != b.get('price')):
                    continue
                ownership = path(parent.get('first_return_id'), child.get('terminal_id'))
                if not ownership:
                    continue
                known = clock_union([initial, pattern_clock(child)] + [e.available(e.nodes[k]) for k in ownership])
                if not visible(known, bound):
                    continue
                record[phase].append({'id':'second-first-link:' + digest([scope_id, parent['id'], child['id'], ownership, a['raw_i'], a['price']])[:24],
                    'scope_id':scope_id, 'parent_pattern_id':parent['id'], 'child_pattern_id':child['id'],
                    'parent_level':parent['level'], 'child_level':child['level'], 'side':parent['side'],
                    'first_return_id':parent['first_return_id'], 'child_terminal_id':child['terminal_id'],
                    'ownership_path':ownership, 'point':deepcopy(a), 'known_at':known,
                    'relation':'verified_same_root_same_extreme', 'independent_formations_verified':True,
                    'strict_confirmation':False, 'strict_original':False})
        records[parent['id']] = record
    return {'schema':'chanlun.second-first-links.v1', 'records':records,
            'scope_id':scope_id, 'cross_root_relations_proved':False,
            'required_for_second_formation':False, 'strict_original':False}


def _minimum_evaluation_basis(e, row):
    if row['level'] != 0:
        return None
    ids = []
    for stage in row['evidence_chain']:
        ids.extend(stage.get('node_ids', []))
        for relation in stage.get('relations', []):
            for ident in relation.get('center_ids', []):
                ids.extend(e.nodes.get(ident, {}).get('seed_child_ids', []))
        for center in stage.get('centers', []):
            ids.extend(center.get('seed_child_ids', []))
    for key in ('terminal_id', 'turn_id', 'first_rebound_id', 'first_return_id', 'departure_id', 'return_id'):
        if row.get(key):
            ids.append(row[key])
    base = (row.get('second_point_candidate') or {}).get('base_type_id')
    if base:
        ids.append(base)
    if not e.minimum_components([e.nodes.get(k) for k in dict.fromkeys(ids)], row['level']):
        return None
    return {'kind':'selected_minimum_segments', 'minimum_resolution':e.graph['minimum_resolution'],
            'finer_structure_verified':False, 'source_lessons':[63,83,84]}


def _formation_decisions(e, rows, third_rows):
    """Final, scoped structural verdicts; never a price-survival backtest.

    Raw research matches remain for replay compatibility. Product consumers
    must use this ledger. A failed named predicate is not a claim that no
    point can exist in a different decomposition or finer unavailable source.
    """
    from divergence_analysis import terminal_context
    by_id={row['id']:row for row in rows}
    ignored={'MACD_and_price_rate_are_auxiliary_not_exact_original_strength_proof',
             'computed_MACD_area_does_not_support_weaker_terminal',
             'MACD_context_or_geometry_window_does_not_support_terminal_measurement',
             'incomparable_level_or_direction', 'visible_close_window_missing',
             'first_point_strength_support_not_established',
             'small_to_large_new_extreme_requires_comparable_weakness_evidence',
             'terminal_extreme_already_broken_before_initial_confirmation'}
    labels={
        'first_return_reentered_core':('首次回试进入中枢', [20,54]),
        'first_return_touched_core':('首次回试触及中枢边界', [54]),
        'minimum_segment_atoms_are_not_completed_sublevel_types':('构件为线段，未构成所需的完整次级走势', [17,61]),
        'comparison_uses_minimum_segment_atoms_not_completed_sublevel_types':('比较构件为线段，未构成完整次级走势', [37]),
        'first_return_not_completed_or_not_yet_visible':('首次回试尚未完成', [20,61]),
        'leave_then_first_opposite_subtype_chain_not_proved':('离开与首次反向回试不接续', [20,61]),
        'unique_completed_previous_and_actual_terminal_same_direction_types_missing':('同向前段与末段未构成唯一完整比较', [24,37]),
        'actual_terminal_and_turn_completion_witness_not_yet_visible':('末段与反向走势尚未完成', [24,43]),
        'first_sublevel_rebound_not_completed_connected_opposite':('首次反向次级走势尚未完成', [21,101]),
        'first_sublevel_retest_not_completed_connected_opposite':('首次次级回试尚未完成', [21,101]),
        'completed_lower_level_turn_after_actual_terminal_missing':('末段后的次级反向走势尚未完成', [43]),
        'terminal_did_not_make_new_price_extreme':('末段未创新高或新低', [37]),
        'proposed_terminal_not_extreme_of_prior_trend_context':('末段不是此前趋势的实际极值', [37]),
        'same_direction_independent_trend_centers_not_proved':('两个中枢未形成独立同向趋势', [18,37]),
        'trend_centers_not_same_level':('两个趋势中枢不同级', [37]),
        'comparison_skips_or_mixes_level':('前后比较段级别不符', [37]),
        'comparison_is_not_same_direction':('前后比较段不同向', [24,37]),
        'terminal_movement_is_not_after_last_owned_center':('末段不在最后中枢之后', [37]),
        'lower_reference_connection_basis_not_proved':('较低级前段缺少实际连接', [37]),
    }
    pending_keys={'first_return_not_completed_or_not_yet_visible',
        'unique_completed_previous_and_actual_terminal_same_direction_types_missing',
        'actual_terminal_and_turn_completion_witness_not_yet_visible',
        'first_sublevel_rebound_not_completed_connected_opposite',
        'first_sublevel_retest_not_completed_connected_opposite',
        'completed_lower_level_turn_after_actual_terminal_missing'}
    closures={}
    def closed_by(row,node):
        closures[row['id']]={'node_id':node['id'],'known_at':e.available(node)}
        return False
    def active(row):
        # A historical missing component is closed when a later same-level
        # context has completed. Only the selected open tail can stay forming.
        clock=row['known_at']['complete_prefix_count']
        owner=e.nodes.get(row.get('trend_id'))
        if owner and e.complete(owner):return closed_by(row,owner)
        if row['pattern']=='first' and owner is None:
            chain=row['evidence_chain']
            ids={k for s in chain for relation in s.get('relations',[]) for k in relation['center_ids']}
            seeds={k for s in chain if s['stage']=='visible_same_level_center_seeds' for k in s['node_ids']}
            for node in e.sequence(row['level']):
                owned=set(node.get('owned_center_ids',[]))
                matching=(bool(ids) and ids.issubset(owned) or bool(seeds) and seeds.issubset(
                    {k for ident in owned for k in e.nodes[ident]['seed_child_ids']}))
                if matching and e.complete(node):return closed_by(row,node)
        later=[n for n in e.sequence(row['level']) if e.complete(n) and n['start_i']>=clock-1]
        if later:
            node=min(later,key=lambda n:(instant(e.available(n)['observed_at']),e.available(n)['complete_prefix_count'],n['id']))
            return closed_by(row,node)
        return True
    def terminal_proof(row, b, c):
        owner=e.nodes.get(row.get('trend_id'))
        if owner:
            centers=[e.nodes[k] for k in owner.get('owned_center_ids',[]) if k in e.nodes and e.center(e.nodes[k])]
            center=centers[-1] if centers else None
        else:
            context=row.get('trend_context') or {}; contexts=context.get('centers',[])
            if not contexts:return None
            ids=contexts[-1]['seed_child_ids']
            center=next((n for n in e.nodes.values() if n.get('kind')=='center' and n.get('seed_child_ids')==ids and e.center(n)),None)
            # The frozen prefix view can precede the final center extent.
            if center:
                frozen=contexts[-1]; center={**center,'zd':frozen['core'][0],'zg':frozen['core'][1]}
            owner={'kind':'uptrend' if row['side']=='sell' else 'downtrend','level':row['level'],
                   'owned_center_ids':[], 'child_ids':context.get('prefix_child_ids',[])}
        if not center:return None
        return terminal_context(e,owner,center,b,c,third_rows)

    def force_receipt(a, c, direction, point):
        if not a or not c or not e.complete(a) or not e.complete(c):
            return None
        if (a['level']>c['level'] or not leg_has_direction(a,direction) or
                not leg_has_direction(c,direction) or not isinstance(point.get('raw_i'),int) or
                not c['start_i']<point['raw_i']<=c['end_i']):
            return None
        # Freeze the numeric evidence when the entire comparison window is
        # observable. A later bar must not complete a lobe outside that window
        # or change the historical receipt's input prefix and hash.
        clock=_raw_clock(e,c['end_i'])
        if not clock['observed_at'] or not e.visible(clock):
            return None
        from trend_force import compare_movements
        count=clock['complete_prefix_count']
        return compare_movements(a,c,direction,e.raw[:count],
            observation_times=e.price_observations()['watermarks'][:count],as_of=clock['observed_at'])
    # Dependency order is explicit; a second point cannot promote a failed
    # first point.53's lower-level origin route is retained separately.
    for row in sorted(rows,key=lambda r:({'third':0,'first':1,'second':2}[r['pattern']],r['level'])):
        conditions=[]; failures=[]; pending=[]; clocks=[row['known_at']]
        minimum_basis = _minimum_evaluation_basis(e, row)
        def check(key,met,text,lessons,**evidence):
            conditions.append({'key':key,'met':bool(met),'text':text,'source_lessons':lessons,**evidence})
            if not met:failures.append(key)
        if not row.get('known_at') or not e.visible(row['known_at']):
            raise ValueError('pattern calculation error: invalid decision clock')
        for key in row.get('missing',[]):
            if key in ignored:continue
            if row['pattern']=='third' and minimum_basis and key in ('minimum_segment_atoms_are_not_completed_sublevel_types',
                                         'comparison_uses_minimum_segment_atoms_not_completed_sublevel_types'):
                check('selected_minimum_segments',True,'已确认线段通过本次最低初始化模型；不冒充更低级完整走势',[63,83,84])
                continue
            if key not in labels:
                raise ValueError('pattern calculation error: unhandled evidence condition '+key)
            text,lessons=labels[key]
            if key in pending_keys and active(row):
                pending.append(key)
                conditions.append({'key':key,'met':False,'pending':True,'text':text,'source_lessons':lessons})
            else:check(key,False,text,lessons)
        if row['id'] in closures:
            closure=closures[row['id']];clocks.append(closure['known_at'])
            conditions.append({'key':'context_closed','met':True,'text':'所属走势已完成，本次核验已结案',
                               'source_lessons':[37,43],'node_ids':[closure['node_id']], 'known_at':closure['known_at']})
        if row.get('point',{}).get('raw_i') is None:
            # A pending return cannot repair an already wrong subtype. Keep
            # known segment/type mismatch separate from an open valid tail.
            ids=[k for stage in row['evidence_chain'] if stage['stage'] in ('completed_departure','visible_same_level_center_seeds')
                 for k in stage.get('node_ids',[])]
            if row['pattern']=='first':
                centers=[ident for stage in row['evidence_chain'] for relation in stage.get('relations',[])
                         for ident in relation.get('center_ids',[])]
                ids += [k for ident in centers for k in e.nodes[ident]['seed_child_ids']]
            if any(e.nodes[k]['kind']=='primitive_segment' for k in ids) and not minimum_basis:
                check('known_sublevel_type_mismatch',False,'已知构件为线段，未构成所需的完整次级走势',[37,61],node_ids=ids)
        point=row.get('point') or {}
        if point.get('raw_i') is not None:
            i=point['raw_i'];value=point.get('price')
            if not isinstance(i,int) or not 0<=i<=e.cutoff or not isinstance(value,(int,float)) or not math.isfinite(value) or not point.get('actual_wick_verified'):
                raise ValueError('pattern calculation error: point is not an owned source extreme')
        if row['pattern']=='third' and row.get('return_id'):
            ids=next((x['node_ids'] for x in row['evidence_chain'] if x['stage']=='three_completed_center_components'),[])+[row['departure_id'],row['return_id']]
            stream=e.sequence(row['level']-1);positions={n['id']:i for i,n in enumerate(stream)};nodes=[]
            qualified=len(ids)==5 and len(set(ids))==5 and all(k in positions for k in ids)
            if qualified:
                indexes=[positions[k] for k in ids]
                nodes=stream[indexes[0]:indexes[-1]+1]
                # An extending center may have intervening complete components.
                # Keep their continuity; do not pretend that the seed's third
                # component is always adjacent to the eventual departure.
                qualified=(indexes[:3]==list(range(indexes[0],indexes[0]+3))
                    and indexes[2]<indexes[3] and indexes[4]==indexes[3]+1
                    and all(e.complete(n) and n['level']==row['level']-1
                        and (n['kind'] in TYPES or minimum_basis and e.minimum_segment(n,row['level'])) for n in nodes)
                    and all(connected(a,b) for a,b in zip(nodes,nodes[1:])))
            check('five_completed_minimum_segments' if minimum_basis else 'five_completed_sublevel_types',qualified,
                  '成枢三段与离开、首次回试须为已确认线段，延伸链须连续' if minimum_basis else '成枢三段、离开及首次回试须为五段完整次级走势',
                  [20,54,63,83,84] if minimum_basis else [61],node_ids=ids,
                  continuity_child_ids=[n['id'] for n in nodes])
            check('strict_noncontact',row.get('center_break_price_proof') is True,
                  '首次完整回试不得触及中枢', [20,54,61],
                  return_price=point.get('price'),boundary=row['invalidation']['boundary'],
                  operator='>' if row['side']=='buy' else '<',node_ids=[row['departure_id'],row['return_id']])
        elif row['pattern']=='first' and row.get('terminal_id'):
            terminal=e.nodes[row['terminal_id']]; turn=e.nodes.get(row.get('turn_id'))
            direction='up' if row['side']=='sell' else 'down'
            prior_id=next((s['node_ids'][0] for s in row['evidence_chain']
                           if s['stage']=='previous_comparable' and s.get('node_ids')),None)
            prior=e.nodes.get(prior_id)
            completed=bool(turn and all(x['kind'] in TYPES and x['level']==row['level']-1 and e.complete(x)
                                       for x in (terminal,turn)) and connected(terminal,turn)
                           and leg_has_direction(turn,opposite(direction)))
            check('completed_sublevel_type',completed,'末段与首次反向走势须为连续的完整次级走势',
                  [37,43],node_ids=[terminal['id'],row.get('turn_id')])
            contradictory=turn and e.complete(turn) and (turn['actual_range']['high']>terminal['actual_range']['high'] if row['side']=='sell' else turn['actual_range']['low']<terminal['actual_range']['low'])
            check('terminal_extreme',not contradictory,'反向走势不得否定所选末端极值', [37,43])
            if terminal['kind'] in TYPES and prior:
                proof=terminal_proof(row,prior,terminal)
                check('named_terminal_center_context',proof is not None,
                      '末段须归属可核验的最后同级中枢', [37])
                if proof:
                    row['terminal_qualification']=proof
                    clocks.append(proof.get('known_at'))
                    for key,met in proof['gates'].items():
                        check(key,met,{'terminal_has_two_named_own_level_centers':'末段须包含两个本级中枢',
                            'B_third_point_inside_terminal_verified':'末段须包含B中枢三类点'}.get(key,'趋势末段结构条件'),[37],
                            node_ids=proof['terminal_center_ids'],witnesses=proof['third_point_witnesses'])
            measurement=force_receipt(prior,terminal,direction,point) if completed else None
            measurement_clock=(measurement or {}).get('known_at')
            measured=bool(measurement and measurement.get('available') and e.visible(measurement_clock))
            if measured:clocks.append(measurement_clock)
            check('closed_directional_force_weakening',measured and measurement['mathematical_weakening'],
                  '可归属的两段同向闭合均线面积须可比，且末段减弱', [15,37,61],
                  node_ids=[prior_id,terminal['id']],areas=(measurement or {}).get('areas'),
                  windows=(measurement or {}).get('windows_inclusive'),measurement_available=measured,
                  missing=(measurement or {}).get('missing',[]))
            if measurement is not None:
                row['formation_force_measurement']=measurement
        elif row['pattern']=='second':
            anchor=by_id.get(row.get('anchor_pattern_id'))
            if not anchor or 'formation' not in anchor:
                raise ValueError('pattern calculation error: second-point origin missing')
            check('formed_origin',anchor['formation']['status']=='formed',
                  '同级或53讲规定的低级前置一类点须已形成', [21,53],
                  pattern_id=anchor['id'],origin_route=row['origin_route'])
            clocks.append(anchor['formation']['known_at'])
            ids=[row['second_point_candidate']['base_type_id'],row.get('first_rebound_id'),row.get('first_return_id')]
            base,rebound,retest=[e.nodes.get(ident) for ident in ids]
            if all(ids):
                direction='up' if row['side']=='buy' else 'down'
                completed=all(n and n['kind'] in TYPES and n['level']==row['level']-1 and e.complete(n)
                              for n in (base,rebound,retest))
                check('completed_first_rebound_and_retest',
                      completed and connected(base,rebound) and connected(rebound,retest)
                      and leg_has_direction(rebound,direction) and leg_has_direction(retest,opposite(direction)),
                      '首次反向与首次回试须为连续、方向相反的完整次级走势', [21,53,101],node_ids=ids)
                if completed and row['origin_route'].startswith('lesson53') and row['weak_price_case']:
                    measurement=force_receipt(base,retest,opposite(direction),point)
                    measurement_clock=(measurement or {}).get('known_at')
                    measured=bool(measurement and measurement.get('available') and e.visible(measurement_clock))
                    if measured:clocks.append(measurement_clock)
                    check('small_to_large_new_extreme_requires_comparable_weakness_evidence',
                          measured and measurement['mathematical_weakening'],
                          '小转大回试刷新原极值时须有同向闭合力度减弱证据', [15,53],
                          node_ids=[ids[0],ids[2]],areas=(measurement or {}).get('areas'))
        if not failures and not pending and point.get('raw_i') is None:
            raise ValueError('pattern calculation error: closed decision has no point')
        status='not_formed' if failures else 'forming' if pending else 'formed'
        if not conditions:
            check('completed_structure',True,'完整结构条件已具备',[21,61])
        row['formation']={'schema':'chanlun.pattern-formation.v1','status':status,
            'known_at':clock_union(clocks),'conditions':conditions,'failed_conditions':list(dict.fromkeys(failures)),
            'pending_conditions':pending,
            'method':{'first':'completed_trend_and_closed_directional_force',
                      'second':'formed_origin_and_completed_first_retest',
                      'third':'completed_sublevel_strict_noncontact'}[row['pattern']],
            'scope':'named_structure_in_supplied_source_not_universal_market_absence_or_profit',
            'historical_formation_preserved':True,'strict_original':False}
        if minimum_basis:
            row['formation']['evaluation_basis']=minimum_basis


def pattern_analysis(graph, raw_bars=None, *, as_of_raw_i=None, as_of=None,_indicator_session=None):
    """Analyze actual typed evidence at a complete raw observation prefix.

    Accepts v5 decompose_primitives output. raw_bars use original zero-based
    positions and close key 'c'; they are only for recomputable auxiliary force.
    No readiness, signal, order or caller-provided divergence flag is consumed.
    """
    if graph.get("schema") != "chanlun.recursive-v5.v1":
        raise ValueError("v5 typed DAG required")
    if _indicator_session is not None and type(_indicator_session) is not IndicatorSession:
        raise ValueError('opaque in-process IndicatorSession required')
    raw = list(raw_bars or [])
    if (not raw and graph.get('initialization') == 'lesson83_minimum_segments'
            and graph.get('source_sha256') and isinstance(graph.get('source_strokes'), dict)):
        raise ValueError('actual raw history is required for a source-derived minimum model')
    if as_of_raw_i is None:
        clocks = [n.get("availability", {}) for n in graph.get("dag_nodes", {}).values()]
        clocks += [x.get("availability", {}) for x in (graph.get("selected_publications") or {}).values()]
        as_of_raw_i = len(raw) - 1 if raw else max((x.get("complete_prefix_count", 0) - 1 for x in clocks), default=-1)
    if raw and not -1 <= as_of_raw_i < len(raw):
        raise ValueError("as_of_raw_i outside supplied original raw prefix")
    e = Evidence(graph, raw, as_of_raw_i, as_of,_indicator_session=_indicator_session)
    closes = [x["c"] for x in raw[:as_of_raw_i + 1]]
    if not all(isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x) for x in closes):
        raise ValueError("finite visible closes required")
    series = macd(closes) if _indicator_session is None else _indicator_session.macd(closes)
    first = _first_points(e, series)
    third=_third_points(e)
    rows = third + first + _second_points(e, first, series)
    from divergence_analysis import analyze_divergences
    divergences=analyze_divergences(e,series,first,third)
    clock_semantics = ("selected_type_publication_and_center_seed_dependency_bound_not_exact_pattern_first_visibility"
                       if e.publications is not None else "legacy_intrinsic_structure_without_selected_publication_proof")
    for row in rows:
        row["known_at_semantics"] = clock_semantics
        if (graph.get('scope_identity') or {}).get('id') is not None:
            row['scope_id']=graph['scope_identity']['id']
        if row['pattern'] in ('second','third'):
            row['current_validity']=_continuation_price(e,row)
    # A future dependency in a final DAG is not an observed pattern yet.
    # Keep malformed clocks a technical error, rather than silently hiding it.
    for row in rows:
        clock=row.get('known_at')
        if not clock or not isinstance(clock.get('complete_prefix_count'),int):
            raise ValueError('pattern calculation error: malformed dependency clock')
        instant(clock['observed_at'])
    unique = {x["id"]: x for x in rows if e.visible(x['known_at'])}
    if raw:
        _formation_decisions(e,list(unique.values()),third)
    validity=[x.get('current_validity',{}).get('status') for x in unique.values()]
    nesting=_structural_nesting(e,list(unique.values()))
    return {"schema": SCHEMA, "input_schema": graph["schema"], "as_of_raw_i": as_of_raw_i,
            "as_of": as_of, "patterns": list(unique.values()),
            'divergences':divergences,
            'structural_nesting':nesting,
            'second_first_links':_second_first_links(e,list(unique.values()),nesting),
            'nesting_policy':'owned_terminal_membership_containment_effective_clock_initial_and_current_v1',
            'divergence_policy':'separate_trend_and_consolidation_structure_MA_subset_and_auxiliary_force',
            'divergence_counts':{kind:sum(x['kind']==kind for x in divergences)
                                 for kind in ('trend','consolidation')},
            'force_measurement_policy':'declared_SMA5_10_exact_decimal_closed_crossing_area_subset',
            "counts": {name: sum(x["pattern"] == name for x in unique.values()) for name in ("first", "second", "third")},
            "definition_mode": "source_linked_structural_research", "strict_original": False,
            "force_policy": "computed_MACD_12_26_9_auxiliary_not_original_strength_equivalence",
            "pattern_policy":"evidence_formation_separate_price_followup_v18",
            'formation_counts':{status:sum(x.get('formation',{}).get('status')==status for x in unique.values())
                                for status in ('formed','not_formed','forming')},
            "selection_policy": "levels_units_selected_not_false_then_owned_and_turn_proof_dependencies",
            "unselected_dag_nodes_ignored": len(set(e.nodes) - e.fact_ids),
            "selected_publications_used": e.publications is not None,
            "availability_semantics": graph.get("availability_semantics"),
            "pattern_clock_semantics": clock_semantics,
            "price_lifecycle_counts":{name:validity.count(name) for name in
                ('no_price_invalidation_observed','invalidated','rejected_at_initial_knowledge',
                 'not_established','not_evaluated')},
            "price_lifecycle_policy":"preserve_historical_pattern_and_observe_current_price_condition_separately",
            "caller_readiness_flags_used": False, "order_authorized": False}


analyze_patterns = pattern_analysis
