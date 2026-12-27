"""Chan source-20/33/35 natural recursion with explicit proof DAGs.

Initial atoms are complete owned source segments under the lesson-83 initializer.
They are primitive level -1, NOT completed trend types. No raw-time counting
and no prefilled readiness flag can create a higher-level center.
"""
import copy
import hashlib
import json
import math
import datetime as dt


SCHEMA = "chanlun.recursive-v5.v1"


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=False,
                                     allow_nan=False, separators=(",", ":")).encode()).hexdigest()


def _range(node):
    return node["actual_range"]


def _union(nodes):
    return {"low": min(_range(x)["low"] for x in nodes),
            "high": max(_range(x)["high"] for x in nodes)}


def _core(nodes):
    low = max(_range(x)["low"] for x in nodes)
    high = min(_range(x)["high"] for x in nodes)
    return {"zd": low, "zg": high, "exists": low <= high}


def _availability(nodes):
    clocks = [x["availability"] for x in nodes]
    if not clocks:
        return {"required_raw_i": None, "complete_prefix_count": None, "observed_at": None}
    required = max(x["required_raw_i"] for x in clocks)
    counts = [x.get("complete_prefix_count") for x in clocks]
    times = [x.get("observed_at") for x in clocks]
    return {"required_raw_i": required,
            "complete_prefix_count": max(counts) if all(x is not None for x in counts) else None,
            "observed_at": max(times) if all(x is not None for x in times) else None}


def _net(first, last):
    return "up" if last > first else "down" if last < first else "flat"


def _orientation(node):
    return node.get("trend_direction") or node.get("formation_orientation") or node.get("orientation")


def _touch(node, low, high):
    return _range(node)["low"] <= high and _range(node)["high"] >= low


def _normalization(nodes, orientation):
    a, b, c = nodes[:3]
    ar, br, cr = _range(a), _range(b), _range(c)
    if orientation == "up":
        equalities = {"a_high_equals_b_high": ar["high"] == br["high"],
                      "b_low_equals_c_low": br["low"] == cr["low"]}
    elif orientation == "down":
        equalities = {"a_low_equals_b_low": ar["low"] == br["low"],
                      "b_high_equals_c_high": br["high"] == cr["high"]}
    else:
        equalities = {"formation_orientation_named": False}
    alternating = (_orientation(a) == orientation and _orientation(c) == orientation
                   and _orientation(b) in ("up", "down") and _orientation(b) != orientation)
    adjacent=[]
    for left,right in zip(nodes,nodes[1:]):
        ld,rd=_orientation(left),_orientation(right)
        if ld=="up" and rd=="down":
            valid=(_range(left)["high"]==_range(right)["high"]==left["end_price"]==right["start_price"])
            rule="shared_actual_high"
        elif ld=="down" and rd=="up":
            valid=(_range(left)["low"]==_range(right)["low"]==left["end_price"]==right["start_price"])
            rule="shared_actual_low"
        else:
            valid=False;rule="nonalternating_structural_view_requires_general_formula"
        adjacent.append({"left_id":left["id"],"right_id":right["id"],"rule":rule,"applicable":valid})
    return {"applicable": alternating and all(equalities.values()) and all(x["applicable"] for x in adjacent),
            "equalities": equalities, "structural_orientation_alternates": alternating,
            "all_owned_adjacent_boundaries":adjacent,
            "scope": "lesson20_Z_simplification_only_not_general_center_formation"}


def _finalize(node):
    node["evidence_sha256"] = digest({k:v for k,v in node.items() if k != "evidence_sha256"})
    return node


class Registry:
    def __init__(self):
        self.nodes = {}
        self.promotions = []
        self.absorptions = []

    def add(self, node):
        node = _finalize(copy.deepcopy(node))
        existing = self.nodes.get(node["id"])
        if existing is not None and existing != node:
            raise ValueError("proof identity reused with different content: "+node["id"])
        self.nodes[node["id"]] = node
        return node


def _component_evidence(nodes,registry):
    """Bind actual child facts, including same-id historical corrections.

    Registry-owned immutable copies have already been hashed by add(). Low-level
    mathematical APIs can also receive original dictionaries; compute those
    facts instead of trusting a caller-provided hash flag.
    """
    result=[]
    for node in nodes:
        canonical=registry.nodes.get(node["id"])
        proof=(node["evidence_sha256"] if canonical is node else
               digest({k:v for k,v in node.items() if k not in ("evidence_sha256","_scan")}))
        result.append({"id":node["id"],"evidence_sha256":proof})
    return result


def _referenced_evidence(evidence,registry):
    identifiers=[]
    def collect(value,reference=False):
        if isinstance(value,str):
            if reference and value in registry.nodes and value not in identifiers:identifiers.append(value)
        elif isinstance(value,dict):
            for key,item in value.items():
                if key=="referenced_node_evidence":continue
                collect(item,key.endswith("_id") or key.endswith("_ids"))
        elif isinstance(value,(list,tuple)):
            for item in value:collect(item,reference)
    collect(evidence)
    return _component_evidence([registry.nodes[key] for key in identifiers],registry)


def _validate_children(children):
    for index, node in enumerate(children):
        r = _range(node)
        if (not node.get("complete") or not all(isinstance(r[k], (int,float))
                and not isinstance(r[k],bool) and math.isfinite(r[k]) for k in ("low","high"))
                or r["low"] > r["high"]):
            raise ValueError("complete finite input components required")
        if not (r["low"] <= node["start_price"] <= r["high"]
                and r["low"] <= node["end_price"] <= r["high"]):
            raise ValueError("component range must contain its endpoints")
        if index:
            previous = children[index-1]
            if (previous["source_primitive_span"][1] != node["source_primitive_span"][0]
                    or previous["end_i"] != node["start_i"]
                    or previous["end_price"] != node["start_price"]):
                raise ValueError("continuous component identities, raw vertices and prices required")


