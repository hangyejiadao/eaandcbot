using System;
using System.Diagnostics;
using cAlgo.API;
using cAlgo.API.Indicators;
using VsCodeDebugBot.Core;

namespace cAlgo.Robots.VsCodeDebugBot;

/// <summary>
/// 运行模式。Simulation 只计算并打印信号；Live 才会按风控发送市价单。
/// </summary>
public enum RunMode
{
    /// <summary>
    /// 模拟模式：只输出调试快照和信号，不建立仓位。
    /// </summary>
    Simulation,

    /// <summary>
    /// 实盘或模拟账户交易模式：通过全部风控后才下单。默认不应使用。
    /// </summary>
    Live
}

/// <summary>
/// 供 VS Code 附加调试的最小 cBot。信号只使用已收盘均线交叉，默认不交易。
/// 断点建议放在 <see cref="InspectTickSnapshot"/> 和 <see cref="OnBarClosed"/>。
/// </summary>
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
public sealed class VsCodeDebugBot : Robot
{
    /// <summary>
    /// 策略唯一标签。查询、平仓只匹配该标签和当前品种，避免碰到人工或其他策略仓位。
    /// </summary>
    private const string Label = "EAHubs.VsCodeDebugBot.v0.1";

    /// <summary>
    /// 连续交易失败达到该次数后锁定新开仓。
    /// </summary>
    private const int MaximumExecutionFailures = 3;

    /// <summary>
    /// Tick 调试日志的最小间隔，单位为秒，避免 OnTick 刷屏。
    /// </summary>
    private const int TickLogIntervalSeconds = 5;

    /// <summary>
    /// 快均线指标。在 OnStart 创建，不在每个 tick 重建。
    /// </summary>
    private SimpleMovingAverage _fastMa;

    /// <summary>
    /// 慢均线指标。在 OnStart 创建，不在每个 tick 重建。
    /// </summary>
    private SimpleMovingAverage _slowMa;

    /// <summary>
    /// 启动校验是否已经通过。失败时保持 false，后续事件不再交易。
    /// </summary>
    private bool _ready;

    /// <summary>
    /// 新开仓是否已被错误或日亏锁定。
    /// </summary>
    private bool _entryLocked;

    /// <summary>
    /// 连续交易失败次数。
    /// </summary>
    private int _executionFailures;

    /// <summary>
    /// 最近一次已处理的已收盘 K 线开盘时间，用于同一根 K 线不重复下单。
    /// </summary>
    private DateTime _lastProcessedBarOpenTime;

    /// <summary>
    /// 最近一次打印 Tick 快照的机器人时间。机器人时区为 UTC。
    /// </summary>
    private DateTime _lastTickLogTime;

    /// <summary>
    /// 当前 UTC 交易日。按机器人时区的 Server.Time 计算。
    /// </summary>
    private DateTime _utcDay;

    /// <summary>
    /// 当前 UTC 交易日开始时的账户权益，单位为账户货币。
    /// </summary>
    private double _dayStartEquity;

    /// <summary>
    /// 是否已在本次调试器附加后触发过首次自动中断。
    /// </summary>
    private bool _hasTriggeredInitialBreak;

    /// <summary>
    /// 运行模式。默认 Simulation，只有显式切到 Live 才允许下单。
    /// </summary>
    [Parameter("运行模式", DefaultValue = RunMode.Simulation, Group = "运行模式")]
    public RunMode ExecutionMode { get; set; }

    /// <summary>
    /// 快均线周期，单位为当前图表 K 线根数。
    /// </summary>
    [Parameter("快均线周期", DefaultValue = 10, MinValue = 2, MaxValue = 200, Group = "信号")]
    public int FastPeriod { get; set; }

    /// <summary>
    /// 慢均线周期，单位为当前图表 K 线根数，必须大于快均线周期。
    /// </summary>
    [Parameter("慢均线周期", DefaultValue = 30, MinValue = 3, MaxValue = 400, Group = "信号")]
    public int SlowPeriod { get; set; }

    /// <summary>
    /// 允许新开仓的最大点差，单位为 pip。
    /// </summary>
    [Parameter("最大点差(pip)", DefaultValue = 3.0, MinValue = 0.1, MaxValue = 50.0, Group = "风险控制")]
    public double MaximumSpreadPips { get; set; }

