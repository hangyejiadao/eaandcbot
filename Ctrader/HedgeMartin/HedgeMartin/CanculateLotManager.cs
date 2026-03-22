using cAlgo.API;

namespace HedgeMartin;

public class CanculateLotManager : Robot
{
   public OrderCostSummary CalculateOrderCostSummary(IEnumerable<Position> positions)
   {
      if (positions == null)
      {
        positions = this.Positions;
         
      }
 

      var positionList = positions.ToList();
      if (positionList.Count == 0)
         return OrderCostSummary.Empty;

      var buyPositions = positionList.Where(p => p.TradeType == TradeType.Buy).ToList();
      var sellPositions = positionList.Where(p => p.TradeType == TradeType.Sell).ToList();

      double buyVolumeInUnits = buyPositions.Sum(p => (double)p.VolumeInUnits);
      double sellVolumeInUnits = sellPositions.Sum(p => (double)p.VolumeInUnits);
      double totalVolumeInUnits = buyVolumeInUnits + sellVolumeInUnits;

      double buyCostAmount = buyPositions.Sum(p => p.EntryPrice * (double)p.VolumeInUnits);
      double sellCostAmount = sellPositions.Sum(p => p.EntryPrice * (double)p.VolumeInUnits);

      double? buyAveragePrice = buyVolumeInUnits > 0 ? buyCostAmount / buyVolumeInUnits : null;
      double? sellAveragePrice = sellVolumeInUnits > 0 ? sellCostAmount / sellVolumeInUnits : null;

      double netVolumeInUnits = buyVolumeInUnits - sellVolumeInUnits;
      double? netBreakEvenPrice = Math.Abs(netVolumeInUnits) > double.Epsilon
          ? (buyCostAmount - sellCostAmount) / netVolumeInUnits
          : null;

      return new OrderCostSummary
      {
         OrderCount = positionList.Count,
         BuyVolumeInUnits = buyVolumeInUnits,
         SellVolumeInUnits = sellVolumeInUnits,
         TotalVolumeInUnits = totalVolumeInUnits,
         BuyLots = Symbol.VolumeInUnitsToQuantity(buyVolumeInUnits),
         SellLots = Symbol.VolumeInUnitsToQuantity(sellVolumeInUnits),
         TotalLots = Symbol.VolumeInUnitsToQuantity(totalVolumeInUnits),
         NetVolumeInUnits = Math.Abs(netVolumeInUnits),
         NetLots = Symbol.VolumeInUnitsToQuantity(Math.Abs(netVolumeInUnits)),
         NetTradeType = netVolumeInUnits > 0 ? TradeType.Buy : netVolumeInUnits < 0 ? TradeType.Sell : null,
         BuyAveragePrice = buyAveragePrice,
         SellAveragePrice = sellAveragePrice,
         NetBreakEvenPrice = netBreakEvenPrice
      };
   }

   public OrderCostSummary CalculateCurrentSymbolOrderCostSummary(string label, TradeType? tradeType = null)
   {
      var positions = tradeType.HasValue
          ? Positions.FindAll(label, SymbolName, tradeType.Value)
          : Positions.FindAll(label, SymbolName);

      return CalculateOrderCostSummary(positions);
   }
}

public sealed class OrderCostSummary
{
   public static OrderCostSummary Empty { get; } = new();

   public int OrderCount { get; init; }

   public double BuyVolumeInUnits { get; init; }

   public double SellVolumeInUnits { get; init; }

   public double TotalVolumeInUnits { get; init; }

   public double NetVolumeInUnits { get; init; }

   public double BuyLots { get; init; }

   public double SellLots { get; init; }

   public double TotalLots { get; init; }

   public double NetLots { get; init; }

   public TradeType? NetTradeType { get; init; }

   public double? BuyAveragePrice { get; init; }

   public double? SellAveragePrice { get; init; }

   public double? NetBreakEvenPrice { get; init; }
}