def _center(children, level, seed_at, owned_start, owned_stop, head_start, break_at, registry,
            view="natural", extent_witness_at=None):
    seed = children[seed_at:seed_at+3]
    owned = children[owned_start:owned_stop]
    overlap = _core(seed)
    orientation = _orientation(seed[0]) if _orientation(seed[0]) == _orientation(seed[2]) else "mixed"
    z = [x for x in owned if _orientation(x) == orientation] if orientation != "mixed" else []
    zr = _union(z) if z else None
    geometry_key = "center:L%d:p%d:%d:%s" % (level,seed[0]["source_primitive_span"][0],
                                             seed[-1]["source_primitive_span"][1],view)
    seed_evidence=_component_evidence(seed,registry)
    owned_evidence=_component_evidence(owned,registry)
    extent_witness=children[extent_witness_at] if extent_witness_at is not None else None
    extent_support=owned+([extent_witness] if extent_witness is not None else [])
    extent_witness_evidence=_component_evidence([extent_witness],registry) if extent_witness is not None else []
    break_children=children[owned_stop:break_at+1] if break_at is not None else []
    break_evidence=_component_evidence(break_children,registry)
    structural_key=geometry_key+":seed"+digest(seed_evidence)[:20]
    ident = structural_key+":extent%d:break%d" % (owned[-1]["source_primitive_span"][1],
                children[break_at]["source_primitive_span"][1] if break_at is not None else -1)
    ident+=":deps"+digest([owned_evidence,break_evidence])[:20]
    if extent_witness_evidence:
        ident+=":return"+digest(extent_witness_evidence)[:20]
    formation = {"rule": "lesson83_three_complete_segment_atoms" if level == 0 else
                           "lesson18_three_complete_continuous_sublevel_types",
                 "seed_child_ids": [x["id"] for x in seed],
                 "seed_ranges": [_range(x) for x in seed], "seed_child_evidence":seed_evidence,
                 "availability": _availability(seed)}
    node = {"id":ident, "center_id":ident, "kind":"center", "level":level,
            "seed_child_ids":[x["id"] for x in seed], "child_ids":[x["id"] for x in owned],
            "formation_orientation":orientation, "z_child_ids":[x["id"] for x in z],
            "zd":overlap["zd"], "zg":overlap["zg"],
            "dd":zr["low"] if zr else None, "gg":zr["high"] if zr else None,
            "full_component_range":_union(owned), "actual_range":_union(owned),
            "source_primitive_span":[owned[0]["source_primitive_span"][0],owned[-1]["source_primitive_span"][1]],
            "source_raw_span":[owned[0]["start_i"],owned[-1]["end_i"]],
            "start_i":owned[0]["start_i"], "end_i":owned[-1]["end_i"],
            "formation_evidence":formation,
            "extent_evidence":{"rule":"owned_return_confirmed_extent", "child_ids":[x["id"] for x in owned],
                               "child_evidence":owned_evidence,
                               "availability":_availability(extent_support)},
            "availability":_availability(extent_support), "normalization":_normalization(owned,orientation),
            "status":"closed" if break_at is not None else "active", "complete":False,
            "geometry_key":geometry_key,"structural_key":structural_key,"state_id":ident,"decomposition_mode":view}
    if extent_witness is not None:
        node["extent_evidence"]["return_witness_id"]=extent_witness["id"]
        node["extent_evidence"]["return_witness_evidence"]=extent_witness_evidence
    if break_at is not None:
        node["break_evidence"]={"rule":"lesson18_completed_departure_and_nonreturn",
                                "availability":_availability(children[owned_stop:break_at+1]),
                                "departure_ids":[x["id"] for x in children[owned_stop:break_at]],
                                "return_child_id":children[break_at]["id"],"child_evidence":break_evidence}
        node["closed_break_evidence"]=copy.deepcopy(node["break_evidence"])
        node["availability"]=_availability(extent_support+children[owned_stop:break_at+1])
    node["availability_meaning"]="all_facts_in_this_state_including_closed_break"
    stored=registry.add(node)
    return {**stored,"_scan":{"head_start":head_start,"seed_at":seed_at,
                              "owned_start":owned_start,"owned_stop":owned_stop,"break_at":break_at}}


def scan_centers(children, level, registry):
    """A departure stays provisional until a completed return determines ownership."""
    centers, events = [], []
    cursor, head = 0, 0
    while cursor+2 < len(children):
        seed_at = next((i for i in range(cursor,len(children)-2)
                        if _core(children[i:i+3])["exists"]), None)
        if seed_at is None:
            break
        core = _core(children[seed_at:seed_at+3])
        owned_stop, pending_at, departure_side, break_at = seed_at+3, None, None, None
        extent_witness_at = None
        position = seed_at+3
        while position < len(children):
            child = children[position]
            if pending_at is None:
                side = "up" if child["end_price"] > core["zg"] else "down" if child["end_price"] < core["zd"] else None
                if side is not None:
                    pending_at, departure_side = position, side
                    events.append({"event":"pending_departure", "level":level,
                                   "child_id":child["id"], "side":side,
                                   "availability":child["availability"]})
                else:
                    owned_stop = position+1
            else:
                touches=_touch(child,core["zd"],core["zg"])
                returning = touches or (_orientation(child) != departure_side or child["net_direction"] != departure_side)
                if returning:
                    if touches:
                        owned_stop = position+1
                        extent_witness_at = None
                        events.append({"event":"departure_returned_extension", "level":level,
                                       "departure_ids":[x["id"] for x in children[pending_at:position]],
                                       "return_child_id":child["id"], "availability":child["availability"]})
                        reverse_side = "down" if departure_side == "up" else "up"
                        reverses = (child["end_price"] < core["zd"] if reverse_side == "down"
                                    else child["end_price"] > core["zg"])
                        if reverses:
                            # This return confirms the old departure's extent,
                            # but is itself an unowned opposite departure. Keep
                            # its proof clock without adding its range to the core.
                            owned_stop, extent_witness_at = position, position
                            pending_at, departure_side = position, reverse_side
                            events.append({"event":"pending_departure", "level":level,
                                           "child_id":child["id"], "side":reverse_side,
                                           "availability":child["availability"]})
                        else:
                            pending_at, departure_side = None, None
                    else:
                        break_at = position
                        events.append({"event":"departure_nonreturn_break", "level":level,
                                       "departure_ids":[x["id"] for x in children[pending_at:position]],
                                       "return_child_id":child["id"], "availability":child["availability"],
                                       "touches_boundary":(_range(child)["low"] == core["zg"] if departure_side == "up"
                                                           else _range(child)["high"] == core["zd"])})
                        break
            position += 1
        node = _center(children,level,seed_at,seed_at,owned_stop,head,break_at,registry,
                       extent_witness_at=extent_witness_at)
        centers.append(node)
        if break_at is None:
            if pending_at is not None:
                events.append({"event":"unresolved_departure_ownership", "level":level,
                               "child_ids":[x["id"] for x in children[pending_at:]],
                               "availability":_availability(children[pending_at:])})
            break
        # The departure belongs to the next movement's lower-level head, while
        # the completed nonreturn is its earliest new center component.
        head, cursor = owned_stop, break_at
    return centers,events