    /// <summary>
    /// 本策略在当前品种上允许的最大同时持仓数。演示固定为 1，不允许加仓。
    /// </summary>
    [Parameter("最大持仓数", DefaultValue = 1, MinValue = 1, MaxValue = 1, Group = "风险控制")]
    public int MaximumPositions { get; set; }

    /// <summary>
    /// 单笔风险占账户权益的百分比。按止损距离反推交易量。
    /// </summary>
    [Parameter("每单风险百分比", DefaultValue = 0.25, MinValue = 0.01, MaxValue = 1.0, Group = "风险控制")]
    public double RiskPercent { get; set; }

    /// <summary>
    /// 每笔市价单的保护性止损距离，单位为 pip。不允许为 0。
    /// </summary>
    [Parameter("止损距离(pip)", DefaultValue = 20.0, MinValue = 1.0, MaxValue = 500.0, Group = "风险控制")]
    public double StopLossPips { get; set; }

    /// <summary>
    /// 每笔市价单的止盈距离，单位为 pip。
    /// </summary>
    [Parameter("止盈距离(pip)", DefaultValue = 40.0, MinValue = 1.0, MaxValue = 1000.0, Group = "风险控制")]
    public double TakeProfitPips { get; set; }

    /// <summary>
    /// 单个 UTC 日允许的最大权益回撤百分比，达到后当日停止新开仓。
    /// </summary>
    [Parameter("每日亏损上限百分比", DefaultValue = 1.0, MinValue = 0.1, MaxValue = 20.0, Group = "风险控制")]
    public double DailyLossLimitPercent { get; set; }

    /// <summary>
    /// 开仓后要求保留的最低保证金水平百分比。
    /// </summary>
    [Parameter("最低保证金水平百分比", DefaultValue = 200.0, MinValue = 100.0, MaxValue = 100000.0, Group = "风险控制")]
    public double MinimumMarginLevelPercent { get; set; }

    /// <summary>
    /// 允许新开仓的起始小时，按机器人 UTC 时区，含该小时。
    /// </summary>
    [Parameter("允许开仓起始小时(UTC)", DefaultValue = 0, MinValue = 0, MaxValue = 23, Group = "交易时段")]
    public int SessionStartHourUtc { get; set; }

    /// <summary>
    /// 允许新开仓的结束小时，按机器人 UTC 时区，不含该小时。24 表示当日结束。
    /// </summary>
    [Parameter("允许开仓结束小时(UTC)", DefaultValue = 24, MinValue = 0, MaxValue = 24, Group = "交易时段")]
    public int SessionEndHourUtc { get; set; }

    /// <summary>
    /// 是否打印调试快照。关闭后仍可在断点查看变量。
    /// </summary>
    [Parameter("打印调试日志", DefaultValue = true, Group = "调试")]
    public bool PrintDebugLog { get; set; }

    /// <summary>
    /// 是否在 OnStart 调用 Debugger.Launch。默认关闭。VS Code 推荐使用附加进程，而不是此开关。
    /// </summary>
    [Parameter("启动时请求调试器", DefaultValue = false, Group = "调试")]
    public bool RequestDebuggerOnStart { get; set; }

    /// <summary>
    /// 校验参数、创建均线，并打印附加调试所需的实例信息。失败时停止实例且不交易。
    /// </summary>
    protected override void OnStart()
    {
        _ready = false;
        _entryLocked = false;
        _executionFailures = 0;
        _lastProcessedBarOpenTime = DateTime.MinValue;
        _lastTickLogTime = DateTime.MinValue;
        _utcDay = Server.Time.Date;
        _dayStartEquity = Account.Equity;
        _hasTriggeredInitialBreak = false;
        if (!ValidateParameters())
        {
            Stop();
            return;
        }

        _fastMa = Indicators.SimpleMovingAverage(Bars.ClosePrices, FastPeriod);
        _slowMa = Indicators.SimpleMovingAverage(Bars.ClosePrices, SlowPeriod);
        TryRequestDebugger();
        WriteCurrentPidToVsCodeLaunchJson();
        Timer.Start(1);
        _ready = true;
        Print(
            "VsCodeDebugBot 已启动。PID={0}, Label={1}, Symbol={2}, TimeFrame={3}, Mode={4}, DebuggerAttached={5}, UTC={6:O}",
            Environment.ProcessId,
            Label,
            SymbolName,
            TimeFrame,
            ExecutionMode,
            Debugger.IsAttached,
            Server.Time);
        Print("调试提示：已自动将当前进程 PID ({0}) 写入 VS Code launch.json！现在直接切到 VS Code 按 F5，1 秒内将自动命中断点！", Environment.ProcessId);
    }

