using System;
using System.Linq;
using cAlgo.API;

namespace HedgeMartin;

public sealed class ClosePositionInputParameter
{
    public string Label { get; set; } = "HedgeMartin";

    public double TargetProfitPips { get; set; } = 300;
}

public class ClosePositonStrategy
{
    private ClosePositionInputParameter _input = new();

    public void SetInput(ClosePositionInputParameter input)
    {
        _input = input ?? throw new ArgumentNullException(nameof(input));

        if (string.IsNullOrWhiteSpace(_input.Label))
        {
            _input.Label = "HedgeMartin";
        }
    }

    public void Execute(Robot robot)
    {
        ArgumentNullException.ThrowIfNull(robot);

        var positions = robot.Positions.ToArray();

        double equivalentProfitPips = positions.Length == 1
            ? positions[0].Pips
            : CalculateEquivalentProfitPips(positions, robot);

        if (equivalentProfitPips <= _input.TargetProfitPips)
        {
            return;
        }

        robot.Print(
            $"Close strategy triggered. Count: {positions.Length}, profit pips: {equivalentProfitPips:F2}, target: {_input.TargetProfitPips:F2}");

        ClosePositions(positions, robot);
    }

    private double CalculateEquivalentProfitPips(Position[] positions, Robot robot)
    {
        double buyVolumeInUnits = positions
            .Where(position => position.TradeType == TradeType.Buy)
            .Sum(position => (double)position.VolumeInUnits);

        double sellVolumeInUnits = positions
            .Where(position => position.TradeType == TradeType.Sell)
            .Sum(position => (double)position.VolumeInUnits);

        double netVolumeInUnits = buyVolumeInUnits - sellVolumeInUnits;
        if (Math.Abs(netVolumeInUnits) < double.Epsilon)
        {
            return double.NegativeInfinity;
        }

        double buyCostAmount = positions
            .Where(position => position.TradeType == TradeType.Buy)
            .Sum(position => position.EntryPrice * (double)position.VolumeInUnits);

        double sellCostAmount = positions
            .Where(position => position.TradeType == TradeType.Sell)
            .Sum(position => position.EntryPrice * (double)position.VolumeInUnits);

        double breakEvenPrice = (buyCostAmount - sellCostAmount) / netVolumeInUnits;

        if (netVolumeInUnits > 0)
        {
            return (robot.Symbol.Bid - breakEvenPrice) / robot.Symbol.PipSize;
        }

        return (breakEvenPrice - robot.Symbol.Ask) / robot.Symbol.PipSize;
    }

    private void ClosePositions(Position[] positions, Robot robot)
    {
        foreach (var position in positions)
        {
            var result = robot.ClosePositionAsync(position);

            if (result.TradeResult.IsSuccessful)
            {
                robot.Print(
                    $"Closed {position.TradeType} position: volume={position.VolumeInUnits}, entry={position.EntryPrice}, pips={position.Pips:F2}");
            }
            else
            {
                robot.Print($"Close position failed: {result.TradeResult.Error}");
            }
        }
    }
}
