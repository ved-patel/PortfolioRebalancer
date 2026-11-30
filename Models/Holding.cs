namespace PortfolioRebalancer.Models;

public class Holding
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public int AssetClassId { get; set; }

    public decimal MarketValue { get; set; }

    public AssetClass AssetClass { get; set; } = null!;
}
