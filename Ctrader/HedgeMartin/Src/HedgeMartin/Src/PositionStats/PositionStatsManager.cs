using cAlgo.API;
using HedgeMartin.Src.Common;

namespace HedgeMartin.Src.PositionStats;

public sealed class PositionStatsManager
{
    public PositionStats Calculate(Robot robot, string label)
    {
        var positions = robot.Positions
            .Where(position => position.Label == label && position.SymbolName == robot.SymbolName)
            .ToArray();

        if (positions.Length == 0)
        {
            return PositionStats.Empty;
        }

        var buyPositions = positions.Where(position => position.TradeType == TradeType.Buy).ToArray();
        var sellPositions = positions.Where(position => position.TradeType == TradeType.Sell).ToArray();

        double buyVolume = buyPositions.Sum(position => (double)position.VolumeInUnits);
        double sellVolume = sellPositions.Sum(position => (double)position.VolumeInUnits);
        double totalVolume = buyVolume + sellVolume;
        double netVolume = buyVolume - sellVolume;

        double buyCost = buyPositions.Sum(position => position.EntryPrice * (double)position.VolumeInUnits);
        double sellCost = sellPositions.Sum(position => position.EntryPrice * (double)position.VolumeInUnits);

        double? buyAverage = buyVolume > 0 ? buyCost / buyVolume : null;
        double? sellAverage = sellVolume > 0 ? sellCost / sellVolume : null;
        double? breakEven = Math.Abs(netVolume) > double.Epsilon ? (buyCost - sellCost) / netVolume : null;

        double? equivalentPips = null;
        if (breakEven.HasValue)
        {
            equivalentPips = netVolume > 0
                ? (robot.Symbol.Bid - breakEven.Value) / robot.Symbol.PipSize
                : (breakEven.Value - robot.Symbol.Ask) / robot.Symbol.PipSize;
        }

        var bestProfit = positions.OrderByDescending(position => position.NetProfit).FirstOrDefault();
        var worstLoss = positions.OrderBy(position => position.NetProfit).FirstOrDefault();

        return new PositionStats
        {
            Positions = positions,
            OrderCount = positions.Length,
            BuyLots = robot.Symbol.VolumeInUnitsToQuantity(buyVolume),
            SellLots = robot.Symbol.VolumeInUnitsToQuantity(sellVolume),
            TotalLots = robot.Symbol.VolumeInUnitsToQuantity(totalVolume),
            NetLots = robot.Symbol.VolumeInUnitsToQuantity(Math.Abs(netVolume)),
            NetTradeType = netVolume > 0 ? TradeType.Buy : netVolume < 0 ? TradeType.Sell : null,
            BuyAveragePrice = buyAverage,
            SellAveragePrice = sellAverage,
            NetBreakEvenPrice = breakEven,
            NetProfit = positions.Sum(position => position.NetProfit),
            EquivalentProfitPips = equivalentPips,
            BestProfitPosition = bestProfit,
            WorstLossPosition = worstLoss
        };
    }
}

public sealed class PositionStats
{
    public static PositionStats Empty { get; } = new();

    public Position[] Positions { get; init; } = Array.Empty<Position>();

    public bool HasNoPositions => OrderCount == 0;

    public int OrderCount { get; init; }

    public double BuyLots { get; init; }

    public double SellLots { get; init; }

    public double TotalLots { get; init; }

    public double NetLots { get; init; }

    public TradeType? NetTradeType { get; init; }

    public double? BuyAveragePrice { get; init; }

    public double? SellAveragePrice { get; init; }

    public double? NetBreakEvenPrice { get; init; }

    public double NetProfit { get; init; }

    public double? EquivalentProfitPips { get; init; }

    public Position? BestProfitPosition { get; init; }

    public Position? WorstLossPosition { get; init; }

    public Direction NetDirection => NetTradeType == TradeType.Buy
        ? Direction.Bullish
        : NetTradeType == TradeType.Sell
            ? Direction.Bearish
            : Direction.None;
}