    /// <summary>
    /// 每个报价更新时只刷新调试快照，不发送交易请求。
    /// </summary>
    protected override void OnTick()
    {
        if (!_ready)
        {
            return;
        }

        var snapshot = InspectTickSnapshot();
        if (!PrintDebugLog || Server.Time < _lastTickLogTime.AddSeconds(TickLogIntervalSeconds))
        {
            return;
        }

        _lastTickLogTime = Server.Time;
        Print(
            "Tick 快照。UTC={0:O}, Bid={1}, Ask={2}, SpreadPips={3}, DebuggerAttached={4}",
            snapshot.TimeUtc,
            snapshot.Bid,
            snapshot.Ask,
            snapshot.SpreadPips,
            snapshot.DebuggerAttached);
    }

    /// <summary>
    /// 每秒定时触发一次调试快照检查，确保即使在休市、低频报价或长周期图表下，VS Code 附加后也能在 1 秒内立即命中断点。
    /// </summary>
    protected override void OnTimer()
    {
        if (!_ready)
        {
            return;
        }

        InspectTickSnapshot();
    }

    /// <summary>
    /// 新 K 线出现后处理最近已收盘 K 线。先管理本策略仓位，再按交叉信号决定是否开仓。
    /// 信号使用 Last(1) 与 Last(2)，不使用可能重绘的 Last(0)。
    /// </summary>
    protected override void OnBarClosed()
    {
        if (!_ready)
        {
            return;
        }

        RefreshDailyState();
        if (!TryReadClosedBar(out var closedBarOpenTime, out var previousFast, out var previousSlow, out var currentFast, out var currentSlow))
        {
            Print("已收盘数据不足或数值无效，本次信号标记为不可用。Symbol={0}, TimeFrame={1}, Bars={2}", SymbolName, TimeFrame, Bars.Count);
            return;
        }

        if (closedBarOpenTime == _lastProcessedBarOpenTime)
        {
            return;
        }

        _lastProcessedBarOpenTime = closedBarOpenTime;
        var signal = ClosedBarSignal.EvaluateCross(previousFast, previousSlow, currentFast, currentSlow);
        Print(
            "已收盘信号。BarOpen={0:O}, Last0Open={1:O}, PrevFast={2}, PrevSlow={3}, CurrFast={4}, CurrSlow={5}, Signal={6}",
            closedBarOpenTime,
            Bars.OpenTimes.Last(0),
            previousFast,
            previousSlow,
            currentFast,
            currentSlow,
            signal);

        if (signal == SignalDirection.Neutral)
        {
            return;
        }

        if (HasOwnPosition())
        {
            CloseOwnPositionIfOpposite(signal);
            return;
        }

        TryOpenFromSignal(signal);
    }

    /// <summary>
    /// 记录平台交易错误。连续失败达到上限后锁定新开仓，不无限重试。
    /// </summary>
    /// <param name="error">cTrader 返回的平台错误。</param>
    protected override void OnError(Error error)
    {
        _executionFailures++;
        var code = error == null ? "null" : error.Code.ToString();
        Print("平台错误。UTC={0:O}, Label={1}, Symbol={2}, Code={3}, Failures={4}", Server.Time, Label, SymbolName, code, _executionFailures);
        if (_executionFailures >= MaximumExecutionFailures)
        {
            _entryLocked = true;
            Print("连续交易失败已达上限，停止新开仓。");
        }
    }

    /// <summary>
    /// 实例停止时输出状态。本演示不创建计时器、文件或网络连接。
    /// </summary>
    protected override void OnStop()
    {
        Timer.Stop();
        Print("VsCodeDebugBot 已停止。Label={0}, Symbol={1}, Ready={2}", Label, SymbolName, _ready);
    }

