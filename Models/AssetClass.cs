namespace PortfolioRebalancer.Models;

public class AssetClass
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public TargetAllocation? TargetAllocation { get; set; }

    public List<Holding> Holdings { get; set; } = [];
}
