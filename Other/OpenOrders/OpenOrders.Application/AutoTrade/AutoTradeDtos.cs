namespace OpenOrders.Application.AutoTrade;

/// <summary>自动交易配置的页面展示模型，附带绑定项名称与运行状态摘要。</summary>
public sealed class AutoTradeConfigDto
{
    /// <summary>配置编号。</summary>
    public int Id { get; set; }

    /// <summary>配置名称。</summary>
    public string Name { get; set; } = "";

    /// <summary>是否启用调度。</summary>
    public bool Enabled { get; set; }

    /// <summary>交易品种。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>绑定的大模型地址项目编号。</summary>
    public int ProviderId { get; set; }

    /// <summary>绑定的大模型地址项目名称；配置已删除时为空。</summary>
    public string ProviderName { get; set; } = "";

    /// <summary>使用的模型名称；为空表示提供商默认模型。</summary>
    public string ModelName { get; set; } = "";

    /// <summary>绑定的 Skill 编号。</summary>
    public int SkillId { get; set; }

    /// <summary>绑定的 Skill 名称；配置已删除时为空。</summary>
    public string SkillName { get; set; } = "";

    /// <summary>运行周期（分钟）。</summary>
    public int CycleMinutes { get; set; }

    /// <summary>K 线数据周期列表（多选），每轮按所选周期把最近 K 线写入决策上下文。</summary>
    public IReadOnlyList<string> Timeframes { get; set; } = [];

    /// <summary>仓位大小（手数）。</summary>
    public decimal Lot { get; set; }

    /// <summary>止损距离（价格单位）。</summary>
    public decimal StopLossDistance { get; set; }

    /// <summary>止盈距离（价格单位）；0 表示不设置止盈。</summary>
    public decimal TakeProfitDistance { get; set; }

    /// <summary>置信度阈值（0 到 1）。</summary>
    public double ConfidenceThreshold { get; set; }

    /// <summary>开仓附带的交易策略编号列表。</summary>
    public IReadOnlyList<int> StrategyIds { get; set; } = [];

    /// <summary>开仓附带的交易策略名称列表，与编号顺序一致。</summary>
    public IReadOnlyList<string> StrategyNames { get; set; } = [];

    /// <summary>是否因连续失败被自动暂停。</summary>
    public bool AutoPaused { get; set; }

    /// <summary>连续失败轮数。</summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>最近一轮开始的 UTC 时间。</summary>
    public DateTime? LastRunUtc { get; set; }

    /// <summary>最近一轮完成的 UTC 时间。</summary>
    public DateTime? LastFinishedUtc { get; set; }

    /// <summary>按周期推算的下一次触发 UTC 时间（页面展示用估算值）；未启用或已暂停时为空。</summary>
    public DateTime? NextRunUtc { get; set; }
}

/// <summary>新增或修改自动交易配置时提交的表单模型。</summary>
public sealed class AutoTradeConfigInputDto
{
    /// <summary>配置名称。</summary>
    public string Name { get; set; } = "";

    /// <summary>是否启用调度。</summary>
    public bool Enabled { get; set; }

    /// <summary>交易品种。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>绑定的大模型地址项目编号。</summary>
    public int ProviderId { get; set; }

    /// <summary>使用的模型名称；为空表示提供商默认模型。</summary>
    public string ModelName { get; set; } = "";

    /// <summary>绑定的 Skill 编号。</summary>
    public int SkillId { get; set; }

    /// <summary>运行周期（分钟），只能取预设档位。</summary>
    public int CycleMinutes { get; set; } = 60;

    /// <summary>K 线数据周期列表（多选），至少一个，只能取 M1、M5、M15、M30、H1、H4、D1、W1。</summary>
    public IReadOnlyList<string> Timeframes { get; set; } = ["H1"];

    /// <summary>仓位大小（手数）。</summary>
    public decimal Lot { get; set; } = 0.01m;

    /// <summary>止损距离（价格单位），必须大于 0。</summary>
    public decimal StopLossDistance { get; set; } = 5m;

    /// <summary>止盈距离（价格单位）；0 表示不设置止盈。</summary>
    public decimal TakeProfitDistance { get; set; }

