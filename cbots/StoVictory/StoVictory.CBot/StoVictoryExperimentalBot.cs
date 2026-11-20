using System;
using System.Collections.Generic;
using System.Linq;
using cAlgo.API;
using StoVictory.Core.Configuration;
using StoVictory.Core.Domain;
using StoVictory.Core.Indicators;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;

namespace cAlgo.Robots;

/// <summary>
/// Sto Victory 实验 cBot：以唯一 Label 和当前品种为边界，接入已收盘信号重放、状态恢复、
/// 固定风险市价单、硬止损与 EMA/时间退出。永久输出“未验证实验策略”警告，禁止真实账户部署。
/// </summary>
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
public sealed class StoVictoryExperimentalBot : Robot
{
    /// <summary>策略唯一标签，用于隔离本策略的仓位与挂单。</summary>
    private const string Label = "EAHubs.StoVictory.v0.1";
    /// <summary>每个实例启动时打印的未验证实验策略警告。</summary>
    private const string ExperimentalWarning = "未验证实验策略：H1/M15/M5 业绩门禁均未通过，仅供研究与模拟验证。";
    /// <summary>当前实验运行配置。</summary>
    private ExperimentalBotSettings _settings;
    /// <summary>已处理过的信号 ID 集合，防止重复下单。</summary>
    private readonly HashSet<string> _processedSignalIds = new(StringComparer.Ordinal);
    /// <summary>等待执行的已确认信号；尚未下单。</summary>
    private SignalObservation _pendingSignal;
    /// <summary>当前实验运行状态。</summary>
    private ExperimentalRuntimeState _runtimeState = ExperimentalRuntimeState.Starting;
    /// <summary>当前 UTC 交易日。</summary>
    private DateTime _utcDay;
    /// <summary>当前 UTC 交易日开初的账户权益。</summary>
    private double _dayStartEquity;
    /// <summary>当前 UTC 交易日内的连续亏损笔数。</summary>
    private int _consecutiveLosses;
    /// <summary>连续交易失败次数，达到阈值后锁定新开仓。</summary>
    private int _executionFailures;
    /// <summary>是否已锁定新开仓。</summary>
    private bool _executionLocked;
    /// <summary>部署探针的自停时间；null 表示未启用。</summary>
    private DateTime? _deploymentProbeStopUtc;

    /// <summary>
    /// 实验 cBot 的运行状态：启动中、就绪、持仓中或保护锁定。
    /// </summary>
    private enum ExperimentalRuntimeState
    {
        /// <summary>
        /// 启动中：尚未完成参数校验、历史重放与状态恢复，不处理任何信号。
        /// </summary>
        Starting,
        /// <summary>
        /// 就绪：参数校验与状态恢复均已完成，允许登记并执行新的实验信号。
        /// </summary>
        Ready,
        /// <summary>
        /// 持仓中：只管理唯一策略仓位的退出，不登记新的开仓信号。
        /// </summary>
        PositionOpen,
        /// <summary>
        /// 保护锁定：出现状态冲突、无硬止损或连续执行异常，只允许管理已有仓位并禁止新开仓。
        /// </summary>
        ProtectionLocked
    }

    /// <summary>
    /// 单笔交易允许承担的账户权益风险百分比，按止损距离与账户权益计算交易量。
    /// 冻结研究边界：最小 0.01%，最大 2.0%。
    /// </summary>
    [Parameter("单笔风险百分比", DefaultValue = 0.10, MinValue = 0.01, MaxValue = 2.0, Group = "风险控制")]
    public double RiskPerTradePercent { get; set; }

    /// <summary>
    /// 允许新开仓的绝对最大点差，单位为 pip；点差超过该上限时拒绝新信号。
    /// </summary>
    [Parameter("最大点差(pip)", DefaultValue = 2.0, MinValue = 0.1, MaxValue = 20.0, Group = "风险控制")]
    public double MaximumSpreadPips { get; set; }

    /// <summary>
    /// UTC 日内允许的最大权益亏损百分比，达到后当日禁止新开仓，次日 UTC 自动重置。
    /// </summary>
    [Parameter("每日亏损上限百分比", DefaultValue = 0.50, MinValue = 0.01, MaxValue = 20.0, Group = "风险控制")]
    public double DailyLossLimitPercent { get; set; }