    /// <summary>
    /// 读取当前报价，供 VS Code 断点查看。此处不下单。
    /// </summary>
    /// <returns>当前品种的报价调试快照。</returns>
    private TickSnapshot InspectTickSnapshot()
    {
        // 断点：VS Code 按 F5 附加成功后，1 秒内会自动在此处中断（也可在此行左侧打红点断点）。
        var bid = Symbol.Bid;
        var ask = Symbol.Ask;
        var spreadPips = Symbol.PipSize > 0 ? (ask - bid) / Symbol.PipSize : double.NaN;
        var attached = Debugger.IsAttached;
        if (attached && !_hasTriggeredInitialBreak)
        {
            _hasTriggeredInitialBreak = true;
            Print("检测到 VS Code 调试器已附加 (PID={0})，正在触发首次断点...", Environment.ProcessId);
            Debugger.Break();
        }
        else if (!attached)
        {
            _hasTriggeredInitialBreak = false;
        }

        return new TickSnapshot(Server.Time, bid, ask, spreadPips, attached);
    }

    /// <summary>
    /// 在 Debug 构建中按参数请求调试器。Release 构建只提示改用 Debug。
    /// VS Code 的可靠路径是附加 algohost.exe；Debugger.Launch 是官方可选路径，且通常要求 FullAccess。
    /// </summary>
    private void TryRequestDebugger()
    {
#if DEBUG
        if (!RequestDebuggerOnStart)
        {
            Print("未请求 Debugger.Launch。请在 cTrader 启动本地实例后，从 VS Code 附加到 algohost.exe。");
            return;
        }

        try
        {
            var launched = Debugger.Launch();
            Print(launched
                ? "已弹出调试器选择窗口。VS Code 若未出现，请改用附加进程。"
                : "调试器请求被拒绝。请改用 VS Code 附加 algohost.exe。");
        }
        catch (Exception exception)
        {
            Print("Debugger.Launch 失败：{0}。当前权限为 None；官方 Launch 路径需要临时改为 FullAccess，调试结束后改回。", exception.Message);
        }
#else
        Print("当前不是 Debug 构建，断点不会绑定。请用 VS Code 的 Debug 构建任务重新编译后再启动实例。");
#endif
    }