def center_relation(previous, current):
    if previous["normalization"]["applicable"] and current["normalization"]["applicable"]:
        if current["dd"] > previous["gg"]:
            return "newborn_up"
        if current["gg"] < previous["dd"]:
            return "newborn_down"
        return "expansion" if (current["zd"] > previous["zg"] or current["zg"] < previous["zd"]) else "extension"
    # The general formula remains valid; the specialized Z theorem is not
    # silently applied to an unnormalized selected-level projection.
    a,b = previous["full_component_range"],current["full_component_range"]
    if b["low"] > a["high"]:
        return "newborn_up_general_disjoint_sufficient"
    if b["high"] < a["low"]:
        return "newborn_down_general_disjoint_sufficient"
    return "normalization_required"


def _movement(children, level, start, stop, centers, kind, complete, completion, registry,
              mode="natural", orientation=None):
    members = children[start:stop]
    completion=copy.deepcopy(completion)
    completion["referenced_node_evidence"]=_referenced_evidence(completion,registry)
    child_evidence=_component_evidence(members,registry)
    ident = "type:L%d:p%d:%d:%s" % (level,members[0]["source_primitive_span"][0],
                                    members[-1]["source_primitive_span"][1],mode)
    formation = orientation or centers[0]["formation_orientation"] if centers else orientation
    trend = "up" if kind=="uptrend" else "down" if kind=="downtrend" else None
    seed_start = centers[0]["_scan"]["seed_at"] if centers else stop
    owned_stop = centers[-1]["_scan"]["owned_stop"] if centers else start
    head = children[start:min(stop,seed_start)]
    tail = children[max(start,owned_stop):stop]
    node = {"id":ident, "movement_id":ident, "kind":kind, "type":kind, "level":level,
            "child_ids":[x["id"] for x in members], "child_evidence":child_evidence,
            "owned_center_ids":[x["id"] for x in centers],
            "owned_centers":[registry.nodes[x["id"]] for x in centers], "head_connector_ids":[x["id"] for x in head],
            "tail_connector_ids":[x["id"] for x in tail], "formation_orientation":formation,
            "orientation":trend or formation, "trend_direction":trend,
            "net_direction":_net(members[0]["start_price"],members[-1]["end_price"]),
            "start_i":members[0]["start_i"], "end_i":members[-1]["end_i"],
            "start_price":members[0]["start_price"], "end_price":members[-1]["end_price"],
            "source_primitive_span":[members[0]["source_primitive_span"][0],members[-1]["source_primitive_span"][1]],
            "source_raw_span":[members[0]["start_i"],members[-1]["end_i"]],
            "actual_range":_union(members), "low":_union(members)["low"], "high":_union(members)["high"],
            "complete":complete, "status":"complete" if complete else "active",
            "decomposition_mode":mode, "completion_evidence":completion,
            "availability":completion["availability"] if complete else _availability(members)}
    # Geometry/view identifies a movement; a proof state also names its frozen
    # completion witness. Different legal candidates must coexist before selection.
    node["geometry_key"]=ident
    node["structural_key"]=ident+":children"+digest(child_evidence)[:20]
    proof_digest=digest(node)
    ident=node["structural_key"]+":proof"+proof_digest[:20]
    node["id"]=node["movement_id"]=node["state_id"]=ident
    node = registry.add(node)
    for side,connectors in (("head",head),("tail",tail)):
        if not connectors:
            continue
        no_center=not any(_core(connectors[i:i+3])["exists"] for i in range(len(connectors)-2))
        if not no_center and not complete:
            continue
        registry.absorptions.append({"absorption_id":ident+":absorb:"+side,"owner_id":ident,
          "connector_child_ids":[x["id"] for x in connectors],"side":side,
          "source_primitive_span":[connectors[0]["source_primitive_span"][0],connectors[-1]["source_primitive_span"][1]],
          "proof_no_owner_level_center_in_connector":no_center,
          "rule":"lesson35_associative_a_plus_B1_or_B3_plus_b", "result_child_ids":node["child_ids"],
          "updated_actual_range":node["actual_range"]})
    return node


