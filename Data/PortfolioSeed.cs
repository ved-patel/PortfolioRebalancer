using Microsoft.EntityFrameworkCore;
using PortfolioRebalancer.Models;

namespace PortfolioRebalancer.Data;

public static class PortfolioSeed
{
    public static async Task SeedAsync(PortfolioDbContext db)
    {
        if (await db.AssetClasses.AnyAsync())
        {
            return;
        }

        var indianEquity = new AssetClass { Name = "Indian equity" };
        var usEquity = new AssetClass { Name = "US equity" };
        var gold = new AssetClass { Name = "Gold" };
        var debt = new AssetClass { Name = "Debt" };

        db.AssetClasses.AddRange(indianEquity, usEquity, gold, debt);
        db.TargetAllocations.AddRange(
            new TargetAllocation { AssetClass = indianEquity, TargetPercent = 50m },
            new TargetAllocation { AssetClass = usEquity, TargetPercent = 20m },
            new TargetAllocation { AssetClass = gold, TargetPercent = 15m },
            new TargetAllocation { AssetClass = debt, TargetPercent = 15m });
        db.Holdings.AddRange(
            new Holding { AssetClass = indianEquity, Name = "Nifty 50 ETF", MarketValue = 400m },
            new Holding { AssetClass = indianEquity, Name = "HDFC Bank", MarketValue = 300m },
            new Holding { AssetClass = usEquity, Name = "S&P 500 ETF", MarketValue = 100m },
            new Holding { AssetClass = gold, Name = "Gold ETF", MarketValue = 100m },
            new Holding { AssetClass = debt, Name = "PPF", MarketValue = 100m });

        await db.SaveChangesAsync();
    }
}
