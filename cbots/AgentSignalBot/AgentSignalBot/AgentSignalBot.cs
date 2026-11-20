using System;
using System.Collections.Generic;
using cAlgo.API;

namespace cAlgo.Robots.AgentSignalBot;

/// <summary>
/// 运行模式：Simulation 只分析并输出信号，不实际下单；Live 才会下单。
/// </summary>
public enum RunMode
{
    /// <summary>
    /// 模拟模式：仅执行分析并打印信号，不建立真实仓位。
    /// </summary>
    Simulation,

    /// <summary>
    /// 实盘模式：通过智能体信号建立仓位。
    /// </summary>
    Live
}

/// <summary>
/// 仓位计算方式：按账户权益风险百分比，或使用固定交易单位数。
/// </summary>
public enum PositionSizingMode
{
    /// <summary>
    /// 按每单风险占账户权益的百分比计算交易量。
    /// </summary>
    RiskPercent,

    /// <summary>
    /// 使用固定的基础货币单位数。
    /// </summary>
    FixedVolume
}

/// <summary>
/// AgentSignalBot：基于 OpenAI 兼容 Chat Completions API（如 DeepSeek）的多周期（1H/4H/D1）量化分析 cBot。
/// 通过量化提示词分析行情，解析出方向/置信度/止损/止盈，经风控门禁后下单。
/// 默认运行模式为 Simulation（不实盘），并强制使用唯一 Label 隔离策略订单。
/// </summary>
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
public sealed class AgentSignalBot : Robot
{
    /// <summary>
    /// 策略唯一标签，用于隔离本策略的订单与仓位，不触碰人工或其他策略仓位。
    /// </summary>
    private const string Label = "EAHubs.AgentSignalBot.v0.1";

    /// <summary>
    /// 智能体 API 客户端；在 OnStart 中初始化。
    /// </summary>
    private OpenAiResponsesClient _apiClient;

    /// <summary>
    /// 风控门禁实例。
    /// </summary>
    private RiskManager _riskManager;

    /// <summary>
    /// 风控参数集合。
    /// </summary>
    private RiskSettings _riskSettings;

    /// <summary>
    /// 上次成功发起分析请求的 UTC 时间，用于信号冷却。
    /// </summary>
    private DateTime? _lastAnalysisUtc;

    /// <summary>
    /// 标记是否正在等待 API 响应，避免并发重复调用。
    /// </summary>
    private bool _apiBusy;

    /// <summary>
    /// 标记是否已完成启动校验并处于可分析状态。
    /// </summary>
    private bool _ready;

    /// <summary>
    /// OpenAI API 密钥，仅用于运行时调用，绝不写入源码或提交仓库。
    /// </summary>
    [Parameter("API 密钥", DefaultValue = "", Group = "智能体 API")]
    public string ApiKey { get; set; }

    /// <summary>
    /// OpenAI 兼容 Chat Completions API 接口地址。
    /// </summary>
    [Parameter("API 接口地址", DefaultValue = "https://api.deepseek.com/chat/completions", Group = "智能体 API")]
    public string ApiEndpoint { get; set; }

    /// <summary>
    /// 使用的模型名称，具体可用模型以 OpenAI 官方文档为准。
    /// </summary>
    [Parameter("模型名称", DefaultValue = "deepseek-v4-flash", Group = "智能体 API")]
    public string Model { get; set; }

    /// <summary>
    /// 策略提示词，作为发送给智能体的系统指令；留空时使用默认策略指令。
    /// 返回格式约束由 <see cref="PromptBuilder.FormatInstructions"/> 固定追加，不受此参数影响。
    /// </summary>
    [Parameter("策略提示词", DefaultValue = PromptBuilder.DefaultStrategy, Group = "智能体 API")]
    public string StrategyPrompt { get; set; }

    /// <summary>
    /// 运行模式：Simulation 仅分析不下单，Live 才会下单。
    /// </summary>
    [Parameter("运行模式", DefaultValue = RunMode.Simulation, Group = "运行模式")]
    public RunMode ExecutionMode { get; set; }

