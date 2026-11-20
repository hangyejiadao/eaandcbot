using System;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;
using PinbarOnnxBot.Core.Backtesting;
using PinbarOnnxBot.Core.Domain;
using PinbarOnnxBot.Core.Patterns;

namespace cAlgo.Robots
{
    /// <summary>仅允许在 cTrader 历史回测器运行的无模型 Pinbar 规则基线。</summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class PinbarRuleBaselineBot : Robot
    {
        private const string BacktestLabel = "EAHubs.Pinbar.RuleBaseline.XAUUSD.H1.BT1";
        private const int AtrPeriod = 14;
        private const int MaximumHoldingBars = 12;
        private const int RequiredLeverage = 1000;
        private AverageTrueRange _atr;
        private int _entryBarIndex = -1;
        private string _lastSignalId = string.Empty;
        private int _signals;
        private int _spreadRejected;
        private int _positionRejected;
        private int _volumeRejected;
        private int _orderFailures;
        private int _opened;
        private int _timeouts;

        /// <summary>单笔交易允许承担的账户权益风险百分比。</summary>
        [Parameter("单笔风险百分比", DefaultValue = 0.5, MinValue = 0.01, MaxValue = 0.5, Group = "回测风控")]
        public double RiskPerTradePercent { get; set; }

        /// <summary>允许开仓的最大实时点差，单位为 pip。</summary>
        [Parameter("最大点差(pip)", DefaultValue = 5.0, MinValue = 0.1, MaxValue = 5.0, Group = "回测风控")]
        public double MaxSpreadPips { get; set; }

        /// <summary>校验回测模式与冻结运行范围，并初始化 Wilder ATR14。</summary>
        protected override void OnStart()
        {
            if (RunningMode != RunningMode.SilentBacktesting && RunningMode != RunningMode.VisualBacktesting)
            {
                Print("BT1 is historical-backtest-only. RunningMode={0}. Bot stopped without trading.", RunningMode);
                Stop();
                return;
            }

            if (Account.IsLive
                || !RuleBaselineRiskGate.IsLeverageAccepted(Account.PreciseLeverage, RequiredLeverage)
                || !StrategyContract.IsSupportedRuntime(SymbolName, TimeFrame.ToString()))
            {
                Print("BT1 runtime rejected. IsLive={0}, Leverage={1}, RequiredLeverage={2}, Symbol={3}, TimeFrame={4}.",
                    Account.IsLive,
                    Account.PreciseLeverage,
                    RequiredLeverage,
                    SymbolName,
                    TimeFrame);
                Stop();
                return;
            }

            _atr = Indicators.AverageTrueRange(AtrPeriod, MovingAverageType.WilderSmoothing);
            Positions.Closed += OnPositionClosed;
            RecoverPositionState();
            Print("BT1 started. RuleBaseline=true, ONNX=false, Leverage={0}, Risk={1}%, MaxSpread={2} pip.", Account.PreciseLeverage, RiskPerTradePercent, MaxSpreadPips);
        }

        /// <summary>管理超时仓位并在已收盘 Pinbar 上尝试一次带保护市价单。</summary>
        protected override void OnBarClosed()
        {
            if (_atr == null || Bars.Count < AtrPeriod + 2)
                return;

            var currentIndex = Bars.Count - 1;
            var signalAtr = _atr.Result[currentIndex];
            var detection = PinbarDetector.Detect(
                Bars.OpenPrices[currentIndex],
                Bars.HighPrices[currentIndex],
                Bars.LowPrices[currentIndex],
                Bars.ClosePrices[currentIndex],
                signalAtr);
            if (detection.Classification != PinbarClassification.Bullish
                && detection.Classification != PinbarClassification.Bearish)
            {
                ManageTimeout(currentIndex);
                return;
            }

            _signals++;
            var existingPositions = FindStrategyPositions();
            if (!RuleBaselineRiskGate.HasPositionCapacity(existingPositions.Length, StrategyContract.MaxStrategyPositions))
            {
                _positionRejected++;
                ManageTimeout(currentIndex);
                return;
            }

            var signalId = PinbarDetector.BuildSignalId("XAUUSD", "H1", Bars.OpenTimes[currentIndex], detection.Classification);
            if (signalId == _lastSignalId)
                return;
            _lastSignalId = signalId;

            var spreadPips = (Symbol.Ask - Symbol.Bid) / Symbol.PipSize;
            if (!RuleBaselineRiskGate.IsSpreadAccepted(spreadPips, MaxSpreadPips))
            {
                _spreadRejected++;
                return;
            }

            TryOpenPosition(currentIndex, signalAtr, detection.Classification, signalId);
        }

        /// <summary>取消事件订阅并输出回测审计计数。</summary>
        protected override void OnStop()
        {
            Positions.Closed -= OnPositionClosed;
            Print("BT1 summary. Signals={0}, Opened={1}, SpreadRejected={2}, PositionRejected={3}, VolumeRejected={4}, OrderFailures={5}, Timeouts={6}.",
                _signals,
                _opened,
                _spreadRejected,
                _positionRejected,
                _volumeRejected,
                _orderFailures,
                _timeouts);
        }

        /// <summary>记录平台交易错误，不自动重试信号。</summary>
        /// <param name="error">cTrader 返回的交易错误。</param>
        protected override void OnError(Error error)
        {
            _orderFailures++;
            Print("BT1 trade error: {0}.", error);
        }

        /// <summary>建立计划、计算风险交易量、检查保证金并提交带止损止盈的市价单。</summary>
        /// <param name="signalIndex">信号 K 线索引。</param>
        /// <param name="signalAtr">信号 K 线 Wilder ATR14。</param>
        /// <param name="direction">Pinbar 方向。</param>
        /// <param name="signalId">冻结格式信号 ID。</param>
        private void TryOpenPosition(int signalIndex, double signalAtr, PinbarClassification direction, string signalId)
        {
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
                _volumeRejected++;
                Print("BT1 plan rejected. Signal={0}, Reason={1}.", signalId, exception.Message);
                return;
            }

            var riskAmount = Account.Equity * RiskPerTradePercent / 100.0;
            var volume = Symbol.VolumeForFixedRisk(riskAmount, plan.StopLossPips, RoundingMode.Down);
            if (!IsFinite(volume) || volume < Symbol.VolumeInUnitsMin || volume > Symbol.VolumeInUnitsMax)
            {
                _volumeRejected++;
                return;
            }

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
                Account.FreeMargin))
            {
                _volumeRejected++;
                return;
            }

            var result = ExecuteMarketOrder(
                tradeType,
                SymbolName,
                volume,
                BacktestLabel,
                plan.StopLossPips,
                plan.TakeProfitPips,
                signalId);
            if (!result.IsSuccessful || result.Position == null)
            {
                _orderFailures++;
                Print("BT1 entry failed. Signal={0}, Error={1}.", signalId, result.Error);
                return;
            }

            _entryBarIndex = signalIndex;
            _opened++;
        }

        /// <summary>达到 12 根完整 H1 K 线时只关闭本策略单一仓位。</summary>
        /// <param name="currentIndex">当前已收盘 K 线索引。</param>
        /// <returns>本轮已处理已有仓位时返回 true。</returns>
        private bool ManageTimeout(int currentIndex)
        {
            var positions = FindStrategyPositions();
            if (positions.Length == 0)
                return false;
            if (positions.Length > 1)
            {
                Print("BT1 protection mode: multiple strategy positions detected.");
                return true;
            }

            if (!RuleBaselineTradePlanCalculator.HasTimedOut(_entryBarIndex, currentIndex, MaximumHoldingBars))
                return true;

            var result = ClosePosition(positions[0]);
            if (!result.IsSuccessful)
            {
                _orderFailures++;
                Print("BT1 timeout close failed. Position={0}, Error={1}.", positions[0].Id, result.Error);
                return true;
            }

            _timeouts++;
            return true;
        }

        /// <summary>在历史回测恢复单一策略仓位的入场 K 线索引。</summary>
        private void RecoverPositionState()
        {
            var positions = FindStrategyPositions();
            if (positions.Length == 1)
                _entryBarIndex = Bars.OpenTimes.GetIndexByTime(positions[0].EntryTime);
        }

        /// <summary>查找当前 Label 和当前品种下的全部规则基线仓位。</summary>
        /// <returns>匹配的策略仓位数组。</returns>
        private Position[] FindStrategyPositions()
        {
            return Positions.FindAll(BacktestLabel, SymbolName);
        }

        /// <summary>在策略仓位关闭后清除入场索引。</summary>
        /// <param name="args">平台仓位关闭事件。</param>
        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            if (args.Position.Label == BacktestLabel && args.Position.SymbolName == SymbolName)
                _entryBarIndex = -1;
        }

        /// <summary>判断双精度值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
