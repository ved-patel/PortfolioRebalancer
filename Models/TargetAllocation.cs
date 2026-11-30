namespace PortfolioRebalancer.Models;

public class TargetAllocation
{
    public int Id { get; set; }

    public int AssetClassId { get; set; }

    public decimal TargetPercent { get; set; }

    public AssetClass AssetClass { get; set; } = null!;
}