    /// <summary>
    /// 是否把 1H 周期纳入多周期分析。
    /// </summary>
    [Parameter("纳入 1H 周期", DefaultValue = true, Group = "多周期分析")]
    public bool UseH1 { get; set; }

    /// <summary>
    /// 是否把 4H 周期纳入多周期分析。
    /// </summary>
    [Parameter("纳入 4H 周期", DefaultValue = true, Group = "多周期分析")]
    public bool UseH4 { get; set; }

    /// <summary>
    /// 是否把 D1 周期纳入多周期分析。
    /// </summary>
    [Parameter("纳入 D1 周期", DefaultValue = true, Group = "多周期分析")]
    public bool UseD1 { get; set; }

    /// <summary>
    /// 每个周期纳入提示词的已收盘 K 线数量。
    /// </summary>
    [Parameter("每周期K线数量", DefaultValue = 30, MinValue = 3, MaxValue = 100, Group = "多周期分析")]
    public int BarsPerTimeframe { get; set; }

    /// <summary>
    /// 允许开单的最低置信度，取值 0 到 1。
    /// </summary>
    [Parameter("最低置信度", DefaultValue = 0.60, MinValue = 0.05, MaxValue = 1.0, Group = "风控")]
    public double MinConfidence { get; set; }

    /// <summary>
    /// 该策略允许的最大同时持仓数。
    /// </summary>
    [Parameter("最大持仓数", DefaultValue = 1, MinValue = 1, MaxValue = 10, Group = "风控")]
    public int MaxPositions { get; set; }

    /// <summary>
    /// 仓位计算方式：按风险百分比或固定交易单位数。
    /// </summary>
    [Parameter("仓位计算方式", DefaultValue = PositionSizingMode.RiskPercent, Group = "风控")]
    public PositionSizingMode SizingMode { get; set; }

    /// <summary>
    /// 每单风险占账户权益的百分比。
    /// </summary>
    [Parameter("每单风险百分比", DefaultValue = 0.5, MinValue = 0.01, MaxValue = 5.0, Group = "风控")]
    public double RiskPercent { get; set; }

    /// <summary>
    /// 固定交易单位数；FX 品种 1000 单位通常等于 0.01 手。
    /// </summary>
    [Parameter("固定交易单位数", DefaultValue = 1000, MinValue = 1, Group = "风控")]
    public double FixedVolumeUnits { get; set; }

    /// <summary>
    /// 两次信号分析之间的最小间隔（分钟），用于控制 API 调用频率。
    /// </summary>
    [Parameter("信号间隔（分钟）", DefaultValue = 60, MinValue = 1, Group = "风控")]
    public int MinSignalIntervalMinutes { get; set; }

    /// <summary>
    /// 允许的最小止损距离（pip）。
    /// </summary>
    [Parameter("最小止损距离（pip）", DefaultValue = 5.0, MinValue = 1.0, Group = "止损止盈")]
    public double MinStopPips { get; set; }

    /// <summary>
    /// 是否优先采用智能体给出的止损止盈价。
    /// </summary>
    [Parameter("采用智能体止损止盈", DefaultValue = true, Group = "止损止盈")]
    public bool UseAiStopLossTakeProfit { get; set; }

    /// <summary>
    /// 智能体未给出合理止损时的回退止损距离（pip）。
    /// </summary>
    [Parameter("回退止损距离（pip）", DefaultValue = 20.0, MinValue = 1.0, Group = "止损止盈")]
    public double FallbackStopLossPips { get; set; }

    /// <summary>
    /// 智能体未给出合理止盈时的回退止盈距离（pip）。
    /// </summary>
    [Parameter("回退止盈距离（pip）", DefaultValue = 40.0, MinValue = 1.0, Group = "止损止盈")]
    public double FallbackTakeProfitPips { get; set; }

