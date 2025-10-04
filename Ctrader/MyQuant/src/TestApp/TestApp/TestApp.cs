using cAlgo.API;



namespace cAlgo.Robots {
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class marto : Robot {
        [Parameter("Initial Volume", DefaultValue = 1000, MinValue = 0)]
        public int InitialVolume { get; set; }

        [Parameter("Stop Loss", DefaultValue = 40)]
        public int StopLoss { get; set; }

        [Parameter("Take Profit", DefaultValue = 40)]
        public int TakeProfit { get; set; }

        private Random random = new Random();

        protected override void OnStart() {
#if DEBUG
            System.Diagnostics.Debugger.Launch();
            Print("Debugging");
#endif

            Positions.Opened += (e) => {
                Console.WriteLine(e);
            };

            PendingOrders.Created +=
                        (e) => {
                            Console.WriteLine(e);
                        };
            //订单修改回调1
            PendingOrders.Modified +=
               (e) => {
                   Console.WriteLine(e);
               };
            ///平仓回调
            PendingOrders.Cancelled +=
                     (e) => {
                         Console.WriteLine(e);

                     };



            Positions.Closed += OnPositionsClosed;
            var _ss = Symbols.ToList();

            ExecuteOrder("SpotBrent", InitialVolume, GetRandomTradeType());
            ExecuteOrder("SpotCrude", InitialVolume, GetRandomTradeType());
        }

        private void ExecuteOrder(string symbol, long volume, TradeType tradeType) {
            var result = ExecuteMarketOrder(tradeType, symbol, volume, "Martingale", StopLoss, TakeProfit);

            if (result.Error != null) {
                Console.WriteLine();
            } else {
                Console.WriteLine();
            }
        }

        private void OnPositionsClosed(PositionClosedEventArgs args) {
            Print("Closed");
            var position = args.Position;

            if (position.Label != "Martingale")
                return;

            //if (position.GrossProfit > 0) {
            //    ExecuteOrder(position.SymbolName, InitialVolume, GetRandomTradeType());
            //} else {
            //    if (position.TradeType == TradeType.Buy)
            //        ExecuteOrder(position.SymbolName, (int)position.Volume * 2, TradeType.Sell);
            //    else
            //        ExecuteOrder(position.SymbolName, (int)position.Volume * 2, TradeType.Buy);
            //}
        }







        private TradeType GetRandomTradeType() {
            return random.Next(2) == 0 ? TradeType.Buy : TradeType.Sell;
        }
    }
}