    /// <summary>
    /// 单个 UTC 日内允许的最大连续亏损笔数，达到后当日禁止新开仓，盈利时计数清零。
    /// </summary>
    [Parameter("最大连续亏损笔数", DefaultValue = 3, MinValue = 1, MaxValue = 100, Group = "风险控制")]
    public int MaximumConsecutiveLosses { get; set; }

    /// <summary>
    /// 新开仓后要求保留的最低保证金水平百分比，预计保证金不足时拒绝开仓。
    /// </summary>
    [Parameter("最低保证金水平百分比", DefaultValue = 300.0, MinValue = 100.0, MaxValue = 100000.0, Group = "风险控制")]
    public double MinimumMarginLevelPercent { get; set; }

    /// <summary>
    /// 保护性止损距离允许达到的最大 ATR 倍数，超出时拒绝开仓，防止止损过宽。
    /// </summary>
    [Parameter("最大止损ATR倍数", DefaultValue = 5.0, MinValue = 0.1, MaxValue = 20.0, Group = "风险控制")]
    public double MaximumStopAtr { get; set; }

    /// <summary>
    /// 长期趋势必须达到的最小 ATR 位移倍数，用于量化“单边趋势走了很长”。
    /// </summary>
    [Parameter("最小趋势ATR倍数", DefaultValue = 3.0, MinValue = 0.1, MaxValue = 20.0, Group = "形态参数")]
    public double MinimumTrendAtr { get; set; }

    /// <summary>
    /// 逆趋势回撤相对前一推进段允许达到的最大比例，超过后回撤形态失效。
    /// </summary>
    [Parameter("最大回撤比例", DefaultValue = 0.786, MinValue = 0.01, MaxValue = 0.99, Group = "形态参数")]
    public double MaximumPullbackRatio { get; set; }

    /// <summary>
    /// 逆趋势回撤形态允许持续的最大已收盘 K 线数量，超过后回撤形态失效。
    /// </summary>
    [Parameter("最大回撤K线数", DefaultValue = 36, MinValue = 3, MaxValue = 1000, Group = "形态参数")]
    public int MaximumPullbackBars { get; set; }

    /// <summary>
    /// 多单候选回撤阶段要求达到的随机指标超买阈值，用于确认 Sto 强反向摆动。
    /// </summary>
    [Parameter("随机指标超买阈值", DefaultValue = 75.0, MinValue = 51.0, MaxValue = 99.0, Group = "随机指标")]
    public double Overbought { get; set; }

    /// <summary>
    /// 空单候选回撤阶段要求达到的随机指标超卖阈值，用于确认 Sto 强反向摆动。
    /// </summary>
    [Parameter("随机指标超卖阈值", DefaultValue = 25.0, MinValue = 1.0, MaxValue = 49.0, Group = "随机指标")]
    public double Oversold { get; set; }

    /// <summary>
    /// 回撤武装后等待价格最终延伸的最大已收盘 K 线数量，超时则形态失效。
    /// </summary>
    [Parameter("最终延伸有效K线数", DefaultValue = 30, MinValue = 1, MaxValue = 1000, Group = "形态参数")]
    public int FinalExtensionExpiryBars { get; set; }

    /// <summary>
    /// 价格突破前极值时额外要求的 ATR 缓冲倍数，用于降低边界噪声。
    /// </summary>
    [Parameter("最终延伸ATR缓冲倍数", DefaultValue = 0.0, MinValue = 0.0, MaxValue = 5.0, Group = "形态参数")]
    public double FinalExtensionBufferAtr { get; set; }

    /// <summary>
    /// 最终延伸后等待反转确认的最大已收盘 K 线数量，超时则形态失效。
    /// </summary>
    [Parameter("入场确认有效K线数", DefaultValue = 20, MinValue = 1, MaxValue = 1000, Group = "入场确认")]
    public int EntryConfirmationExpiryBars { get; set; }

