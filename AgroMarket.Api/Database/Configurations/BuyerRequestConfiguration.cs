using AgroMarket.Api.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroMarket.Api.Database.Configurations;

public sealed class BuyerRequestConfiguration : IEntityTypeConfiguration<BuyerRequest>
{
    public void Configure(EntityTypeBuilder<BuyerRequest> builder)
    {
        builder.ToTable("buyer_requests");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.BuyerType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(r => r.Category)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(r => r.ProductName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(r => r.QuantityKg)
            .HasPrecision(12, 2);

        builder.Property(r => r.Region)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(r => r.DeliveryAddress)
            .HasMaxLength(400);

        builder.Property(r => r.TargetMaxPricePerKg)
            .HasPrecision(12, 2);

        builder.Property(r => r.FulfillmentType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(r => r.ContactPhone)
            .HasMaxLength(32);

        builder.Property(r => r.Notes)
            .HasMaxLength(1500);

        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(r => new { r.Status, r.NeededByDate });
        builder.HasIndex(r => new { r.Category, r.Status });
        builder.HasIndex(r => new { r.BuyerType, r.Status });
        builder.HasIndex(r => new { r.BuyerId, r.CreatedAt });

        builder.HasOne(r => r.Buyer)
            .WithMany()
            .HasForeignKey(r => r.BuyerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BuyerRequestOfferConfiguration : IEntityTypeConfiguration<BuyerRequestOffer>
{
    public void Configure(EntityTypeBuilder<BuyerRequestOffer> builder)
    {
        builder.ToTable("buyer_request_offers");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.OfferedPricePerKg)
            .HasPrecision(12, 2);

        builder.Property(o => o.AvailableQuantityKg)
            .HasPrecision(12, 2);

        builder.Property(o => o.Message)
            .HasMaxLength(1000);

        builder.Property(o => o.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(o => new { o.BuyerRequestId, o.FarmerId }).IsUnique();
        builder.HasIndex(o => new { o.FarmerId, o.CreatedAt });
        builder.HasIndex(o => new { o.BuyerRequestId, o.Status });

        builder.HasOne(o => o.BuyerRequest)
            .WithMany(r => r.Offers)
            .HasForeignKey(o => o.BuyerRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(o => o.Farmer)
            .WithMany()
            .HasForeignKey(o => o.FarmerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
