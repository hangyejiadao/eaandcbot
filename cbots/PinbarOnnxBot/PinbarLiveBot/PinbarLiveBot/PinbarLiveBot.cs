using System;
using System.Globalization;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;
using PinbarOnnxBot.Core.Backtesting;
using PinbarOnnxBot.Core.Domain;
using PinbarOnnxBot.Core.Live;
using PinbarOnnxBot.Core.Patterns;

namespace cAlgo.Robots
{
    /// <summary>默认禁单并带硬风控的 Pinbar LIVE1 工程原型。</summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class PinbarLiveBot : Robot
    {
        private const string LiveLabel = "EAHubs.Pinbar.Live.XAUUSD.H1.LIVE1";
        private const int AtrPeriod = 14;
        private const int MaximumHoldingBars = 12;
        private const int MaximumStrategyPositions = 1;
        private const int MaximumTradeErrors = 3;
        private const string StorageDateKey = "LIVE1UtcDate";
        private const string StorageEquityKey = "LIVE1DayStartEquity";
        private AverageTrueRange _atr;
        private bool _executionAuthorized;
        private bool _protectionMode;
        private bool _exitPending;
        private DateTime _tradingDayStart;
        private double _dayStartEquity;
        private double _realizedLossToday;
        private int _consecutiveLosses;
        private int _entryBarIndex = -1;
        private int _consecutiveTradeErrors;
        private string _lastSignalId = string.Empty;

        /// <summary>显式允许订单执行；默认 false 时只记录信号。</summary>
        [Parameter("启用订单执行", DefaultValue = false, Group = "实盘授权")]
        public bool EnableOrderExecution { get; set; }

        /// <summary>必须精确输入 LIVE1 No-Go 风险确认口令。</summary>
        [Parameter("实盘风险确认口令", DefaultValue = "", Group = "实盘授权")]
        public string LiveRiskAcknowledgement { get; set; }

        /// <summary>单笔交易允许承担的账户权益风险百分比。</summary>
        [Parameter("单笔风险百分比", DefaultValue = 0.10, MinValue = 0.01, MaxValue = 0.25, Group = "风险控制")]
        public double RiskPerTradePercent { get; set; }

        /// <summary>允许开仓的最大实时点差，单位为 pip。</summary>
        [Parameter("最大点差(pip)", DefaultValue = 5.0, MinValue = 0.1, MaxValue = 5.0, Group = "风险控制")]
        public double MaxSpreadPips { get; set; }

        /// <summary>达到后停止当日新开仓的已实现亏损百分比。</summary>
        [Parameter("日内已实现亏损上限百分比", DefaultValue = 1.0, MinValue = 0.1, MaxValue = 1.0, Group = "风险控制")]
        public double DailyRealizedLossLimitPercent { get; set; }

        /// <summary>达到后停止当日新开仓的账户权益亏损百分比。</summary>
        [Parameter("日内权益亏损上限百分比", DefaultValue = 1.5, MinValue = 0.1, MaxValue = 1.5, Group = "风险控制")]
        public double DailyEquityLossLimitPercent { get; set; }

        /// <summary>达到后停止当日新开仓的连续亏损笔数。</summary>
        [Parameter("最大连续亏损笔数", DefaultValue = 3, MinValue = 1, MaxValue = 3, Group = "风险控制")]
        public int MaxConsecutiveLosses { get; set; }

        /// <summary>已有保证金占用时允许开仓的最低保证金水平。</summary>
        [Parameter("最低保证金水平百分比", DefaultValue = 300.0, MinValue = 300.0, MaxValue = 1000.0, Group = "风险控制")]
        public double MinimumMarginLevelPercent { get; set; }

        /// <summary>新仓最多使用当前可用保证金的百分比。</summary>
        [Parameter("最大可用保证金占用百分比", DefaultValue = 10.0, MinValue = 1.0, MaxValue = 10.0, Group = "风险控制")]
        public double MaximumFreeMarginUsagePercent { get; set; }

        /// <summary>验证合同、初始化状态并恢复本策略仓位。</summary>
        protected override void OnStart()
        {
            if (!StrategyContract.IsSupportedRuntime(SymbolName, TimeFrame.ToString()) || !ValidateParameters())
            {
                Stop();
                return;
            }

            _executionAuthorized = PinbarLiveRiskGate.IsExecutionAuthorized(EnableOrderExecution, LiveRiskAcknowledgement);
            _atr = Indicators.AverageTrueRange(AtrPeriod, MovingAverageType.WilderSmoothing);
            Positions.Opened += OnPositionOpened;
            Positions.Closed += OnPositionClosed;
            ResetTradingDayIfNeeded(Server.Time);
            RecoverPositionState();

            Print("LIVE1 started. AccountIsLive={0}, ExecutionAuthorized={1}, Mode={2}, Risk={3}%, MaxSpread={4} pip. Historical strategy result is No-Go.",
                Account.IsLive,
                _executionAuthorized,
                RunningMode,
                RiskPerTradePercent,
                MaxSpreadPips);
            if (!_executionAuthorized)
                Print("LIVE1 dry-run lock active. No order create, modify, or close calls are reachable.");
        }

        /// <summary>管理本策略仓位、更新风控并处理一个已收盘 Pinbar。</summary>
        protected override void OnBarClosed()
        {
            if (_atr == null || Bars.Count < AtrPeriod + 2)
                return;

            ResetTradingDayIfNeeded(Server.Time);
            var currentIndex = Bars.Count - 1;
            if (_executionAuthorized)
                ManageOpenPosition(currentIndex);

            var signalAtr = _atr.Result[currentIndex];
            var detection = PinbarDetector.Detect(
                Bars.OpenPrices[currentIndex],
                Bars.HighPrices[currentIndex],
                Bars.LowPrices[currentIndex],
                Bars.ClosePrices[currentIndex],
                signalAtr);
            if (detection.Classification != PinbarClassification.Bullish
                && detection.Classification != PinbarClassification.Bearish)
                return;

            var signalId = PinbarDetector.BuildSignalId("XAUUSD", "H1", Bars.OpenTimes[currentIndex], detection.Classification);
            if (signalId == _lastSignalId)
                return;
            _lastSignalId = signalId;

            if (!_executionAuthorized)
            {
                Print("LIVE1 dry-run signal. Id={0}, Direction={1}.", signalId, detection.Classification);
                return;
            }

            TryOpenPosition(currentIndex, signalAtr, detection.Classification, signalId);
        }

        /// <summary>取消事件订阅并刷新本实例的本地风险状态。</summary>
        protected override void OnStop()
        {
            Positions.Opened -= OnPositionOpened;
            Positions.Closed -= OnPositionClosed;
            LocalStorage.Flush(LocalStorageScope.Instance);
            Print("LIVE1 stopped. ExecutionAuthorized={0}, ProtectionMode={1}.", _executionAuthorized, _protectionMode);
        }

        /// <summary>记录平台错误并在连续错误达到三次时进入保护模式。</summary>
        /// <param name="error">cTrader 返回的交易错误。</param>
        protected override void OnError(Error error)
        {
            _consecutiveTradeErrors++;
            Print("LIVE1 trade error. Count={0}, Error={1}.", _consecutiveTradeErrors, error);
            if (_consecutiveTradeErrors >= MaximumTradeErrors)
                EnterProtectionMode("maximum consecutive trade errors reached");
        }

        /// <summary>执行全部信号、账户和交易量门禁后提交一次带保护市价单。</summary>
        /// <param name="signalIndex">信号 K 线索引。</param>
        /// <param name="signalAtr">信号 K 线 Wilder ATR14。</param>
        /// <param name="direction">Pinbar 方向。</param>
        /// <param name="signalId">冻结格式信号 ID。</param>
        private void TryOpenPosition(int signalIndex, double signalAtr, PinbarClassification direction, string signalId)
        {
            if (_protectionMode || IsDailyRiskBlocked())
                return;

            var positions = FindStrategyPositions();
            if (positions.Length >= MaximumStrategyPositions)
            {
                if (positions.Length > MaximumStrategyPositions)
                    EnterProtectionMode("multiple strategy positions detected");
                return;
            }

            var spreadPips = (Symbol.Ask - Symbol.Bid) / Symbol.PipSize;
            if (!RuleBaselineRiskGate.IsSpreadAccepted(spreadPips, MaxSpreadPips))
                return;

            var tradeType = direction == PinbarClassification.Bullish ? TradeType.Buy : TradeType.Sell;
            var entryPrice = tradeType == TradeType.Buy ? Symbol.Ask : Symbol.Bid;
            RuleBaselineTradePlan plan;
            try
            {
                plan = RuleBaselineTradePlanCalculator.Calculate(
                    direction,
                    entryPrice,
                    Bars.HighPrices[signalIndex],
                    Bars.LowPrices[signalIndex],
                    signalAtr,
                    Symbol.PipSize);
            }
            catch (Exception exception)
            {
                Print("LIVE1 plan rejected. Signal={0}, Reason={1}.", signalId, exception.Message);
                return;
            }

            var riskAmount = Account.Equity * RiskPerTradePercent / 100.0;
            var volume = Symbol.VolumeForFixedRisk(riskAmount, plan.StopLossPips, RoundingMode.Down);
            if (!IsFinitePositive(volume))
                return;
            volume = Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
            var estimatedRisk = Symbol.AmountRisked(volume, plan.StopLossPips);
            var estimatedMargin = Symbol.GetEstimatedMargin(tradeType, volume);
            if (!RuleBaselineRiskGate.IsVolumeAccepted(
                    volume,
                    Symbol.VolumeInUnitsMin,
                    Symbol.VolumeInUnitsMax,
                    estimatedRisk,
                    riskAmount,
                    estimatedMargin,
                    Account.FreeMargin)
                || !PinbarLiveRiskGate.IsMarginAccepted(
                    Account.MarginLevel,
                    MinimumMarginLevelPercent,
                    estimatedMargin,
                    Account.FreeMargin,
                    MaximumFreeMarginUsagePercent))
                return;

            var result = ExecuteMarketOrder(
                tradeType,
                SymbolName,
                volume,
                LiveLabel,
                plan.StopLossPips,
                plan.TakeProfitPips,
                signalId);
            if (!result.IsSuccessful || result.Position == null)
            {
                _consecutiveTradeErrors++;
                Print("LIVE1 entry failed. Signal={0}, Error={1}.", signalId, result.Error);
                if (_consecutiveTradeErrors >= MaximumTradeErrors)
                    EnterProtectionMode("maximum consecutive entry failures reached");
                return;
            }

            _consecutiveTradeErrors = 0;
            _entryBarIndex = signalIndex;
            if (result.Position.StopLoss == null || result.Position.TakeProfit == null)
            {
                EnterProtectionMode("new position is missing server protection");
                CloseStrategyPosition(result.Position, "missing server protection");
            }
        }

        /// <summary>按冻结的 12 根完整 H1 K 线超时规则管理单一策略仓位。</summary>
        /// <param name="currentIndex">当前已收盘 K 线索引。</param>
        private void ManageOpenPosition(int currentIndex)
        {
            var positions = FindStrategyPositions();
            if (positions.Length == 0)
                return;
            if (positions.Length > MaximumStrategyPositions)
            {
                EnterProtectionMode("multiple strategy positions detected");
                return;
            }

            var position = positions[0];
            if (position.StopLoss == null || position.TakeProfit == null)
            {
                EnterProtectionMode("unprotected strategy position detected");
                CloseStrategyPosition(position, "unprotected strategy position");
                return;
            }

            if (RuleBaselineTradePlanCalculator.HasTimedOut(_entryBarIndex, currentIndex, MaximumHoldingBars))
                CloseStrategyPosition(position, "twelve-bar timeout");
        }

        /// <summary>仅关闭与 LIVE1 Label 和当前品种匹配的仓位。</summary>
        /// <param name="position">待关闭仓位。</param>
        /// <param name="reason">审计原因。</param>
        private void CloseStrategyPosition(Position position, string reason)
        {
            if (_exitPending || position == null || !IsStrategyPosition(position))
                return;

            _exitPending = true;
            var result = ClosePosition(position);
            if (!result.IsSuccessful)
            {
                _exitPending = false;
                _consecutiveTradeErrors++;
                Print("LIVE1 close failed. Position={0}, Reason={1}, Error={2}.", position.Id, reason, result.Error);
                return;
            }

            _consecutiveTradeErrors = 0;
            Print("LIVE1 close submitted. Position={0}, Reason={1}.", position.Id, reason);
        }

        /// <summary>恢复已有 LIVE1 仓位或进入保护模式。</summary>
        private void RecoverPositionState()
        {
            var positions = FindStrategyPositions();
            if (positions.Length > MaximumStrategyPositions)
            {
                EnterProtectionMode("multiple strategy positions detected on startup");
                return;
            }
            if (positions.Length == 0)
                return;

            _entryBarIndex = Bars.OpenTimes.GetIndexByTime(positions[0].EntryTime);
            if (_entryBarIndex < 0)
                _entryBarIndex = Bars.Count - 1;
            if (positions[0].StopLoss == null || positions[0].TakeProfit == null)
            {
                EnterProtectionMode("unprotected strategy position detected on startup");
                if (_executionAuthorized)
                    CloseStrategyPosition(positions[0], "startup unprotected position");
            }
        }

        /// <summary>在 UTC 日期变化时持久化并重建当日风险基准。</summary>
        /// <param name="utcTime">当前服务器 UTC 时间。</param>
        private void ResetTradingDayIfNeeded(DateTime utcTime)
        {
            var day = utcTime.Date;
            if (day == _tradingDayStart)
                return;

            _tradingDayStart = day;
            var trades = History.FindAll(LiveLabel, SymbolName)
                .Where(trade => trade.ClosingTime >= day)
                .OrderBy(trade => trade.ClosingTime)
                .ToArray();
            _realizedLossToday = trades.Where(trade => trade.NetProfit < 0).Sum(trade => -trade.NetProfit);
            _consecutiveLosses = 0;
            for (var index = trades.Length - 1; index >= 0 && trades[index].NetProfit < 0; index--)
                _consecutiveLosses++;

            var netToday = trades.Sum(trade => trade.NetProfit);
            var derivedStartEquity = Math.Max(Account.Equity, Account.Balance - netToday);
            var storedDay = LocalStorage.GetString(StorageDateKey, LocalStorageScope.Instance);
            var storedEquityText = LocalStorage.GetString(StorageEquityKey, LocalStorageScope.Instance);
            double storedEquity;
            if (storedDay == day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                && double.TryParse(storedEquityText, NumberStyles.Float, CultureInfo.InvariantCulture, out storedEquity)
                && storedEquity > 0)
                _dayStartEquity = Math.Max(storedEquity, derivedStartEquity);
            else
                _dayStartEquity = derivedStartEquity;

            LocalStorage.SetString(StorageDateKey, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), LocalStorageScope.Instance);
            LocalStorage.SetString(StorageEquityKey, _dayStartEquity.ToString("R", CultureInfo.InvariantCulture), LocalStorageScope.Instance);
            LocalStorage.Flush(LocalStorageScope.Instance);
            Print("LIVE1 daily risk rebuilt. Day={0:yyyy-MM-dd}, StartEquity={1}, RealizedLoss={2}, ConsecutiveLosses={3}.",
                day,
                _dayStartEquity,
                _realizedLossToday,
                _consecutiveLosses);
        }