    /// <summary>
    /// 规则退出使用的指数移动平均线周期；已收盘 K 线收盘价穿越该均线时触发退出。
    /// </summary>
    [Parameter("退出EMA周期", DefaultValue = 20, MinValue = 2, MaxValue = 1000, Group = "退出参数")]
    public int ExitEmaPeriod { get; set; }

    /// <summary>
    /// 单笔仓位允许持有的最大已收盘 K 线数量，超过后触发时间退出。
    /// </summary>
    [Parameter("最大持仓K线数", DefaultValue = 50, MinValue = 1, MaxValue = 10000, Group = "退出参数")]
    public int MaximumHoldingBars { get; set; }

    /// <summary>
    /// 启动时用于恢复确定性状态机的历史已收盘 K 线数量，不足时实例停止且不交易。
    /// </summary>
    [Parameter("启动重放K线数", DefaultValue = ExperimentalBotSettings.MinimumReplayBars, MinValue = ExperimentalBotSettings.MinimumReplayBars, MaxValue = 10000, Group = "运行保护")]
    public int ReplayBars { get; set; }

    /// <summary>
    /// 部署检查时允许实例在指定秒数后自行停止，用于模拟环境自动退出；0 表示禁用探针。
    /// </summary>
    [Parameter("部署探针自停秒数", DefaultValue = 0, MinValue = 0, MaxValue = 300, Group = "运行保护")]
    public int DeploymentProbeStopSeconds { get; set; }

    /// <summary>
    /// 校验实验参数、历史数据和当前品种能力；任何失败都会停止实例且不交易。
    /// 启动完成后按唯一 Label 恢复平台状态，并可选启用部署探针自停。
    /// </summary>
    protected override void OnStart()
    {
        Print(ExperimentalWarning);
        try
        {
            _settings = BuildSettings();
            _settings.Validate();
            if (DeploymentProbeStopSeconds < 0 || DeploymentProbeStopSeconds > 300) throw new ArgumentOutOfRangeException(nameof(DeploymentProbeStopSeconds));
        }
        catch (Exception exception)
        {
            StopWithReason("参数校验失败: " + exception.Message);
            return;
        }

        if (!HasTradableSymbolCapabilities())
        {
            StopWithReason("当前品种的 PipSize、交易量最小值或步进无效。");
            return;
        }

        if (!EnsureReplayHistory())
        {
            StopWithReason("无法加载足够的重放预热历史。");
            return;
        }
        RecoverPlatformState();
        _utcDay = Server.Time.Date;
        _dayStartEquity = Account.Equity;
        Positions.Closed += OnPositionClosed;
        if (_runtimeState != ExperimentalRuntimeState.ProtectionLocked)
            ReplayClosedHistory(true);
        Print("部署环境。UTC={0:O}, MarketOpen={1}, TimeTillOpen={2}, TimeTillClose={3}", Server.Time, Symbol.MarketHours.IsOpened(), Symbol.MarketHours.TimeTillOpen(), Symbol.MarketHours.TimeTillClose());
        if (DeploymentProbeStopSeconds > 0)
        {
            _deploymentProbeStopUtc = Server.Time.AddSeconds(DeploymentProbeStopSeconds);
            Timer.Start(1);
            Print("部署探针已启用，将在 {0:O} 自行停止。", _deploymentProbeStopUtc.Value);
        }
        Print("{0} 参数骨架启动成功。Label={1}, Symbol={2}, TimeFrame={3}, Bars={4}", ExperimentalWarning, Label, SymbolName, TimeFrame, Bars.Count);
    }

    /// <summary>
    /// 在新 K 线形成后只处理平台提供的已收盘 Bars：
    /// 已有仓位时先管理退出，无仓位时重放状态机并尝试执行已登记的信号意图。
    /// </summary>
    protected override void OnBarClosed()
    {
        if (_runtimeState == ExperimentalRuntimeState.ProtectionLocked) return;
        RefreshDailyState();
        var mappedBars = MapClosedBars();
        if (_runtimeState == ExperimentalRuntimeState.PositionOpen)
        {
            ManageOpenPosition(mappedBars);
            return;
        }
        ReplayClosedHistory(false);
        TryOpenPendingSignal(mappedBars);
    }

