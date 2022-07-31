using System;
using System.Collections.Concurrent;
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

        
       
 

    }



}
