using cAlgo.API;

namespace cAlgo.Robots;

/// <summary>
/// 用于 VS Code 通过 debugpy 断点调试 cTrader Python cBot 的最小示例。
/// 默认仅打印 RSI 与报价调试快照，不发送真实下单请求。
/// </summary>
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess, AddIndicators = true)]
public partial class VsCodePythonDebugBot : Robot
{
    /// <summary>
    /// 计算 RSI 指标所使用的 K 线价格序列。
    /// </summary>
    [Parameter("价格源", Group = "RSI 指标")]
    public DataSeries Source { get; set; }

    /// <summary>
    /// RSI 指标的计算周期，单位为 K 线根数。
    /// </summary>
    [Parameter("RSI 周期(根)", Group = "RSI 指标", DefaultValue = 14, MinValue = 2, MaxValue = 200, Step = 1)]
    public int RsiPeriods { get; set; }

    /// <summary>
    /// Tick 调试快照的最小日志打印间隔，单位为秒，避免高频报价刷屏。
    /// </summary>
    [Parameter("日志打印间隔(秒)", Group = "调试", DefaultValue = 5, MinValue = 1, MaxValue = 300, Step = 1)]
    public int TickLogIntervalSeconds { get; set; }

    /// <summary>
    /// debugpy 监听的本地 TCP 端口号，默认 5678；多实例并行调试时请配置不同端口。
    /// </summary>
    [Parameter("调试端口(TCP)", Group = "调试", DefaultValue = 5678, MinValue = 1024, MaxValue = 65535, Step = 1)]
    public int DebugPort { get; set; }

    /// <summary>
    /// 启动时若未连接 VS Code 调试器，是否一直阻塞等待直到 debugpy 客户端附加成功。
    /// </summary>
    [Parameter("等待调试器附加", Group = "调试", DefaultValue = true)]
    public bool WaitForDebugger { get; set; }

    /// <summary>
    /// VS Code 附加成功后是否在 on_start 内立即触发一次断点中断，便于从启动处单步调试。
    /// </summary>
    [Parameter("附加后立即中断", Group = "调试", DefaultValue = true)]
    public bool BreakOnAttach { get; set; }

    /// <summary>
    /// 可选的本机 python.exe 绝对路径；留空时由脚本自动探测可用的 Python 解释器。
    /// </summary>
    [Parameter("Python路径(可选)", Group = "调试", DefaultValue = "")]
    public string PythonExecutablePath { get; set; }
}
