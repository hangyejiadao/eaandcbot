using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.Robots.StochasticBollinger;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class StochasticBollingerScalper : Robot
    {
        private const string StrategyLabel = "EAHubs.StochasticBollingerScalper.v0.3.0";

        private BollingerBands _bollinger;
        private StochasticOscillator _stochastic;
        private AverageTrueRange _atr;
        private StrategyState _state;
        private SignalSnapshot _signal;
        private TradePlan _tradePlan;
        private string _lastConsumedSignalIdentity;
        private DateTime _tradingDayStart;
        private double _tradingDayStartEquity;
        private double _realizedLossToday;
        private int _consecutiveLosses;
        private int _entryBarIndex = -1;
        private int _cooldownUntilBarIndex = -1;
        private bool _exitPending;
        private bool _isStopping;
        private int _consecutiveTradeErrors;
        private HourlyMaAlignmentFilter _hourlyFilter;

        /// <summary>布林带计算周期。</summary>
        [Parameter("布林带周期", DefaultValue = 20, MinValue = 2, MaxValue = 500, Group = "指标参数")]
        public int BollingerPeriod { get; set; }

        /// <summary>布林带上下轨使用的标准差倍数。</summary>
        [Parameter("布林带标准差倍数", DefaultValue = 2.0, MinValue = 0.1, MaxValue = 10.0, Group = "指标参数")]
        public double BollingerStdDev { get; set; }

        /// <summary>随机震荡指标的 K 周期。</summary>
        [Parameter("随机指标K周期", DefaultValue = 14, MinValue = 1, MaxValue = 500, Group = "指标参数")]
        public int StochasticKPeriods { get; set; }

        /// <summary>随机震荡指标 K 线的平滑周期。</summary>
        [Parameter("随机指标K平滑周期", DefaultValue = 3, MinValue = 1, MaxValue = 100, Group = "指标参数")]
        public int StochasticKSlowing { get; set; }

        /// <summary>随机震荡指标的 D 周期。</summary>
        [Parameter("随机指标D周期", DefaultValue = 3, MinValue = 1, MaxValue = 100, Group = "指标参数")]
        public int StochasticDPeriods { get; set; }

        /// <summary>随机震荡指标的超卖阈值。</summary>
        [Parameter("超卖阈值", DefaultValue = 20.0, MinValue = 0.0, MaxValue = 99.0, Group = "指标参数")]
        public double Oversold { get; set; }

        /// <summary>随机震荡指标的超买阈值。</summary>
        [Parameter("超买阈值", DefaultValue = 80.0, MinValue = 1.0, MaxValue = 100.0, Group = "指标参数")]
        public double Overbought { get; set; }

        /// <summary>平均真实波幅指标的计算周期。</summary>
        [Parameter("ATR周期", DefaultValue = 14, MinValue = 1, MaxValue = 500, Group = "指标参数")]
        public int AtrPeriod { get; set; }

        /// <summary>随机交叉出现后等待中轨确认的最大 K 线数量。</summary>
        [Parameter("信号有效K线数", DefaultValue = 5, MinValue = 1, MaxValue = 100, Group = "信号参数")]
        public int SignalValidBars { get; set; }

        /// <summary>计算结构止损时回看的已收盘 K 线数量。</summary>
        [Parameter("结构止损回看K线数", DefaultValue = 5, MinValue = 1, MaxValue = 500, Group = "信号参数")]
        public int SwingLookback { get; set; }

        /// <summary>结构高低点外侧使用的 ATR 止损缓冲倍数。</summary>
        [Parameter("止损ATR缓冲倍数", DefaultValue = 0.05, MinValue = 0.0, MaxValue = 10.0, Group = "信号参数")]
        public double StopBufferAtr { get; set; }

        /// <summary>允许确认 K 线实体占 ATR 的最大倍数。</summary>
        [Parameter("确认K线最大ATR倍数", DefaultValue = 1.5, MinValue = 0.1, MaxValue = 100.0, Group = "信号参数")]
        public double MaxConfirmationBodyAtr { get; set; }

        /// <summary>单笔交易允许承担的账户权益风险百分比。</summary>
        [Parameter("单笔风险百分比", DefaultValue = 0.10, MinValue = 0.01, MaxValue = 5.0, Group = "风险控制")]
        public double RiskPerTradePercent { get; set; }

        /// <summary>达到后停止当日新开仓的亏损百分比上限。</summary>
        [Parameter("每日亏损上限百分比", DefaultValue = 0.50, MinValue = 0.01, MaxValue = 20.0, Group = "风险控制")]
        public double DailyLossLimitPercent { get; set; }

        /// <summary>达到后停止当日新开仓的连续亏损笔数。</summary>
        [Parameter("最大连续亏损笔数", DefaultValue = 2, MinValue = 1, MaxValue = 100, Group = "风险控制")]
        public int MaxConsecutiveLosses { get; set; }

        /// <summary>扣除估算成本后允许开仓的最低盈亏比。</summary>
        [Parameter("最低盈亏比", DefaultValue = 1.01, MinValue = 1.0, Group = "风险控制")]
        public double MinimumRewardRisk { get; set; }

        /// <summary>当前点差占固定止盈距离的最大百分比。</summary>
        [Parameter("点差占目标最大百分比", DefaultValue = 10.0, MinValue = 0.1, MaxValue = 100.0, Group = "风险控制")]
        public double MaxSpreadOfTargetPercent { get; set; }

        /// <summary>允许开仓的绝对最大点差，单位为 pip。</summary>
        [Parameter("最大点差(pip)", DefaultValue = 2.0, MinValue = 0.1, MaxValue = 1000.0, Group = "风险控制")]
        public double MaxSpreadPips { get; set; }

        /// <summary>用于净盈亏比计算的往返佣金和滑点估算值，单位为 pip。</summary>
        [Parameter("预估往返成本(pip)", DefaultValue = 0.2, MinValue = 0.0, MaxValue = 100.0, Group = "风险控制")]
        public double EstimatedRoundTurnCostPips { get; set; }

        /// <summary>已有保证金占用时允许开仓的最低保证金水平。</summary>
        [Parameter("最低保证金水平百分比", DefaultValue = 200.0, MinValue = 0.0, MaxValue = 100000.0, Group = "风险控制")]
        public double MinimumMarginLevelPercent { get; set; }

        /// <summary>新仓预计保证金占当前可用保证金的最大百分比。</summary>
        [Parameter("最大可用保证金占用百分比", DefaultValue = 20.0, MinValue = 0.1, MaxValue = 100.0, Group = "风险控制")]
        public double MaxFreeMarginUsagePercent { get; set; }

        /// <summary>触发保护模式前允许出现的连续交易错误次数。</summary>
        [Parameter("最大连续交易错误数", DefaultValue = 3, MinValue = 1, MaxValue = 100, Group = "运行保护")]
        public int MaxConsecutiveTradeErrors { get; set; }

        /// <summary>启用 1 小时均线排列过滤，多头排列只做多、空头排列只做空。</summary>
        [Parameter("启用1H均线过滤", DefaultValue = true, Group = "均线过滤")]
        public bool EnableHourlyMaFilter { get; set; }

        /// <summary>1 小时均线快线计算周期。</summary>
        [Parameter("1H快线周期", DefaultValue = 20, MinValue = 2, MaxValue = 500, Group = "均线过滤")]
        public int HourlyMaFastPeriod { get; set; }

        /// <summary>1 小时均线中线计算周期。</summary>
        [Parameter("1H中线周期", DefaultValue = 50, MinValue = 2, MaxValue = 500, Group = "均线过滤")]
        public int HourlyMaMidPeriod { get; set; }

        /// <summary>1 小时均线慢线计算周期。</summary>
        [Parameter("1H慢线周期", DefaultValue = 200, MinValue = 2, MaxValue = 500, Group = "均线过滤")]
        public int HourlyMaSlowPeriod { get; set; }

        /// <summary>1 小时均线计算方法。</summary>
        [Parameter("1H均线类型", DefaultValue = MovingAverageType.Exponential, Group = "均线过滤")]
        public MovingAverageType HourlyMaType { get; set; }

        /// <summary>相邻均线最小间距，单位为 pip。0 表示仅严格排序即可。</summary>
        [Parameter("1H最小排列间距(pip)", DefaultValue = 0.0, MinValue = 0.0, MaxValue = 100.0, Group = "均线过滤")]
        public double HourlyMaMinGapPips { get; set; }

        /// <summary>仓位允许持有的最大 K 线数量。</summary>
        [Parameter("最大持仓K线数", DefaultValue = 10, MinValue = 1, MaxValue = 1000, Group = "退出参数")]
        public int TimeExitBars { get; set; }

        /// <summary>初始化参数、指标、事件订阅、日内风险和已有仓位状态。</summary>
        protected override void OnStart()
        {
            if (!ValidateParameters())
            {
                Stop();
                return;
            }

            _bollinger = Indicators.BollingerBands(Bars.ClosePrices, BollingerPeriod, BollingerStdDev, MovingAverageType.Simple);
            _stochastic = Indicators.StochasticOscillator(StochasticKPeriods, StochasticKSlowing, StochasticDPeriods, MovingAverageType.Simple);
            _atr = Indicators.AverageTrueRange(AtrPeriod, MovingAverageType.WilderSmoothing);
            _state = StrategyState.Idle;

            if (EnableHourlyMaFilter)
            {
                var hourlyBars = MarketData.GetBars(TimeFrame.Hour, SymbolName);
                var fastMa = Indicators.MovingAverage(hourlyBars.ClosePrices, HourlyMaFastPeriod, HourlyMaType);
                var midMa = Indicators.MovingAverage(hourlyBars.ClosePrices, HourlyMaMidPeriod, HourlyMaType);
                var slowMa = Indicators.MovingAverage(hourlyBars.ClosePrices, HourlyMaSlowPeriod, HourlyMaType);
                _hourlyFilter = new HourlyMaAlignmentFilter(
                    hourlyBars, fastMa, midMa, slowMa,
                    HourlyMaMinGapPips * Symbol.PipSize,
                    SymbolName);
            }

            Positions.Opened += OnPositionOpened;
            Positions.Closed += OnPositionClosed;

            ResetTradingDayIfNeeded(Server.Time);
            RecoverPositionState();

            Print("{0} started. Symbol={1}, TimeFrame={2}, State={3}, Risk={4}%, DailyLoss={5}%, MaxSpread={6} pips, TradingHours=Unrestricted",
                StrategyLabel,
                SymbolName,
                TimeFrame,
                _state,
                RiskPerTradePercent,
                DailyLossLimitPercent,
                MaxSpreadPips);
        }

        /// <summary>在 K 线收盘后管理已有仓位并处理新的已收盘信号。</summary>
        protected override void OnBarClosed()
        {
            if (_isStopping)
                return;

            ResetTradingDayIfNeeded(Server.Time);

            var currentIndex = Bars.Count - 1;
            var previousIndex = currentIndex - 1;
            if (!HasWarmupData(currentIndex) || previousIndex < 0)
                return;

            ManageOpenPositionOnBar(currentIndex);
            if (FindStrategyPositions().Length > 0)
                return;

            if (_state == StrategyState.Protection)
                return;

            if (_state == StrategyState.Cooldown)
            {
                if (currentIndex <= _cooldownUntilBarIndex)
                    return;

                _state = StrategyState.Idle;
            }

            if (IsDailyRiskBlocked())
            {
                ClearPendingSignal("daily risk blocked");
                return;
            }

            var cross = SignalLogic.DetectStochasticCross(_stochastic, previousIndex, currentIndex, Oversold, Overbought);

            if (_state == StrategyState.Armed)
            {
                if (currentIndex > _signal.ExpiresAfterBarIndex)
                {
                    ClearPendingSignal("signal expired");
                }
                else if (cross != SignalDirection.None && cross != _signal.Direction)
                {
                    ClearPendingSignal("opposite stochastic cross");
                    return;
                }
                else if (IsTargetAlreadyReached(_signal.Direction, currentIndex))
                {
                    ClearPendingSignal("target band already reached");
                }
                else if (SignalLogic.IsMiddleBandConfirmed(_signal.Direction, Bars, _bollinger, previousIndex, currentIndex))
                {
                    if (EnableHourlyMaFilter && _hourlyFilter != null && !_hourlyFilter.IsDirectionAllowed(_signal.Direction))
                    {
                        ClearPendingSignal("1H MA alignment lost before confirmation");
                        return;
                    }

                    ConfirmAndExecute(currentIndex);
                    return;
                }
            }

            if (_state == StrategyState.Idle && cross != SignalDirection.None)
            {
                if (EnableHourlyMaFilter && _hourlyFilter != null && !_hourlyFilter.IsDirectionAllowed(cross))
                {
                    Print("1H MA alignment filtered {0} signal at bar {1}", cross, currentIndex);
                    return;
                }

                ArmSignal(cross, currentIndex);
            }
        }

        /// <summary>在实时报价到达时检查策略仓位是否缺失止损或止盈保护。</summary>
        protected override void OnTick()
        {
            if (_isStopping || _exitPending)
                return;

            var positions = FindStrategyPositions();
            if (positions.Length > 1)
            {
                EnterProtectionMode("multiple strategy positions detected on tick");
                return;
            }

            if (positions.Length != 1)
                return;

            var position = positions[0];
            if (position.StopLoss == null || position.TakeProfit == null)
                CloseStrategyPosition(position, "missing protection");
        }

        /// <summary>记录交易错误，并在连续错误达到上限时进入保护模式。</summary>
        /// <param name="error">cTrader 返回的交易错误。</param>
        protected override void OnError(Error error)
        {
            _consecutiveTradeErrors++;
            Print("{0} trade error: {1}. ConsecutiveTradeErrors={2}/{3}",
                StrategyLabel,
                error,
                _consecutiveTradeErrors,
                MaxConsecutiveTradeErrors);

            if (_consecutiveTradeErrors >= MaxConsecutiveTradeErrors)
                EnterProtectionMode("maximum consecutive trade errors reached");
        }

        /// <summary>取消事件订阅并输出 cBot 停止时的最终状态。</summary>
        protected override void OnStop()
        {
            _isStopping = true;
            Positions.Opened -= OnPositionOpened;
            Positions.Closed -= OnPositionClosed;
            Print("{0} stopped. State={1}", StrategyLabel, _state);
        }

        /// <summary>根据确认 K 线冻结结构止损和布林带外轨目标，然后尝试执行交易计划。</summary>
        /// <param name="confirmationIndex">中轨确认 K 线在当前 Bars 中的索引。</param>
        private void ConfirmAndExecute(int confirmationIndex)
        {
            var atr = _atr.Result[confirmationIndex];
            if (!SignalLogic.IsFinite(atr) || atr <= 0)
            {
                ClearPendingSignal("invalid ATR");
                return;
            }

            var body = Math.Abs(Bars.ClosePrices[confirmationIndex] - Bars.OpenPrices[confirmationIndex]);
            if (body > MaxConfirmationBodyAtr * atr)
            {
                ClearPendingSignal("confirmation candle too large");
                return;
            }

            var stop = CalculateStructureStop(_signal.Direction, confirmationIndex, atr);
            var target = _signal.Direction == SignalDirection.Long
                ? _bollinger.Top[confirmationIndex]
                : _bollinger.Bottom[confirmationIndex];

            if (!SignalLogic.IsFinite(stop) || !SignalLogic.IsFinite(target))
            {
                ClearPendingSignal("invalid stop or target");
                return;
            }

            _tradePlan = new TradePlan
            {
                Direction = _signal.Direction,
                ConfirmationBarTime = Bars.OpenTimes[confirmationIndex],
                StopLossPrice = stop,
                TakeProfitPrice = target,
                SignalIdentity = _signal.Identity
            };
            _state = StrategyState.Confirmed;

            ExecuteTradePlan();
        }

        /// <summary>执行成交前风控、提交市价单、校验实际成交并设置绝对保护价格。</summary>
        private void ExecuteTradePlan()
        {
            if (_tradePlan == null || FindStrategyPositions().Length > 0)
                return;

            if (EnableHourlyMaFilter && _hourlyFilter != null && !_hourlyFilter.IsDirectionAllowed(_tradePlan.Direction))
            {
                RejectTradePlan("1H MA alignment lost before execution");
                return;
            }

            var entryPrice = _tradePlan.Direction == SignalDirection.Long ? Symbol.Ask : Symbol.Bid;
            var stopPips = _tradePlan.Direction == SignalDirection.Long
                ? (entryPrice - _tradePlan.StopLossPrice) / Symbol.PipSize
                : (_tradePlan.StopLossPrice - entryPrice) / Symbol.PipSize;
            var targetPips = _tradePlan.Direction == SignalDirection.Long
                ? (_tradePlan.TakeProfitPrice - entryPrice) / Symbol.PipSize
                : (entryPrice - _tradePlan.TakeProfitPrice) / Symbol.PipSize;
            var spreadPips = (Symbol.Ask - Symbol.Bid) / Symbol.PipSize;
            var netRewardPips = targetPips - EstimatedRoundTurnCostPips;

            if (stopPips <= 0 || targetPips <= 0 || netRewardPips <= 0)
            {
                RejectTradePlan("invalid stop or target distance");
                return;
            }

            if (netRewardPips / stopPips < MinimumRewardRisk)
            {
                RejectTradePlan("reward/risk below minimum");
                return;
            }

            if (spreadPips > targetPips * MaxSpreadOfTargetPercent / 100.0)
            {
                RejectTradePlan("spread exceeds target ratio");
                return;
            }

            if (spreadPips > MaxSpreadPips)
            {
                RejectTradePlan("spread exceeds absolute limit");
                return;
            }

            var volume = RiskCalculator.CalculateVolumeInUnits(Symbol, Account.Equity, RiskPerTradePercent, stopPips);
            if (volume <= 0)
            {
                RejectTradePlan("calculated volume below minimum");
                return;
            }

            var estimatedRisk = RiskCalculator.EstimatedRiskAmount(Symbol, volume, stopPips);
            var allowedRisk = Account.Equity * RiskPerTradePercent / 100.0;
            if (estimatedRisk > allowedRisk + 0.01)
            {
                RejectTradePlan("normalized volume exceeds risk limit");
                return;
            }

            if (!HasSufficientMargin(_tradePlan.TradeType, volume))
            {
                RejectTradePlan("margin protection rejected trade");
                return;
            }

            var result = ExecuteMarketOrder(
                _tradePlan.TradeType,
                SymbolName,
                volume,
                StrategyLabel,
                stopPips,
                targetPips,
                _tradePlan.SignalIdentity);

            _lastConsumedSignalIdentity = _tradePlan.SignalIdentity;
            if (!result.IsSuccessful || result.Position == null)
            {
                Print("Entry rejected. Signal={0}, Error={1}", _tradePlan.SignalIdentity, result.Error);
                RejectTradePlan("trade result failed");
                return;
            }

            _consecutiveTradeErrors = 0;

            var actualStopPips = result.Position.TradeType == TradeType.Buy
                ? (result.Position.EntryPrice - _tradePlan.StopLossPrice) / Symbol.PipSize
                : (_tradePlan.StopLossPrice - result.Position.EntryPrice) / Symbol.PipSize;
            var actualTargetPips = result.Position.TradeType == TradeType.Buy
                ? (_tradePlan.TakeProfitPrice - result.Position.EntryPrice) / Symbol.PipSize
                : (result.Position.EntryPrice - _tradePlan.TakeProfitPrice) / Symbol.PipSize;
            var actualNetRewardPips = actualTargetPips - EstimatedRoundTurnCostPips;

            if (actualStopPips <= 0 || actualTargetPips <= 0 || actualNetRewardPips <= 0)
            {
                Print("Post-fill price validation failed. Position={0}, StopPips={1}, TargetPips={2}",
                    result.Position.Id,
                    actualStopPips,
                    actualTargetPips);
                CloseStrategyPosition(result.Position, "post-fill price validation failed");
                return;
            }

            var actualRisk = RiskCalculator.EstimatedRiskAmount(Symbol, result.Position.VolumeInUnits, actualStopPips);
            if (actualRisk > allowedRisk + 0.01 || actualNetRewardPips / actualStopPips < MinimumRewardRisk)
            {
                Print("Post-fill risk validation failed. Position={0}, Risk={1}, RewardRisk={2}",
                    result.Position.Id,
                    actualRisk,
                    actualNetRewardPips / actualStopPips);
                CloseStrategyPosition(result.Position, "post-fill validation failed");
                return;
            }

            var protectionResult = ModifyPosition(result.Position, _tradePlan.StopLossPrice, _tradePlan.TakeProfitPrice, ProtectionType.Absolute);
            if (!protectionResult.IsSuccessful)
            {
                Print("Protection adjustment failed. Position={0}, Error={1}", result.Position.Id, protectionResult.Error);
                CloseStrategyPosition(result.Position, "protection adjustment failed");
                return;
            }

            _consecutiveTradeErrors = 0;

            _entryBarIndex = Bars.Count - 1;
            _state = StrategyState.Open;
            Print("Opened {0}. Position={1}, Volume={2}, Stop={3}, Target={4}, Signal={5}",
                _tradePlan.TradeType,
                result.Position.Id,
                volume,
                _tradePlan.StopLossPrice,
                _tradePlan.TakeProfitPrice,
                _tradePlan.SignalIdentity);
        }

        /// <summary>按中轨失效和最大持仓时间规则管理当前策略仓位。</summary>
        /// <param name="currentIndex">最新已收盘 K 线索引。</param>
        private void ManageOpenPositionOnBar(int currentIndex)
        {
            var positions = FindStrategyPositions();
            if (positions.Length == 0)
                return;

            if (positions.Length > 1)
            {
                EnterProtectionMode("multiple strategy positions detected");
                return;
            }

            var position = positions[0];
            var middle = _bollinger.Main[currentIndex];
            var close = Bars.ClosePrices[currentIndex];

            if ((position.TradeType == TradeType.Buy && close < middle) ||
                (position.TradeType == TradeType.Sell && close > middle))
            {
                CloseStrategyPosition(position, "middle band invalidation");
                return;
            }

            if (_entryBarIndex >= 0 && currentIndex - _entryBarIndex >= TimeExitBars)
            {
                CloseStrategyPosition(position, "time exit");
                return;
            }

        }

        /// <summary>使用确认前的结构高低点和 ATR 缓冲计算止损价格。</summary>
        /// <param name="direction">信号方向。</param>
        /// <param name="confirmationIndex">确认 K 线索引。</param>
        /// <param name="atr">确认 K 线对应的 ATR 值。</param>
        /// <returns>绝对止损价格。</returns>
        private double CalculateStructureStop(SignalDirection direction, int confirmationIndex, double atr)
        {
            var firstIndex = Math.Max(0, confirmationIndex - SwingLookback);
            var extreme = direction == SignalDirection.Long ? double.MaxValue : double.MinValue;

            for (var index = firstIndex; index < confirmationIndex; index++)
            {
                if (direction == SignalDirection.Long)
                    extreme = Math.Min(extreme, Bars.LowPrices[index]);
                else
                    extreme = Math.Max(extreme, Bars.HighPrices[index]);
            }

            var buffer = StopBufferAtr * atr;
            return direction == SignalDirection.Long ? extreme - buffer : extreme + buffer;
        }

        /// <summary>创建带唯一标识和失效索引的等待确认信号。</summary>
        /// <param name="direction">随机指标交叉方向。</param>
        /// <param name="barIndex">交叉 K 线索引。</param>
        private void ArmSignal(SignalDirection direction, int barIndex)
        {
            var identity = string.Format("{0}|{1}|{2:O}|{3}", SymbolName, TimeFrame, Bars.OpenTimes[barIndex], direction);
            if (identity == _lastConsumedSignalIdentity)
                return;

            _signal = new SignalSnapshot
            {
                Direction = direction,
                SignalBarTime = Bars.OpenTimes[barIndex],
                SignalBarIndex = barIndex,
                ExpiresAfterBarIndex = barIndex + SignalValidBars,
                Identity = identity
            };
            _state = StrategyState.Armed;
            Print("Signal armed. Direction={0}, Identity={1}, ExpiresAtIndex={2}", direction, identity, _signal.ExpiresAfterBarIndex);
        }

        /// <summary>判断等待确认期间价格是否已经提前触及目标外轨。</summary>
        /// <param name="direction">等待确认的信号方向。</param>
        /// <param name="barIndex">当前已收盘 K 线索引。</param>
        /// <returns>已经触及目标外轨时返回 true。</returns>
        private bool IsTargetAlreadyReached(SignalDirection direction, int barIndex)
        {
            if (direction == SignalDirection.Long)
                return Bars.HighPrices[barIndex] >= _bollinger.Top[barIndex];

            return Bars.LowPrices[barIndex] <= _bollinger.Bottom[barIndex];
        }

        /// <summary>响应策略仓位开仓事件并同步持仓状态。</summary>
        /// <param name="args">仓位开仓事件参数。</param>
        private void OnPositionOpened(PositionOpenedEventArgs args)
        {
            if (!IsStrategyPosition(args.Position))
                return;

            _state = StrategyState.Open;
            _exitPending = false;
            if (_entryBarIndex < 0)
                _entryBarIndex = Bars.Count - 1;
        }

        /// <summary>响应策略仓位平仓事件并更新日内亏损、连续亏损和冷却状态。</summary>
        /// <param name="args">仓位平仓事件参数。</param>
        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            if (!IsStrategyPosition(args.Position))
                return;

            var remainInProtection = _state == StrategyState.Protection;
            _exitPending = false;
            if (args.Position.NetProfit < 0)
            {
                _realizedLossToday += -args.Position.NetProfit;
                _consecutiveLosses++;
            }
            else
            {
                _consecutiveLosses = 0;
            }

            _entryBarIndex = -1;
            _tradePlan = null;
            _signal = null;
            _cooldownUntilBarIndex = Bars.Count;
            if (!remainInProtection)
                _state = StrategyState.Cooldown;
            Print("Position closed. NetProfit={0}, ConsecutiveLosses={1}, RealizedLossToday={2}",
                args.Position.NetProfit,
                _consecutiveLosses,
                _realizedLossToday);
        }

        /// <summary>仅关闭与当前 Label 和品种匹配的策略仓位，并检查交易结果。</summary>
        /// <param name="position">需要关闭的策略仓位。</param>
        /// <param name="reason">写入日志的平仓原因。</param>
        private void CloseStrategyPosition(Position position, string reason)
        {
            if (_exitPending || position == null || !IsStrategyPosition(position))
                return;

            _exitPending = true;
            var result = ClosePosition(position);
            if (!result.IsSuccessful)
            {
                _exitPending = false;
                Print("Close failed. Position={0}, Reason={1}, Error={2}", position.Id, reason, result.Error);
                return;
            }

            _consecutiveTradeErrors = 0;

            Print("Close submitted. Position={0}, Reason={1}", position.Id, reason);
        }

        /// <summary>启动时恢复单一合法策略仓位，或对异常仓位状态启用保护模式。</summary>
        private void RecoverPositionState()
        {
            var positions = FindStrategyPositions();
            if (positions.Length == 0)
                return;

            var unprotectedPositions = positions.Where(position => position.StopLoss == null || position.TakeProfit == null).ToArray();
            if (unprotectedPositions.Length > 0)
            {
                EnterProtectionMode("unprotected strategy position detected on startup");
                CloseUnprotectedPositions(unprotectedPositions);
                return;
            }

            if (positions.Length > 1)
            {
                EnterProtectionMode("multiple strategy positions detected on startup");
                return;
            }

            _state = StrategyState.Open;
            _entryBarIndex = Bars.OpenTimes.GetIndexByTime(positions[0].EntryTime);
            if (_entryBarIndex < 0)
                _entryBarIndex = Bars.Count - 1;

            Print("Recovered position {0}. EntryBarIndex={1}", positions[0].Id, _entryBarIndex);
        }

        /// <summary>查找当前 Label 和当前品种下的全部策略仓位。</summary>
        /// <returns>匹配的策略仓位数组。</returns>
        private Position[] FindStrategyPositions()
        {
            return Positions.FindAll(StrategyLabel, SymbolName);
        }

        /// <summary>判断仓位是否属于当前策略实例的管理范围。</summary>
        /// <param name="position">待检查仓位。</param>
        /// <returns>Label 和品种均匹配时返回 true。</returns>
        private bool IsStrategyPosition(Position position)
        {
            return position != null && position.Label == StrategyLabel && position.SymbolName == SymbolName;
        }

        /// <summary>判断指标历史数据是否达到策略预热要求。</summary>
        /// <param name="currentIndex">最新已收盘 K 线索引。</param>
        /// <returns>达到预热数量时返回 true。</returns>
        private bool HasWarmupData(int currentIndex)
        {
            var required = Math.Max(Math.Max(BollingerPeriod, StochasticKPeriods + StochasticKSlowing + StochasticDPeriods), AtrPeriod) + 50;
            if (currentIndex < required)
                return false;

            if (EnableHourlyMaFilter && _hourlyFilter != null && !_hourlyFilter.HasWarmupData(HourlyMaSlowPeriod))
                return false;

            return true;
        }

        /// <summary>判断每日亏损或连续亏损限制是否已经禁止新开仓。</summary>
        /// <returns>禁止新开仓时返回 true。</returns>
        private bool IsDailyRiskBlocked()
        {
            var dailyLossLimit = _tradingDayStartEquity * DailyLossLimitPercent / 100.0;
            return _realizedLossToday >= dailyLossLimit || _consecutiveLosses >= MaxConsecutiveLosses;
        }

        /// <summary>在 UTC 自然日变化时重建当日风险统计。</summary>
        /// <param name="utcTime">当前 UTC 时间。</param>
        private void ResetTradingDayIfNeeded(DateTime utcTime)
        {
            var start = utcTime.Date;
            if (start == _tradingDayStart)
                return;

            _tradingDayStart = start;
            RebuildDailyRiskFromHistory();
            Print("Trading day reset. Start={0:O}, StartEquity={1}", _tradingDayStart, _tradingDayStartEquity);
        }

        /// <summary>清除等待或已确认信号并恢复空闲状态。</summary>
        /// <param name="reason">信号被清除的原因。</param>
        private void ClearPendingSignal(string reason)
        {
            if (_state == StrategyState.Armed || _state == StrategyState.Confirmed)
                Print("Pending signal cleared. Reason={0}", reason);

            _signal = null;
            _tradePlan = null;
            _state = StrategyState.Idle;
        }

        /// <summary>记录交易计划拒绝原因并清除计划状态。</summary>
        /// <param name="reason">交易计划被拒绝的原因。</param>
        private void RejectTradePlan(string reason)
        {
            Print("Trade plan rejected. Reason={0}, Signal={1}", reason, _tradePlan == null ? "none" : _tradePlan.SignalIdentity);
            _tradePlan = null;
            _signal = null;
            _state = StrategyState.Idle;
        }

        /// <summary>停止产生新订单，同时保留已有合法仓位的退出管理。</summary>
        /// <param name="reason">进入保护模式的原因。</param>
        private void EnterProtectionMode(string reason)
        {
            _state = StrategyState.Protection;
            _signal = null;
            _tradePlan = null;
            Print("Protection mode enabled. Reason={0}", reason);
        }

        /// <summary>从当前 Label 和品种的历史成交重建当日亏损及连续亏损统计。</summary>
        private void RebuildDailyRiskFromHistory()
        {
            var trades = History.FindAll(StrategyLabel, SymbolName)
                .Where(trade => trade.ClosingTime >= _tradingDayStart)
                .OrderBy(trade => trade.ClosingTime)
                .ToArray();

            _realizedLossToday = trades
                .Where(trade => trade.NetProfit < 0)
                .Sum(trade => -trade.NetProfit);

            _consecutiveLosses = 0;
            for (var index = trades.Length - 1; index >= 0; index--)
            {
                if (trades[index].NetProfit >= 0)
                    break;

                _consecutiveLosses++;
            }

            _tradingDayStartEquity = Account.Equity + _realizedLossToday;
            Print("Daily risk rebuilt. Trades={0}, RealizedLoss={1}, ConsecutiveLosses={2}",
                trades.Length,
                _realizedLossToday,
                _consecutiveLosses);
        }

        /// <summary>检查账户保证金水平和新仓预计保证金占用。</summary>
        /// <param name="tradeType">计划交易方向。</param>
        /// <param name="volume">计划交易量，单位为交易单位。</param>
        /// <returns>保证金条件满足时返回 true。</returns>
        private bool HasSufficientMargin(TradeType tradeType, double volume)
        {
            if (Account.MarginLevel.HasValue && Account.MarginLevel.Value < MinimumMarginLevelPercent)
            {
                Print("Margin level blocked entry. Current={0}%, Minimum={1}%", Account.MarginLevel.Value, MinimumMarginLevelPercent);
                return false;
            }

            var estimatedMargin = Symbol.GetEstimatedMargin(tradeType, volume);
            var allowedMargin = Account.FreeMargin * MaxFreeMarginUsagePercent / 100.0;
            if (estimatedMargin > allowedMargin)
            {
                Print("Estimated margin blocked entry. Required={0}, Allowed={1}, FreeMargin={2}", estimatedMargin, allowedMargin, Account.FreeMargin);
                return false;
            }

            return true;
        }

        /// <summary>紧急关闭属于本策略且缺失止损或止盈的异常仓位。</summary>
        /// <param name="positions">需要检查并关闭的异常仓位数组。</param>
        private void CloseUnprotectedPositions(Position[] positions)
        {
            foreach (var position in positions)
            {
                if (!IsStrategyPosition(position))
                    continue;

                var result = ClosePosition(position);
                if (!result.IsSuccessful)
                {
                    Print("Emergency close failed. Position={0}, Error={1}", position.Id, result.Error);
                    continue;
                }

                Print("Emergency close submitted for unprotected position {0}", position.Id);
            }
        }

        /// <summary>执行参数之间的交叉合法性校验。</summary>
        /// <returns>全部参数合法时返回 true。</returns>
        private bool ValidateParameters()
        {
            if (Oversold >= Overbought)
                return InvalidParameter("Oversold must be less than Overbought");
            if (RiskPerTradePercent > DailyLossLimitPercent)
                return InvalidParameter("RiskPerTradePercent must not exceed DailyLossLimitPercent");
            if (EnableHourlyMaFilter && HourlyMaMinGapPips < 0)
                return InvalidParameter("HourlyMaMinGapPips must not be negative");
            return true;
        }

        /// <summary>记录参数错误并向调用方返回失败结果。</summary>
        /// <param name="message">参数错误说明。</param>
        /// <returns>始终返回 false。</returns>
        private bool InvalidParameter(string message)
        {
            Print("Invalid parameter: {0}. cBot stopped.", message);
            return false;
        }
    }
}