    /// <summary>
    /// 记录平台交易错误；连续三次错误后锁定新开仓，只保留已有仓位管理。
    /// </summary>
    /// <param name="error">cTrader 返回的平台错误。</param>
    protected override void OnError(Error error)
    {
        _executionFailures++;
        Print("平台错误。UTC={0:O}, Label={1}, Symbol={2}, Code={3}, Failures={4}", Server.Time, Label, SymbolName, error.Code, _executionFailures);
        if (_executionFailures >= 3) _executionLocked = true;
    }

    /// <summary>
    /// 部署探针到期时从 cTrader 主线程正常停止实例，避免测试进程残留。
    /// </summary>
    protected override void OnTimer()
    {
        if (_deploymentProbeStopUtc is null || Server.Time < _deploymentProbeStopUtc.Value) return;
        Print("部署探针到期，正常停止实例。UTC={0:O}", Server.Time);
        _deploymentProbeStopUtc = null;
        Stop();
    }

    /// <summary>
    /// 解除仓位关闭事件订阅并输出停止日志；不创建订单或持久化外部状态。
    /// </summary>
    protected override void OnStop()
    {
        Positions.Closed -= OnPositionClosed;
        _deploymentProbeStopUtc = null;
        Print("Sto Victory 实验实例已停止。Label={0}, Symbol={1}, PendingSignal={2}", Label, SymbolName, _pendingSignal?.SignalId ?? "none");
    }

    /// <summary>
    /// 把 cTrader 中文参数映射为纯 C# Core 配置，供 Core 独立校验与信号重放使用。
    /// </summary>
    /// <returns>可由 <see cref="ExperimentalBotSettings.Validate"/> 独立校验的实验配置。</returns>
    private ExperimentalBotSettings BuildSettings()
    {
        var strategy = new StrategyParameters(
            MinimumTrendAtr,
            MaximumPullbackRatio,
            MaximumPullbackBars,
            Overbought,
            Oversold,
            FinalExtensionExpiryBars,
            FinalExtensionBufferAtr,
            EntryConfirmationExpiryBars,
            ExitEmaPeriod,
            FinalExtensionMode.CloseBreak,
            StochasticExtremeMode.PostExtension);
        return new ExperimentalBotSettings(
            strategy,
            RiskPerTradePercent,
            MaximumSpreadPips,
            DailyLossLimitPercent,
            MaximumConsecutiveLosses,
            MinimumMarginLevelPercent,
            MaximumStopAtr,
            MaximumHoldingBars,
            ReplayBars);
    }

    /// <summary>
    /// 同步加载足够的历史 Bars，避免短窗口重放改变 EMA、pivot 和形态状态。
    /// </summary>
    /// <returns>Bars 数量达到配置的重放窗口时返回 true。</returns>
    private bool EnsureReplayHistory()
    {
        const int maximumLoadAttempts = 100;
        var attempts = 0;
        while (Bars.Count < ReplayBars && attempts < maximumLoadAttempts)
        {
            var loaded = Bars.LoadMoreHistory();
            attempts++;
            if (loaded <= 0) break;
        }
        Print("历史预热加载完成。Bars={0}, Required={1}, Attempts={2}", Bars.Count, ReplayBars, attempts);
        return Bars.Count >= ReplayBars;
    }

