using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace HedgeMartin
{
    public class MacdStrategy
    {
        private MacdInputParameter? _macdInputParameter;
        private MacdCrossOver? _macd;
        private int _lastSignalBarIndex = -1;
        private CanculateLotManager _canculateLotManager = new CanculateLotManager();

        public void SetInput(MacdInputParameter input)
        {
            _macdInputParameter = input;
        }

        public virtual void OnStart(Robot robot)
        {
            if (_macdInputParameter == null)
                throw new InvalidOperationException("MacdInputParameter is not set.");

            if (_macdInputParameter.ShortCycle >= _macdInputParameter.LongCycle)
            {
                robot.Print("Invalid MACD input: ShortCycle must be less than LongCycle.");
                robot.Stop();
                return;
            }

            _macd = robot.Indicators.MacdCrossOver(
                robot.Bars.ClosePrices,
                _macdInputParameter.LongCycle,
                _macdInputParameter.ShortCycle,
                _macdInputParameter.SignalPeriods);

            robot.Print("MACD crossover strategy started.");
            robot.Print($"MACD parameters: {_macdInputParameter.ShortCycle}/{_macdInputParameter.LongCycle}/{_macdInputParameter.SignalPeriods}");

        }

        public virtual void Execute(Robot robot)
        {
            if (_macdInputParameter == null || _macd == null)
                return;

            int minimumBars = Math.Max(_macdInputParameter.LongCycle, _macdInputParameter.ShortCycle) + _macdInputParameter.SignalPeriods + 2;
            if (robot.Bars.Count < minimumBars)
                return;

            int signalBarIndex = robot.Bars.Count - 2;
            if (signalBarIndex <= 0)
                return;

            bool isGoldenCross = IsGoldenCross(signalBarIndex);
            bool isDeathCross = IsDeathCross(signalBarIndex);

            if (!isGoldenCross && !isDeathCross)
                return;

            if (_lastSignalBarIndex == signalBarIndex)
                return;



            if (isGoldenCross)
            {

                {
                    OpenPosition(TradeType.Buy, robot);
                }

            }
            else if (isDeathCross)
            {
                robot.Print($"MACD death cross detected at bar index {signalBarIndex}.");




                {
                    OpenPosition(TradeType.Sell, robot);
                }

            }

            _lastSignalBarIndex = signalBarIndex;
        }

        protected virtual void OnStop(Robot robot)
        {
            robot.Print("MACD crossover strategy stopped.");
        }

        private bool IsGoldenCross(int signalBarIndex)
        {
            if (_macd == null)
                return false;

            int previousBarIndex = signalBarIndex - 1;

            return _macd.MACD[previousBarIndex] <= _macd.Signal[previousBarIndex]
                   && _macd.MACD[signalBarIndex] > _macd.Signal[signalBarIndex];
        }

        private bool IsDeathCross(int signalBarIndex)
        {
            if (_macd == null)
                return false;

            int previousBarIndex = signalBarIndex - 1;

            return _macd.MACD[previousBarIndex] >= _macd.Signal[previousBarIndex]
                   && _macd.MACD[signalBarIndex] < _macd.Signal[signalBarIndex];
        }

        private void OpenPosition(TradeType tradeType, Robot robot)
        {

            var _statistic = _canculateLotManager.CalculateOrderCostSummary(robot);

            if (_macdInputParameter == null)
                return;

            var _lotSize = 0d;
            if (_statistic.TotalLots != 0)
            {
                _lotSize += _macdInputParameter.LotSize;
            }
            else
            {
                _lotSize = _macdInputParameter.LotSize;

            }
            double volumeInUnits = robot.Symbol.QuantityToVolumeInUnits(_lotSize);

            // double? stopLoss = _macdInputParameter.StopLossPips > 0 ? _macdInputParameter.StopLossPips : null;
            // double? takeProfit = _macdInputParameter.TakeProfitPips > 0 ? _macdInputParameter.TakeProfitPips : null;

            var result = robot.ExecuteMarketOrder(
                tradeType,
                robot.SymbolName,
                volumeInUnits,
                _macdInputParameter.Label,
                0,
                0);

            if (result.IsSuccessful)
            {
                robot.Print($"Opened {tradeType} position, lots: {_macdInputParameter.LotSize}, price: {result.Position.EntryPrice}");
            }
            else
            {
                robot.Print($"Open position failed: {result.Error}");
            }
        }


    }
}