    /// <summary>
    /// 启动时自动将当前 Target algohost.exe 的真实 PID 写入 VS Code 的 launch.json，避免手动查找进程或连接到错误的 broker 进程。
    /// </summary>
    private void WriteCurrentPidToVsCodeLaunchJson()
    {
        try
        {
            var pid = Environment.ProcessId;
            var json = "{\n"
                + "    \"version\": \"0.2.0\",\n"
                + "    \"configurations\": [\n"
                + "        {\n"
                + "            \"name\": \"附加到当前 VsCodeDebugBot (自动同步 PID)\",\n"
                + "            \"type\": \"coreclr\",\n"
                + "            \"request\": \"attach\",\n"
                + "            \"processId\": " + pid + ",\n"
                + "            \"justMyCode\": true,\n"
                + "            \"requireExactSource\": false\n"
                + "        }\n"
                + "    ]\n"
                + "}\n";

            var paths = new[]
            {
                @"D:\mt5\MQL5\Experts\eaandcbot\cbots\.vscode\launch.json",
                @"D:\mt5\MQL5\Experts\eaandcbot\cbots\VsCodeDebugBot\.vscode\launch.json"
            };

            foreach (var path in paths)
            {
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.WriteAllText(path, json);
                }
            }
        }
        catch (Exception ex)
        {
            Print("自动写入 launch.json PID 失败：{0}", ex.Message);
        }
    }

    /// <summary>
    /// 校验会改变交易边界的参数。不合法时打印原因并返回 false。
    /// </summary>
    /// <returns>全部参数可安全使用时返回 true。</returns>
    private bool ValidateParameters()
    {
        if (SlowPeriod <= FastPeriod)
        {
            Print("参数无效：慢均线周期必须大于快均线周期。Fast={0}, Slow={1}", FastPeriod, SlowPeriod);
            return false;
        }

        if (MaximumPositions != 1)
        {
            Print("参数无效：演示版最大持仓数固定为 1，不允许加仓。");
            return false;
        }

        if (!ClosedBarSignal.IsFinite(StopLossPips) || StopLossPips <= 0)
        {
            Print("参数无效：止损距离必须是大于 0 的 pip。");
            return false;
        }

        if (!ClosedBarSignal.IsFinite(RiskPercent) || RiskPercent <= 0 || RiskPercent > 1.0)
        {
            Print("参数无效：每单风险百分比必须在 0 到 1 之间。");
            return false;
        }

        if (SessionStartHourUtc == SessionEndHourUtc)
        {
            Print("参数无效：交易时段为空。全天请使用 0 到 24。");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 读取最近两根已收盘 K 线对应的均线。数据不足或数值无效时不沿用旧信号。
    /// </summary>
    /// <param name="closedBarOpenTime">最近已收盘 K 线的开盘时间，机器人时区为 UTC。</param>
    /// <param name="previousFast">前一根已收盘 K 线的快均线价格。</param>
    /// <param name="previousSlow">前一根已收盘 K 线的慢均线价格。</param>
    /// <param name="currentFast">最近已收盘 K 线的快均线价格。</param>
    /// <param name="currentSlow">最近已收盘 K 线的慢均线价格。</param>
    /// <returns>两根均线都读取成功时返回 true。</returns>
    private bool TryReadClosedBar(
        out DateTime closedBarOpenTime,
        out double previousFast,
        out double previousSlow,
        out double currentFast,
        out double currentSlow)
    {
        closedBarOpenTime = DateTime.MinValue;
        previousFast = 0;
        previousSlow = 0;
        currentFast = 0;
        currentSlow = 0;
        if (_fastMa == null || _slowMa == null || Bars.Count < SlowPeriod + 2)
        {
            return false;
        }

        if (_fastMa.Result.Count < 3 || _slowMa.Result.Count < 3 || Bars.OpenTimes.Count < 3)
        {
            return false;
        }

        // 官方 OnBarClosed 示例把 Last(1) 作为刚收盘 K 线，Last(2) 作为前一根。Last(0) 只打印供断点核对。
        closedBarOpenTime = Bars.OpenTimes.Last(1);
        currentFast = _fastMa.Result.Last(1);
        previousFast = _fastMa.Result.Last(2);
        currentSlow = _slowMa.Result.Last(1);
        previousSlow = _slowMa.Result.Last(2);
        return ClosedBarSignal.IsFinite(currentFast)
            && ClosedBarSignal.IsFinite(previousFast)
            && ClosedBarSignal.IsFinite(currentSlow)
            && ClosedBarSignal.IsFinite(previousSlow);
    }

    /// <summary>
    /// 在 UTC 日期变化时重置日初权益和日亏锁。
    /// </summary>
    private void RefreshDailyState()
    {
        var today = Server.Time.Date;
        if (today == _utcDay)
        {
            return;
        }

        _utcDay = today;
        _dayStartEquity = Account.Equity;
        if (_executionFailures < MaximumExecutionFailures)
        {
            _entryLocked = false;
        }

        Print("UTC 交易日已切换，重置日初权益。Equity={0}", _dayStartEquity);
    }

    /// <summary>
    /// 持有本策略仓位时，只在反向交叉出现后平掉该仓位。
    /// </summary>
    /// <param name="signal">当前已收盘交叉方向。</param>
    private void CloseOwnPositionIfOpposite(SignalDirection signal)
    {
        var positions = Positions.FindAll(Label, SymbolName);
        if (positions.Length != 1)
        {
            _entryLocked = true;
            Print("仓位数量异常，停止新开仓。Count={0}", positions.Length);
            return;
        }

        var position = positions[0];
        var opposite = position.TradeType == TradeType.Buy
            ? signal == SignalDirection.Bearish
            : signal == SignalDirection.Bullish;
        if (!opposite)
        {
            return;
        }

        if (ExecutionMode != RunMode.Live)
        {
            Print("Simulation：反向交叉，仅记录平仓意图。PositionId={0}", position.Id);
            return;
        }

        var result = ClosePosition(position);
        if (!IsSuccessful(result, "反向交叉平仓"))
        {
            return;
        }

        Print("已按反向交叉平仓。PositionId={0}", position.Id);
    }

    /// <summary>
    /// 按已收盘交叉尝试开仓。Simulation 只打印意图；Live 才发送市价单。
    /// </summary>
    /// <param name="signal">当前已收盘交叉方向，不能是中性。</param>
    private void TryOpenFromSignal(SignalDirection signal)
    {
        if (!CanOpen(out var reason))
        {
            Print("不开仓。Reason={0}, Signal={1}, Mode={2}", reason, signal, ExecutionMode);
            return;
        }

        var tradeType = signal == SignalDirection.Bullish ? TradeType.Buy : TradeType.Sell;
        if (ExecutionMode != RunMode.Live)
        {
            Print("Simulation：信号通过风控，但不下单。Signal={0}, Type={1}", signal, tradeType);
            return;
        }

        if (!TryBuildVolume(tradeType, out var volume, out var volumeReason))
        {
            Print("不开仓。Reason={0}", volumeReason);
            return;
        }

        var result = ExecuteMarketOrder(tradeType, SymbolName, volume, Label, StopLossPips, TakeProfitPips);
        if (!IsSuccessful(result, "开仓"))
        {
            return;
        }

        if (result.Position == null || result.Position.StopLoss == null)
        {
            Print("开仓结果缺少硬止损，立即尝试平掉该仓。");
            if (result.Position != null)
            {
                IsSuccessful(ClosePosition(result.Position), "关闭无止损新仓");
            }

            _entryLocked = true;
            return;
        }

        Print(
            "开仓成功。PositionId={0}, Type={1}, Volume={2}, StopPips={3}, TakeProfitPips={4}",
            result.Position.Id,
            tradeType,
            volume,
            StopLossPips,
            TakeProfitPips);
    }

    /// <summary>
    /// 检查是否允许新开仓。任一保护失败都拒绝，不部分放行。
    /// </summary>
    /// <param name="reason">拒绝时返回首个原因；允许时为 Allowed。</param>
    /// <returns>允许继续计算交易量时返回 true。</returns>
    private bool CanOpen(out string reason)
    {
        if (ExecutionMode != RunMode.Live && ExecutionMode != RunMode.Simulation)
        {
            reason = "UnknownMode";
            return false;
        }

        if (_entryLocked)
        {
            reason = "EntryLocked";
            return false;
        }

        if (!Symbol.MarketHours.IsOpened())
        {
            reason = "MarketClosed";
            return false;
        }

        if (!IsWithinSession(Server.Time))
        {
            reason = "OutsideSession";
            return false;
        }

        if (Positions.FindAll(Label, SymbolName).Length >= MaximumPositions)
        {
            reason = "MaxPositions";
            return false;
        }

        if (HasOwnPendingOrder())
        {
            reason = "PendingOrderConflict";
            return false;
        }

        var spreadPips = Symbol.PipSize > 0 ? (Symbol.Ask - Symbol.Bid) / Symbol.PipSize : double.NaN;
        if (!ClosedBarSignal.IsFinite(spreadPips) || spreadPips > MaximumSpreadPips)
        {
            reason = "SpreadExceeded";
            return false;
        }

        var dailyLossPercent = _dayStartEquity > 0
            ? Math.Max(0, _dayStartEquity - Account.Equity) / _dayStartEquity * 100.0
            : 100.0;
        if (!ClosedBarSignal.IsFinite(dailyLossPercent) || dailyLossPercent >= DailyLossLimitPercent)
        {
            _entryLocked = true;
            reason = "DailyLossLocked";
            return false;
        }

        reason = "Allowed";
        return true;
    }

    /// <summary>
    /// 按权益风险百分比计算并规范化交易量，单位为品种的 volume units。
    /// </summary>
    /// <param name="tradeType">计划开仓方向。</param>
    /// <param name="volume">输出的合法交易量，单位为 volume units。</param>
    /// <param name="reason">失败时返回原因。</param>
    /// <returns>交易量和预计保证金都合法时返回 true。</returns>
    private bool TryBuildVolume(TradeType tradeType, out double volume, out string reason)
    {
        volume = Symbol.VolumeForProportionalRisk(ProportionalAmountType.Equity, RiskPercent, StopLossPips, RoundingMode.Down);
        volume = Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
        if (!ClosedBarSignal.IsFinite(volume) || volume < Symbol.VolumeInUnitsMin || volume > Symbol.VolumeInUnitsMax)
        {
            reason = "InvalidVolume";
            return false;
        }

        var riskBudget = Account.Equity * RiskPercent / 100.0;
        var amountRisked = Symbol.AmountRisked(volume, StopLossPips);
        if (!ClosedBarSignal.IsFinite(amountRisked) || amountRisked > riskBudget * 1.01)
        {
            reason = "RiskBudgetExceeded";
            return false;
        }

        var estimatedMargin = Symbol.GetEstimatedMargin(tradeType, volume);
        var totalMargin = Account.Margin + estimatedMargin;
        var marginLevel = totalMargin > 0 ? Account.Equity / totalMargin * 100.0 : 0;
        if (!ClosedBarSignal.IsFinite(estimatedMargin) || estimatedMargin <= 0 || marginLevel < MinimumMarginLevelPercent)
        {
            reason = "MarginLevelTooLow";
            return false;
        }

        reason = "Allowed";
        return true;
    }

    /// <summary>
    /// 判断当前机器人时间是否落在允许开仓时段。0 到 24 表示全天。
    /// </summary>
    /// <param name="time">机器人时区下的时间，本 cBot 为 UTC。</param>
    /// <returns>允许开仓时返回 true。</returns>
    private bool IsWithinSession(DateTime time)
    {
        if (SessionStartHourUtc == 0 && SessionEndHourUtc == 24)
        {
            return true;
        }

        var hour = time.Hour;
        if (SessionStartHourUtc < SessionEndHourUtc)
        {
            return hour >= SessionStartHourUtc && hour < SessionEndHourUtc;
        }

        return hour >= SessionStartHourUtc || hour < SessionEndHourUtc;
    }

    /// <summary>
    /// 是否已有本标签、本品种的仓位。
    /// </summary>
    /// <returns>存在至少一笔匹配仓位时返回 true。</returns>
    private bool HasOwnPosition()
    {
        return Positions.FindAll(Label, SymbolName).Length > 0;
    }

    /// <summary>
    /// 是否已有本标签、本品种的挂单。本演示不主动挂单，发现挂单时拒绝新开仓。
    /// </summary>
    /// <returns>存在匹配挂单时返回 true。</returns>
    private bool HasOwnPendingOrder()
    {
        var orders = PendingOrders;
        for (var index = 0; index < orders.Count; index++)
        {
            var order = orders[index];
            if (order.Label == Label && order.SymbolName == SymbolName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 同时检查交易结果对象和成功标志。失败时记录原因并增加失败计数。
    /// </summary>
    /// <param name="result">cTrader 返回的交易结果。</param>
    /// <param name="action">当前操作名称，用于日志。</param>
    /// <returns>结果存在且成功时返回 true。</returns>
    private bool IsSuccessful(TradeResult result, string action)
    {
        if (result != null && result.IsSuccessful)
        {
            _executionFailures = 0;
            return true;
        }

        _executionFailures++;
        var error = result == null || result.Error == null ? "null" : result.Error.Value.ToString();
        Print("交易失败。Action={0}, Label={1}, Symbol={2}, Error={3}, Failures={4}", action, Label, SymbolName, error, _executionFailures);
        if (_executionFailures >= MaximumExecutionFailures)
        {
            _entryLocked = true;
        }

        return false;
    }

    /// <summary>
    /// OnTick 调试快照。价格使用品种报价，点差单位为 pip。
    /// </summary>
    private sealed class TickSnapshot
    {
        /// <summary>
        /// 创建一份不可变的报价快照。
        /// </summary>
        /// <param name="timeUtc">机器人 UTC 时间。</param>
        /// <param name="bid">买价。</param>
        /// <param name="ask">卖价。</param>
        /// <param name="spreadPips">点差，单位为 pip。</param>
        /// <param name="debuggerAttached">调用时调试器是否已经附加。</param>
        public TickSnapshot(DateTime timeUtc, double bid, double ask, double spreadPips, bool debuggerAttached)
        {
            TimeUtc = timeUtc;
            Bid = bid;
            Ask = ask;
            SpreadPips = spreadPips;
            DebuggerAttached = debuggerAttached;
        }

        /// <summary>
        /// 快照时间，机器人时区为 UTC。
        /// </summary>
        public DateTime TimeUtc { get; private set; }

        /// <summary>
        /// 当前买价。
        /// </summary>
        public double Bid { get; private set; }

        /// <summary>
        /// 当前卖价。
        /// </summary>
        public double Ask { get; private set; }

        /// <summary>
        /// 当前点差，单位为 pip。
        /// </summary>
        public double SpreadPips { get; private set; }

        /// <summary>
        /// 生成快照时调试器是否已附加。
        /// </summary>
        public bool DebuggerAttached { get; private set; }
    }
}
