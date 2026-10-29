namespace OpenOrders.Application.OpenPositions;

/// <summary>表示开仓页面需要的配置和已保存图表设置。</summary>
public sealed record OpenPositionSettingsDto
{
    /// <summary>获取或初始化可选交易品种。</summary>
    public IReadOnlyList<string> Symbols { get; init; } = [];

    /// <summary>获取或初始化交易注意事项。</summary>
    public string Notice { get; init; } = string.Empty;

    /// <summary>获取或初始化已保存的图表研究项标识。</summary>
    public IReadOnlyList<string> SelectedStudies { get; init; } = [];
}

/// <summary>表示保存个人图表研究项的请求。</summary>
/// <param name="SelectedStudies">需要保存的研究项标识。</param>
public sealed record SaveChartStudiesRequest(IReadOnlyList<string> SelectedStudies);

/// <summary>表示提交给 API 的开仓请求。</summary>
public sealed record PlaceOrderRequest
{
    /// <summary>获取或初始化操作名称。</summary>
    public string Operation { get; init; } = string.Empty;

    /// <summary>获取或初始化交易品种。</summary>
    public string Symbol { get; init; } = string.Empty;

    /// <summary>获取或初始化请求手数。</summary>
    public double Lot { get; init; }

    /// <summary>获取或初始化止损价格。</summary>
    public double StopLossPrice { get; init; }

    /// <summary>获取或初始化止盈价格，0 表示不设置止盈。</summary>
    public double TakeProfitPrice { get; init; }

    /// <summary>获取或初始化挂单价格。</summary>
    public double PendingPrice { get; init; }

    /// <summary>获取或初始化止盈点数。</summary>
    public double ProfitPoint { get; init; }

    /// <summary>获取或初始化交易理由。</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>获取或初始化市场消息背景。</summary>
    public string? News { get; init; }

    /// <summary>获取或初始化页面当前选中的图表研究项。</summary>
    public IReadOnlyList<string> SelectedStudies { get; init; } = [];

    /// <summary>获取或初始化本次开仓选中的策略编号，至少一个。</summary>
    public IReadOnlyList<int> StrategyIds { get; init; } = [];

    /// <summary>获取或初始化页面当前标签页。</summary>
    public string ActiveTab { get; init; } = "normal";
}

/// <summary>表示开仓 API 的最终反馈。</summary>
/// <param name="Message">EA 响应或安全失败说明。</param>
/// <param name="ActiveTab">操作完成后需要保持的页面标签页。</param>
/// <param name="IsSuccess">EA 请求和复盘记录是否均成功。</param>
public sealed record PlaceOrderResultDto(string Message, string ActiveTab, bool IsSuccess);
