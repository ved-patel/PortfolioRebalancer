namespace PortfolioRebalancer.Models;

public sealed record DriftItem(
    int AssetClassId,
    string AssetClass,
    decimal CurrentPercent,
    decimal TargetPercent,
    decimal Deviation,
    bool NeedsRebalance);
