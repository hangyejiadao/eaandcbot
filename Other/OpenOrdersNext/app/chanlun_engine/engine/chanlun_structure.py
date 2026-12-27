#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""缠论结构引擎(纯计算层) · strict-er 多级别

零数据依赖、零网络:只做缠论结构数学,供 chanlun_engine 在任意级别(日线/30m/...)复用。
管线:包含处理 → 分型 → 笔 → 【线段(特征序列分型法)】 → 中枢(线段重叠)。

线段 = 缠中说禅《教你炒股票》65/67 课「特征序列分型法」:
  · 向上线段以「向下笔」为特征序列元素,向下线段以「向上笔」为特征序列元素;
  · 前三笔必须有共同重叠;初始化未归属前缀通过 segment_analysis 明示;
  · 特征序列包含处理方向由线段方向初始化,再随最近非包含元素更新;
  · 向上线段在特征序列出现「顶分型」处结束,向下线段在「底分型」处结束;
  · 第一种破坏(分型前两元素无缺口)→ 即时成立;
    第二种破坏(有缺口)→ 等待反向特征分型,不要求缺口封闭。

严格声明:只研究、绝不下单;输入来源由调用方提供,本模块不证明行情真实性或完整原著符合度。
"""
from __future__ import annotations


# ----------------------------------------------------------------------------
# 1) 包含处理
# ----------------------------------------------------------------------------
def merge_inclusion(bars):
    """缠论包含处理:按方向合并被包含 K 线。bar={date,o,h,l,c,v}。
    每个合并K额外带原始索引范围 ri0/ri1(供背驰把结构点映回原始K的 MACD,避免索引错配)。"""
    if not bars:
        return []
    first = dict(bars[0]); first["ri0"] = 0; first["ri1"] = 0
    m = [first]
    direction = 1
    for ri, b in enumerate(bars[1:], start=1):
        last = m[-1]
        contains = last["h"] >= b["h"] and last["l"] <= b["l"]
        contained = b["h"] >= last["h"] and b["l"] <= last["l"]
        if contains or contained:
            if direction >= 0:  # 上涨:取高高
                last["h"] = max(last["h"], b["h"]); last["l"] = max(last["l"], b["l"])
            else:               # 下跌:取低低
                last["h"] = min(last["h"], b["h"]); last["l"] = min(last["l"], b["l"])
            last["c"] = b["c"]; last["date"] = b["date"]; last["v"] = last.get("v", 0) + b["v"]
            last["ri1"] = ri
        else:
            direction = 1 if b["h"] > last["h"] else -1
            nb = dict(b); nb["ri0"] = ri; nb["ri1"] = ri
            m.append(nb)
    return m


# ----------------------------------------------------------------------------
# 2) 分型
# ----------------------------------------------------------------------------
def fractals(m, *, clean=True):
    """分型:顶分型(中间K高高低高)/底分型(中间K低低高低)。返回 [(idx,type,price)]。"""
    fx = []
    for i in range(1, len(m) - 1):
        a, b, c = m[i - 1], m[i], m[i + 1]
        if b["h"] > a["h"] and b["h"] > c["h"] and b["l"] > a["l"] and b["l"] > c["l"]:
            fx.append((i, "top", b["h"]))
        elif b["l"] < a["l"] and b["l"] < c["l"] and b["h"] < a["h"] and b["h"] < c["h"]:
            fx.append((i, "bottom", b["l"]))
    if not clean:
        return fx
    cleaned = []
    for f in fx:
        if cleaned and cleaned[-1][1] == f[1]:
            if (f[1] == "top" and f[2] > cleaned[-1][2]) or (f[1] == "bottom" and f[2] < cleaned[-1][2]):
                cleaned[-1] = f
        else:
            cleaned.append(f)
    return cleaned


# ----------------------------------------------------------------------------
# 3) 笔
# ----------------------------------------------------------------------------
def _more_extreme(t, p, q):
    """同类分型 t 下,价 p 是否比 q 更极端(顶取高、底取低)。"""
    return (t == "top" and p > q) or (t == "bottom" and p < q)


def strokes(fx, min_gap=4, *, merged=None):
    """Continuous, extremum-checked strokes under the web product's gap rule.

    A skipped short reversal still constrains later endpoints. Never join a
    weaker later top/bottom across it. A short reversal can extend the previous
    stroke only if the entire replacement span remains valid; commit that
    rollback atomically, keeping shared endpoints. This is a declared stroke
    policy, not proof of the original theory's unique partition or immutability.
    Pass all local fractals and merged bars for complete OHLC-range validation.
    """
    import math
    if isinstance(min_gap, bool) or not isinstance(min_gap, int) or min_gap < 1:
        raise ValueError("positive integer min_gap required")
    for k, (i, kind, price) in enumerate(fx):
        if isinstance(i, bool) or not isinstance(i, int) or i < 0 or kind not in ("top", "bottom"):
            raise ValueError("nonnegative fractal index and top/bottom required")
        if isinstance(price, bool) or not isinstance(price, (int, float)) or not math.isfinite(price):
            raise ValueError("finite fractal price required")
        if k and i <= fx[k-1][0]:
            raise ValueError("increasing fractal indexes required")
        if merged is not None and (i >= len(merged) or price != merged[i]["h" if kind == "top" else "l"]):
            raise ValueError("fractal endpoint must match merged-bar extremum")

    def valid(a, b):
        if a[1] == b[1] or b[0]-a[0] < min_gap or a[2] == b[2]:
            return False
        if (b[2] > a[2]) != (a[1] == "bottom"):
            return False
        lo, hi = sorted((a[2], b[2]))
        if merged is not None:
            span = merged[a[0]:b[0]+1]
            return (min(x["l"] for x in span) >= lo and max(x["h"] for x in span) <= hi
                    and not any(x["h" if b[1] == "top" else "l"] == b[2] for x in span[1:-1]))
        return (all(lo <= f[2] <= hi for f in fx if a[0] <= f[0] <= b[0])
                and not any(f[1:] == b[1:] for f in fx if a[0] < f[0] < b[0]))

    pts = []
    for f in fx:
        if not pts:
            pts.append(f)
        elif f[1] != pts[-1][1] and valid(pts[-1], f):
            pts.append(f)
        else:
            start = len(pts)-1 if f[1] == pts[-1][1] else len(pts)-2
            if start < 0 or not _more_extreme(f[1], f[2], pts[start][2]):
                continue
            # A short reversal can invalidate more than the nearest pair.
            # Recompare same-kind ancestors until a complete valid span is
            # found. Never leave the stream permanently attached to a stale
            # endpoint after a later, previously skipped extreme.
            for k in range(start, -1, -2):
                if _more_extreme(f[1], f[2], pts[k][2]) and (k == 0 or valid(pts[k-1], f)):
                    pts[k:] = [f]
                    break
    return [(a[0], a[2], b[0], b[2], "up" if a[1] == "bottom" else "down")
            for a, b in zip(pts, pts[1:])]


# ----------------------------------------------------------------------------
# 4) 线段(特征序列分型法)—— 本模块核心
# ----------------------------------------------------------------------------
def _elem(stroke):
    """一笔的价格区间 (high, low)。"""
    return max(stroke[1], stroke[3]), min(stroke[1], stroke[3])


def _merge_feature(feats, seg_dir, *, provenance=False):
    """特征序列包含处理。feats=[{hi,lo,bi}],bi=该特征笔在 strokes 中的下标。
    合并方向由线段方向初始化，再随最近非包含元素更新。
    peak_bi/peak_price 保留原始线段方向极值的来源，不以合并后边界代替。"""
    if not feats:
        return []
    first = dict(feats[0]); first["peak_bi"] = feats[0]["bi"]
    first["peak_price"] = first["hi"] if seg_dir == "up" else first["lo"]
    if provenance:
        first["source_bis"] = [first["bi"]]
    merge_dir = seg_dir
    merged = [first]
    for e in feats[1:]:
        last = merged[-1]
        inc = (last["hi"] >= e["hi"] and last["lo"] <= e["lo"]) or \
              (e["hi"] >= last["hi"] and e["lo"] <= last["lo"])
        if inc:
            if provenance:
                last["source_bis"].append(e["bi"])
            peak = e["hi"] if seg_dir == "up" else e["lo"]
            if (peak > last["peak_price"] if seg_dir == "up" else peak < last["peak_price"]):
                last["peak_bi"], last["peak_price"] = e["bi"], peak
            if merge_dir == "up":
                last["hi"] = max(last["hi"], e["hi"]); last["lo"] = max(last["lo"], e["lo"])
            else:                    # 低低合并
                last["hi"] = min(last["hi"], e["hi"]); last["lo"] = min(last["lo"], e["lo"])
        else:
            merge_dir = "up" if e["hi"] > last["hi"] else "down"
            ne = dict(e); ne["peak_bi"] = e["bi"]
            ne["peak_price"] = e["hi"] if seg_dir == "up" else e["lo"]
            if provenance:
                ne["source_bis"] = [e["bi"]]
            merged.append(ne)
    return merged


def _feature_seq(bi, start, seg_dir):
    """收集线段(从 strokes[start] 起、方向 seg_dir)的特征序列:与线段反向的笔。"""
    feats = []
    for k in range(start + 1, len(bi)):
        if bi[k][4] != seg_dir:  # 反向笔 = 特征元素
            hi, lo = _elem(bi[k])
            feats.append({"hi": hi, "lo": lo, "bi": k})
    return feats


def _feature_fractal(a, b, c, direction):
    if direction == "up":
        return b["hi"] > max(a["hi"], c["hi"]) and b["lo"] > max(a["lo"], c["lo"])
    return b["hi"] < min(a["hi"], c["hi"]) and b["lo"] < min(a["lo"], c["lo"])


def _segment_confirmation(bi, start, available_from, *, evidence=None, _candidate_gate=None):
    direction = bi[start][4]
    opposite = "down" if direction == "up" else "up"
    invalid_turns = set()
    engulfing_turns = set()
    discovery_start = start + 2
    # Observe successive prefixes: later prices cannot veto an already confirmed end.
    for count in range(max(start + 3, available_from + 1), len(bi) + 1):
        prefix = bi[:count]
        raw = _feature_seq(prefix, start, direction)
        feats = _merge_feature(raw, direction, provenance=evidence is not None)
        if evidence is not None:
            evidence.update(observed_stroke_count=count, raw_features=raw,
                            standard_features=feats, candidate=None,
                            reverse_raw_features=[], reverse_standard_features=[],
                            reverse_fractal=None)
        ordinary = {}
        for j in range(1, len(feats) - 1):
            a, b, c = feats[j - 1:j + 2]
            if not _feature_fractal(a, b, c, direction):
                continue
            turn = b["peak_bi"] - 1
            if turn < start + 2:
                continue
            ordinary.setdefault(turn, (a, b, c))
        gate_statuses = {}
        if _candidate_gate is not None:
            # Lesson 71's strict-engulfing first reversal can swallow the
            # very feature fractal the old search required before calling its
            # guard. Discover each complete first-reversal candidate once.
            # Its verdict still observes only this prefix and inherited time.
            for turn in range(discovery_start, count - 1, 2):
                status = _candidate_gate(prefix, start, turn)
                gate_statuses[turn] = status
                if status != "out_of_scope":
                    engulfing_turns.add(turn)
            discovery_start = max(discovery_start, count - 1)
            if (discovery_start-start) % 2:
                discovery_start += 1
        for turn in sorted(set(ordinary) | engulfing_turns):
            if turn in invalid_turns:
                continue
            triple = ordinary.get(turn)
            extreme = bi[turn][3]
            # Standardized inclusion must not hide a more extreme raw endpoint.
            if any((x[3] > extreme if direction == "up" else x[3] < extreme)
                   for x in prefix[start:turn]):
                invalid_turns.add(turn)
                if evidence is not None:
                    evidence.setdefault("rejected_candidates", []).append({
                        "turn_bi": turn, "turn_vertex": bi[turn][2], "turn_price": extreme,
                        "observed_at_bi": count - 1, "reason": "earlier_raw_extreme",
                        "original_fractal": list(triple) if triple else None,
                    })
                continue
            if _candidate_gate is not None:
                gate_status = (gate_statuses[turn] if turn in gate_statuses
                               else _candidate_gate(prefix, start, turn))
                if gate_status == "rejected":
                    invalid_turns.add(turn)
                    continue
                if gate_status == "pending":
                    continue
                if gate_status == "confirmed":
                    if evidence is not None:
                        evidence["candidate"] = {
                            "turn_bi": turn, "turn_vertex": bi[turn][2], "turn_price": extreme,
                            "first_second_gap": False,
                            "legacy_flat_first_second_gap": ((triple[0]["hi"] < triple[1]["lo"] if direction == "up" else triple[0]["lo"] > triple[1]["hi"]) if triple else None),
                            "legacy_candidate_fractal": list(triple) if triple else None,
                            "candidate_discovery": "feature_fractal" if triple else "strict_engulfing_first_reversal",
                            "confirmation_basis": "lesson71_boundary_gate",
                            "confirmed_at_bi": count - 1,
                            "evidence_scope": "private_gate_verdict; full rule witness is in guarded_segment_analysis",
                        }
                        evidence["confirmation_case"] = "lesson71_first_break"
                    return turn, count - 1, "lesson71_first_break"
                if gate_status != "out_of_scope":
                    raise ValueError("unsupported candidate gate status")
            if triple is None:
                continue
            a, b, c = triple
            gap = a["hi"] < b["lo"] if direction == "up" else a["lo"] > b["hi"]
            if evidence is not None:
                evidence.update(reverse_raw_features=[], reverse_standard_features=[], reverse_fractal=None)
                evidence["candidate"] = {
                    "turn_bi": turn, "turn_vertex": bi[turn][2], "turn_price": extreme,
                    "first_second_gap": gap, "original_fractal": list(triple),
                }
            if not gap:
                return turn, count - 1, "no_gap"
            # Lesson 67 case two needs the reverse feature fractal, not gap closure.
            reverse_raw = _feature_seq(prefix, turn + 1, opposite)
            reverse = _merge_feature(reverse_raw, opposite, provenance=evidence is not None)
            reverse_fractal = next((reverse[k - 1:k + 2]
                                    for k in range(1, len(reverse) - 1)
                                    if _feature_fractal(*reverse[k - 1:k + 2], opposite)), None)
            if evidence is not None:
                evidence.update(reverse_raw_features=reverse_raw,
                                reverse_standard_features=reverse, reverse_fractal=reverse_fractal)
            if reverse_fractal is not None:
                return turn, count - 1, "gap_reverse_fractal"
            if any(x[4] == direction and
                   (x[3] > extreme if direction == "up" else x[3] < extreme)
                   for x in prefix[turn + 1:]):
                invalid_turns.add(turn)
                if evidence is not None:
                    evidence.setdefault("rejected_candidates", []).append(
                        {**evidence["candidate"], "observed_at_bi": count - 1,
                         "reverse_raw_features": evidence["reverse_raw_features"],
                         "reverse_standard_features": evidence["reverse_standard_features"],
                         "reason": "new_extreme_before_reverse_confirmation"})
                    evidence.update(candidate=None, reverse_raw_features=[],
                                    reverse_standard_features=[], reverse_fractal=None)
    return None


def _validate_stroke_geometry(bi):
    """Validate complete-stroke geometry without interpreting a segment."""
    import math

    for index, stroke in enumerate(bi):
        if len(stroke) != 5:
            raise ValueError("five fields per stroke required")
        i0, p0, i1, p1, direction = stroke
        if any(isinstance(i, bool) or not isinstance(i, int) for i in (i0, i1)) or not 0 <= i0 < i1:
            raise ValueError("increasing nonnegative stroke indexes required")
        if any(isinstance(p, bool) or not isinstance(p, (int, float)) or not math.isfinite(p)
               for p in (p0, p1)) or p0 == p1:
            raise ValueError("finite distinct stroke prices required")
        if direction != ("up" if p1 > p0 else "down"):
            raise ValueError("stroke direction disagrees with prices")
        if index and (tuple(bi[index - 1][2:4]) != tuple(stroke[:2]) or bi[index - 1][4] == direction):
            raise ValueError("continuous alternating strokes required")


def feature_destruction_audit(bi, seg_dir=None, *, segment_profile="guarded"):
    """Explain the first input segment using the same confirmation path.

    Inputs are assumed complete strokes, not raw market bars. This API validates
    their geometry but cannot authenticate their level or real-time availability.
    """
    if segment_profile not in ("guarded", "legacy_research"):
        raise ValueError("unknown segment profile")
    _validate_stroke_geometry(bi)
    if seg_dir is not None and seg_dir not in ("up", "down"):
        raise ValueError("seg_dir must be up or down")
    direction = seg_dir if seg_dir is not None else bi[0][4] if bi else None
    if bi and direction != bi[0][4]:
        raise ValueError("seg_dir disagrees with first input stroke")
    result = {
        "schema": "chanlun.feature-destruction-audit.v2", "source_lessons": [65, 67, 71, 78],
        "segment_profile": segment_profile,
        "input_layer": "assumed_complete_strokes", "input_stroke_count": len(bi),
        "proof_index_basis": "zero_based_positions_in_supplied_stroke_sequence",
        "endpoint_index_basis": "caller_supplied_stroke_endpoint_indices",
        "segment_direction": direction, "feature_direction": "down" if direction == "up" else "up" if direction else None,
        "fractal_kind": "top" if direction == "up" else "bottom" if direction else None,
        "strict_original": False, "order_authorized": False,
        "definition_mode": "structure_proxy",
        "unverified_rules": ["lesson67_relay_element_qualification", "upstream_stroke_availability_and_level",
                             "prior_segment_identity_and_predecessor_destruction",
                             "lesson78_non_extreme_segment_start_context",
                             "candidates_hidden_from_legacy_feature_merge"],
        "confirmed": False, "confirmed_at_bi": None, "turn_price": None,
        "first_second_gap": None, "original_fractal_observed": False,
        "reverse_fractal_observed": False, "gap_closure_required": False,
        "required_confirmation": ["original_feature_fractal"], "feature_case": None,
        "forbidden_assertion": "单笔反向破坏不能确认线段结束",
        "evidence": {},
    }
    if len(bi) < 3:
        return {**result, "status": "insufficient_strokes", "required_confirmation": ["three_overlapping_strokes"]}
    if not _three_stroke_overlap(bi, 0):
        return {**result, "status": "seed_missing", "required_confirmation": ["valid_overlapping_seed"]}
    proof = result["evidence"]
    gate = None
    if segment_profile == "guarded":
        from chanlun_boundary_experiment import first_break_candidate_audit

        def gate(prefix, start, turn):
            out = first_break_candidate_audit(prefix[start:], turn_bi=turn-start)
            proof.setdefault("boundary_events", []).append(out)
            return out["status"]
    confirmation = _segment_confirmation(bi, 0, 0, evidence=proof, _candidate_gate=gate)
    candidate = proof.get("candidate")
    if candidate:
        result.update(first_second_gap=candidate["first_second_gap"],
                      original_fractal_observed=bool(candidate.get("original_fractal") or candidate.get("legacy_candidate_fractal")),
                      turn_price=candidate["turn_price"],
                      reverse_fractal_observed=proof.get("reverse_fractal") is not None)
    if confirmation is not None:
        turn, observed, case = confirmation
        result.update(
            status=("feature_fractal_confirmed_no_gap" if case == "no_gap" else
                    "lesson71_first_break_confirmed" if case == "lesson71_first_break" else
                    "feature_fractal_confirmed_gap_case"),
            confirmed=True, confirmed_at_bi=observed,
            required_confirmation=[],
            feature_case=("first_case_no_gap" if case == "no_gap" else
                          "lesson71_first_break" if case == "lesson71_first_break" else "second_case_gap"),
            segment=(bi[0][0], bi[0][1], bi[turn][2], bi[turn][3], direction),
        )
        return result
    result["status"] = "feature_fractal_missing"
    if candidate is None and proof.get("rejected_candidates"):
        return {**result, "status": "candidate_rejected", "required_confirmation": ["new_valid_feature_fractal"]}
    if candidate and candidate["first_second_gap"]:
        result.update(status="gap_case_followup_required", feature_case="second_case_gap",
                      required_confirmation=["reverse_feature_fractal", "不得要求缺口封闭"])
    elif len(proof.get("standard_features", [])) >= 2:
        left, right = proof["standard_features"][-2:]
        pair_gap = left["hi"] < right["lo"] if direction == "up" else left["lo"] > right["hi"]
        if pair_gap:
            result.update(status="gap_case_followup_required", first_second_gap=True,
                          required_confirmation=["original_feature_fractal", "reverse_feature_fractal", "不得要求缺口封闭"])
            proof["gap_scope"] = "adjacent_pair_not_yet_original_fractal"
        elif segment_profile == "guarded":
            result["status"] = "stroke_break_only_pending_feature_fractal"
    if proof.get("boundary_events") and proof["boundary_events"][-1]["status"] in ("pending", "rejected"):
        boundary = proof["boundary_events"][-1]
        result.update(status="boundary_" + boundary["status"],
                      required_confirmation=[boundary["reason"]])
    return result


def _three_stroke_overlap(bi, start):
    triple = bi[start:start + 3]
    return len(triple) == 3 and max(_elem(x)[1] for x in triple) <= min(_elem(x)[0] for x in triple)


def _segment_analysis_legacy(bi, *, _candidate_gate=None):
    """Seed only overlapping triples; report unsegmented input explicitly.

    Searching an initial suffix is an engineering left-boundary policy, not a
    proof of the book's unique full-history partition. Never skip a broken
    continuation after a confirmed segment.
    """
    records = []
    seed = next((k for k in range(len(bi) - 2) if _three_stroke_overlap(bi, k)), None)
    coverage = {
        "input_stroke_count": len(bi), "initial_seed_bi": seed,
        "skipped_initial_strokes": seed if seed is not None else 0,
        "pending_seed_strokes": len(bi) if seed is None else 0,
        "blocked_continuation_at_bi": None,
        "seed_policy": "first_overlapping_triple_closed_intervals",
        "strict_original_partition": False,
    }
    if seed is None:
        return {"records": records, "coverage": coverage}
    start, available_from = seed, seed
    while start <= len(bi) - 3:
        if not _three_stroke_overlap(bi, start):
            coverage["blocked_continuation_at_bi"] = start
            break
        direction = bi[start][4]
        if _candidate_gate is None:
            confirmation = _segment_confirmation(bi, start, available_from)
        else:
            confirmation = _segment_confirmation(bi, start, available_from, _candidate_gate=_candidate_gate)
        if confirmation is None:
            same = [k for k in range(start, len(bi)) if bi[k][4] == direction]
            end = (max if direction == "up" else min)(same, key=lambda k: bi[k][3])
            records.append({
                "segment": (bi[start][0], bi[start][1], bi[end][2], bi[end][3], direction),
                "status": "open", "confirmed_at_bi": None, "confirmation_case": None,
            })
            break
        end, confirmed_at, case = confirmation
        records.append({
            "segment": (bi[start][0], bi[start][1], bi[end][2], bi[end][3], direction),
            "status": "confirmed", "confirmed_at_bi": confirmed_at, "confirmation_case": case,
        })
        start, available_from = end + 1, confirmed_at
    starts = {x[0]: k for k, x in enumerate(bi)}
    ends = {x[2]: k for k, x in enumerate(bi)}
    for record in records:
        first = starts[record["segment"][0]]
        last = ends[record["segment"][2]]
        members = bi[first:last + 1]
        # Lesson 78 permits a non-extreme segment start. The tuple endpoints
        # describe the connecting line, not necessarily its full price range.
        record["price_range"] = {
            "high": max(_elem(x)[0] for x in members),
            "low": min(_elem(x)[1] for x in members),
            "start_bi": first, "end_bi": last,
            "basis": "all_constituent_stroke_extrema",
        }
    return {"records": records, "coverage": coverage}


def segment_analysis(bi, *, profile="guarded", _candidate_gate=None):
    """Default to the bounded lesson-71 guard, not an original-theory proof.

    The lazy import avoids the boundary module's dependency on this module.
    Its private gate callback uses the common partitioner without recursing.
    """
    if profile not in ("guarded", "legacy_research"):
        raise ValueError("unknown segment profile")
    _validate_stroke_geometry(bi)
    if _candidate_gate is not None:
        return _segment_analysis_legacy(bi, _candidate_gate=_candidate_gate)
    if profile == "legacy_research":
        out = _segment_analysis_legacy(bi)
        return {**out, "policy": "legacy_research", "strict_original": False,
                "order_authorized": False, "definition_mode": "structure_proxy"}
    from chanlun_boundary_experiment import guarded_segment_analysis
    return guarded_segment_analysis(bi)


def segment_records(bi, *, profile="guarded"):
    """Compatibility records; segment_analysis also exposes uncovered prefixes."""
    return segment_analysis(bi, profile=profile)["records"]


def segments(bi, *, profile="guarded"):
    """Compatibility tuples; use segment_records for completion evidence."""
    return [record["segment"] for record in segment_records(bi, profile=profile)]


# ----------------------------------------------------------------------------
# 5) 中枢(连续 3 个走势单元的重叠区)—— 可吃 strokes 或 segments
# ----------------------------------------------------------------------------
def first_three_overlap(items, start=0):
    """Interval seed evidence; does not authenticate continuity or level."""
    triple = items[start:start + 3]
    if len(triple) != 3:
        return False, {"status": "insufficient_units", "overlap_width": 0.0}
    zd = max(_elem(x)[1] for x in triple)
    zg = min(_elem(x)[0] for x in triple)
    return zd <= zg, {"zd": zd, "zg": zg, "overlap_width": max(0.0, zg-zd),
                      "endpoint_contact_only": zd == zg, "strict_original": False}


def _center_relation(previous, current):
    if max(previous["zd"], current["zd"]) <= min(previous["zg"], current["zg"]):
        return "extension"
    if max(previous["dd"], current["dd"]) <= min(previous["gg"], current["gg"]):
        return "expansion"
    return "newborn_up" if current["zd"] > previous["zg"] else "newborn_down"


def centers(items, unit="stroke", center_prefix=None, *, extend=False, component_ranges=None):
    """中枢:连续 3 个单元(笔或线段)的重叠区。items 用 (i0,p0,i1,p1,dir) 布局。
    返回 [{start_i,end_i,zg,zd,gg,dd,n}]。"""
    import math

    if unit not in ("stroke", "segment", "completed_movement"):
        raise ValueError("unsupported center component unit")
    if extend:
        _validate_stroke_geometry(items)
    for item in items:
        if len(item) != 5 or any(not math.isfinite(float(item[k])) for k in (1, 3)):
            raise ValueError("finite five-field center components required")
    if component_ranges is not None:
        if len(component_ranges) != len(items):
            raise ValueError("one actual range per center component required")
        for item, actual in zip(items, component_ranges):
            hi, lo = actual["high"], actual["low"]
            if (not all(isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v) for v in (hi, lo))
                    or hi < max(item[1], item[3]) or lo > min(item[1], item[3])):
                raise ValueError("actual component range must contain both endpoints")
    def interval(k):
        return ((component_ranges[k]["high"], component_ranges[k]["low"])
                if component_ranges is not None else _elem(items[k]))
    prefix = center_prefix or ("SEG" if unit == "segment" else "BI")
    cs = []
    i = 0
    while i + 2 < len(items):
        s = items[i:i + 3]
        highs = [interval(k)[0] for k in range(i, i+3)]
        lows = [interval(k)[1] for k in range(i, i+3)]
        zg = min(highs); zd = max(lows)
        if zd <= zg:  # 有重叠 → 成中枢
            center_id = f"{prefix}{len(cs)+1:03d}"
            components = [{"component_id": f"{unit}:{x[0]}:{x[2]}",
                           "component_type": unit, "start_i": x[0], "end_i": x[2],
                           "high": hi, "low": lo, "direction": x[4]}
                          for x, hi, lo in zip(s, highs, lows)]
            current = {"start_i": s[0][0], "end_i": s[-1][2], "zg": zg, "zd": zd,
                       "gg": max(highs), "dd": min(lows), "n": 3,
                       "center_id": center_id,
                       "structural_key": f"{prefix}:{unit}:{s[0][0]}:{s[-1][2]}",
                       "identity_scope": "append_only_fixed_input_origin_not_sliding_window",
                       "components": components, "component_count": 3,
                       "source_segments": list(s), "unit": unit,
                       "formed_at_component": i+2,
                       "boundary_mode": f"fixed_3_{unit}_overlap_proxy",
                       "definition_mode": "structure_proxy", "strict_original": False,
                       "order_authorized": False,
                       "recursive_type_proven": False,
                       "component_range_basis": "all_constituent_stroke_extrema" if component_ranges is not None else "endpoint_intervals_only",
                       "proof_limitations": ["components_not_proven_completed_next_level_movement_types",
                                             "interval_lifecycle_not_recursive_center_identity_proof"]}
            relation = _center_relation(cs[-1], current) if cs else "newborn"
            current.update(status=relation, relation_to_previous=relation,
                           lifecycle=[{"event": "formed", "at_component": i+2,
                                       "center_id": center_id}])
            if cs:
                current["lifecycle"].append({"event": relation, "at_component": i+2,
                                             "previous_center_id": cs[-1]["center_id"],
                                             "center_id": center_id, "proof_tier": "interval_proxy"})
            # Fixed seed boundaries never move; subsequent visits are a separate
            # append-only trace, not a claim of higher-level center completion.
            trace = []
            for k, item in enumerate(items[i+3:], i+3):
                hi, lo = interval(k)
                if max(lo, zd) <= min(hi, zg):
                    trace.append({"event": "core_intersection", "component": k,
                                  "component_id": f"{unit}:{item[0]}:{item[2]}"})
                else:
                    trace.append({"event": "departure_up" if lo > zg else "departure_down",
                                  "component": k, "completed_type_proven": False})
                    break
            current["extension_trace"] = trace
            if extend:
                current["seed_end_i"] = current["end_i"]
                current["seed_components"] = list(components)
                current["boundary_mode"] = f"fixed_core_extended_{unit}_overlap_proxy"
                current["status"] = "active"
                current["departure"] = None
                for event in trace:
                    k = event["component"]
                    if event["event"] != "core_intersection":
                        current["status"] = "departed"
                        current["departure"] = event
                        break
                    item = items[k]
                    hi, lo = interval(k)
                    current["components"].append({"component_id": f"{unit}:{item[0]}:{item[2]}",
                                                  "component_type": unit, "start_i": item[0], "end_i": item[2],
                                                  "high": hi, "low": lo, "direction": item[4]})
                    current["source_segments"].append(item)
                    current["end_i"] = item[2]
                    current["gg"] = max(current["gg"], hi)
                    current["dd"] = min(current["dd"], lo)
                    current["lifecycle"].append({"event": "extended", "at_component": k,
                                                "center_id": center_id, "proof_tier": "interval_proxy"})
                current["component_count"] = current["n"] = len(current["components"])
            cs.append(current)
            i += current["component_count"] if extend else 3
        else:
            i += 1
    return cs


def center_upgrade(child_centers, center_prefix="UP"):
    """Three-way child-core overlap candidates, NOT recursive level proof."""
    import math

    for k, child in enumerate(child_centers):
        if any(not math.isfinite(float(child[field])) for field in ("zd", "zg", "dd", "gg")):
            raise ValueError("finite child center intervals required")
        if child["zd"] > child["zg"] or child["dd"] > child["zd"] or child["gg"] < child["zg"]:
            raise ValueError("invalid child center interval")
        if k and child["start_i"] < child_centers[k-1]["end_i"]:
            raise ValueError("nonoverlapping chronological child centers required")
    upgraded = []
    for start in range(0, len(child_centers)-2, 3):
        children = child_centers[start:start+3]
        ids = [c.get("center_id") for c in children]
        if not all(ids) or len(set(ids)) != 3:
            raise ValueError("distinct child center identities required")
        zd, zg = max(c["zd"] for c in children), min(c["zg"] for c in children)
        if zd > zg:
            continue
        upgraded.append({"center_id": f"{center_prefix}{len(upgraded)+1:03d}",
                         "start_i": children[0]["start_i"], "end_i": children[-1]["end_i"],
                         "zd": zd, "zg": zg, "dd": min(c["dd"] for c in children),
                         "gg": max(c["gg"] for c in children), "sub_center_count": 3,
                         "sub_center_ids": ids, "components": children,
                         "status": "upgrade_candidate_proxy", "level_upgrade_proven": False,
                         "definition_mode": "structure_proxy", "strict_original": False,
                         "order_authorized": False,
                         "proof_limitations": ["child_centers_are_not_three_completed_next_level_types",
                                               "child_core_overlap_alone_cannot_certify_level_upgrade"]})
    return upgraded


def segment_decomposition(bi):
    """Expose guarded partition versus unconfirmed early-fractal hypotheses.

    `multivocal` describes competing ENGINE hypotheses, never ambiguity of the
    original theory. Alternate early breaks cannot be used as completed units.
    """
    analysis = segment_analysis(bi)
    primary = [r["segment"] for r in analysis["records"]]
    alternate = list(primary)
    points = []
    if bi and analysis["coverage"]["initial_seed_bi"] is not None:
        start = analysis["coverage"]["initial_seed_bi"]
        direction = bi[start][4]
        features = _merge_feature(_feature_seq(bi, start, direction), direction)
        for k in range(1, len(features)-1):
            a, b, c = features[k-1:k+2]
            if not _feature_fractal(a, b, c, direction):
                continue
            gap = a["hi"] < b["lo"] if direction == "up" else a["lo"] > b["hi"]
            turn = b["peak_bi"]-1
            if gap and turn >= start+2 and primary and primary[0][2] != bi[turn][2]:
                hypothesis = (bi[start][0], bi[start][1], bi[turn][2], bi[turn][3], direction)
                alternate = [hypothesis]
                if turn+1 < len(bi):
                    alternate.append((bi[turn+1][0], bi[turn+1][1], bi[-1][2], bi[-1][3],
                                      bi[turn+1][4]))
                points.append({"turn_bi": turn, "reason": "gap_fractal_without_reverse_confirmation",
                               "confirmed": False, "not_original_multivocality": True})
                break
    return {"primary_continuation": primary, "alternate_early_break": alternate,
            "primary_segment_count": len(primary), "alternate_segment_count": len(alternate),
            "multivocal": bool(points), "divergence_points": points,
            "alternate_status": "unconfirmed_research_hypothesis_not_partition",
            "primary_analysis": analysis, "strict_original": False, "order_authorized": False}


def segment_validity_audit(bi):
    """Fail closed on malformed/seedless input and expose partial coverage."""
    issues = []
    try:
        _validate_stroke_geometry(bi)
        analysis = segment_analysis(bi)
    except (ValueError, TypeError, IndexError) as exc:
        issues.append({"reason": "invalid_stroke_geometry", "detail": str(exc)})
        analysis = {"records": [], "coverage": {"initial_seed_bi": None}}
    records = []
    for record in analysis["records"]:
        start = next(k for k, x in enumerate(bi) if x[0] == record["segment"][0])
        ok, detail = first_three_overlap(bi, start)
        records.append({**record, "valid_seed": ok, "seed_evidence": detail})
        if not ok:
            issues.append({"reason": "first_three_overlap_missing", "start_bi": start})
    if bi and not records:
        ok, detail = first_three_overlap(bi)
        records.append({"status": "invalid_or_unsegmented_input_span", "valid_seed": ok,
                        "seed_evidence": detail, "not_a_confirmed_segment": True})
        issues.append({"reason": "no_valid_segment_partition"})
    return {"segment_count": len(records), "records": records, "all_valid": not issues,
            "invalid_count": len(issues), "issues": issues,
            "coverage": analysis["coverage"], "strict_original": False,
            "order_authorized": False, "original_partition_proven": False}


def build_structure(bars, min_gap=4, *, segment_profile="guarded", sealed=False):
    """一站式:bars → {merged, fractals, strokes, segments, centers_seg, centers_bi}。"""
    m = merge_inclusion(bars)
    if isinstance(min_gap, bool) or not isinstance(min_gap, int) or min_gap < 1:
        raise ValueError("positive integer min_gap required")
    if sealed:
        m = m[:-1]
    fx = fractals(m, clean=False)
    # Local (uncleaned) fractals already have three sealed merged bars.
    # Waiting for another fractal can hide a valid turn indefinitely.
    bi = strokes(fx, min_gap=min_gap, merged=m)
    pending = bi[-1:] if sealed else []
    if sealed:
        bi = bi[:-1]
    candidate_end = pending[-1][2] if pending else bi[-1][2] if bi else None
    coverage = {"merged_bar_count": len(m), "local_fractal_count": len(fx),
                "last_processed_fractal_i": fx[-1][0] if fx else None,
                "last_published_endpoint_i": bi[-1][2] if bi else None,
                "last_candidate_endpoint_i": candidate_end,
                "pending_stroke_count": len(pending),
                "unresolved_tail_start_i": candidate_end+1 if candidate_end is not None else 0,
                "unresolved_tail_end_i": len(m)-1 if m else None,
                "meaning": "unresolved_tail_is_not_proof_that_the_market_has_no_structure"}
    analysis = segment_analysis(bi, profile=segment_profile)
    records = analysis["records"]
    seg = [record["segment"] for record in records]
    completed = [record for record in records if record["status"] == "confirmed"]
    confirmed = [record["segment"] for record in completed]
    return {
        "merged": m, "fractals": fx, "strokes": bi, "segments": seg,
        "segment_records": records,
        "segment_coverage": analysis["coverage"],
        "segment_analysis": analysis, "segment_profile": segment_profile,
        "stroke_generation_min_gap": min_gap, "sealed": sealed,
        "tail_policy": "withhold_last_merged_bar_and_last_candidate_stroke" if sealed else "mutable_research_tail",
        "fractal_policy": "all_local_fractals_on_sealed_merged_bars",
        "stroke_policy": "extrema_checked_recursive_recomparison_v2",
        "stroke_confirmation": {"policy": "current_prefix_partition", "immutable": False},
        "pending_strokes": pending, "stroke_coverage": coverage,
        "prefix_immutability_proven": False,
        "availability_verified": False, "strict_original": False, "order_authorized": False,
        "centers_seg": centers(confirmed, unit="segment", extend=True,
                               component_ranges=[r["price_range"] for r in completed]),
        "centers_bi": centers(bi, unit="stroke"),
    }


# ----------------------------------------------------------------------------
# 自检:合成用例(手算可验)
# ----------------------------------------------------------------------------
def _selftest():
    # 构造一个清晰的「向上线段(5笔)→向下反转」笔序列。
    # 上段:底10→顶20→底14→顶26→底18→顶30(创新高,段未结束),
    # 然后明确反转向下:顶30→底12(跌破前低,触发顶分型破坏)。
    bi = [
        (0, 10, 4, 20, "up"),
        (4, 20, 8, 14, "down"),
        (8, 14, 12, 26, "up"),
        (12, 26, 16, 18, "down"),
        (16, 18, 20, 30, "up"),
        (20, 30, 24, 12, "down"),
        (24, 12, 28, 16, "up"),
        (28, 16, 32, 8, "down"),
    ]
    seg = segments(bi)
    print("[selftest] segments:")
    for s in seg:
        print("   ", s)
    assert seg, "应至少划出 1 段"
    assert seg[0][4] == "up", f"首段应向上,实际 {seg[0][4]}"
    # 首段应在 30(最高点)结束:end_price≈30
    assert abs(seg[0][3] - 30) < 1e-6, f"首段应止于顶 30,实际 {seg[0][3]}"
    cs = centers(bi)
    print("[selftest] centers(bi):", cs)
    print("[selftest] OK ✅")


if __name__ == "__main__":
    _selftest()
