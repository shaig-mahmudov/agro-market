using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AgroMarket.Api.Features.Products;

public sealed class DailyRestockWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<MarketplaceOptions> options,
    ILogger<DailyRestockWorker> logger) : BackgroundService
{
    private readonly MarketplaceOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var restocked = await RunDailyRestockAsync(db, _options, stoppingToken);
                if (restocked > 0)
                {
                    logger.LogInformation("Auto-restocked {Count} products with daily harvest capacity.", restocked);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error during daily auto-restock sweep.");
            }
        }
    }

    public static async Task<int> RunDailyRestockAsync(
        AppDbContext db,
        MarketplaceOptions opts,
        CancellationToken cancellationToken)
    {
        TimeZoneInfo tz;
        try
        {
            tz = TimeZoneInfo.FindSystemTimeZoneById(opts.TimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            tz = TimeZoneInfo.Utc;
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, tz);
        if (localNow.Hour < 5)
        {
            return 0;
        }

        var localToday = DateOnly.FromDateTime(localNow.Date);

        var candidates = await db.Products
            .NotDeleted()
            .Where(p => p.DailyAutoRestockKg != null
                        && p.DailyAutoRestockKg > 0
                        && (p.IsActive || p.IsAutoPaused)
                        && (p.LastAutoRestockDate == null || p.LastAutoRestockDate < localToday))
            .Take(100)
            .ToListAsync(cancellationToken);

        var count = 0;
        foreach (var product in candidates)
        {
            var restockTarget = product.DailyAutoRestockKg!.Value;
            if (product.AvailableStockKg < restockTarget)
            {
                StockControlService.ApplyStockChange(
                    db,
                    product,
                    restockTarget,
                    StockMovementType.ScheduledRestock,
                    orderId: null,
                    actorUserId: null,
                    reason: $"Daily automatic harvest restock ({restockTarget:F2} kg).",
                    now: nowUtc);
            }
            product.LastAutoRestockDate = localToday;
            count++;
        }

        if (count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return count;
    }
}
