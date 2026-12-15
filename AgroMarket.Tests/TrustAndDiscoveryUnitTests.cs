using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Products;
using AgroMarket.Api.Features.Ratings;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Tests;

public sealed class TrustAndDiscoveryUnitTests
{
    private static AppDbContext CreateDesignDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=agromarket_design;Username=postgres;Password=postgres")
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public void StockControl_AutoPausesBelowMinOrder_AndAutoReactivatesOnRestock()
    {
        using var db = CreateDesignDb();
        var now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            FarmerId = Guid.NewGuid(),
            Title = "Zira Tomatoes",
            Category = "Tomatoes",
            AvailableStockKg = 25m,
            MinOrderKg = 10m,
            BasePricePerKg = 1.2m,
            IsActive = true,
            AutoPauseWhenOutOfStock = true,
            LowStockThresholdKg = 20m,
            Farmer = new User { Id = Guid.NewGuid(), TelegramChatId = 12345 }
        };

        // Drop below min order -> auto-pause + low stock alert + 2 movements (CheckoutReserve + AutoPause)
        var alert = StockControlService.ApplyStockChange(
            db,
            product,
            targetStockKg: 5m,
            StockMovementType.CheckoutReserve,
            orderId: Guid.NewGuid(),
            actorUserId: Guid.NewGuid(),
            reason: "Order checkout",
            now: now);

        Assert.NotNull(alert);
        Assert.True(alert!.WasAutoPaused);
        Assert.False(product.IsActive);
        Assert.True(product.IsAutoPaused);
        Assert.Equal(StockStatus.AutoPaused, StockControlService.ComputeStockStatus(product));

        var movements = db.ChangeTracker.Entries<StockMovement>().Select(e => e.Entity).ToList();
        Assert.Contains(movements, m => m.MovementType == StockMovementType.CheckoutReserve && m.DeltaKg == -20m);
        Assert.Contains(movements, m => m.MovementType == StockMovementType.AutoPause);

        // Restore above min order -> auto-reactivate!
        StockControlService.ApplyStockChange(
            db,
            product,
            targetStockKg: 35m,
            StockMovementType.OrderRejectRestore,
            orderId: Guid.NewGuid(),
            actorUserId: null,
            reason: "Order rejected",
            now: now.AddMinutes(5));

        Assert.True(product.IsActive);
        Assert.False(product.IsAutoPaused);
        Assert.Equal(StockStatus.InStock, StockControlService.ComputeStockStatus(product));

        movements = db.ChangeTracker.Entries<StockMovement>().Select(e => e.Entity).ToList();
        Assert.Contains(movements, m => m.MovementType == StockMovementType.AutoReactivate);
    }

    [Fact]
    public void StockControl_ComputesLowStockStatus_UsingDefaultThreshold()
    {
        var product = new Product
        {
            AvailableStockKg = 18m,
            MinOrderKg = 10m,
            LowStockThresholdKg = null,
            IsActive = true,
            IsAutoPaused = false
        };

        // Default low-stock threshold is 2 * MinOrderKg = 20
        Assert.Equal(20m, StockControlService.GetEffectiveLowStockThreshold(product));
        Assert.Equal(StockStatus.LowStock, StockControlService.ComputeStockStatus(product));
    }

    [Fact]
    public void RatingMappings_ComputesOverallAverageAccurately()
    {
        var overall = RatingMappings.ComputeOverallRating(5, 5, 4, 5, 5, 4);
        Assert.Equal(4.67m, overall);
    }

    [Fact]
    public void HighlightAndTopRatedRules_RespectExpiryAndSuspension()
    {
        var now = DateTimeOffset.UtcNow;
        var profile = new BusinessProfile
        {
            IsHighlighted = true,
            HighlightBadge = "Featured Farm",
            HighlightedUntil = now.AddDays(3),
            AverageRating = 4.8m,
            ReviewCount = 5
        };

        Assert.True(ProductMappings.IsFarmerHighlightedActive(profile, now));
        Assert.True(ProductMappings.IsFarmerTopRated(profile, isSuspended: false));
        Assert.False(ProductMappings.IsFarmerTopRated(profile, isSuspended: true));

        profile.HighlightedUntil = now.AddMinutes(-1);
        Assert.False(ProductMappings.IsFarmerHighlightedActive(profile, now));
    }

    [Fact]
    public void AdvancedFilteringQueries_TranslateCleanlyToPostgresSql()
    {
        using var db = CreateDesignDb();
        var now = DateTimeOffset.UtcNow;
        var fulfillmentName = FulfillmentType.PlatformCourier.ToString();

        var productSql = db.Products
            .AsNoTracking()
            .ActiveCatalog()
            .Where(p => p.Farmer.IsVerified && !p.Farmer.IsSuspended)
            .Where(p => p.Farmer.BusinessProfile != null
                        && p.Farmer.BusinessProfile.ReviewCount > 0
                        && p.Farmer.BusinessProfile.AverageRating >= 4.0m)
            .Where(p => (p.Farmer.BusinessProfile!.ApproxDeliveryHoursMax ?? 24) <= 24)
            .Where(p => p.BasePricePerKg >= 0.2m && p.BasePricePerKg <= 2.0m)
            .Where(p => p.AvailableStockKg >= p.MinOrderKg)
            .Where(p => p.IsHighlighted ||
                        (p.Farmer.BusinessProfile != null &&
                         p.Farmer.BusinessProfile.IsHighlighted &&
                         (p.Farmer.BusinessProfile.HighlightedUntil == null ||
                          p.Farmer.BusinessProfile.HighlightedUntil > now)))
            .Where(p => p.Farmer.BusinessProfile == null ||
                        p.Farmer.BusinessProfile.SupportedFulfillmentTypes.Length == 0 ||
                        p.Farmer.BusinessProfile.SupportedFulfillmentTypes.Contains(fulfillmentName))
            .OrderByDescending(p => p.Farmer.BusinessProfile!.AverageRating)
            .ToQueryString();

        Assert.Contains("AverageRating", productSql);
        Assert.Contains("ApproxDeliveryHoursMax", productSql);
        Assert.Contains("IsHighlighted", productSql);
        Assert.Contains("IsSuspended", productSql);
    }

    [Fact]
    public void AddingNewPriceTierViaDbSet_MarksEntityAsAddedNotModified()
    {
        using var db = CreateDesignDb();
        var existingProduct = new Product
        {
            Id = Guid.NewGuid(),
            FarmerId = Guid.NewGuid(),
            Category = "Tomatoes",
            Title = "Existing",
            AvailableStockKg = 100m,
            MinOrderKg = 10m,
            BasePricePerKg = 1.0m
        };
        db.Attach(existingProduct);

        var newTier = new PriceTier
        {
            Id = Guid.NewGuid(),
            ProductId = existingProduct.Id,
            MinQuantityKg = 50m,
            PricePerKg = 0.8m
        };
        db.PriceTiers.Add(newTier);
        existingProduct.PriceTiers.Add(newTier);

        db.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Added, db.Entry(newTier).State);
    }

    [Fact]
    public void DemoLoginValidator_ValidatesE164PhoneNumbers()
    {
        var validator = new AgroMarket.Api.Features.Auth.DemoLogin.Validator();
        Assert.True(validator.Validate(new AgroMarket.Api.Features.Auth.DemoLogin.Request("+994500000000")).IsValid);
        Assert.False(validator.Validate(new AgroMarket.Api.Features.Auth.DemoLogin.Request("")).IsValid);
        Assert.False(validator.Validate(new AgroMarket.Api.Features.Auth.DemoLogin.Request("123")).IsValid);
    }
}
