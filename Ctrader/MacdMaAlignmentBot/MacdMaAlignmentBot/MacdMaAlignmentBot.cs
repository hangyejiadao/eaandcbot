using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots
{ 
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess, AddIndicators = true)]
    public class MacdMaAlignmentBot : Robot
    {
        private const string DefaultLabel = "MacdMaAlignmentBot";

        private Bars _hourBars;
        private MacdCrossOver _macd;
        private MovingAverage _hourFastMa;
        private MovingAverage _hourMediumMa;
        private MovingAverage _hourSlowMa;
        private double _volumeInUnits;
        private bool _isOrderSubmitting;
        private TradeType? _pendingOpenTradeType;
        private int _pendingCloseCount;

        [Parameter("Volume (Lots)", DefaultValue = 0.01, MinValue = 0.01, Step = 0.01, Group = "Trade")]
        public double VolumeInLots { get; set; }

        [Parameter("Stop Loss (Pips)", DefaultValue = 500, MinValue = 0.1, Step = 0.1, Group = "Trade")]
        public double StopLossInPips { get; set; }

        [Parameter("Take Profit (Pips)", DefaultValue = 300, MinValue = 0.1, Step = 0.1, Group = "Trade")]
        public double TakeProfitInPips { get; set; }

        [Parameter("Label", DefaultValue = DefaultLabel, Group = "Trade")]
        public string Label { get; set; }

        [Parameter("Long Cycle", DefaultValue = 26, MinValue = 2, Group = "MACD")]
        public int MacdLongCycle { get; set; }

        [Parameter("Short Cycle", DefaultValue = 12, MinValue = 1, Group = "MACD")]
        public int MacdShortCycle { get; set; }

        [Parameter("Signal Period", DefaultValue = 9, MinValue = 1, Group = "MACD")]
        public int MacdSignalPeriod { get; set; }

        [Parameter("MA Type", DefaultValue = MovingAverageType.Simple, Group = "H1 Filter")]
        public MovingAverageType HourMaType { get; set; }

        [Parameter("Fast MA", DefaultValue = 20, MinValue = 2, Group = "H1 Filter")]
        public int HourFastPeriod { get; set; }

        [Parameter("Medium MA", DefaultValue = 60, MinValue = 3, Group = "H1 Filter")]
        public int HourMediumPeriod { get; set; }

        [Parameter("Slow MA", DefaultValue = 120, MinValue = 4, Group = "H1 Filter")]
        public int HourSlowPeriod { get; set; }

        protected override void OnStart()
        {
            var result = System.Diagnostics.Debugger.Launch();

            if (Bars.TimeFrame != TimeFrame.Minute)
            {
                Print("This cBot must be attached to a 1-minute chart. Current timeframe: {0}", Bars.TimeFrame);
                Stop();
                return;
            }

            if (!(MacdShortCycle < MacdLongCycle))
            {
                Print("MACD parameters are invalid: Short Cycle must be smaller than Long Cycle.");
                Stop();
                return;
            }

            if (!(HourFastPeriod < HourMediumPeriod && HourMediumPeriod < HourSlowPeriod))
            {
                Print("MA periods are invalid: Fast MA < Medium MA < Slow MA is required.");
                Stop();
                return;
            }

            _volumeInUnits = Symbol.QuantityToVolumeInUnits(VolumeInLots);
            _macd = Indicators.MacdCrossOver(MacdLongCycle, MacdShortCycle, MacdSignalPeriod);

            _hourBars = MarketData.GetBars(TimeFrame.Hour, SymbolName);
            _hourFastMa = Indicators.MovingAverage(_hourBars.ClosePrices, HourFastPeriod, HourMaType);
            _hourMediumMa = Indicators.MovingAverage(_hourBars.ClosePrices, HourMediumPeriod, HourMaType);
            _hourSlowMa = Indicators.MovingAverage(_hourBars.ClosePrices, HourSlowPeriod, HourMaType);

            Print("MacdMaAlignmentBot started on {0}. Use on M1 chart only.", SymbolName);
        }

        protected override void OnBarClosed()
        {
            if (!HasEnoughData())
                return;

            if (_isOrderSubmitting)
                return;

            var bullishCross = IsBullishMacdCross();
            var bearishCross = IsBearishMacdCross();
            var bullishAlignment = IsHourBullishAlignment();
            var bearishAlignment = IsHourBearishAlignment();

            if (bullishCross && bullishAlignment)
            {
                HandleSignal(TradeType.Buy);
            }
            else if (bearishCross && bearishAlignment)
            {
                HandleSignal(TradeType.Sell);
            }
        }

        private bool HasEnoughData()
        {
            if (Bars.Count < 3)
                return false;

            if (_hourBars == null || _hourBars.Count < HourSlowPeriod + 2)
                return false;

            return true;
        }

        private bool IsBullishMacdCross()
        {
            var index = Bars.Count - 1;
            return _macd.MACD[index] > _macd.Signal[index] && _macd.MACD[index - 1] <= _macd.Signal[index - 1];
        }

        private bool IsBearishMacdCross()
        {
            var index = Bars.Count - 1;
            return _macd.MACD[index] < _macd.Signal[index] && _macd.MACD[index - 1] >= _macd.Signal[index - 1];
        }

        private bool IsHourBullishAlignment()
        {
            var index = _hourBars.Count - 2;
            return _hourFastMa.Result[index] > _hourMediumMa.Result[index] &&
                   _hourMediumMa.Result[index] > _hourSlowMa.Result[index];
        }

        private bool IsHourBearishAlignment()
        {
            var index = _hourBars.Count - 2;
            return _hourFastMa.Result[index] < _hourMediumMa.Result[index] &&
                   _hourMediumMa.Result[index] < _hourSlowMa.Result[index];
        }

        private bool HasPosition(TradeType tradeType)
        {
            return Positions.FindAll(Label, SymbolName, tradeType).Length > 0;
        }

        private void HandleSignal(TradeType targetTradeType)
        {
            if (HasPosition(targetTradeType))
                return;

            var oppositeTradeType = GetOppositeTradeType(targetTradeType);
            var oppositePositions = Positions.FindAll(Label, SymbolName, oppositeTradeType);

            if (oppositePositions.Length == 0)
            {
                OpenPosition(targetTradeType);
                return;
            }

            _isOrderSubmitting = true;
            _pendingOpenTradeType = targetTradeType;
            _pendingCloseCount = oppositePositions.Length;

            foreach (var position in oppositePositions)
            {
                ClosePositionAsync(position, result =>
                {
                    if (result.IsSuccessful)
                        Print("Closed {0} position {1}", position.TradeType, position.Id);
                    else
                        Print("Close position failed: {0}", result.Error);

                    _pendingCloseCount--;
                    if (_pendingCloseCount == 0)
                        OnAllCloseOperationsCompleted();
                });
            }
        }

        private void OpenPosition(TradeType tradeType)
        {
            _isOrderSubmitting = true;

            ExecuteMarketOrderAsync(
                tradeType,
                SymbolName,
                _volumeInUnits,
                Label,
                StopLossInPips,
                TakeProfitInPips,
                result =>
                {
                    _isOrderSubmitting = false;

                    if (result.IsSuccessful)
                        Print("Opened {0} position at {1}", tradeType, result.Position.EntryPrice);
                    else
                        Print("Open position failed: {0}", result.Error);
                });
        }

        private void OnAllCloseOperationsCompleted()
        {
            var pendingOpenTradeType = _pendingOpenTradeType;
            _pendingOpenTradeType = null;

            if (!pendingOpenTradeType.HasValue)
            {
                _isOrderSubmitting = false;
                return;
            }

            var oppositeTradeType = GetOppositeTradeType(pendingOpenTradeType.Value);
            if (HasPosition(oppositeTradeType))
            {
                Print("Some opposite positions are still open, skip new entry.");
                _isOrderSubmitting = false;
                return;
            }

            if (HasPosition(pendingOpenTradeType.Value))
            {
                _isOrderSubmitting = false;
                return;
            }

            OpenPosition(pendingOpenTradeType.Value);
        }

        private TradeType GetOppositeTradeType(TradeType tradeType)
        {
            return tradeType == TradeType.Buy ? TradeType.Sell : TradeType.Buy;
        }
    }
}
