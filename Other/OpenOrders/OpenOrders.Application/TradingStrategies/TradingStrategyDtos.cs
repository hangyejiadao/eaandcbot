namespace OpenOrders.Application.TradingStrategies;

/// <summary>策略管理页与开仓页读取的策略视图。</summary>
public sealed class TradingStrategyDto
{
    /// <summary>策略的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>策略名称。</summary>
    public string Name { get; set; } = "";

    /// <summary>策略说明。</summary>
    public string Description { get; set; } = "";

    /// <summary>是否启用；停用的策略不能被新订单选用。</summary>
    public bool Enabled { get; set; }

    /// <summary>策略创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>策略最近修改的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}

/// <summary>策略管理页新增或修改策略时提交的表单内容。</summary>
public sealed class TradingStrategyInputDto
{
    /// <summary>策略名称，同一用户名下不可重复。</summary>
    public string Name { get; set; } = "";

    /// <summary>策略说明，可为空。</summary>
    public string? Description { get; set; }

    /// <summary>是否启用。</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>策略新增、修改、删除接口的统一反馈。</summary>
/// <param name="Success">操作是否成功。</param>
/// <param name="Message">给用户看的中文反馈。</param>
/// <param name="Id">受影响的策略编号；失败时为空。</param>
public sealed record TradingStrategyOperationDto(bool Success, string Message, int? Id);
