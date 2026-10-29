namespace OpenOrders.Domain.Entities;

/// <summary>
/// 保存订单提交的完整上下文，供后续复盘使用。
/// </summary>
public sealed class TradeOrderRecord
{
    /// <summary>获取或设置数据库标识。</summary>
    public long Id { get; set; }
    /// <summary>获取或设置已认证的用户名。</summary>
    public string UserName { get; set; } = string.Empty;
    /// <summary>获取或设置订单提交时间。</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    /// <summary>获取或设置订单操作，例如开多或漂移止损开空。</summary>
    public string Operation { get; set; } = string.Empty;
    /// <summary>获取或设置交易品种。</summary>
    public string Symbol { get; set; } = string.Empty;
    /// <summary>获取或设置请求手数。</summary>
    public double Lot { get; set; }
    /// <summary>获取或设置止损价格。</summary>
    public double StopLossPrice { get; set; }
    /// <summary>获取或设置挂单价格。</summary>
    public double? PendingPrice { get; set; }
    /// <summary>获取或设置请求的止盈点数。</summary>
    public double? ProfitPoint { get; set; }
    /// <summary>获取或设置请求的止盈价格。</summary>
    public double? TakeProfitPrice { get; set; }
    /// <summary>获取或设置交易理由。</summary>
    public string Reason { get; set; } = string.Empty;
    /// <summary>获取或设置市场消息背景。</summary>
    public string News { get; set; } = string.Empty;
    /// <summary>获取或设置图表周期配置。</summary>
    public string ChartInterval { get; set; } = "60";
    /// <summary>获取或设置图表指标配置 JSON。</summary>
    public string StudiesJson { get; set; } = "[]";
    /// <summary>获取或设置发送给 EA 的原始请求。</summary>
    public string EaRequest { get; set; } = string.Empty;
    /// <summary>获取或设置 EA 响应。</summary>
    public string EaResponse { get; set; } = string.Empty;
    /// <summary>获取或设置兼容旧版本的第一张截图本地路径。</summary>
    public string? ScreenshotPath { get; set; }
    /// <summary>获取或设置兼容旧版本的第一张截图公开地址。</summary>
    public string? ScreenshotUrl { get; set; }
    /// <summary>获取或设置复盘备注。</summary>
    public string ReviewNotes { get; set; } = string.Empty;
    /// <summary>获取或设置按周期保存的截图本地路径 JSON。</summary>
    public string ChartScreenshotPathsJson { get; set; } = "{}";
    /// <summary>获取或设置按周期保存的截图公开地址 JSON。</summary>
    public string ChartScreenshotUrlsJson { get; set; } = "{}";
}
