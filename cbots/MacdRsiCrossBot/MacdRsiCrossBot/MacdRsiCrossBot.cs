using System;
using System.Globalization;
using cAlgo.API;
using cAlgo.API.Indicators;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// RSI 超卖/超买 + 自定义周期 MACD 金叉/死叉交易 cBot（移植自 MQL5 MacdRsiDivergenceAlgo.mq5）。
    /// 支持在 cTrader Desktop、cTrader Cloud 及无头 Linux Docker（ghcr.io/spotware/ctrader-console）中运行。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public sealed class MacdRsiCrossBot : Robot
    {
        /// <summary>连续下单失败触发新开仓锁定的次数上限（单位：次）。</summary>
        private const int MaxConsecutiveExecutionFailures = 3;

        /// <summary>默认策略持仓隔离标签。</summary>
        private const string DefaultBotLabel = "EAHubs.MacdRsiCrossBot.v1";

        private MacdRsiCrossSettings _settings = null!;
        private MacdRsiCrossEngine _engine = null!;
        private TimeFrame _resolvedMacdTimeFrame = null!;
        private Bars _macdBars = null!;
        private RelativeStrengthIndex _rsi = null!;
        private MacdCrossOver _macd = null!;
        private AverageTrueRange? _atr;
        private bool _isInitialized;
        private bool _executionLocked;
        private int _consecutiveFailures;

        /// <summary>RSI 指标计算周期，单位为图表 K 线根数，必须大于 0。</summary>
        [Parameter("RSI 周期(根)", DefaultValue = 14, MinValue = 1, Group = "RSI 参数")]
        public int RsiPeriod { get; set; }

        /// <summary>RSI 指标使用的 K 线价格口径（Close/Open/High/Low/Median/Typical/Weighted）。</summary>
        [Parameter("RSI 计算价格", DefaultValue = AppliedPriceMode.Close, Group = "RSI 参数")]
        public AppliedPriceMode RsiAppliedPrice { get; set; }

        /// <summary>RSI 超卖阈值，必须满足 0 &lt; 超卖阈值 &lt; 超买阈值 &lt; 100。</summary>
        [Parameter("RSI 超卖阈值", DefaultValue = 30.0, MinValue = 0.1, MaxValue = 99.8, Step = 0.5, Group = "RSI 参数")]
        public double OversoldLevel { get; set; }

        /// <summary>RSI 超买阈值，必须满足 0 &lt; 超卖阈值 &lt; 超买阈值 &lt; 100。</summary>
        [Parameter("RSI 超买阈值", DefaultValue = 70.0, MinValue = 0.2, MaxValue = 99.9, Step = 0.5, Group = "RSI 参数")]
        public double OverboughtLevel { get; set; }

        /// <summary>是否使用自定义 MACD 时间周期；关闭时自动跟随当前图表或 CLI PERIOD 周期。</summary>
        [Parameter("启用自定义MACD周期", DefaultValue = true, Group = "MACD 参数")]
        public bool UseCustomMacdTimeFrame { get; set; }

        /// <summary>MACD 应用时间周期，仅当“启用自定义MACD周期”为 true 时生效（默认半小时周期）。</summary>
        [Parameter("MACD 应用时间周期", DefaultValue = "Minute30", Group = "MACD 参数")]
        public TimeFrame MacdTimeFrame { get; set; } = null!;

        /// <summary>MACD 快线 EMA 周期（单位：根），必须大于 0 且小于慢线周期。</summary>
        [Parameter("MACD 快线周期(根)", DefaultValue = 12, MinValue = 1, Group = "MACD 参数")]
        public int MacdFastPeriod { get; set; }

        /// <summary>MACD 慢线 EMA 周期（单位：根），必须大于快线周期。</summary>
        [Parameter("MACD 慢线周期(根)", DefaultValue = 26, MinValue = 2, Group = "MACD 参数")]
        public int MacdSlowPeriod { get; set; }

        /// <summary>MACD 信号线周期（单位：根），必须大于 0。</summary>
        [Parameter("MACD 信号线周期(根)", DefaultValue = 9, MinValue = 1, Group = "MACD 参数")]
        public int MacdSignalPeriod { get; set; }

        /// <summary>MACD 指标使用的 K 线价格口径。</summary>
        [Parameter("MACD 计算价格", DefaultValue = AppliedPriceMode.Close, Group = "MACD 参数")]
        public AppliedPriceMode MacdAppliedPrice { get; set; }

        /// <summary>是否允许发送实际市价单；默认关闭以便先在模拟或容器日志中核验信号。</summary>
        [Parameter("启用实际下单", DefaultValue = false, Group = "交易与风控")]
        public bool EnableTrading { get; set; }

        /// <summary>每次开仓交易手数（单位：手），下单前会按品种规则标准化。</summary>
        [Parameter("每次交易手数(手)", DefaultValue = 0.10, MinValue = 0.01, Step = 0.01, Group = "交易与风控")]
        public double LotSize { get; set; }

        /// <summary>市价单允许的最大滑点范围（单位：pip）；设为 0 时使用不限滑点的普通市价单。</summary>
        [Parameter("最大允许滑点(pip)", DefaultValue = 2.0, MinValue = 0.0, Step = 0.1, Group = "交易与风控")]
        public double MaxSlippagePips { get; set; }

        /// <summary>开仓前允许的最大点差上限（单位：pip）；设为 0 时关闭点差过滤。</summary>
        [Parameter("最大允许点差(pip)", DefaultValue = 5.0, MinValue = 0.0, Step = 0.1, Group = "交易与风控")]
        public double MaxSpreadPips { get; set; }

        /// <summary>本策略在同一品种上允许同时持有的最大持仓笔数（单位：笔）。</summary>
        [Parameter("最大同时持仓数(笔)", DefaultValue = 1, MinValue = 1, MaxValue = 10, Group = "交易与风控")]
        public int MaxPositions { get; set; }

        /// <summary>本策略专用持仓标签，用于严格隔离人工或其他 cBot 仓位。</summary>
        [Parameter("策略持仓标签", DefaultValue = DefaultBotLabel, Group = "交易与风控")]
        public string BotLabel { get; set; } = DefaultBotLabel;

        /// <summary>是否启用基于已收盘 ATR 的初始止损；开启实际下单时必须为 true。</summary>
        [Parameter("启用ATR止损", DefaultValue = true, Group = "ATR 止盈止损")]
        public bool UseAtrStopLoss { get; set; }

        /// <summary>初始止损距离对应的 ATR 倍数（单位：ATR 倍数）。</summary>
        [Parameter("止损距离(ATR倍数)", DefaultValue = 1.5, MinValue = 0.1, Step = 0.1, Group = "ATR 止盈止损")]
        public double AtrStopMultiplier { get; set; }

        /// <summary>是否启用基于已收盘 ATR 的初始止盈。</summary>
        [Parameter("启用ATR止盈", DefaultValue = true, Group = "ATR 止盈止损")]
        public bool UseAtrTakeProfit { get; set; }

        /// <summary>初始止盈距离对应的 ATR 倍数（单位：ATR 倍数）。</summary>
        [Parameter("止盈距离(ATR倍数)", DefaultValue = 3.0, MinValue = 0.1, Step = 0.1, Group = "ATR 止盈止损")]
        public double AtrTakeProfitMultiplier { get; set; }

        /// <summary>ATR 计算周期（单位：图表 K 线根数）。</summary>
        [Parameter("ATR 计算周期(根)", DefaultValue = 14, MinValue = 1, Group = "ATR 止盈止损")]
        public int AtrPeriod { get; set; }

        /// <summary>是否启用三档每手金额分档移动止损（仅向盈利方向推进，不回退）。</summary>
        [Parameter("启用分档移动止损", DefaultValue = false, Group = "分档移动止损")]
        public bool UseTrailingStop { get; set; }

        /// <summary>第一档移动止损触发盈利金额（单位：账户货币/手）。</summary>
        [Parameter("第一档触发金额(每手账户货币)", DefaultValue = 100.0, MinValue = 0.0, Step = 10.0, Group = "分档移动止损")]
        public double TrailTrigger1 { get; set; }

        /// <summary>第一档移动止损锁定利润金额（单位：账户货币/手）。</summary>
        [Parameter("第一档锁利金额(每手账户货币)", DefaultValue = 10.0, MinValue = 0.0, Step = 5.0, Group = "分档移动止损")]
        public double TrailLock1 { get; set; }

        /// <summary>第二档移动止损触发盈利金额（单位：账户货币/手）。</summary>
        [Parameter("第二档触发金额(每手账户货币)", DefaultValue = 150.0, MinValue = 0.0, Step = 10.0, Group = "分档移动止损")]
        public double TrailTrigger2 { get; set; }

        /// <summary>第二档移动止损锁定利润金额（单位：账户货币/手）。</summary>
        [Parameter("第二档锁利金额(每手账户货币)", DefaultValue = 50.0, MinValue = 0.0, Step = 5.0, Group = "分档移动止损")]
        public double TrailLock2 { get; set; }

        /// <summary>第三档移动止损触发盈利金额（单位：账户货币/手）。</summary>
        [Parameter("第三档触发金额(每手账户货币)", DefaultValue = 200.0, MinValue = 0.0, Step = 10.0, Group = "分档移动止损")]
        public double TrailTrigger3 { get; set; }

        /// <summary>第三档移动止损锁定利润金额（单位：账户货币/手）。</summary>
        [Parameter("第三档锁利金额(每手账户货币)", DefaultValue = 60.0, MinValue = 0.0, Step = 5.0, Group = "分档移动止损")]
        public double TrailLock3 { get; set; }

        /// <summary>
        /// 校验全部参数、初始化图表周期 RSI/ATR 与指定周期 MACD 指标，并输出启动配置摘要。
        /// 任一参数非法或跨周期序列不可用时立即停止实例，避免带病运行。
        /// </summary>
        protected override void OnStart()
        {
            _settings = BuildSettings();
            if (!_settings.Validate(out var validationError))
            {
                Print("初始化中止：{0}", validationError);
                Stop();
                return;
            }

            _resolvedMacdTimeFrame = ResolveMacdTimeFrame();
            _macdBars = _resolvedMacdTimeFrame == TimeFrame
                ? Bars
                : MarketData.GetBars(_resolvedMacdTimeFrame);

            if (_macdBars == null)
            {
                Print("初始化中止：无法加载 MACD 周期 {0} 的历史 K 线序列。", _resolvedMacdTimeFrame.Name);
                Stop();
                return;
            }

            WarmupMacdBarsIfNeeded();

            var rsiSource = SelectPriceSeries(Bars, RsiAppliedPrice);
            var macdSource = SelectPriceSeries(_macdBars, MacdAppliedPrice);

            _rsi = Indicators.RelativeStrengthIndex(rsiSource, _settings.RsiPeriod);
            // 注意：cTrader MacdCrossOver 签名顺序为 (source, longCycle=慢线, shortCycle=快线, signalPeriods)
            _macd = Indicators.MacdCrossOver(macdSource, _settings.MacdSlowPeriod, _settings.MacdFastPeriod, _settings.MacdSignalPeriod);
            _atr = (_settings.UseAtrStopLoss || _settings.UseAtrTakeProfit)
                ? Indicators.AverageTrueRange(Bars, _settings.AtrPeriod, MovingAverageType.Simple)
                : null;

            _engine = new MacdRsiCrossEngine(_settings.OversoldLevel, _settings.OverboughtLevel);
            _executionLocked = false;
            _consecutiveFailures = 0;
            _isInitialized = true;

            Print(
                "RSI+MACD cBot 启动完成：Label={0}，品种={1}，RSI({2},{3},{4})，MACD({5},{6},{7},{8},{9})，手数={10:F2}，滑点={11:F1}pip，最大点差={12:F1}pip，最大持仓={13}，实际下单={14}，ATR止损={15}({16:F2}x)，ATR止盈={17}({18:F2}x)，移动止损={19}。",
                _settings.Label,
                SymbolName,
                TimeFrame.Name,
                _settings.RsiPeriod,
                RsiAppliedPrice,
                _resolvedMacdTimeFrame.Name,
                _settings.MacdFastPeriod,
                _settings.MacdSlowPeriod,
                _settings.MacdSignalPeriod,
                MacdAppliedPrice,
                _settings.LotSize,
                _settings.MaxSlippagePips,
                _settings.MaxSpreadPips,
                _settings.MaxPositions,
                _settings.EnableTrading ? "开启" : "关闭(仅日志)",
                _settings.UseAtrStopLoss ? "开启" : "关闭",
                _settings.AtrStopMultiplier,
                _settings.UseAtrTakeProfit ? "开启" : "关闭",
                _settings.AtrTakeProfitMultiplier,
                _settings.UseTrailingStop ? "开启" : "关闭");
        }

        /// <summary>
        /// 在图表周期 K 线收盘时推进已收盘信号状态机。
        /// </summary>
        protected override void OnBarClosed()
        {
            if (!_isInitialized)
                return;

            EvaluateClosedBarsAndTrade();
        }

        /// <summary>
        /// 在每个报价 tick 检查跨周期 MACD 已收盘信号（确保小周期 MACD 及时触发）并推进分档移动止损。
        /// </summary>
        protected override void OnTick()
        {
            if (!_isInitialized)
                return;

            EvaluateClosedBarsAndTrade();

            if (_settings.UseTrailingStop)
                ManageTrailingStops();
        }

        /// <summary>
        /// 记录交易平台回调错误并在严重资金或账户异常时锁定新开仓，防止容器内持续重试。
        /// </summary>
        /// <param name="error">cTrader 返回的交易错误对象。</param>
        protected override void OnError(Error error)
        {
            Print("cTrader 交易错误：Code={0}", error.Code);
            if (error.Code == ErrorCode.NoMoney ||
                error.Code == ErrorCode.BadVolume ||
                error.Code == ErrorCode.TechnicalError)
            {
                _executionLocked = true;
                Print("风控保护已触发：因严重交易错误 {0} 锁定新开仓，请人工检查账户与参数后重启。", error.Code);
            }
        }

        /// <summary>
        /// 在实例停止时输出收尾运行摘要，便于容器日志排查。
        /// </summary>
        protected override void OnStop()
        {
            if (!_isInitialized)
            {
                Print("RSI+MACD cBot 已停止（未完成初始化）。");
                return;
            }

            var openCount = Positions.FindAll(_settings.Label, SymbolName).Length;
            Print(
                "RSI+MACD cBot 已停止：Label={0}，品种={1}，当前策略持仓数={2}，等待方向={3}，执行锁定={4}。",
                _settings.Label,
                SymbolName,
                openCount,
                _engine.PendingSignal,
                _executionLocked ? "是" : "否");
        }

        /// <summary>
        /// 将当前 cBot 参数属性组装为不可变核心配置对象。
        /// </summary>
        /// <returns>用于校验与运行的 <see cref="MacdRsiCrossSettings"/> 实例。</returns>
        private MacdRsiCrossSettings BuildSettings()
        {
            return new MacdRsiCrossSettings
            {
                RsiPeriod = RsiPeriod,
                OversoldLevel = OversoldLevel,
                OverboughtLevel = OverboughtLevel,
                MacdFastPeriod = MacdFastPeriod,
                MacdSlowPeriod = MacdSlowPeriod,
                MacdSignalPeriod = MacdSignalPeriod,
                LotSize = LotSize,
                MaxSlippagePips = MaxSlippagePips,
                MaxSpreadPips = MaxSpreadPips,
                MaxPositions = MaxPositions,
                EnableTrading = EnableTrading,
                UseAtrStopLoss = UseAtrStopLoss,
                AtrStopMultiplier = AtrStopMultiplier,
                UseAtrTakeProfit = UseAtrTakeProfit,
                AtrTakeProfitMultiplier = AtrTakeProfitMultiplier,
                AtrPeriod = AtrPeriod,
                UseTrailingStop = UseTrailingStop,
                TrailTrigger1 = TrailTrigger1,
                TrailLock1 = TrailLock1,
                TrailTrigger2 = TrailTrigger2,
                TrailLock2 = TrailLock2,
                TrailTrigger3 = TrailTrigger3,
                TrailLock3 = TrailLock3,
                Label = (BotLabel ?? string.Empty).Trim()
            };
        }

        /// <summary>
        /// 解析 MACD 实际应用时间周期：未启用自定义周期或参数为空时返回当前图表周期。
        /// </summary>
        /// <returns>生效的 cTrader <see cref="TimeFrame"/>。</returns>
        private TimeFrame ResolveMacdTimeFrame()
        {
            if (!UseCustomMacdTimeFrame || MacdTimeFrame == null)
                return TimeFrame;

            return MacdTimeFrame;
        }

        /// <summary>
        /// 当 MACD 使用独立时间周期且历史 K 线数量不足时，执行有上限的历史补拉以加速冷启动就绪。
        /// </summary>
        private void WarmupMacdBarsIfNeeded()
        {
            if (_macdBars == Bars)
                return;

            var minimumBars = _settings.MacdSlowPeriod + _settings.MacdSignalPeriod + 5;
            for (var attempt = 0; attempt < 2 && _macdBars.Count < minimumBars; attempt++)
            {
                var loaded = _macdBars.LoadMoreHistory();
                if (loaded <= 0)
                    break;
            }
        }

        /// <summary>
        /// 根据价格口径枚举从 K 线序列中选择对应的数据序列。
        /// </summary>
        /// <param name="bars">目标时间周期的 K 线序列。</param>
        /// <param name="priceMode">指标计算价格口径。</param>
        /// <returns>对应的 <see cref="DataSeries"/> 价格序列。</returns>
        private static DataSeries SelectPriceSeries(Bars bars, AppliedPriceMode priceMode)
        {
            switch (priceMode)
            {
                case AppliedPriceMode.Open:
                    return bars.OpenPrices;
                case AppliedPriceMode.High:
                    return bars.HighPrices;
                case AppliedPriceMode.Low:
                    return bars.LowPrices;
                case AppliedPriceMode.Median:
                    return bars.MedianPrices;
                case AppliedPriceMode.Typical:
                    return bars.TypicalPrices;
                case AppliedPriceMode.Weighted:
                    return bars.WeightedPrices;
                default:
                    return bars.ClosePrices;
            }
        }

        /// <summary>
        /// 读取图表周期已收盘 RSI 快照与 MACD 周期已收盘快照，推进状态机并在触发信号时执行入场检查。
        /// </summary>
        private void EvaluateClosedBarsAndTrade()
        {
            var rsiSnapshot = ReadClosedRsiSnapshot();
            var macdSnapshot = ReadClosedMacdSnapshot();

            var outcome = _engine.Evaluate(rsiSnapshot, macdSnapshot);

            if (outcome.RsiZoneChanged)
            {
                Print(
                    "RSI 区域变化：{0} -> {1}，RSI={2:F2}，K线={3}。",
                    FormatZoneName(outcome.PreviousRsiZone),
                    FormatZoneName(outcome.CurrentRsiZone),
                    outcome.RsiValue,
                    FormatUtcTime(outcome.RsiBarOpenTimeUtc));
            }

            if (outcome.NewlyArmedDirection == PendingSignalDirection.Long)
            {
                Print(
                    "RSI 出现超卖，等待后续 MACD({0}) 金叉。K线={1}，RSI={2:F2}。",
                    _resolvedMacdTimeFrame.Name,
                    FormatUtcTime(outcome.RsiBarOpenTimeUtc),
                    outcome.RsiValue);
            }
            else if (outcome.NewlyArmedDirection == PendingSignalDirection.Short)
            {
                Print(
                    "RSI 出现超买，等待后续 MACD({0}) 死叉。K线={1}，RSI={2:F2}。",
                    _resolvedMacdTimeFrame.Name,
                    FormatUtcTime(outcome.RsiBarOpenTimeUtc),
                    outcome.RsiValue);
            }

            if (outcome.Signal == EntrySignalType.Buy)
            {
                TryOpenPosition(TradeType.Buy, outcome.SignalBarOpenTimeUtc, outcome.RsiValue);
            }
            else if (outcome.Signal == EntrySignalType.Sell)
            {
                TryOpenPosition(TradeType.Sell, outcome.SignalBarOpenTimeUtc, outcome.RsiValue);
            }
        }

        /// <summary>
        /// 读取图表周期最近一根已收盘 K 线（Last(1)）的 RSI 快照。
        /// </summary>
        /// <returns>数据完整时返回有效快照，否则返回不可用快照。</returns>
        private ClosedRsiBarSnapshot ReadClosedRsiSnapshot()
        {
            if (Bars.Count < 2 || _rsi.Result.Count < 2)
                return ClosedRsiBarSnapshot.Unavailable;

            var barOpenUtc = Bars.OpenTimes.Last(1);
            var rsiValue = _rsi.Result.Last(1);
            if (barOpenUtc == DateTime.MinValue || double.IsNaN(rsiValue) || double.IsInfinity(rsiValue))
                return ClosedRsiBarSnapshot.Unavailable;

            var barCloseUtc = TimeFrameDuration.CalculateBarCloseTimeUtc(barOpenUtc, TimeFrame.Name);
            return new ClosedRsiBarSnapshot(true, barOpenUtc, barCloseUtc, rsiValue);
        }

        /// <summary>
        /// 读取 MACD 应用周期最近两根已收盘 K 线（Last(1) 与 Last(2)）的主线与信号线快照。
        /// </summary>
        /// <returns>数据完整时返回有效快照，否则返回不可用快照。</returns>
        private ClosedMacdBarSnapshot ReadClosedMacdSnapshot()
        {
            if (_macdBars.Count < 3 || _macd.MACD.Count < 3 || _macd.Signal.Count < 3)
                return ClosedMacdBarSnapshot.Unavailable;

            var barOpenUtc = _macdBars.OpenTimes.Last(1);
            var mainCurrent = _macd.MACD.Last(1);
            var mainPrevious = _macd.MACD.Last(2);
            var signalCurrent = _macd.Signal.Last(1);
            var signalPrevious = _macd.Signal.Last(2);

            if (barOpenUtc == DateTime.MinValue ||
                double.IsNaN(mainCurrent) || double.IsInfinity(mainCurrent) ||
                double.IsNaN(mainPrevious) || double.IsInfinity(mainPrevious) ||
                double.IsNaN(signalCurrent) || double.IsInfinity(signalCurrent) ||
                double.IsNaN(signalPrevious) || double.IsInfinity(signalPrevious))
            {
                return ClosedMacdBarSnapshot.Unavailable;
            }

            var barCloseUtc = TimeFrameDuration.CalculateBarCloseTimeUtc(barOpenUtc, _resolvedMacdTimeFrame.Name);
            return new ClosedMacdBarSnapshot(
                true,
                barOpenUtc,
                barCloseUtc,
                mainCurrent,
                mainPrevious,
                signalCurrent,
                signalPrevious);
        }

        /// <summary>
        /// 在完成交易开关、执行锁定、持仓上限、点差过滤、手数规范化与 ATR 保护计算后提交市价单。
        /// </summary>
        /// <param name="tradeType">开仓方向（Buy 或 Sell）。</param>
        /// <param name="signalBarOpenTimeUtc">触发 MACD 交叉的已收盘 K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">触发时最新已收盘图表 K 线的 RSI 数值。</param>
        private void TryOpenPosition(TradeType tradeType, DateTime signalBarOpenTimeUtc, double rsiValue)
        {
            var directionText = tradeType == TradeType.Buy ? "做多" : "做空";
            var crossText = tradeType == TradeType.Buy ? "金叉" : "死叉";

            if (!_settings.EnableTrading)
            {
                Print(
                    "出现{0}信号，但实际下单已关闭。MACD周期={1}，K线={2}，RSI={3:F2}。",
                    directionText,
                    _resolvedMacdTimeFrame.Name,
                    FormatUtcTime(signalBarOpenTimeUtc),
                    rsiValue);
                return;
            }

            if (_executionLocked)
            {
                Print(
                    "出现{0}信号，但执行保护已锁定新开仓，跳过下单。MACD周期={1}，K线={2}。",
                    directionText,
                    _resolvedMacdTimeFrame.Name,
                    FormatUtcTime(signalBarOpenTimeUtc));
                return;
            }

            var ownPositions = Positions.FindAll(_settings.Label, SymbolName);
            if (ownPositions.Length >= _settings.MaxPositions)
            {
                Print(
                    "出现{0}信号，但本策略已有 {1}/{2} 笔持仓，跳过下单。MACD周期={3}，K线={4}，RSI={5:F2}。",
                    directionText,
                    ownPositions.Length,
                    _settings.MaxPositions,
                    _resolvedMacdTimeFrame.Name,
                    FormatUtcTime(signalBarOpenTimeUtc),
                    rsiValue);
                return;
            }

            if (!IsSpreadAllowed(out var currentSpreadPips))
            {
                Print(
                    "出现{0}信号，但当前点差 {1:F2} pip 超过上限 {2:F2} pip，跳过下单。",
                    directionText,
                    currentSpreadPips,
                    _settings.MaxSpreadPips);
                return;
            }

            if (!TryNormalizeOrderVolume(out var volumeInUnits))
            {
                Print(
                    "MACD({0}) {1}{2}已取消：手数 {3:F2} 标准化后超出该品种允许范围。",
                    _resolvedMacdTimeFrame.Name,
                    crossText,
                    directionText,
                    _settings.LotSize);
                return;
            }

            if (!TryCalculateAtrProtection(out var protection))
            {
                Print(
                    "MACD({0}) {1}{2}已取消：无法读取有效已收盘 ATR 止盈止损。K线={3}，RSI={4:F2}。",
                    _resolvedMacdTimeFrame.Name,
                    crossText,
                    directionText,
                    FormatUtcTime(signalBarOpenTimeUtc),
                    rsiValue);
                return;
            }

            if (_settings.UseAtrStopLoss && !protection.StopLossPips.HasValue)
            {
                Print("MACD({0}) {1}{2}已取消：风控要求每笔订单必须带有效止损。", _resolvedMacdTimeFrame.Name, crossText, directionText);
                return;
            }

            var basePrice = tradeType == TradeType.Buy ? Symbol.Ask : Symbol.Bid;
            var result = _settings.MaxSlippagePips > 0.0
                ? ExecuteMarketRangeOrder(
                    tradeType,
                    SymbolName,
                    volumeInUnits,
                    _settings.MaxSlippagePips,
                    basePrice,
                    _settings.Label,
                    protection.StopLossPips,
                    protection.TakeProfitPips)
                : ExecuteMarketOrder(
                    tradeType,
                    SymbolName,
                    volumeInUnits,
                    _settings.Label,
                    protection.StopLossPips,
                    protection.TakeProfitPips);

            if (result.IsSuccessful && result.Position != null)
            {
                _consecutiveFailures = 0;
                Print(
                    "MACD({0}) {1}{2}成功：持仓ID={3}，成交价={4}，交易量={5:F0}，SL={6}，TP={7}，K线={8}，RSI={9:F2}。",
                    _resolvedMacdTimeFrame.Name,
                    crossText,
                    directionText,
                    result.Position.Id,
                    result.Position.EntryPrice.ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture),
                    result.Position.VolumeInUnits,
                    result.Position.StopLoss.HasValue ? result.Position.StopLoss.Value.ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture) : "无",
                    result.Position.TakeProfit.HasValue ? result.Position.TakeProfit.Value.ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture) : "无",
                    FormatUtcTime(signalBarOpenTimeUtc),
                    rsiValue);
                return;
            }

            _consecutiveFailures++;
            Print(
                "MACD({0}) {1}{2}失败：Error={3}（连续失败 {4}/{5} 次），K线={6}，RSI={7:F2}。",
                _resolvedMacdTimeFrame.Name,
                crossText,
                directionText,
                result.Error,
                _consecutiveFailures,
                MaxConsecutiveExecutionFailures,
                FormatUtcTime(signalBarOpenTimeUtc),
                rsiValue);

            if (_consecutiveFailures >= MaxConsecutiveExecutionFailures)
            {
                _executionLocked = true;
                Print("风控保护已触发：连续 {0} 次下单失败，已锁定新开仓，请人工排查后重启。", _consecutiveFailures);
            }
        }

        /// <summary>
        /// 检查当前品种点差是否满足最大点差风控上限。
        /// </summary>
        /// <param name="currentSpreadPips">输出当前实时点差（单位：pip）。</param>
        /// <returns>未启用点差过滤或当前点差不超过上限时返回 true。</returns>
        private bool IsSpreadAllowed(out double currentSpreadPips)
        {
            currentSpreadPips = Symbol.PipSize > 0.0
                ? (Symbol.Ask - Symbol.Bid) / Symbol.PipSize
                : double.PositiveInfinity;

            if (_settings.MaxSpreadPips <= 0.0)
                return true;

            return currentSpreadPips <= _settings.MaxSpreadPips;
        }

        /// <summary>
        /// 按品种步进与最小/最大限制将配置手数转换为合规的交易量（单位：Units）。
        /// </summary>
        /// <param name="volumeInUnits">输出标准化后的合法交易量（Units）。</param>
        /// <returns>标准化后处于品种允许区间内时返回 true，否则返回 false。</returns>
        private bool TryNormalizeOrderVolume(out double volumeInUnits)
        {
            var requestedUnits = Symbol.QuantityToVolumeInUnits(_settings.LotSize);
            volumeInUnits = Symbol.NormalizeVolumeInUnits(requestedUnits, RoundingMode.Down);
            return volumeInUnits >= Symbol.VolumeInUnitsMin &&
                   volumeInUnits <= Symbol.VolumeInUnitsMax &&
                   volumeInUnits > 0.0;
        }

        /// <summary>
        /// 读取图表周期上一根已收盘 K 线的 ATR 并换算为下单所需的相对止损/止盈 pip 距离。
        /// </summary>
        /// <param name="protection">输出计算得到的 ATR 保护参数。</param>
        /// <returns>计算成功时返回 true，数据未就绪或无效时返回 false。</returns>
        private bool TryCalculateAtrProtection(out AtrProtectionResult protection)
        {
            if (!_settings.UseAtrStopLoss && !_settings.UseAtrTakeProfit)
            {
                protection = new AtrProtectionResult(true, null, null);
                return true;
            }

            if (_atr == null || _atr.Result.Count < 2)
            {
                protection = AtrProtectionResult.Invalid;
                return false;
            }

            var atrValue = _atr.Result.Last(1);
            var spreadPrice = Symbol.Ask > Symbol.Bid ? Symbol.Ask - Symbol.Bid : 0.0;
            protection = ProtectionAndTrailingCalculator.CalculateAtrProtectionPips(
                _settings.UseAtrStopLoss,
                _settings.AtrStopMultiplier,
                _settings.UseAtrTakeProfit,
                _settings.AtrTakeProfitMultiplier,
                atrValue,
                spreadPrice,
                Symbol.TickSize,
                Symbol.PipSize);
            return protection.IsValid;
        }

        /// <summary>
        /// 遍历本策略在当前品种上的全部持仓，按三档每手账户货币毛利单向推进止损。
        /// </summary>
        private void ManageTrailingStops()
        {
            var bid = Symbol.Bid;
            var ask = Symbol.Ask;
            var tickSize = Symbol.TickSize;
            // cTrader 中 Symbol.TickValue 为 1 Unit 对应的 tick 价值，乘以 Symbol.LotSize 换算为 1 手价值以对齐 MQL5 口径
            var tickValuePerOneLot = Symbol.TickValue * Symbol.LotSize;
            if (bid <= 0.0 || ask <= 0.0 || tickSize <= 0.0 || tickValuePerOneLot <= 0.0)
                return;

            var ownPositions = Positions.FindAll(_settings.Label, SymbolName);
            for (var i = 0; i < ownPositions.Length; i++)
            {
                var position = ownPositions[i];
                var decision = ProtectionAndTrailingCalculator.EvaluateTieredTrailingStop(
                    position.TradeType == TradeType.Buy,
                    position.EntryPrice,
                    position.StopLoss,
                    bid,
                    ask,
                    tickSize,
                    tickValuePerOneLot,
                    Symbol.Digits,
                    _settings.TrailTrigger1,
                    _settings.TrailLock1,
                    _settings.TrailTrigger2,
                    _settings.TrailLock2,
                    _settings.TrailTrigger3,
                    _settings.TrailLock3);

                if (!decision.ShouldModify)
                    continue;

                var modifyResult = ModifyPosition(
                    position,
                    decision.TargetStopLossPrice,
                    position.TakeProfit,
                    ProtectionType.Absolute);

                if (modifyResult.IsSuccessful)
                {
                    Print(
                        "移动止损成功：持仓ID={0}，第{1}档，每手盈利={2:F2}，目标锁利={3:F2}，新止损={4}。",
                        position.Id,
                        decision.ReachedTier,
                        decision.ProfitPerLot,
                        decision.TargetLockPerLot,
                        decision.TargetStopLossPrice.ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture));
                }
                else
                {
                    Print(
                        "移动止损失败：持仓ID={0}，第{1}档，Error={2}，目标止损={3}。",
                        position.Id,
                        decision.ReachedTier,
                        modifyResult.Error,
                        decision.TargetStopLossPrice.ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture));
                }
            }
        }

        /// <summary>
        /// 将 RSI 区域枚举转换为中文日志文案。
        /// </summary>
        /// <param name="zone">待格式化的 RSI 区域枚举。</param>
        /// <returns>对应的中文区域名称。</returns>
        private static string FormatZoneName(RsiZone zone)
        {
            switch (zone)
            {
                case RsiZone.Oversold:
                    return "超卖";
                case RsiZone.Neutral:
                    return "中性";
                case RsiZone.Overbought:
                    return "超买";
                default:
                    return "未判断";
            }
        }

        /// <summary>
        /// 将 UTC 时间戳格式化为便于日志排查的标准时间字符串。
        /// </summary>
        /// <param name="timeUtc">待格式化的 UTC 时间。</param>
        /// <returns>格式为 yyyy-MM-dd HH:mm UTC 的文本。</returns>
        private static string FormatUtcTime(DateTime timeUtc)
        {
            return timeUtc == DateTime.MinValue
                ? "无"
                : timeUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
        }
    }
}