def _nine_guard(block, level, registry):
    if len(block)!=9:
        return None
    if not all(_core(block[i:i+3])["exists"] for i in (0,3,6)):
        return None
    if _core(block)["exists"]:
        return {"rule":"lesson33_nine_complete_children_extension",
                "extension_basis":"nine_actual_ranges_share_a_price",
                "child_ids":[x["id"] for x in block]}
    seed=block[:3];orientation=_orientation(seed[0]);core=_core(seed)
    if not _normalization(seed,orientation)["applicable"]:
        return None
    z=[x for x in block if _orientation(x)==orientation]
    cells,_=scan_centers(block,level,registry)
    if len(cells)==1 and z and all(_touch(x,core["zd"],core["zg"]) for x in z):
        return {"rule":"lesson33_nine_complete_children_extension",
                "extension_basis":"normalized_Z_extension_of_fixed_core",
                "child_ids":[x["id"] for x in block],"z_child_ids":[x["id"] for x in z]}
    return None


def _candidate(members, level, registry, *, permit_nine=False):
    if len(members)<3:
        return None
    centers,_=scan_centers(members,level,registry)
    if not centers:
        return None
    if not permit_nine:
        for c in centers:
            i=c["_scan"]["seed_at"]
            if i+9<=len(members) and _nine_guard(members[i:i+9],level,registry):
                return None
    tail=members[centers[-1]["_scan"]["owned_stop"]:]
    if any(_core(tail[i:i+3])["exists"] for i in range(len(tail)-2)):
        return None
    if len(centers)==1:
        return {"kind":"consolidation","centers":centers}
    relations=[center_relation(a,b) for a,b in zip(centers,centers[1:])]
    if all(x.startswith("newborn_up") for x in relations):
        return {"kind":"uptrend","centers":centers}
    if all(x.startswith("newborn_down") for x in relations):
        return {"kind":"downtrend","centers":centers}
    return None


def _make_regrouped(parts, candidates, level, context, rule, guard, registry):
    completion={"rule":rule,"availability":_availability(context),
                "witness_child_ids":[x["id"] for x in context],"guard":guard,
                "natural_endpoint_reversal_claimed":False}
    movements=[]
    for members,candidate in zip(parts,candidates):
        movements.append(_movement(members,level,0,len(members),candidate["centers"],
          candidate["kind"],True,completion,registry,mode=rule))
    core=_core(movements)
    if not core["exists"]:
        raise ValueError("regrouping lacks an actual three-completed-type overlap")
    higher=_center(movements,level+1,0,0,3,0,None,registry,view=rule)
    certificate={"promotion_id":"promotion:"+higher["id"],"center_id":higher["id"],
                 "target_level":level+1,"seed_child_ids":[x["id"] for x in movements],
                 "seed_ranges":[x["actual_range"] for x in movements],
                 "source_primitive_span":higher["source_primitive_span"],
                 "source_raw_span":higher["source_raw_span"],
                 "availability":_availability(movements),"rule":rule,"guard":guard,
                 "core_source":"intersection_of_whole_completed_types_not_child_center_cores_or_wave_intersection"}
    registry.promotions.append(certificate)
    return movements,certificate


def _source33_option(members, level, centers, registry):
    for center in centers:
        start=center["_scan"]["seed_at"]
        stop=start+9
        if stop>len(members):
            continue
        block=members[start:stop]
        guard=_nine_guard(block,level,registry)
        if guard is None:
            continue
        groups=[members[:start+3],members[start+3:start+6],members[start+6:stop]]
        candidates=[_candidate(group,level,registry) for group in groups]
        if not all(candidates) or not _core([{"actual_range":_union(x)} for x in groups])["exists"]:
            continue
        parts,certificate=_make_regrouped(groups,candidates,level,members[:stop],
                    "lesson33_nine_child_reassociation",guard,registry)
        return {"consume":stop,"units":parts,"certificate":certificate,
                "availability":certificate["availability"],"witness_stop":stop}
    return None


def _natural_option(members,level,centers,registry):
    if len(centers)<2:
        return None
    group=[centers[0]];trend=None
    for center in centers[1:]:
        relation=center_relation(group[-1],center)
        direction="up" if relation.startswith("newborn_up") else "down" if relation.startswith("newborn_down") else None
        if direction is not None and (trend is None or trend==direction):
            trend=direction;group.append(center);continue
        if relation=="extension":
            group.append(center);continue
        core_noncontinuation=(trend=="up" and center["zg"]<group[-1]["zd"] or
                              trend=="down" and center["zd"]>group[-1]["zg"])
        if center["status"]!="closed":
            return None
        if relation=="normalization_required" and not core_noncontinuation:
            return {"consume":0,"units":[],"availability":center["closed_break_evidence"]["availability"],
                    "witness_stop":center["_scan"]["break_at"]+1,
                    "normalization_context":(group[-1],center)}
        stop=center["_scan"]["head_start"]
        if stop<=0:
            return None
        candidate=_candidate(members[:stop],level,registry)
        if candidate is None:
            return None
        # Reassociated children can become known after the later geometric
        # return. Completion needs the owned children and the whole blocker.
        completion={"rule":"lesson35_noncontinuing_center" if trend else "lesson20_completed_center_expansion",
                    "relation":relation,"blocking_center_id":center["id"],
                    "core_direction_noncontinuation":bool(core_noncontinuation),
                    "availability":_availability(members[:stop]+[center]),
                    "price_condition_availability":_availability([{"availability":x["extent_evidence"]["availability"]} for x in (group[-1],center)]),
                    "both_center_states_complete":True}
        unit=_movement(members[:stop],level,0,stop,candidate["centers"],candidate["kind"],
                       True,completion,registry)
        return {"consume":stop,"units":[unit],"availability":completion["availability"],
                "witness_stop":center["_scan"]["break_at"]+1,
                "expansion_context": (group[-1],center) if relation=="expansion" else None}
    return None