        /// <summary>判断日内账户保护是否已经阻止新开仓。</summary>
        /// <returns>任一硬限制触发时返回 true。</returns>
        private bool IsDailyRiskBlocked()
        {
            return PinbarLiveRiskGate.IsDailyRiskBlocked(
                _dayStartEquity,
                Account.Equity,
                _realizedLossToday,
                DailyRealizedLossLimitPercent,
                DailyEquityLossLimitPercent,
                _consecutiveLosses,
                MaxConsecutiveLosses);
        }

        /// <summary>响应 LIVE1 仓位开仓并同步入场 K 线索引。</summary>
        /// <param name="args">平台仓位开仓事件。</param>
        private void OnPositionOpened(PositionOpenedEventArgs args)
        {
            if (IsStrategyPosition(args.Position) && _entryBarIndex < 0)
                _entryBarIndex = Bars.Count - 1;
        }

        /// <summary>响应 LIVE1 仓位平仓并更新日亏损和连续亏损。</summary>
        /// <param name="args">平台仓位关闭事件。</param>
        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            if (!IsStrategyPosition(args.Position))
                return;

            _exitPending = false;
            _entryBarIndex = -1;
            if (args.Position.NetProfit < 0)
            {
                _realizedLossToday += -args.Position.NetProfit;
                _consecutiveLosses++;
            }
            else
            {
                _consecutiveLosses = 0;
            }
        }

        /// <summary>查找当前 LIVE1 Label 和当前品种下的全部仓位。</summary>
        /// <returns>匹配的策略仓位数组。</returns>
        private Position[] FindStrategyPositions()
        {
            return Positions.FindAll(LiveLabel, SymbolName);
        }

        /// <summary>判断仓位是否属于 LIVE1 当前品种实例。</summary>
        /// <param name="position">待检查仓位。</param>
        /// <returns>Label 和品种都匹配时返回 true。</returns>
        private bool IsStrategyPosition(Position position)
        {
            return position != null && position.Label == LiveLabel && position.SymbolName == SymbolName;
        }

        /// <summary>进入禁止新开仓的保护模式。</summary>
        /// <param name="reason">保护模式原因。</param>
        private void EnterProtectionMode(string reason)
        {
            _protectionMode = true;
            Print("LIVE1 protection mode enabled. Reason={0}.", reason);
        }

        /// <summary>验证全部 LIVE1 参数组合。</summary>
        /// <returns>全部参数符合硬上限时返回 true。</returns>
        private bool ValidateParameters()
        {
            var valid = PinbarLiveRiskGate.AreParametersValid(
                RiskPerTradePercent,
                MaxSpreadPips,
                DailyRealizedLossLimitPercent,
                DailyEquityLossLimitPercent,
                MaxConsecutiveLosses,
                MinimumMarginLevelPercent)
                && MaximumFreeMarginUsagePercent >= 1.0
                && MaximumFreeMarginUsagePercent <= 10.0;
            if (!valid)
                Print("LIVE1 invalid parameter combination. cBot stopped.");
            return valid;
        }

        /// <summary>判断双精度值有限且大于零。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>有限正数返回 true。</returns>
        private static bool IsFinitePositive(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0;
        }
    }
}