    /// <summary>
    /// 按唯一 Label 与当前品种恢复仓位状态；发现挂单、多仓或无硬止损仓位时进入保护锁定。
    /// </summary>
    private void RecoverPlatformState()
    {
        var matchingPositions = Positions.FindAll(Label, SymbolName);
        var matchingPendingOrders = PendingOrders.Where(order => order.Label == Label && order.SymbolName == SymbolName).ToArray();
        Print("状态恢复检查。匹配仓位={0}, 匹配挂单={1}", matchingPositions.Length, matchingPendingOrders.Length);
        if (matchingPendingOrders.Length > 0 || matchingPositions.Length > 1)
        {
            _runtimeState = ExperimentalRuntimeState.ProtectionLocked;
            Print("状态恢复进入保护锁定。匹配仓位={0}, 匹配挂单={1}", matchingPositions.Length, matchingPendingOrders.Length);
            return;
        }
        if (matchingPositions.Length == 1)
        {
            var position = matchingPositions[0];
            if (position.StopLoss is null)
            {
                var closeResult = ClosePosition(position);
                HandleTradeResult(closeResult, "关闭无止损仓位", "recovery");
                _runtimeState = ExperimentalRuntimeState.ProtectionLocked;
                Print("状态恢复发现无硬止损仓位，已尝试立即平仓并禁止新信号。PositionId={0}", position.Id);
                return;
            }
            _runtimeState = ExperimentalRuntimeState.PositionOpen;
            Print("已恢复实验策略仓位。PositionId={0}, EntryTime={1:O}, StopLoss={2}", position.Id, position.EntryTime, position.StopLoss);
            return;
        }
        _runtimeState = ExperimentalRuntimeState.Ready;
    }

    /// <summary>
    /// 映射最近已收盘 Bars 并通过纯 Core 重放状态机；
    /// 启动重放只登记历史信号，实时重放才登记新的交易意图。
    /// </summary>
    /// <param name="isStartupReplay">启动恢复时为 true，此时历史信号不会作为新交易意图。</param>
    private void ReplayClosedHistory(bool isStartupReplay)
    {
        var mappedBars = MapClosedBars();
        var result = new SignalReplayEngine().Replay(mappedBars, SymbolName, TimeFrame.ToString(), StrategyBaseline.StochasticCross, _settings.Strategy);
        var latestClosedBarOpenTimeUtc = mappedBars[^1].OpenTimeUtc;
        foreach (var observation in result.Observations)
        {
            if (!_processedSignalIds.Add(observation.SignalId)) continue;
            if (isStartupReplay) continue;
            if (!SignalReplayEngine.IsCurrentClosedBarSignal(observation, latestClosedBarOpenTimeUtc)) continue;
            if (_runtimeState != ExperimentalRuntimeState.Ready)
            {
                Print("忽略新信号，运行状态不允许开仓。State={0}, SignalId={1}", _runtimeState, observation.SignalId);
                continue;
            }
            _pendingSignal = observation;
            Print("登记实验信号意图，不下单。SignalId={0}, Direction={1}, Confirmed={2:O}, PlannedEntry={3:O}, Anchor={4}", observation.SignalId, observation.Direction, observation.ConfirmationTimeUtc, observation.PlannedEntryTimeUtc, observation.ProtectiveAnchor);
        }
    }

    /// <summary>
    /// 把 cTrader 最近的已收盘 Bars 映射为 Core 不可变行情结构，保证信号核心只消费已收盘数据。
    /// </summary>
    /// <returns>按 UTC 时间严格升序排列的 Core Bars。</returns>
    private List<MarketBar> MapClosedBars()
    {
        var result = new List<MarketBar>();
        var startIndex = Math.Max(0, Bars.Count - ReplayBars);
        for (var index = startIndex; index < Bars.Count; index++)
        {
            var openTime = DateTime.SpecifyKind(Bars.OpenTimes[index], DateTimeKind.Utc);
            result.Add(new MarketBar(openTime, Bars.OpenPrices[index], Bars.HighPrices[index], Bars.LowPrices[index], Bars.ClosePrices[index], Convert.ToInt64(Bars.TickVolumes[index])));
        }
        return result;
    }