def _source20_option(members,level,natural,registry):
    if natural is None or not (natural.get("expansion_context") or natural.get("normalization_context")):
        return None
    old,new=natural.get("expansion_context") or natural["normalization_context"]
    support=natural["witness_stop"]
    guard={"rule":("lesson20_closed_normalized_center_wave_expansion" if natural.get("expansion_context") else
                   "lesson35_36_recomposition_required_before_Z_theorem"),
           "old_center_id":old["id"],"new_center_id":new["id"],
           "old_Z_range":[old["dd"],old["gg"]],"new_Z_range":[new["dd"],new["gg"]],
           "wave_intersection_is_not_parent_core":True,
           "availability":natural["availability"]}
    cache={}
    def candidate(a,b):
        key=(a,b)
        if key not in cache:
            cache[key]=_candidate(members[a:b],level,registry)
        return cache[key]
    for stop in range(9,len(members)+1):
        for first in range(3,stop-5):
            a=candidate(0,first)
            if a is None:continue
            for second in range(first+3,stop-2):
                b,c=candidate(first,second),candidate(second,stop)
                if b is None or c is None:continue
                groups=[members[:first],members[first:second],members[second:stop]]
                if not _core([{"actual_range":_union(x)} for x in groups])["exists"]:continue
                actual_support=max(stop,support)
                rule=("lesson20_35_equivalent_reassociation" if natural.get("expansion_context") else
                      "lesson35_36_normalizing_reassociation")
                units,certificate=_make_regrouped(groups,[a,b,c],level,members[:actual_support],rule,guard,registry)
                return {"consume":stop,"units":units,"certificate":certificate,
                        "availability":certificate["availability"],"witness_stop":actual_support}
    return None


def _natural_observation(members, level, centers, option, registry, publications, preceding):
    """Keep the observed fixed core when promotion re-partitions its children.

    Reassociation certificates need smaller completed types. Their internal
    centers are not replacement observations of the original extending center.
    Re-scan only the consumed prefix so a later return cannot extend a center
    retrospectively past the point at which it was promoted.
    """
    certificate = option.get("certificate") if option else None
    if certificate:
        observed, _ = scan_centers(members[:option["consume"]], level, registry)
    elif option:
        observed = [c for c in centers if c["_scan"]["seed_at"] < option["consume"]]
    else:
        observed = centers
    sources = ([registry.nodes[cid] for unit in option["units"] for cid in unit["owned_center_ids"]]
               if option else centers)
    links = {}
    for center in observed:
        publications.seed(center, registry, preceding)
        start, stop = center["source_primitive_span"]
        links[center["id"]] = [c["id"] for c in sources
                               if start <= c["source_primitive_span"][0] < stop]
    event = {"event":"natural_center_view", "level":level,
             "center_ids":[c["id"] for c in observed],
             "partition_center_ids":links,
             "rule":"fixed_seed_core_before_reassociation_not_partition_boxes"}
    if certificate:
        event["promotion"] = {"promotion_id":certificate["promotion_id"],
                              "center_id":certificate["center_id"],
                              "target_level":certificate["target_level"],
                              "availability":certificate["availability"],
                              "rule":certificate["rule"]}
    return [registry.nodes[c["id"]] for c in observed], event


def selected_level_projection(children, *, level, registry=None):
    """Explicit 38 display view. Its output is NOT fed recursively by default."""
    registry=registry or Registry()
    _validate_children(children)
    for x in children:registry.add(x)
    units=[];cursor=0
    while cursor+2<len(children):
        members=children[cursor:cursor+3]
        if not _core(members)["exists"]:
            cursor+=1;continue
        candidate=_candidate(members,level,registry,permit_nine=True)
        completion={"rule":"lesson38_selected_level_projection_only",
                    "availability":_availability(members),"higher_recursion_authorized":False}
        units.append(_movement(members,level,0,3,candidate["centers"],"consolidation",True,
                     completion,registry,mode="lesson38_selected_level_projection_only"))
        cursor+=3
    return {"level":level,"units":units,"dag_nodes":registry.nodes,
            "higher_recursion_authorized":False,"rule":"lesson38_author_selected_level_only"}


def form_center(children, *, level, registry=None, view="explicit_completed_components"):
    if len(children)!=3:
        raise ValueError("exactly three initial center components required")
    overlap=_core(children)
    missing=[x["id"] for x in children if not x.get("complete")]
    if missing or not overlap["exists"]:
        return {"certified_center":False,"candidate_core":overlap,
                "pending_component_ids":missing,"status":"waiting_complete_components" if missing else "no_overlap"}
    _validate_children(children)
    registry=registry or Registry()
    for x in children:registry.add(x)
    center=_center(children,level,0,0,3,0,None,registry,view=view)
    return {"certified_center":True,"center":registry.nodes[center["id"]],"dag_nodes":registry.nodes}


def recompose_for_promotion(groups, *, level, registry=None, rule="lesson35_38_explicit_associative_view"):
    if len(groups)!=3 or any(len(x)<3 for x in groups):
        raise ValueError("three contiguous groups with actual completed substructure required")
    registry=registry or Registry()
    flat=[x for group in groups for x in group]
    _validate_children(flat)
    for x in flat:registry.add(x)
    candidates=[_candidate(group,level,registry) for group in groups]
    if not all(candidates):
        raise ValueError("every recomposed part must be a valid own-level type")
    if not _core([{"actual_range":_union(x)} for x in groups])["exists"]:
        raise ValueError("recomposed whole type ranges do not form the higher center")
    parts,certificate=_make_regrouped(groups,candidates,level,flat,rule,
          {"rule":"lesson35_associative_explicit_level_view","source_child_ids":[x["id"] for x in flat]},registry)
    return {"units":parts,"center":registry.nodes[certificate["center_id"]],
            "promotion_certificate":certificate,"dag_nodes":registry.nodes,
            "absorption_certificates":registry.absorptions}