    /// <summary>置信度阈值（0 到 1）。</summary>
    public double ConfidenceThreshold { get; set; } = 0.6;

    /// <summary>开仓附带的交易策略编号列表，至少一个。</summary>
    public IReadOnlyList<int> StrategyIds { get; set; } = [];
}

/// <summary>自动交易配置写操作的统一反馈。</summary>
/// <param name="Success">操作是否成功。</param>
/// <param name="Message">面向用户的反馈文本。</param>
/// <param name="Id">相关配置编号；不适用时为空。</param>
public sealed record AutoTradeOperationDto(bool Success, string Message, int? Id);

/// <summary>自动交易一轮运行记录的页面展示模型。</summary>
public sealed class AutoTradeRunLogDto
{
    /// <summary>运行记录编号。</summary>
    public long Id { get; set; }

    /// <summary>所属配置编号。</summary>
    public int ConfigId { get; set; }

    /// <summary>所属配置名称；配置已删除时为空。</summary>
    public string ConfigName { get; set; } = "";

    /// <summary>本轮开始的 UTC 时间。</summary>
    public DateTime StartedUtc { get; set; }

    /// <summary>本轮完成的 UTC 时间。</summary>
    public DateTime? FinishedUtc { get; set; }

    /// <summary>本轮结果：executed、hold、rejected 或 failed。</summary>
    public string Outcome { get; set; } = "";

    /// <summary>模型决策动作：buy、sell 或 hold。</summary>
    public string? Action { get; set; }

    /// <summary>模型自报置信度（0 到 1）。</summary>
    public double? Confidence { get; set; }

    /// <summary>决策理由或本轮说明。</summary>
    public string Reason { get; set; } = "";

    /// <summary>发送给模型的行情上下文全文。</summary>
    public string ContextText { get; set; } = "";

    /// <summary>模型返回的原始文本。</summary>
    public string ModelOutput { get; set; } = "";

    /// <summary>风控判定与下单后核对说明。</summary>
    public string RiskNote { get; set; } = "";

    /// <summary>发送给 EA 的请求文本。</summary>
    public string? EaRequest { get; set; }

    /// <summary>EA 返回的响应文本。</summary>
    public string? EaResponse { get; set; }

    /// <summary>关联的交易记录编号。</summary>
    public long? TradeOrderRecordId { get; set; }

    /// <summary>失败原因摘要。</summary>
    public string? Error { get; set; }
}

/// <summary>运行记录分页查询结果。</summary>
/// <param name="Items">当前页的运行记录。</param>
/// <param name="Total">符合条件的记录总数。</param>
public sealed record AutoTradeRunLogPageDto(IReadOnlyList<AutoTradeRunLogDto> Items, int Total);

/// <summary>配置表单所需的候选项：提供商（含模型）、Skill 与交易策略。</summary>
public sealed class AutoTradeOptionsDto
{
    /// <summary>当前用户的大模型地址项目列表。</summary>
    public IReadOnlyList<AutoTradeProviderOptionDto> Providers { get; set; } = [];

    /// <summary>当前用户已启用的 Skill 列表。</summary>
    public IReadOnlyList<AutoTradeNamedOptionDto> Skills { get; set; } = [];

    /// <summary>当前用户已启用的交易策略列表。</summary>
    public IReadOnlyList<AutoTradeNamedOptionDto> Strategies { get; set; } = [];
}

/// <summary>一个大模型地址项目候选项，附带其默认模型与可选模型名。</summary>
public sealed class AutoTradeProviderOptionDto
{
    /// <summary>配置编号。</summary>
    public int Id { get; set; }

    /// <summary>配置名称。</summary>
    public string Name { get; set; } = "";

    /// <summary>提供商默认模型名；未设置时为空。</summary>
    public string DefaultModel { get; set; } = "";

    /// <summary>该项目下可选的模型名列表。</summary>
    public IReadOnlyList<string> Models { get; set; } = [];
}

/// <summary>一个只有编号与名称的候选项（Skill 或交易策略）。</summary>
/// <param name="Id">条目编号。</param>
/// <param name="Name">条目名称。</param>
public sealed record AutoTradeNamedOptionDto(int Id, string Name);