    /// <summary>
    /// 对待执行信号依次检查账户、点差、止损、交易量和保证金，并提交带硬止损的市价单；
    /// 任一检查失败只记录日志并拒绝下单。
    /// </summary>
    /// <param name="mappedBars">用于计算最新 ATR 的已收盘 Core Bars。</param>
    private void TryOpenPendingSignal(IReadOnlyList<MarketBar> mappedBars)
    {
        if (_pendingSignal is null) return;
        var signal = _pendingSignal;
        _pendingSignal = null;
        if (!CanOpenNewPosition(out var rejectionReason))
        {
            Print("信号被风控拒绝。SignalId={0}, Reason={1}", signal.SignalId, rejectionReason);
            return;
        }

        var atr = WilderAtrCalculator.Calculate(mappedBars);
        var latestAtr = atr[^1];
        if (!IsPositiveFinite(latestAtr))
        {
            Print("信号被拒绝，ATR 无效。SignalId={0}", signal.SignalId);
            return;
        }
        var isLong = signal.Direction == TrendDirection.DowntrendForLong;
        var tradeType = isLong ? TradeType.Buy : TradeType.Sell;
        var entryPrice = isLong ? Symbol.Ask : Symbol.Bid;
        var stopPrice = isLong ? signal.ProtectiveAnchor - 0.10 * latestAtr : signal.ProtectiveAnchor + 0.10 * latestAtr;
        if ((isLong && stopPrice >= entryPrice) || (!isLong && stopPrice <= entryPrice))
        {
            Print("信号被拒绝，止损方向无效。SignalId={0}, Entry={1}, Stop={2}", signal.SignalId, entryPrice, stopPrice);
            return;
        }
        var stopLossPips = Math.Abs(entryPrice - stopPrice) / Symbol.PipSize;
        if (!IsPositiveFinite(stopLossPips) || stopLossPips > MaximumStopAtr * latestAtr / Symbol.PipSize)
        {
            Print("信号被拒绝，止损距离无效或超过最大 ATR。SignalId={0}, StopPips={1}", signal.SignalId, stopLossPips);
            return;
        }
        var spreadPips = (Symbol.Ask - Symbol.Bid) / Symbol.PipSize;
        if (spreadPips / stopLossPips > 0.15)
        {
            Print("信号被拒绝，点差占止损超过15%。SignalId={0}, SpreadPips={1}, StopPips={2}", signal.SignalId, spreadPips, stopLossPips);
            return;
        }

        var volume = Symbol.VolumeForProportionalRisk(ProportionalAmountType.Equity, RiskPerTradePercent, stopLossPips, RoundingMode.Down);
        volume = Symbol.NormalizeVolumeInUnits(Math.Min(volume, 1000000), RoundingMode.Down);
        if (!IsPositiveFinite(volume) || volume < Symbol.VolumeInUnitsMin || volume > Symbol.VolumeInUnitsMax)
        {
            Print("信号被拒绝，交易量不合法。SignalId={0}, Volume={1}", signal.SignalId, volume);
            return;
        }
        var riskBudget = Account.Equity * RiskPerTradePercent / 100.0;
        var amountRisked = Symbol.AmountRisked(volume, stopLossPips);
        if (!IsPositiveFinite(amountRisked) || amountRisked > riskBudget * 1.01)
        {
            Print("信号被拒绝，实际风险超过预算。SignalId={0}, Risked={1}, Budget={2}", signal.SignalId, amountRisked, riskBudget);
            return;
        }
        var estimatedMargin = Symbol.GetEstimatedMargin(tradeType, volume);
        var totalMargin = Account.Margin + estimatedMargin;
        var postTradeMarginLevel = totalMargin > 0 ? Account.Equity / totalMargin * 100.0 : 0;
        if (!IsPositiveFinite(estimatedMargin) || postTradeMarginLevel < MinimumMarginLevelPercent)
        {
            Print("信号被拒绝，预计保证金水平不足。SignalId={0}, MarginLevel={1}", signal.SignalId, postTradeMarginLevel);
            return;
        }

        var result = ExecuteMarketOrder(tradeType, SymbolName, volume, Label, stopLossPips, null);
        if (!HandleTradeResult(result, "开仓", signal.SignalId)) return;
        if (result.Position is null || result.Position.StopLoss is null)
        {
            Print("严重错误：开仓结果缺少硬止损，立即尝试平仓。SignalId={0}", signal.SignalId);
            if (result.Position is not null) HandleTradeResult(ClosePosition(result.Position), "关闭无止损新仓", signal.SignalId);
            _runtimeState = ExperimentalRuntimeState.ProtectionLocked;
            return;
        }
        _runtimeState = ExperimentalRuntimeState.PositionOpen;
        Print("实验订单成功。SignalId={0}, PositionId={1}, Type={2}, Volume={3}, StopPips={4}, Risked={5}", signal.SignalId, result.Position.Id, tradeType, volume, stopLossPips, amountRisked);
    }