def associate_completed_type(node, *, head=None, tail=None, registry):
    head=list(head or []);tail=list(tail or [])
    original_connectors=head+tail
    if not head and not tail:return node
    if not node.get("complete") or any(not x.get("complete") or x["level"]>=node["level"] for x in head+tail):
        raise ValueError("only actual completed lower-level connectors can be absorbed")
    members=[registry.nodes[x] for x in node["child_ids"]]
    direct_level=node["level"]-1
    if head and any(x["level"]<direct_level for x in head):
        members[0]=associate_completed_type(members[0],head=head,registry=registry);head=[]
    if tail and any(x["level"]<direct_level for x in tail):
        members[-1]=associate_completed_type(members[-1],tail=tail,registry=registry);tail=[]
    members=head+members+tail
    _validate_children(members)
    for x in head+tail:registry.add(x)
    candidate=_candidate(members,node["level"],registry)
    if candidate is None:
        raise ValueError("connector association changes structural level and requires regrouping")
    support=[node]+members+original_connectors
    completion={"rule":"lesson35_associative_lower_connector_absorption",
                "source_type_id":node["id"],"source_lower_connector_ids":[x["id"] for x in original_connectors],
                "availability":_availability(support)}
    return _movement(members,node["level"],0,len(members),candidate["centers"],candidate["kind"],
                     True,completion,registry,mode="lesson35_associated_view")


def _publication_clock(clocks):
    """Join receipt clocks without changing intrinsic hashed node facts."""
    clocks=[x for x in clocks if x is not None]
    def maximum(key):
        values=[x.get(key) for x in clocks]
        if not values or any(x is None for x in values):return None
        return max(values,key=_aware) if key=="observed_at" else max(values)
    return {key:maximum(key) for key in ("required_raw_i","complete_prefix_count","observed_at")}


class _SelectedPublications:
    """Ordered type receipts and a separate center-seed dependency bound.

    Completed partition choices depend on the preceding cursor being resolved.
    An extending state or active owner's final clock is never a seed clock.
    """
    def __init__(self):
        self.types={}
        self.seeds={}

    def support(self,children):
        return [self.types[x["id"]]["availability"] if x["id"] in self.types else x["availability"]
                for x in children]

    def completed(self,node,witnesses,option_clock,preceding):
        previous=self.types.get(preceding)
        structural=node["availability"]
        clock=_publication_clock([structural,option_clock]+self.support(witnesses)+
                                  ([previous["availability"]] if previous else []))
        row={"kind":"completed_movement","certainty":"exact_selected_partition_publication",
             "availability":clock,"structural_availability":copy.deepcopy(structural),
             "selection_witness_availability":copy.deepcopy(option_clock),
             "preceding_selected_id":preceding,"witness_child_ids":[x["id"] for x in witnesses],
             "supporting_publication_ids":[x["id"] for x in witnesses if x["id"] in self.types],
             "rule":"ordered_partition_after_predecessor_and_complete_child_publications"}
        self.types[node["id"]]=_finalize(row)

    def seed(self,center,registry,preceding):
        children=[registry.nodes[x] for x in center["seed_child_ids"]]
        structural=center["formation_evidence"]["availability"]
        previous=self.types.get(preceding)
        clock=_publication_clock([structural]+self.support(children)+
                                  ([previous["availability"]] if previous else []))
        row={"kind":"center_seed","certainty":"dependency_lower_bound",
             "availability":clock,"structural_availability":copy.deepcopy(structural),
             "preceding_selected_id":preceding,"witness_child_ids":list(center["seed_child_ids"]),
             "supporting_publication_ids":[x["id"] for x in children if x["id"] in self.types],
             "rule":"seed_and_completed_children_after_earliest_observed_scan_cursor",
             "not_product_first_visibility":True}
        old=self.seeds.get(center["structural_key"])
        # A scan is a structural witness, not a claim that the product chose it.
        # Keep the earliest necessary bound across equivalent seed states.
        def order(value):
            c=value["availability"]
            return (c["complete_prefix_count"] if c["complete_prefix_count"] is not None else math.inf,
                    c["required_raw_i"] if c["required_raw_i"] is not None else math.inf)
        if old is None or order(row)<order(old):self.seeds[center["structural_key"]]=row

    def finish(self,centers):
        result=dict(self.types)
        for center in centers:
            row=copy.deepcopy(self.seeds[center["structural_key"]])
            row["state_availability"]=copy.deepcopy(center["availability"])
            row["seed_structural_key"]=center["structural_key"]
            result[center["id"]]=_finalize(row)
        return result


