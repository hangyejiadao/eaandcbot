namespace OpenOrders.Domain.Entities;

/// <summary>保存一条大模型自动交易配置：按固定周期组装行情上下文交给绑定的 Skill 决策，通过风控后经 SuperEa 的 WebSocket 通道下单。</summary>
public sealed class AutoTradeConfig
{
    /// <summary>配置的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>配置所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>配置名称，同一用户名下不可重复，最多 100 个字符。</summary>
    public string Name { get; set; } = "";

    /// <summary>是否启用；启用后调度器按运行周期触发决策，停用后不再触发，手动立即运行不受影响。</summary>
    public bool Enabled { get; set; }

    /// <summary>交易品种名称，与 MT5 中的品种名一致，最多 32 个字符。</summary>
    public string Symbol { get; set; } = "XAUUSD";

    /// <summary>绑定的大模型地址项目编号（AiConfiguration 中 Kind 为 provider 的记录）。</summary>
    public int ProviderId { get; set; }

    /// <summary>使用的模型名称；为空时使用提供商的默认模型，最多 200 个字符。</summary>
    public string ModelName { get; set; } = "";

    /// <summary>绑定的 Skill 编号（AiConfiguration 中 Kind 为 skill 的记录），其内容作为决策的策略指令。</summary>
    public int SkillId { get; set; }

    /// <summary>运行周期（分钟），只能取预设档位：5、15、30、60、120、240、360、720、1440。</summary>
    public int CycleMinutes { get; set; } = 60;

    /// <summary>K 线数据周期列表（JSON 数组，如 ["M15","H1","H4"]），每轮把所选各周期的最近 K 线一并写入决策上下文，至少一个。</summary>
    public string TimeframesJson { get; set; } = "[\"H1\"]";

    /// <summary>仓位大小（手数），每次开仓固定使用该手数。</summary>
    public decimal Lot { get; set; } = 0.01m;

    /// <summary>止损距离（价格单位），开仓时按入场价反向偏移该距离得到止损价，必须大于 0。</summary>
    public decimal StopLossDistance { get; set; } = 5m;

    /// <summary>止盈距离（价格单位），开仓时按入场价同向偏移该距离得到止盈价；0 表示不设置止盈。</summary>
    public decimal TakeProfitDistance { get; set; }

    /// <summary>置信度阈值（0 到 1），模型决策置信度低于该值时按拒绝处理。</summary>
    public double ConfidenceThreshold { get; set; } = 0.6;

    /// <summary>开仓时附带的交易策略编号列表（JSON 数组），写入交易记录供复盘，至少包含一个。</summary>
    public string StrategyIdsJson { get; set; } = "[]";

    /// <summary>对应的 TickerQ Cron 调度记录编号，创建配置时生成，删除配置时一并移除。</summary>
    public Guid TickerId { get; set; }

    /// <summary>运行状态：idle 表示空闲，running 表示有一轮决策正在执行（租约防重叠）。</summary>
    public string Status { get; set; } = "idle";

    /// <summary>最近一轮开始执行的 UTC 时间，用于租约过期判断。</summary>
    public DateTime? LastRunUtc { get; set; }

    /// <summary>最近一轮完成的 UTC 时间。</summary>
    public DateTime? LastFinishedUtc { get; set; }

    /// <summary>最近一轮的执行编号，收尾更新只认领与自己编号一致的那一轮。</summary>
    public Guid? LastExecutionId { get; set; }

    /// <summary>连续失败轮数；达到 3 轮后自动暂停调度，人工恢复或一轮成功后清零。</summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>是否因连续失败被自动暂停；暂停后调度触发直接跳过，页面上可人工恢复。</summary>
    public bool AutoPaused { get; set; }

    /// <summary>配置创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>配置最近修改的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}

/// <summary>TickerQ 触发一轮自动交易决策时携带的请求，只包含业务配置编号。</summary>
/// <param name="ConfigId">自动交易配置编号。</param>
public sealed record AutoTradeRequest(int ConfigId);
