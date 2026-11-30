using Microsoft.EntityFrameworkCore;
using PortfolioRebalancer.Models;

namespace PortfolioRebalancer.Data;

public class PortfolioDbContext : DbContext
{
    public PortfolioDbContext(DbContextOptions<PortfolioDbContext> options)
        : base(options)
    {
    }

    public DbSet<AssetClass> AssetClasses => Set<AssetClass>();

    public DbSet<TargetAllocation> TargetAllocations => Set<TargetAllocation>();

    public DbSet<Holding> Holdings => Set<Holding>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AssetClass>(entity =>
        {
            entity.Property(assetClass => assetClass.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<TargetAllocation>(entity =>
        {
            entity.Property(target => target.TargetPercent).HasPrecision(5, 2);
            entity.HasOne(target => target.AssetClass)
                .WithOne(assetClass => assetClass.TargetAllocation)
                .HasForeignKey<TargetAllocation>(target => target.AssetClassId);
        });

        modelBuilder.Entity<Holding>(entity =>
        {
            entity.Property(holding => holding.Name).HasMaxLength(200);
            entity.Property(holding => holding.MarketValue).HasPrecision(18, 2);
            entity.HasOne(holding => holding.AssetClass)
                .WithMany(assetClass => assetClass.Holdings)
                .HasForeignKey(holding => holding.AssetClassId);
        });
    }
}
