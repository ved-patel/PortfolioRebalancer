using PortfolioRebalancer.Models;
using PortfolioRebalancer.Services;

namespace PortfolioRebalancer.Tests;

public class DriftCalculatorTests
{
    [Fact]
    public void Marks_only_deviations_that_exceed_the_threshold()
    {
        var classes = new[]
        {
            Class(1, "Indian equity", 50m, 400m, 300m),
            Class(2, "US equity", 20m, 100m),
            Class(3, "Gold", 15m, 100m),
            Class(4, "Debt", 15m, 100m),
        };

        var drift = DriftCalculator.Calculate(classes, threshold: 5m);

        Assert.Equal(
            ["Debt", "Gold", "Indian equity", "US equity"],
            drift.Select(item => item.AssetClass).ToArray());

        var indian = drift.Single(item => item.AssetClass == "Indian equity");
        Assert.Equal(70m, indian.CurrentPercent);
        Assert.Equal(50m, indian.TargetPercent);
        Assert.Equal(20m, indian.Deviation);
        Assert.True(indian.NeedsRebalance);

        var gold = drift.Single(item => item.AssetClass == "Gold");
        Assert.Equal(10m, gold.CurrentPercent);
        Assert.Equal(-5m, gold.Deviation);
        Assert.False(gold.NeedsRebalance);
    }

    [Fact]
    public void Treats_an_empty_portfolio_as_zero_percent()
    {
        var drift = DriftCalculator.Calculate([Class(1, "Gold", 15m)], threshold: 5m);

        var gold = Assert.Single(drift);
        Assert.Equal(0m, gold.CurrentPercent);
        Assert.Equal(-15m, gold.Deviation);
        Assert.True(gold.NeedsRebalance);
    }

    [Fact]
    public void Skips_a_class_with_no_target()
    {
        var untargeted = new AssetClass
        {
            Id = 1,
            Name = "Gold",
            Holdings = [new Holding { Name = "SGB", MarketValue = 100m }],
        };

        var drift = DriftCalculator.Calculate([untargeted], threshold: 5m);

        Assert.Empty(drift);
    }

    private static AssetClass Class(int id, string name, decimal targetPercent, params decimal[] marketValues)
    {
        return new AssetClass
        {
            Id = id,
            Name = name,
            TargetAllocation = new TargetAllocation { TargetPercent = targetPercent },
            Holdings = marketValues
                .Select((value, index) => new Holding { Name = $"{name} {index + 1}", MarketValue = value })
                .ToList(),
        };
    }
}