    /// <summary>
    /// cBot 启动：校验参数、构建 API 客户端与风控配置。
    /// </summary>
    protected override void OnStart()
    {
        Print("AgentSignalBot 启动。Symbol={0}, TimeFrame={1}, Mode={2}", SymbolName, TimeFrame, ExecutionMode);

        var validationError = ValidateParameters();
        if (validationError != null)
        {
            Print("参数校验失败：{0}", validationError);
            Stop();
            return;
        }

        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            Print("未配置 API 密钥，停止。请在参数中填入 API 密钥（不要提交到仓库）。");
            Stop();
            return;
        }

        try
        {
            _riskSettings = new RiskSettings
            {
                MinConfidence = MinConfidence,
                MaxPositions = MaxPositions,
                UseAiStopLossTakeProfit = UseAiStopLossTakeProfit,
                FallbackStopLossPips = FallbackStopLossPips,
                FallbackTakeProfitPips = FallbackTakeProfitPips,
                MinStopPips = MinStopPips
            };
            _riskManager = new RiskManager();
            _apiClient = new OpenAiResponsesClient(ApiKey, ApiEndpoint, Model, Http);
            _ready = true;
        }
        catch (Exception ex)
        {
            Print("初始化失败：{0}", ex.Message);
            Stop();
            return;
        }

