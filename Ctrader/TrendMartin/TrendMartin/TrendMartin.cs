// -------------------------------------------------------------------------------------------------
//
//    This code is a cTrader Algo API example.
//
//    This cBot is intended to be used as a sample and does not guarantee any particular outcome or
//    profit of any kind. Use it at your own risk.
//
// -------------------------------------------------------------------------------------------------

using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None, AddIndicators = true)]
    public class TrendMartin : Robot
    {
        private SimpleMovingAverage _fastSimpleMovingAverage;
        private SimpleMovingAverage _mediumSimpleMovingAverage;
        private SimpleMovingAverage _slowSimpleMovingAverage;

        [Parameter("Source", Group = "Fast MA")]
        public DataSeries FastMaSource { get; set; }

        [Parameter("Period", DefaultValue = 9, Group = "Fast MA")]
        public int FastMaPeriod { get; set; }

        [Parameter("Source", Group = "Medium MA")]
        public DataSeries MediumMaSource { get; set; }

        [Parameter("Period", DefaultValue = 21, Group = "Medium MA")]
        public int MediumMaPeriod { get; set; }

        [Parameter("Source", Group = "Slow MA")]
        public DataSeries SlowMaSource { get; set; }

        [Parameter("Period", DefaultValue = 50, Group = "Slow MA")]
        public int SlowMaPeriod { get; set; }

        [Parameter("Base Volume (Lots)", DefaultValue = 0.01, Group = "Trade")]
        public double BaseVolumeInLots { get; set; }

        [Parameter("Martingale Multiplier", DefaultValue = 2.0, MinValue = 1.0, Step = 0.1, Group = "Trade")]
        public double MartingaleMultiplier { get; set; }

        [Parameter("Add Position Step (Pips)", DefaultValue = 5.0, MinValue = 0.1, Step = 0.1, Group = "Trade")]
        public double AddPositionStepInPips { get; set; }

        [Parameter("Max Positions Per Side", DefaultValue = 6, MinValue = 1, Step = 1, Group = "Trade")]
        public int MaxPositionsPerSide { get; set; }

        [Parameter("Stop Loss (Pips)", DefaultValue = 0, MinValue = 0, Step = 1, Group = "Trade")]
        public double StopLossInPips { get; set; }

        [Parameter("Take Profit (Pips)", DefaultValue = 10, MinValue = 0, Step = 1, Group = "Trade")]
        public double TakeProfitInPips { get; set; }

        [Parameter("Label", DefaultValue = "TrendMartin", Group = "Trade")]
        public string Label { get; set; }

        protected override void OnStart()
        {
            _fastSimpleMovingAverage = Indicators.SimpleMovingAverage(FastMaSource, FastMaPeriod);
            _mediumSimpleMovingAverage = Indicators.SimpleMovingAverage(MediumMaSource, MediumMaPeriod);
            _slowSimpleMovingAverage = Indicators.SimpleMovingAverage(SlowMaSource, SlowMaPeriod);
        }

        protected override void OnTick()
        {
            if (!HasEnoughBars())
                return;

            TryManageTradeSide(TradeType.Buy, HasBullishAlignment());
            TryManageTradeSide(TradeType.Sell, HasBearishAlignment());
        }

        private bool HasEnoughBars()
        {
            return Bars.Count > Math.Max(FastMaPeriod, Math.Max(MediumMaPeriod, SlowMaPeriod));
        }

        private void TryManageTradeSide(TradeType tradeType, bool hasAlignment)
        {
            var positions = GetSidePositions(tradeType);

            if (positions.Length == 0)
            {
                if (hasAlignment)
                    OpenPosition(tradeType, 0);

                return;
            }

            if (positions.Length >= MaxPositionsPerSide)
                return;

            if (!ShouldAddPosition(tradeType, positions))
                return;

            OpenPosition(tradeType, positions.Length);
        }

        private bool HasBullishAlignment()
        {
            var fastValue = _fastSimpleMovingAverage.Result.Last(1);
            var mediumValue = _mediumSimpleMovingAverage.Result.Last(1);
            var slowValue = _slowSimpleMovingAverage.Result.Last(1);

            return fastValue > mediumValue && mediumValue > slowValue;
        }

        private bool HasBearishAlignment()
        {
            var fastValue = _fastSimpleMovingAverage.Result.Last(1);
            var mediumValue = _mediumSimpleMovingAverage.Result.Last(1);
            var slowValue = _slowSimpleMovingAverage.Result.Last(1);

            return fastValue < mediumValue && mediumValue < slowValue;
        }

        private bool ShouldAddPosition(TradeType tradeType, Position[] positions)
        {
            var lastPosition = positions.OrderByDescending(position => position.EntryTime).First();
            var adverseMoveInPips = GetAdverseMoveInPips(tradeType, lastPosition.EntryPrice);

            return adverseMoveInPips >= AddPositionStepInPips;
        }

        private double GetAdverseMoveInPips(TradeType tradeType, double entryPrice)
        {
            if (tradeType == TradeType.Buy)
                return (entryPrice - Symbol.Bid) / Symbol.PipSize;

            return (Symbol.Ask - entryPrice) / Symbol.PipSize;
        }

        private void OpenPosition(TradeType tradeType, int positionIndex)
        {
            var volumeInLots = BaseVolumeInLots * Math.Pow(MartingaleMultiplier, positionIndex);
            var volumeInUnits = Symbol.QuantityToVolumeInUnits(volumeInLots);
            var normalizedVolume = Symbol.NormalizeVolumeInUnits(volumeInUnits, RoundingMode.ToNearest);

            if (normalizedVolume <= 0)
                return;

            var result = ExecuteMarketOrder(
                tradeType,
                SymbolName,
                normalizedVolume,
                GetTradeLabel(tradeType),
                GetOptionalPips(StopLossInPips),
                GetOptionalPips(TakeProfitInPips));

            if (!result.IsSuccessful)
                Print("Open position failed: {0}", result.Error);
        }

        private double? GetOptionalPips(double pips)
        {
            return pips <= 0 ? (double?)null : pips;
        }

        private Position[] GetSidePositions(TradeType tradeType)
        {
            return Positions
                .Where(position => position.SymbolName == SymbolName &&
                                   position.Label == GetTradeLabel(tradeType) &&
                                   position.TradeType == tradeType)
                .OrderBy(position => position.EntryTime)
                .ToArray();
        }

        private string GetTradeLabel(TradeType tradeType)
        {
            return string.Format("{0}_{1}", Label, tradeType);
        }
    }
}
