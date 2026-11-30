using PortfolioRebalancer.Models;

namespace PortfolioRebalancer.Services;

public static class DriftCalculator
{
    public static IReadOnlyList<DriftItem> Calculate(
        IEnumerable<AssetClass> assetClasses,
        decimal threshold)
    {
        var classes = assetClasses.Where(assetClass => assetClass.TargetAllocation is not null).ToList();
        var totalValue = classes.SelectMany(assetClass => assetClass.Holdings).Sum(holding => holding.MarketValue);

        return classes
            .Select(assetClass =>
            {
                var currentValue = assetClass.Holdings.Sum(holding => holding.MarketValue);
                var currentPercent = totalValue == 0
                    ? 0m
                    : RoundPercent(currentValue / totalValue * 100m);
                var targetPercent = assetClass.TargetAllocation!.TargetPercent;
                var deviation = RoundPercent(currentPercent - targetPercent);

                return new DriftItem(
                    assetClass.Id,
                    assetClass.Name,
                    currentPercent,
                    targetPercent,
                    deviation,
                    Math.Abs(deviation) > threshold);
            })
            .OrderBy(item => item.AssetClass)
            .ToList();
    }

    private static decimal RoundPercent(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