def decompose_primitives(primitives, *, max_level=8, origin=None, tail=None):
    _validate_children(primitives)
    if any(x.get("kind")!="primitive_segment" or x.get("level")!=-1 for x in primitives):
        raise ValueError("lesson83 input must be actual complete segment primitives at level -1")
    registry=Registry()
    primitives=[registry.add(x) for x in primitives]
    levels=[];children=primitives;selected_promotion_ids=[];publications=_SelectedPublications()
    for level in range(max_level+1):
        if not children:break
        completed=[];cursor=0;layer_events=[];layer_centers=[];natural_centers=[];active=[]
        while cursor<len(children):
            members=children[cursor:]
            centers,events=scan_centers(members,level,registry)
            preceding=completed[-1]["id"] if completed else None
            for center in centers:publications.seed(center,registry,preceding)
            layer_events.extend(events)
            for old,new in zip(centers,centers[1:]):
                relation=center_relation(old,new)
                price_clock=_availability([{"availability":x["extent_evidence"]["availability"]} for x in (old,new)])
                both_closed=all(x["status"]=="closed" for x in (old,new))
                layer_events.append({"event":"adjacent_center_relation","level":level,
                     "old_center_id":old["id"],"new_center_id":new["id"],"relation":relation,
                     "price_condition_availability":price_clock,
                     "availability":_availability([old,new]) if both_closed else price_clock,
                     "status":"completed_center_relation" if both_closed else "price_condition_only",
                     "both_center_states_complete":both_closed,
                     "higher_core_formed_by_this_event":False,
                     "exact_higher_core_requires_three_complete_owned_types":relation=="expansion",
                     "view":"natural_center_observation"})
            natural=_natural_option(members,level,centers,registry)
            nine=_source33_option(members,level,centers,registry)
            expansion=_source20_option(members,level,natural,registry)
            options=[x for x in (nine,expansion,natural) if x is not None and x["units"]]
            if options:
                option=min(options,key=lambda x:(x["availability"]["required_raw_i"],
                                                 x["witness_stop"],-len(x["units"])))
                observed, observation = _natural_observation(members,level,centers,option,
                                                             registry,publications,preceding)
                natural_centers.extend(observed);layer_events.append(observation)
                witnesses=members[:option["witness_stop"]]
                prior=preceding
                for unit in option["units"]:
                    publications.completed(unit,witnesses,option["availability"],prior)
                    prior=unit["id"]
                    for cid in unit["owned_center_ids"]:
                        publications.seed(registry.nodes[cid],registry,preceding)
                completed.extend(option["units"])
                if option.get("certificate"):
                    selected_promotion_ids.append(option["certificate"]["promotion_id"])
                    publications.seed(registry.nodes[option["certificate"]["center_id"]],registry,preceding)
                layer_centers.extend([registry.nodes[cid] for u in option["units"] for cid in u["owned_center_ids"]])
                layer_events.append({"event":"completed_type_partition_advanced","level":level,
                     "movement_ids":[x["id"] for x in option["units"]],"availability":option["availability"]})
                cursor+=option["consume"]
                continue
            candidate=_candidate(members,level,registry)
            kind=candidate["kind"] if candidate else "active_tail"
            active.append(_movement(members,level,0,len(members),candidate["centers"] if candidate else centers,
                kind,False,{"rule":"right_edge_natural_hierarchy_can_extend_or_recompose",
                            "availability":_availability(members)},registry))
            observed, observation = _natural_observation(members,level,centers,None,
                                                         registry,publications,preceding)
            natural_centers.extend(observed);layer_events.append(observation)
            layer_centers.extend(registry.nodes[c["id"]] for c in centers)
            break
        unique={x["id"]:x for x in layer_centers}
        levels.append({"level":level,"units":completed+active,"centers":list(unique.values()),
                       "natural_centers":list({c["id"]:c for c in natural_centers}.values()),
                       "events":layer_events})
        children=completed
        if len(children)<3:break
    complete=[u for layer in levels for u in layer["units"] if u["complete"]]
    history=[];cursor=0;end=len(primitives)
    while cursor<end:
        matches=[u for u in complete if u["source_primitive_span"][0]==cursor]
        if not matches:break
        node=max(matches,key=lambda x:(x["level"],x["source_primitive_span"][1]))
        history.append({"node_id":node["id"],"kind":node["kind"],"level":node["level"],"status":"complete",
          "source_primitive_span":node["source_primitive_span"],"source_raw_span":node["source_raw_span"],
          "absorption_ids":[a["absorption_id"] for a in registry.absorptions if a["owner_id"]==node["id"]]})
        cursor=node["source_primitive_span"][1]
    if cursor<end:
        members=primitives[cursor:];ident="history:active:p%d:%d"%(cursor,end)
        activelevel=max((layer["level"] for layer in levels if any(c["source_primitive_span"][1]>cursor for c in layer["centers"])),default=-1)
        node=registry.add({"id":ident,"kind":"active_tail","level":activelevel,"complete":False,"status":"active",
          "child_ids":[x["id"] for x in members],"source_primitive_span":[cursor,end],
          "source_raw_span":[members[0]["start_i"],members[-1]["end_i"]],"actual_range":_union(members),
          "availability":_availability(members),"rule":"one_right_edge_active_hierarchy"})
        history.append({"node_id":ident,"kind":"active_tail","level":activelevel,"status":"active",
          "source_primitive_span":[cursor,end],"source_raw_span":node["source_raw_span"],"absorption_ids":[]})
    promotions=[p for p in registry.promotions if p["promotion_id"] in selected_promotion_ids]
    roots=[u["id"] for layer in levels for u in layer["units"]]
    roots+=[c["id"] for layer in levels for key in ("centers","natural_centers") for c in layer[key]]
    roots+=[x["node_id"] for x in history]
    roots+=[p["center_id"] for p in promotions]
    # All proof dependencies remain inspectable, while discarded regrouping
    # candidates do not become current-view movement facts.
    reachable=set()
    def visit(value):
        if isinstance(value,str) and value in registry.nodes:
            if value not in reachable:
                reachable.add(value);visit(registry.nodes[value])
        elif isinstance(value,dict):
            for v in value.values():visit(v)
        elif isinstance(value,(list,tuple)):
            for v in value:visit(v)
    visit(roots)
    for layer in levels:visit(layer["events"])
    for p in promotions:visit(p)
    selected_nodes={ident:node for ident,node in registry.nodes.items() if ident in reachable}
    absorptions=[a for a in registry.absorptions if a["owner_id"] in reachable]
    absorption_unique={a["absorption_id"]:a for a in absorptions}
    promotion_unique={p["promotion_id"]:p for p in promotions}
    publication_centers=[c for layer in levels for key in ("centers","natural_centers") for c in layer[key]]
    publication_centers.extend(registry.nodes[p["center_id"]] for p in promotion_unique.values())
    selected_publications=publications.finish(publication_centers)
    return {"schema":SCHEMA,"initialization":"lesson83_minimum_segments","minimum_resolution":"5m",
      "base_primitives":primitives,"levels":levels,"dag_nodes":selected_nodes,
      "selected_publications":selected_publications,
      "availability_semantics":{"schema":"chanlun.selected-publication.v1",
          "intrinsic_node_availability":"structural_evidence_only_not_selected_publication",
          "completed_movement":"exact_selected_partition_publication",
          "center_seed":"dependency_lower_bound_not_product_first_visibility",
          "active_tail":"current_state_only_never_a_historical_seed_publication",
          "center_state":"extent_and_break_remain_separate_from_seed",
          "exact_center_first_visibility":"independent_product_observation_trace"},
      "selected_movement_ids":[u["id"] for layer in levels for u in layer["units"]],
      "dag_scope":"selected_view_and_frozen_evidence_dependencies_only",
      "history_partition":history,"absorption_certificates":list(absorption_unique.values()),
      "promotion_certificates":list(promotion_unique.values()),"origin":origin,"tail":tail,
      "definition_mode":"source_licensed_recursive_views","strict_original":False,"order_authorized":False}



