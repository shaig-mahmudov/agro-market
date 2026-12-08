using AgroMarket.Api.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Database;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PriceTier> PriceTiers => Set<PriceTier>();
    public DbSet<CheckoutGroup> CheckoutGroups => Set<CheckoutGroup>();
    public DbSet<DeliveryRun> DeliveryRuns => Set<DeliveryRun>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<FarmerReview> FarmerReviews => Set<FarmerReview>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<FraudAlert> FraudAlerts => Set<FraudAlert>();
    public DbSet<SecurityAuditLog> SecurityAuditLogs => Set<SecurityAuditLog>();
    public DbSet<BuyerRequest> BuyerRequests => Set<BuyerRequest>();
    public DbSet<BuyerRequestOffer> BuyerRequestOffers => Set<BuyerRequestOffer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