    /// <summary>
    /// 检查是否允许处理新的开仓意图：运行状态、执行锁、仓位冲突、连亏、日亏与点差逐项校验。
    /// </summary>
    /// <param name="reason">拒绝时返回首个风控原因。</param>
    /// <returns>全部账户与运行保护均通过时返回 true。</returns>
    private bool CanOpenNewPosition(out string reason)
    {
        if (_runtimeState != ExperimentalRuntimeState.Ready) { reason = "RuntimeState"; return false; }
        if (_executionLocked) { reason = "ExecutionLocked"; return false; }
        if (Positions.FindAll(Label, SymbolName).Length > 0) { reason = "PositionExists"; return false; }
        if (PendingOrders.Any(order => order.Label == Label && order.SymbolName == SymbolName)) { reason = "PendingOrderConflict"; return false; }
        if (_consecutiveLosses >= MaximumConsecutiveLosses) { reason = "ConsecutiveLossLocked"; return false; }
        var dailyLossPercent = _dayStartEquity > 0 ? Math.Max(0, _dayStartEquity - Account.Equity) / _dayStartEquity * 100.0 : 100;
        if (dailyLossPercent >= DailyLossLimitPercent) { reason = "DailyLossLocked"; return false; }
        var spreadPips = (Symbol.Ask - Symbol.Bid) / Symbol.PipSize;
        if (!IsPositiveFinite(spreadPips) || spreadPips > MaximumSpreadPips) { reason = "SpreadExceeded"; return false; }
        reason = "Allowed";
        return true;
    }

    /// <summary>
    /// 根据 EMA 与最大持仓 Bars 管理唯一策略仓位，并检查所有平仓结果；
    /// 多仓或无止损冲突时进入保护锁定。
    /// </summary>
    /// <param name="mappedBars">用于退出计算的已收盘 Core Bars。</param>
    private void ManageOpenPosition(IReadOnlyList<MarketBar> mappedBars)
    {
        var positions = Positions.FindAll(Label, SymbolName);
        if (positions.Length == 0) { _runtimeState = ExperimentalRuntimeState.Ready; return; }
        if (positions.Length != 1) { _runtimeState = ExperimentalRuntimeState.ProtectionLocked; Print("持仓管理发现多仓冲突。Count={0}", positions.Length); return; }
        var position = positions[0];
        if (position.StopLoss is null) { HandleTradeResult(ClosePosition(position), "关闭无止损仓位", "position-management"); _runtimeState = ExperimentalRuntimeState.ProtectionLocked; return; }
        var entryIndex = FindEntryBarIndex(mappedBars, position.EntryTime);
        if (entryIndex < 0) { HandleTradeResult(ClosePosition(position), "关闭超出重放窗口仓位", "position-management"); return; }
        var ema = EmaCalculator.Calculate(mappedBars, ExitEmaPeriod);
        var direction = position.TradeType == TradeType.Buy ? TrendDirection.DowntrendForLong : TrendDirection.UptrendForShort;
        var decision = ExitRuleEvaluator.Evaluate(direction, mappedBars, ema, entryIndex, mappedBars.Count - 1, MaximumHoldingBars, requireNextBar: false);
        if (!decision.ShouldExit) return;
        if (HandleTradeResult(ClosePosition(position), "规则平仓:" + decision.Reason, "position-management")) _runtimeState = ExperimentalRuntimeState.Ready;
    }

    /// <summary>
    /// 定位平台仓位开仓时间在当前 Core 重放窗口中的首个 Bar 索引，用于退出计算对齐。
    /// </summary>
    /// <param name="bars">按 UTC 升序排列的 Core Bars。</param>
    /// <param name="entryTime">平台仓位开仓时间。</param>
    /// <returns>包含或紧随开仓时间的 Bar 索引；窗口不包含开仓时间时返回 -1。</returns>
    private static int FindEntryBarIndex(IReadOnlyList<MarketBar> bars, DateTime entryTime)
    {
        var utcEntry = entryTime.Kind == DateTimeKind.Utc ? entryTime : entryTime.ToUniversalTime();
        if (bars.Count == 0 || utcEntry < bars[0].OpenTimeUtc) return -1;
        for (var index = bars.Count - 1; index >= 0; index--) if (bars[index].OpenTimeUtc <= utcEntry) return index;
        return -1;
    }

