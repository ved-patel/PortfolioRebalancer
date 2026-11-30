using Microsoft.EntityFrameworkCore;
using PortfolioRebalancer.Data;
using PortfolioRebalancer.Services;

var builder = WebApplication.CreateBuilder(args);

// App Service replaces the deployed folder on every publish. /home is the persistent writable disk.
var connectionString = builder.Configuration.GetConnectionString("Portfolio");
if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME")))
{
    connectionString = "Data Source=/home/portfolio.sqlite";
}

builder.Services.AddDbContext<PortfolioDbContext>(options =>
    options.UseSqlite(connectionString));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PortfolioDbContext>();
    db.Database.EnsureCreated();
    await PortfolioSeed.SeedAsync(db);
}

app.MapGet("/", () => Results.Ok(new { status = "ok" }));

app.MapGet("/health", async (PortfolioDbContext db) =>
{
    var databaseReady = await db.Database.CanConnectAsync();
    return databaseReady
        ? Results.Ok(new { status = "Healthy" })
        : Results.Json(new { status = "Unhealthy" }, statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/api/portfolio/drift", async (PortfolioDbContext db, decimal threshold = 5m) =>
{
    if (threshold < 0)
    {
        return Results.BadRequest(new { error = "Threshold must be zero or greater." });
    }

    var assetClasses = await db.AssetClasses
        .AsNoTracking()
        .Include(assetClass => assetClass.TargetAllocation)
        .Include(assetClass => assetClass.Holdings)
        .ToListAsync();

    return Results.Ok(DriftCalculator.Calculate(assetClasses, threshold));
});

app.Run();
