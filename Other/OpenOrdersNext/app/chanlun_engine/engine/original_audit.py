"""Explain observable rule checks separately from universal original fidelity.

This receipt is derived from an already computed snapshot, never from caller
ready/strict flags. Passing finite source checks does not certify every figure.
"""
import hashlib
import json


def assessment(payload,snapshot):
    dimensions=[]
    def add(key,status,label,detail,category):
        dimensions.append(dict(key=key,status=status,label=label,detail=detail,category=category))
    primary=snapshot['runtime_validation']
    recursion=snapshot['recursive_structure'];graph=recursion.get('evidence') or {}
    validation=graph.get('runtime_validation') or {}
    source=recursion.get('source') or {}
    chart_scope=payload.get('structure_scope')=='primary_model' or (payload['meta']['timeframe']=='30m' and payload.get('base_context') is None)
    base=payload if chart_scope else payload.get('base_context',payload)
    bars=base.get('bars',[])
    # Availability is evaluated only for the used source prefix. An unseen
    # suffix cannot improve or degrade the current evidence assessment.
    used=recursion.get('source',{}).get('base_closed_count',len(payload['bars']) if payload['meta']['timeframe']=='30m' else 0)
    bars=([payload['bars'][m['primary_index']] for m in source.get('matches',[])]
          if payload.get('structure_scope')=='primary_model' and source.get('reconciliation_kind')
          else bars[:used])
    add('bar_prefix','pass','K线与完整观察前缀',
        '已核对声明的完成、缺口、到达时刻及完整批；未通过时不生成本快照。','input')
    pcount=primary.get('counts',{})
    add('primary_structure','pass' if primary.get('has_completed_structure') else 'pending',
        '笔与线段的来源检查',
        f"已核对{pcount.get('completed_strokes',0)}条完成笔、{pcount.get('confirmed_segments',0)}条完成线段的原始范围和确认见证；形成中尾部单列。",'algorithm')
    add('recursive_structure','pass' if validation.get('nonempty') and validation.get('has_centers') else 'pending',
        '递归中枢的组成检查',
        ('已逐层核对实际范围、完整子类型、归属、证据引用、哈希与可见时钟。'
         if validation.get('has_centers') else
         '当前观察基准不足三条完成线段，或尚未满足同源连续零件的重叠条件；不生成确认中枢。' if chart_scope else
         '当前完整前缀尚无足够的来源结构，或缺少可核对的30分钟底层。'),'algorithm')
    add('selected_publication','pass' if validation.get('selection_publication_checked') and validation.get('nonempty') else 'pending',
        '完成证据与选定分解发布时间',
        '已完成类型另核对前驱游标及子类型发布依赖；中枢种子只给依赖下界，精确首次进入所选分解仍由逐前缀追溯核对。','algorithm')
    ready=recursion.get('status')=='source_reconciled'
    add('chart_source_reconciliation','pass' if ready else 'partial',
        '图表计算链一致性' if chart_scope else '图表与30分钟来源核对',
        ('笔、完成线段、中枢沿用当前图表的同一原始输入，未借用其他周期的零件。' if ready and chart_scope else
         '图表组成区间、价格与完整周期已核对。' if ready else
         '当前来源状态：'+str(recursion.get('status'))+'；未证明完整的周期不能作为已核验投影。'),'input')
    assumed=sum(b.get('available_at') is None for b in bars)
    add('arrival_clock','assumed' if assumed or not bars else 'pass',
        '历史到达时刻',
        ('缺少可核对的来源到达记录。' if not bars else
         f'{assumed}根已用'+('当前周期' if chart_scope else '30分钟')+'K线缺少到达记录，按名义收盘可用重建；这不等于供应商历史到达重演。'
         if assumed else '已核对每根声明到达时刻不早于其结束时间；来源真实性另需上游凭证。'),'source_data')
    adjustment=payload['meta'].get('adjustment')
    add('adjustment_history','not_applicable' if adjustment=='none' else 'pending',
        '历史复权口径',
        ('本次输入声明不复权。' if adjustment=='none' else
         '同一快照采用同一声明口径；尚未提供各历史观察点当时的复权版本，不把单批前复权当作历史PIT。'),'source_data')
    period=payload['meta']['timeframe']
    known_calendar=bool(source.get('source_calendar_supplied') and source.get('source_calendar_coverage'))
    missing_calendar=any('calendar' in (x.get('reason','') if isinstance(x,dict) else str(x)) for x in source.get('pending',[]))
    add('calendar','pending' if missing_calendar else 'pass' if known_calendar else 'bounded',
        '交易日历范围',
        ('当前周缺少覆盖整周的交易日历，不能把未返回的交易日自动当成休市。' if missing_calendar else
         '已使用带日期覆盖范围的声明交易日历核对，尚不代表独立认证供应商日历。' if known_calendar else
         '只核对已观察常规交易时段，不补造缺失日期；节假日短周缺少完整日历时保留未完成。'),'source_data')
    add('finite_origin','bounded','有限起点与活动尾部',
        '采用明确的83课最小初始化和所选分解；没有窗口前资料，活动尾部继续等待完成。这是分析范围，不是自动判定旧历史无效。','scope')
    if payload.get('structure_scope')=='primary_model':
        add('observation_model','bounded','本图基准模型与其他观察根',
            '以当前图表已闭合K线为明确的最低观察起点；各根递归独立。共同来源对齐不认证跨根结构包含，日线基准不等于已证明的固定日级理论映射。','scope')
    patterns=(snapshot.get('pattern_analysis') or {}).get('patterns',[])
    minimum_formed=sum(x.get('formation',{}).get('status')=='formed' and
        x.get('formation',{}).get('evaluation_basis',{}).get('kind')=='selected_minimum_segments'
        for x in patterns)
    if minimum_formed:
        add('minimum_model_formation','bounded','最低观察模型的形成条件',
            f'{minimum_formed}项通过已声明的最低线段模型条件；未补造该观察起点以下的内部走势，严格背驰与原始成交递归等价性仍待证。','scope')
    complete=sum(x.get('status')=='structure_complete' for x in patterns)
    visible=(snapshot.get('pattern_analysis') or {}).get('chart_scope_counts',{}).get('inside_verified_chart_scope',0)
    lifecycle=(snapshot.get('pattern_analysis') or {}).get('price_lifecycle_counts',{})
    evaluated=sum(lifecycle.get(k,0) for k in ('no_price_invalidation_observed','invalidated','rejected_at_initial_knowledge'))
    unknown=lifecycle.get('not_evaluated',0)
    divergence=(snapshot.get('pattern_analysis') or {}).get('divergences',[])
    closed=sum(bool(x['force']['original_definition_measurement'].get('available')) for x in divergence)
    weak=sum(x['force'].get('closed_MA_weakening_observed',False) for x in divergence)
    oscillations=sum(x.get('kind')=='consolidation' and x.get('structural_comparison_complete',False)
                     for x in divergence)
    trend_ready=sum(x.get('kind')=='trend' and x.get('structural_comparison_complete',False)
                    for x in divergence)
    add('original_force_measurement','pass' if closed else 'pending',
        '双均线闭合面积的有限测量',
        f'本次有{closed}组比较可唯一映射到声明SMA5/10闭合交叉瓣，其中{weak}组严格小于参考面积；采用精确十进制有理数与线性交叉积分。'
        '未闭合、窗口不唯一、缺预热或时钟不足保持待证；参数与吻子集不冒充原著唯一实现。','algorithm')
    windows=sum(bool(x['force'].get('MA_window_observation',{}).get('available')) for x in divergence)
    add('window_force_observation','pass' if windows else 'pending','固定结构区间的均线辅助观察',
        f'{windows}组可观察区间内同向SMA面积、平均面积与间距变化；多组与截断边界保留，不认证原著完整缠绕或严格背驰。','algorithm')
    add('consolidation_divergence','pass' if oscillations else 'pending',
        '独立盘整弱化比较',
        f'{oscillations}组已命名同枢同向比较，单列枢内、尝试离枢与新极值；盘整比较不强制趋势新高低，也不生成一类点。','algorithm')
    add('trend_divergence_context','pass' if trend_ready else 'pending',
        '37课终端与内部力度门槛',
        f'{trend_ready}组具备所需结构条件；分别核对c的次级类型、B第三类点的实际包含范围及内部力度链。'
        'b可低于c，但不能高于c；几何链到达最小原子不等于力度链已通过。','algorithm')
    add('pattern_price_lifecycle','partial' if evaluated and unknown else 'pass' if evaluated else 'pending',
        '形态的当前价格条件',
        f"在本次输入可见前缀中核对{evaluated}项价格条件，其中{lifecycle.get('invalidated',0)}项随后越界、{lifecycle.get('rejected_at_initial_knowledge',0)}项在结构依赖齐备时已越界；历史结构保留。单次价格越界不证明中枢恢复或高层反转。"+
        (f'{unknown}项缺少到达证据，未作价格存续判断。' if unknown else ''),'algorithm')
    add('pattern_original_proof','pending','背驰与多级模式认证',
        ('当前图表结构中' if chart_scope else '30分钟历史上下文中')+f'{complete}项结构链完整，{visible}项模式的点位位于已核验图表范围；'
        '双均线数学测量、MACD辅助、37课终端条件与区间套力度分别记录，尚未证明全部原著严格背驰的等价与完整来源。','algorithm')
    add('original_corpus','pending','全部原著规则与图例',
        '本版逐项区分作者正文、作者链接存档、编纂改写与后配图，并用独立拓扑/数字反例执行规则。'
        '编纂目录的206图引用不等于206幅作者原图；存档时间、图像精度及全部等价分解尚有逐项未证。','corpus')
    result={'schema':'chanlun.original-audit.v1','profile':'explicit_observation_roots_v21',
        'overall':'scoped_checks_with_explicit_gaps','strict_original':False,
        'engine_version':snapshot['engine_version'],'as_of':snapshot['as_of'],
        'input_sha256':snapshot['input_sha256'],'source_evidence_sha256':graph.get('source_sha256'),
        'dimensions':dimensions,'remaining':[dict(x) for x in dimensions if x['status'] in ('pending','partial','assumed')],
        'counts':{'passed_dimensions':sum(x['status']=='pass' for x in dimensions),
                  'completed_structural_patterns':complete,'patterns':len(patterns)},
        'claim':'observable_rule_checks_are_distinct_from_universal_original_certification',
        'caller_ready_flags_used':False,'order_authorized':False}
    result['evidence_sha256']=hashlib.sha256(json.dumps(result,sort_keys=True,ensure_ascii=False,
        allow_nan=False,separators=(',',':')).encode()).hexdigest()
    return result
