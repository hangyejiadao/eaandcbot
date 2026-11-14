namespace OpenOrders.Domain.Entities;

/// <summary>SuperEa 一份品种配置的头记录：按用户与品种各一行，保存全局止损止盈、全局仓位设置与全局逆势加仓，其下的每条策略单独存为 SuperEaStrategyEntry 行。</summary>
public sealed class SuperEaStrategyConfig
{
    /// <summary>头记录的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>配置所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>交易品种，例如 XAUUSD；与导出的 {品种}Config.json 文件名对应。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>全局止损点数，默认 800 点。</summary>
    public int StopLossPoint { get; set; } = 800;

    /// <summary>全局止盈点数，默认 1500 点。</summary>
    public int ProfitPoint { get; set; } = 1500;

    /// <summary>全局仓位设置是否为固定仓位。</summary>
    public bool PositionIsFixedPosition { get; set; }

    /// <summary>全局仓位设置是否为百分比仓位，默认是。</summary>
    public bool PositionIsPercentage { get; set; } = true;

    /// <summary>全局固定仓位值（手）。</summary>
    public double PositionFixedValue { get; set; }

    /// <summary>全局百分比仓位值，默认 10。</summary>
    public int PositionPercentageValue { get; set; } = 10;

    /// <summary>全局逆势加仓是否启用，默认不启用。</summary>
    public bool AddAgainstTrendIsActive { get; set; }

    /// <summary>全局逆势加仓间隔（点），默认 600 点。</summary>
    public int AddAgainstTrendInterval { get; set; } = 600;

    /// <summary>全局逆势加仓最大层数，默认 1 层。</summary>
    public int AddAgainstTrendMaxCount { get; set; } = 1;

    /// <summary>全局逆势加仓开始点数，默认 800 点。</summary>
    public int AddAgainstTrendStartPoint { get; set; } = 800;

    /// <summary>配置创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>配置最近修改的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }

    /// <summary>该配置下的策略行，按 SortOrder 组装回配置的策略列表。</summary>
    public List<SuperEaStrategyEntry> Entries { get; set; } = new List<SuperEaStrategyEntry>();
}

/// <summary>SuperEa 配置中的一条策略行：标量字段（开关、方向、仓位、逆势加仓）逐列保存，RSI、均线、MACD、画线五组条件各存一列与 DLL 配置文件同形的 JSON。</summary>
public sealed class SuperEaStrategyEntry
{
    /// <summary>策略行的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>所属配置头记录的编号。</summary>
    public int ConfigId { get; set; }

    /// <summary>所属配置头记录。</summary>
    public SuperEaStrategyConfig? Config { get; set; }

    /// <summary>EA 侧的策略编号（雪花编号），导出时原样写回 Strategy.Id。</summary>
    public long StrategyId { get; set; }

    /// <summary>在配置策略列表中的顺序，从 0 开始。</summary>
    public int SortOrder { get; set; }

    /// <summary>策略名称，可为空字符串。</summary>
    public string StrategyName { get; set; } = "";

    /// <summary>是否启用该策略。</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>是否关闭反向订单，默认开启。</summary>
    public bool CloseReverseOrder { get; set; } = true;

    /// <summary>开仓方向数值：1 做多、2 做空。</summary>
    public int OrderType { get; set; } = 1;

    /// <summary>是否平多单，默认开启。</summary>
    public bool IsCloseBuy { get; set; } = true;

    /// <summary>是否平空单，默认开启。</summary>
    public bool IsCloseSell { get; set; } = true;

    /// <summary>交易频率数值：0 一次性、1 循环。</summary>
    public int TradeFrequency { get; set; }

    /// <summary>策略创建时间（本地时间，与 DLL 配置文件口径一致）。</summary>
    public DateTime CreateTime { get; set; }

    /// <summary>本策略仓位设置是否为固定仓位。</summary>
    public bool PositionIsFixedPosition { get; set; }

    /// <summary>本策略仓位设置是否为百分比仓位，默认是。</summary>
    public bool PositionIsPercentage { get; set; } = true;

    /// <summary>本策略固定仓位值（手）。</summary>
    public double PositionFixedValue { get; set; }

    /// <summary>本策略百分比仓位值，默认 10。</summary>
    public int PositionPercentageValue { get; set; } = 10;

    /// <summary>本策略逆势加仓是否启用，默认不启用。</summary>
    public bool AddAgainstTrendIsActive { get; set; }

    /// <summary>本策略逆势加仓间隔（点），默认 600 点。</summary>
    public int AddAgainstTrendInterval { get; set; } = 600;

    /// <summary>本策略逆势加仓最大层数，默认 1 层。</summary>
    public int AddAgainstTrendMaxCount { get; set; } = 1;

    /// <summary>本策略逆势加仓开始点数，默认 800 点。</summary>
    public int AddAgainstTrendStartPoint { get; set; } = 800;

    /// <summary>RSI 突破条件组 JSON，形状与配置文件中的 RsiBreakEntity 数组一致。</summary>
    public string RsiBreakJson { get; set; } = "[]";

    /// <summary>均线排列条件组 JSON，形状与配置文件中的 MaArrangeEntity 数组一致。</summary>
    public string MaArrangeJson { get; set; } = "[]";

    /// <summary>均线交叉条件组 JSON，形状与配置文件中的 MaCrossEntity 数组一致。</summary>
    public string MaCrossJson { get; set; } = "[]";

    /// <summary>MACD 零轴条件组 JSON，形状与配置文件中的 MacdZeroEntities 数组一致。</summary>
    public string MacdZeroJson { get; set; } = "[]";

    /// <summary>MACD 交叉条件组 JSON，形状与配置文件中的 MacdCrossEntities 数组一致。</summary>
    public string MacdCrossJson { get; set; } = "[]";

    /// <summary>画线条件 JSON，形状与配置文件中的 LineEntity 对象一致。</summary>
    public string LineJson { get; set; } = "{}";
}
