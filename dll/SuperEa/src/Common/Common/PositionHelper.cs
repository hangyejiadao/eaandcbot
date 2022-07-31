using System;
using System.Collections.Concurrent;
using System.Linq;

using Common.Helper;

using MtApi5;

namespace Common {

    public static class PositionHelper {

        private static ConcurrentDictionary<string, int> mSymbolCount = new ConcurrentDictionary<string, int>();
        private static ConcurrentBag<Position> positions = new ConcurrentBag<Position>();

        public static void AddPosition(
          int Index,
          DateTime Time,
          int Magic,
          long Identifier,
          double Volume,
          double PriceOpen,
          double Sl,
          double Tp,
          double PriceCurrent,
          double Profit,
          string symbol,
          ENUM_POSITION_TYPE PostionType) {
            positions.Add(new Position() {
                Identifier = Identifier,
                Volume = Volume,
                PriceOpen = PriceOpen,
                Sl = Sl,
                Tp = Tp,
                PriceCurrent = PriceCurrent,
                Profit = Profit,
                Index = Index,
                Magic = Magic,
                PostionType = PostionType,
                symbol = symbol,
                Time = Time

            });
        }




        public static void AddSymbol(string key, int sumLot) {
            var exists = mSymbolCount.ContainsKey(key);
            if (exists) {
                mSymbolCount[key] = sumLot;
            } else {
                mSymbolCount.TryAdd(key, sumLot);
            }
        }




        public static void Clear() {
            mSymbolCount.Clear();
            positions = new ConcurrentBag<Position> { };
        }



        public static void Handle(double maxAccount) {
            foreach (var item in mSymbolCount.Keys) {
                string[] datas = item.Split('|');
                string symbol = datas[0];
                string symbolType = datas[1];
                ENUM_POSITION_TYPE type;
                if (symbolType == "buy") {
                    type = ENUM_POSITION_TYPE.POSITION_TYPE_BUY;
                } else {
                    type = ENUM_POSITION_TYPE.POSITION_TYPE_SELL;
                }
                var orders = positions.Where(x => x.symbol == symbol && x.PostionType == type).OrderByDescending(x => x.Time);
                
            } 
        } 
    }
}