    /// <summary>
    /// 记录交易结果并维护连续执行失败保护；成功后清零失败计数，连续失败达到阈值时锁定新开仓。
    /// </summary>
    /// <param name="result">cTrader 交易操作结果。</param>
    /// <param name="operation">用于审计日志的操作名称。</param>
    /// <param name="signalId">关联 Signal ID 或恢复标识。</param>
    /// <returns>交易操作成功时返回 true。</returns>
    private bool HandleTradeResult(TradeResult result, string operation, string signalId)
    {
        if (result is not null && result.IsSuccessful)
        {
            _executionFailures = 0;
            Print("交易操作成功。UTC={0:O}, Operation={1}, SignalId={2}", Server.Time, operation, signalId);
            return true;
        }
        _executionFailures++;
        Print("交易操作失败。UTC={0:O}, Operation={1}, SignalId={2}, Error={3}, Failures={4}", Server.Time, operation, signalId, result?.Error, _executionFailures);
        if (_executionFailures >= 3) _executionLocked = true;
        return false;
    }

    /// <summary>
    /// 处理匹配策略仓位的关闭事件并更新 UTC 日内连续亏损计数；保护锁定时不改变状态。
    /// </summary>
    /// <param name="args">cTrader 仓位关闭事件参数。</param>
    private void OnPositionClosed(PositionClosedEventArgs args)
    {
        var position = args.Position;
        if (position.Label != Label || position.SymbolName != SymbolName) return;
        RefreshDailyState();
        if (position.NetProfit < 0) _consecutiveLosses++;
        else if (position.NetProfit > 0) _consecutiveLosses = 0;
        if (_runtimeState != ExperimentalRuntimeState.ProtectionLocked) _runtimeState = ExperimentalRuntimeState.Ready;
        Print("策略仓位已关闭。PositionId={0}, NetProfit={1}, ConsecutiveLosses={2}", position.Id, position.NetProfit, _consecutiveLosses);
    }

    /// <summary>
    /// 在新的 UTC 日期重置日初权益、连续亏损和进程内执行错误锁。
    /// </summary>
    private void RefreshDailyState()
    {
        var currentDay = Server.Time.Date;
        if (currentDay == _utcDay) return;
        _utcDay = currentDay;
        _dayStartEquity = Account.Equity;
        _consecutiveLosses = 0;
        _executionFailures = 0;
        _executionLocked = false;
        Print("UTC 日内风控已重置。Day={0:yyyy-MM-dd}, Equity={1}", _utcDay, _dayStartEquity);
    }

    /// <summary>
    /// 检查当前 cTrader 品种是否提供风险计算所需的基础交易属性。
    /// </summary>
    /// <returns>Pip 大小、最小交易量和交易量步进均为正且有限时返回 true。</returns>
    private bool HasTradableSymbolCapabilities()
    {
        return IsPositiveFinite(Symbol.PipSize)
            && IsPositiveFinite(Symbol.VolumeInUnitsMin)
            && IsPositiveFinite(Symbol.VolumeInUnitsStep);
    }

    /// <summary>
    /// 判断数值是否为可用于交易计算的正有限值。
    /// </summary>
    /// <param name="value">待检查数值。</param>
    /// <returns>数值大于零且不是 NaN 或无穷时返回 true。</returns>
    private static bool IsPositiveFinite(double value)
    {
        return value > 0 && !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>
    /// 记录启动失败原因并停止 cBot，确保启动失败阶段不会产生交易。
    /// </summary>
    /// <param name="reason">停止实例的可审计原因。</param>
    private void StopWithReason(string reason)
    {
        Print("Sto Victory 实验实例停止且不会交易。原因: {0}", reason);
        Stop();
    }
}
