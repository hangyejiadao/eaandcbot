using cAlgo.API;
using HedgeMartin.Src.Common;

namespace HedgeMartin.Src.PositionStats;

/// <summary>
/// 负责从 cBot 持仓集合中计算策略持仓统计。
/// </summary>
public sealed class PositionStatsManager
{
    /// <summary>
    /// 计算指定标签和当前品种的策略持仓统计。
    /// </summary>
    /// <param name="robot">提供账户、品种和持仓数据的 cBot 实例。</param>
    /// <param name="label">用于筛选策略持仓的订单标签。</param>
    /// <returns>当前策略持仓统计。</returns>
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

/// <summary>
/// 表示当前策略持仓的数量、方向、均价和盈亏统计。
/// </summary>
public sealed class PositionStats
{
    /// <summary>
    /// 空仓时使用的统计对象。
    /// </summary>
    public static PositionStats Empty { get; } = new();

    /// <summary>
    /// 当前策略持仓数组。
    /// </summary>
    public Position[] Positions { get; init; } = Array.Empty<Position>();

    /// <summary>
    /// 是否没有任何策略持仓。
    /// </summary>
    public bool HasNoPositions => OrderCount == 0;

    /// <summary>
    /// 当前策略持仓数量。
    /// </summary>
    public int OrderCount { get; init; }

    /// <summary>
    /// 买入持仓总手数。
    /// </summary>
    public double BuyLots { get; init; }

    /// <summary>
    /// 卖出持仓总手数。
    /// </summary>
    public double SellLots { get; init; }

    /// <summary>
    /// 所有持仓总手数。
    /// </summary>
    public double TotalLots { get; init; }

    /// <summary>
    /// 净持仓手数的绝对值。
    /// </summary>
    public double NetLots { get; init; }

    /// <summary>
    /// 净持仓交易方向。
    /// </summary>
    public TradeType? NetTradeType { get; init; }

    /// <summary>
    /// 买入持仓按交易量加权后的平均价。
    /// </summary>
    public double? BuyAveragePrice { get; init; }

    /// <summary>
    /// 卖出持仓按交易量加权后的平均价。
    /// </summary>
    public double? SellAveragePrice { get; init; }

    /// <summary>
    /// 当前净持仓的盈亏平衡价格。
    /// </summary>
    public double? NetBreakEvenPrice { get; init; }

    /// <summary>
    /// 当前策略持仓的净盈亏，单位为账户货币。
    /// </summary>
    public double NetProfit { get; init; }

    /// <summary>
    /// 当前净持仓折算后的盈亏点数。
    /// </summary>
    public double? EquivalentProfitPips { get; init; }

    /// <summary>
    /// 当前净利润最高的持仓。
    /// </summary>
    public Position? BestProfitPosition { get; init; }

    /// <summary>
    /// 当前净利润最低的持仓。
    /// </summary>
    public Position? WorstLossPosition { get; init; }

    /// <summary>
    /// 当前净持仓方向。
    /// </summary>
    public Direction NetDirection => NetTradeType == TradeType.Buy
        ? Direction.Bullish
        : NetTradeType == TradeType.Sell
            ? Direction.Bearish
            : Direction.None;
}