def _aware(value):
    if not isinstance(value,(str,dt.datetime)):
        raise ValueError("timezone-aware source and observation timestamps required")
    parsed=value if isinstance(value,dt.datetime) else dt.datetime.fromisoformat(value.replace("Z","+00:00"))
    if parsed.tzinfo is None:raise ValueError("timezone-aware source and observation timestamps required")
    return parsed.astimezone(dt.timezone.utc)


def recursion_from_raw5m(raw_bars, *, observation_times=None, timeframe="5m",max_level=8,
                         timestamp_semantics=None,_minimum_provider=None,_decompose_provider=None):
    if timeframe!="5m":raise ValueError("actual 5m source required, not a clock-time level mapping")
    return recursion_from_chart_bars(raw_bars,observation_times=observation_times,
        timeframe=timeframe,max_level=max_level,timestamp_semantics=timestamp_semantics,
        _minimum_provider=_minimum_provider,_decompose_provider=_decompose_provider)


def recursion_from_chart_bars(raw_bars, *, observation_times=None, timeframe,
                             max_level=8, timestamp_semantics=None,_minimum_provider=None,
                             _decompose_provider=None):
    """Run one explicitly chosen observation basis, without importing other bars.

    L0 is relative to these completed segment atoms. A daily input does not
    certify a named daily theoretical level, or reuse 5m atoms as daily ones.
    """
    durations={'5m':5,'30m':30,'60m':60,'1d':0,'1w':0}
    if timeframe not in durations:raise ValueError('supported chart timeframe required')
    if not isinstance(raw_bars,list) or not 1<=len(raw_bars)<=50000:
        raise ValueError("one to 50000 actual source bars required")
    if timestamp_semantics not in ("bar_open","bar_close"):
        raise ValueError("known source timestamp semantics required")
    if timeframe in ('1d','1w') and timestamp_semantics!='bar_close':
        raise ValueError('daily and weekly chart recursion requires explicit close timestamps')
    duration=durations[timeframe] if timestamp_semantics=='bar_open' else 0
    arrival_assumed=observation_times is None
    if observation_times is None:
        if timestamp_semantics is None:raise ValueError("source close semantics or explicit observation clock required")
        observation_times=[(_aware(x["date"])+dt.timedelta(minutes=duration)).isoformat()
                           for x in raw_bars]
    if len(observation_times)!=len(raw_bars):raise ValueError("one complete source watermark per raw bar required")
    from bar_integrity import validate_bar_sequence
    declared=[]
    for bar,observed in zip(raw_bars,observation_times):
        if bar.get('available_at') is not None and _aware(bar['available_at'])!=_aware(observed):
            raise ValueError('source and observation arrival declarations conflict')
        declared.append({**bar,'available_at':observed})
    clock=[];watermark=None;previous=None
    for bar,observed in zip(raw_bars,observation_times):
        stamp=_aware(bar["date"])
        if previous is not None and stamp<=previous:raise ValueError("unique ordered source timestamps required")
        previous=stamp
        if any(not isinstance(bar.get(k),(int,float)) or isinstance(bar.get(k),bool) or not math.isfinite(bar[k])
               for k in ("o","h","l","c")):
            raise ValueError("finite numeric OHLC required")
        if bar["l"]>min(bar["o"],bar["c"]) or bar["h"]<max(bar["o"],bar["c"]) or bar["l"]>bar["h"]:
            raise ValueError("invalid OHLC range")
        close=stamp+dt.timedelta(minutes=duration)
        arrived=_aware(observed)
        if arrived<close:raise ValueError("observation cannot precede its source bar close")
        watermark=max(watermark,arrived) if watermark else arrived
        if watermark<close:raise ValueError("observation cannot precede source bar close")
        clock.append(watermark.isoformat())
    integrity=validate_bar_sequence(declared,timeframe=timeframe,timestamp_semantics=timestamp_semantics,
                                    timestamp_key='date')
    from minimum_segments import build_minimum_segments
    base=build_minimum_segments(raw_bars,clock) if _minimum_provider is None else _minimum_provider(raw_bars,clock)
    decompose=decompose_primitives if _decompose_provider is None else _decompose_provider
    result=decompose(base["base_primitives"],max_level=max_level,
               origin=base.get("left_context"),tail=base.get("active_raw_tail"))
    result["source_strokes"]=base.get("source_strokes",[])
    result["inclusion_context"]=base.get("inclusion_context")
    result["segment_coverage"]=base.get("segment_coverage")
    result["source_sha256"]=digest(raw_bars)
    result["minimum_resolution"]=timeframe
    result["bar_integrity"]=integrity
    result["observation_clock"]={"watermarks":clock,"timestamp_semantics":timestamp_semantics,
                                  "complete_arrival_prefixes_only":True,
                                  "arrival_at_close_assumed":arrival_assumed}
    return result