        Print("启动就绪。策略标签={0}，多周期={1}/{2}/{3}，风险={4}%，最大持仓={5}",
            Label, UseH1, UseH4, UseD1, RiskPercent, MaxPositions);
    }

    /// <summary>
    /// 每次当前图表 K 线收盘时触发：进行多周期分析、风控与下单。
    /// </summary>
    protected override void OnBarClosed()
    {
        if (!_ready || _apiBusy)
        {
            return;
        }

        if (!CanAnalyze())
        {
            return;
        }

        var snapshot = BuildMarketSnapshot();
        if (snapshot is null)
        {
            return;
        }

        _apiBusy = true;
        try
        {
            var instructions = PromptBuilder.BuildInstructions(StrategyPrompt);
            var userInput = PromptBuilder.BuildUserInput(snapshot);
            var signal = _apiClient.RequestSignal(instructions, userInput);
            HandleSignal(signal);
        }
        catch (Exception ex)
        {
            Print("智能体分析失败。Error={0}", ex.Message);
        }
        finally
        {
            _apiBusy = false;
        }
    }

    /// <summary>
    /// 判断当前是否满足信号冷却时间。
    /// </summary>
    /// <returns>满足冷却时间时返回 true。</returns>
    private bool CanAnalyze()
    {
        if (!_lastAnalysisUtc.HasValue)
        {
            return true;
        }

        double elapsed = (Server.Time - _lastAnalysisUtc.Value).TotalMinutes;
        return elapsed >= MinSignalIntervalMinutes;
    }

    /// <summary>
    /// 处理智能体信号：记录、风控校验并决定是否下单。
    /// </summary>
    /// <param name="signal">智能体提供的交易信号。</param>
    private void HandleSignal(TradingSignal signal)
    {
        _lastAnalysisUtc = Server.Time;

        if (signal is null)
        {
            Print("智能体返回空信号。");
            return;
        }

        Print("智能体信号。Direction={0}, Confidence={1:F2}, SL={2}, TP={3}, Reason={4}",
            signal.Direction, signal.Confidence, signal.StopLoss ?? 0, signal.TakeProfit ?? 0, signal.Reason);

        var openCount = GetOpenPositionCount();
        var riskResult = _riskManager.Validate(signal, Symbol, Symbol.Ask, Symbol.Bid, _riskSettings, openCount);

        if (!riskResult.Allowed)
        {
            Print("风控拒绝开单。Reason={0}", riskResult.Reason);
            return;
        }

        var volume = ComputeVolume(riskResult);
        if (volume <= 0)
        {
            Print("仓位计算失败或低于最小交易量，跳过开单。");
            return;
        }

        if (ExecutionMode == RunMode.Simulation)
        {
            Print("模拟模式：不下单。TradeType={0}, Volume={1}, SL={2}, TP={3}",
                riskResult.TradeType, volume, riskResult.StopLossPrice, riskResult.TakeProfitPrice);
            return;
        }

        PlaceTrade(riskResult, volume);
    }

    /// <summary>
    /// 依据配置计算合法的交易单位数。
    /// </summary>
    /// <param name="risk">风控结果，其中包含止损距离。</param>
    /// <returns>合法化后的交易单位数；低于最小交易量时返回 0。</returns>
    private double ComputeVolume(RiskResult risk)
    {
        if (SizingMode == PositionSizingMode.FixedVolume)
        {
            var normalized = Symbol.NormalizeVolumeInUnits(FixedVolumeUnits, RoundingMode.Down);
            if (normalized < Symbol.VolumeInUnitsMin)
            {
                return 0;
            }

            return Math.Min(normalized, Symbol.VolumeInUnitsMax);
        }

        return PositionSizer.CalculateVolumeInUnits(Symbol, Account.Equity, RiskPercent, risk.StopLossPips);
    }

    /// <summary>
    /// 执行市价单，带唯一标签、止损与止盈，并检查执行结果。
    /// </summary>
    /// <param name="risk">风控结果。</param>
    /// <param name="volume">交易单位数。</param>
    private void PlaceTrade(RiskResult risk, double volume)
    {
        var comment = "AgentSignalBot Signal=" + Server.Time.Ticks;
        var result = ExecuteMarketOrder(
            risk.TradeType,
            SymbolName,
            volume,
            Label,
            risk.StopLossPips,
            risk.TakeProfitPips,
            comment);

        if (result is not null && result.IsSuccessful && result.Position is not null)
        {
            Print("开单成功。PositionId={0}, TradeType={1}, Volume={2}, SL={3}, TP={4}",
                result.Position.Id, risk.TradeType, volume, result.Position.StopLoss, result.Position.TakeProfit);
        }
        else
        {
            Print("开单失败。Error={0}", result is not null ? result.Error : "null result");
        }
    }

    /// <summary>
    /// 统计当前该策略在该品种上的持仓数量。
    /// </summary>
    /// <returns>匹配策略标签与品种的持仓总数。</returns>
    private int GetOpenPositionCount()
    {
        var count = 0;
        foreach (var position in Positions)
        {
            if (string.Equals(position.Label, Label, StringComparison.Ordinal)
                && string.Equals(position.SymbolName, SymbolName, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// 构建多周期行情快照，供提示词使用。
    /// </summary>
    /// <returns>行情快照；无启用周期时返回 null。</returns>
    private MarketSnapshot BuildMarketSnapshot()
    {
        var timeframes = new List<TimeframeSnapshot>();

        if (UseH1)
        {
            AddTimeframe(timeframes, TimeFrame.Hour, "H1");
        }

        if (UseH4)
        {
            AddTimeframe(timeframes, TimeFrame.Hour4, "H4");
        }

        if (UseD1)
        {
            AddTimeframe(timeframes, TimeFrame.Daily, "D1");
        }

        if (timeframes.Count == 0)
        {
            return null;
        }

        return new MarketSnapshot
        {
            SymbolName = SymbolName,
            Timeframes = timeframes
        };
    }

    /// <summary>
    /// 读取某周期最近 N 根已收盘 K 线并加入快照列表。
    /// 以当前收盘时间作为参考，定位该周期最近一根已收盘的 K 线，避免纳入未收盘的粗周期 K 线。
    /// </summary>
    /// <param name="timeframes">目标快照列表。</param>
    /// <param name="timeframe">周期。</param>
    /// <param name="name">周期显示名称。</param>
    private void AddTimeframe(List<TimeframeSnapshot> timeframes, TimeFrame timeframe, string name)
    {
        var bars = MarketData.GetBars(timeframe, SymbolName);
        if (bars is null || bars.Count <= 1)
        {
            return;
        }

        var endIndex = FindLastClosedBarIndex(bars, Server.Time);
        if (endIndex < 0)
        {
            return;
        }

        var startIndex = Math.Max(0, endIndex - BarsPerTimeframe + 1);
        var count = endIndex - startIndex + 1;
        var snapshot = new TimeframeSnapshot
        {
            Name = name,
            Bars = new List<BarSnapshot>(count)
        };

        for (var i = endIndex; i >= startIndex; i--)
        {
            snapshot.Bars.Add(new BarSnapshot
            {
                OpenTime = bars.OpenTimes[i],
                Open = bars.OpenPrices[i],
                High = bars.HighPrices[i],
                Low = bars.LowPrices[i],
                Close = bars.ClosePrices[i],
                Volume = (long)bars.TickVolumes[i]
            });
        }

        timeframes.Add(snapshot);
    }

    /// <summary>
    /// 定位指定周期中最近一根已收盘的 K 线索引。
    /// </summary>
    /// <param name="bars">目标周期 K 线集合。</param>
    /// <param name="referenceTime">收盘参考时间。</param>
    /// <returns>最近一根已收盘 K 线索引；无法确定时返回 0。</returns>
    private static int FindLastClosedBarIndex(Bars bars, DateTime referenceTime)
    {
        var index = bars.OpenTimes.GetIndexByTime(referenceTime);
        if (index < 0)
        {
            return 0;
        }

        if (index >= bars.Count)
        {
            index = bars.Count - 1;
        }

        // 若索引对应的 K 线仍处于形成中（其收盘时间晚于参考时间），回退到上一根。
        if (index > 0 && IsBarStillForming(bars, index, referenceTime))
        {
            index--;
        }

        return Math.Max(0, index);
    }

    /// <summary>
    /// 判断指定索引的 K 线是否仍在形成中。
    /// </summary>
    /// <param name="bars">目标周期 K 线集合。</param>
    /// <param name="index">K 线索引。</param>
    /// <param name="referenceTime">收盘参考时间。</param>
    /// <returns>仍在形成时返回 true。</returns>
    private static bool IsBarStillForming(Bars bars, int index, DateTime referenceTime)
    {
        if (index <= 0)
        {
            return false;
        }

        var duration = bars.OpenTimes[index] - bars.OpenTimes[index - 1];
        return bars.OpenTimes[index] + duration > referenceTime;
    }
    /// <summary>
    /// 校验 cBot 参数是否在合法范围内。
    /// </summary>
    /// <returns>校验失败时的错误描述；通过时返回 null。</returns>
    private string ValidateParameters()
    {
        if (!UseH1 && !UseH4 && !UseD1)
        {
            return "至少需要启用一个分析周期（1H/4H/D1）。";
        }

        if (BarsPerTimeframe < 3)
        {
            return "每周期K线数量不能小于 3。";
        }

        if (MinConfidence <= 0 || MinConfidence > 1)
        {
            return "最低置信度必须在 (0, 1] 之间。";
        }

        if (MaxPositions < 1)
        {
            return "最大持仓数不能小于 1。";
        }

        if (RiskPercent <= 0 || RiskPercent > 5)
        {
            return "每单风险百分比必须在 (0, 5] 之间。";
        }

        if (MinSignalIntervalMinutes < 1)
        {
            return "信号间隔分钟数不能小于 1。";
        }

        if (MinStopPips <= 0 || FallbackStopLossPips <= 0 || FallbackTakeProfitPips <= 0)
        {
            return "最小止损与回退止损/止盈距离必须大于 0。";
        }

        if (SizingMode == PositionSizingMode.FixedVolume && FixedVolumeUnits <= 0)
        {
            return "固定交易单位数必须大于 0。";
        }

        return null;
    }

    /// <summary>
    /// cBot 停止：释放 API 客户端资源。
    /// </summary>
    protected override void OnStop()
    {
        _ready = false;
        if (_apiClient is not null)
        {
            _apiClient.Dispose();
            _apiClient = null;
        }

        Print("AgentSignalBot 已停止。");
    }
}