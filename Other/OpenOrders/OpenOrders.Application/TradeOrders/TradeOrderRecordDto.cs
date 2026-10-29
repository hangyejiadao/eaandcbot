namespace OpenOrders.Application.TradeOrders;

/// <summary>表示返回给前端或 API 调用方的交易记录视图。</summary>
public sealed record TradeOrderRecordDto
{
    /// <summary>获取或初始化数据库标识。</summary>
    public long Id { get; init; }

    /// <summary>获取或初始化提交记录的用户名。</summary>
    public string UserName { get; init; } = string.Empty;

    /// <summary>获取或初始化订单提交时间，单位为 UTC。</summary>
    public DateTime CreatedUtc { get; init; }

    /// <summary>获取或初始化订单操作名称。</summary>
    public string Operation { get; init; } = string.Empty;

    /// <summary>获取或初始化交易品种。</summary>
    public string Symbol { get; init; } = string.Empty;

    /// <summary>获取或初始化请求手数。</summary>
    public double Lot { get; init; }

    /// <summary>获取或初始化止损价格。</summary>
    public double StopLossPrice { get; init; }

    /// <summary>获取或初始化挂单价格。</summary>
    public double? PendingPrice { get; init; }

    /// <summary>获取或初始化止盈点数。</summary>
    public double? ProfitPoint { get; init; }

    /// <summary>获取或初始化止盈价格。</summary>
    public double? TakeProfitPrice { get; init; }

    /// <summary>获取或初始化交易理由。</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>获取或初始化市场消息背景。</summary>
    public string News { get; init; } = string.Empty;

    /// <summary>获取或初始化图表周期配置。</summary>
    public string ChartInterval { get; init; } = "60";

    /// <summary>获取或初始化图表指标配置 JSON。</summary>
    public string StudiesJson { get; init; } = "[]";

    /// <summary>获取或初始化下单时所选策略的名称快照，按选择顺序排列。</summary>
    public IReadOnlyList<string> StrategyNames { get; init; } = [];

    /// <summary>获取或初始化发送给 EA 的原始请求。</summary>
    public string EaRequest { get; init; } = string.Empty;

    /// <summary>获取或初始化 EA 响应。</summary>
    public string EaResponse { get; init; } = string.Empty;

    /// <summary>获取或初始化兼容旧版本的第一张截图本地路径。</summary>
    public string? ScreenshotPath { get; init; }

    /// <summary>获取或初始化兼容旧版本的第一张截图公开地址。</summary>
    public string? ScreenshotUrl { get; init; }

    /// <summary>获取或初始化复盘备注。</summary>
    public string ReviewNotes { get; init; } = string.Empty;

    /// <summary>获取或初始化按周期保存的截图本地路径 JSON。</summary>
    public string ChartScreenshotPathsJson { get; init; } = "{}";

    /// <summary>获取或初始化按周期保存的截图公开地址 JSON。</summary>
    public string ChartScreenshotUrlsJson { get; init; } = "{}";
}
