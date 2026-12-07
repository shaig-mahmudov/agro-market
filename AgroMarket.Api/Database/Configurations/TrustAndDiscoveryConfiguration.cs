using AgroMarket.Api.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroMarket.Api.Database.Configurations;

public sealed class FarmerReviewConfiguration : IEntityTypeConfiguration<FarmerReview>
{
    public void Configure(EntityTypeBuilder<FarmerReview> builder)
    {
        builder.ToTable("farmer_reviews");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.OverallRating).HasPrecision(3, 2);
        builder.Property(r => r.Comment).HasMaxLength(1000);
        builder.Property(r => r.PhotoUrls).HasColumnType("text[]");
        builder.Property(r => r.FarmerReply).HasMaxLength(1000);
        builder.Property(r => r.ModerationNote).HasMaxLength(500);
        builder.Property(r => r.ReviewerIpAddress).HasMaxLength(64);
        builder.Property(r => r.ModerationStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(r => r.OrderId).IsUnique();
        builder.HasIndex(r => new { r.FarmerId, r.ModerationStatus, r.CreatedAt });
        builder.HasIndex(r => new { r.RestaurantId, r.CreatedAt });

        builder.HasOne(r => r.Order)
            .WithOne(o => o.Review)
            .HasForeignKey<FarmerReview>(r => r.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.Farmer)
            .WithMany()
            .HasForeignKey(r => r.FarmerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Restaurant)
            .WithMany()
            .HasForeignKey(r => r.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements");

        builder.HasKey(sm => sm.Id);

        builder.Property(sm => sm.MovementType)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(sm => sm.DeltaKg).HasPrecision(12, 2);
        builder.Property(sm => sm.BalanceBeforeKg).HasPrecision(12, 2);
        builder.Property(sm => sm.BalanceAfterKg).HasPrecision(12, 2);
        builder.Property(sm => sm.Reason).HasMaxLength(300);

        builder.HasIndex(sm => new { sm.ProductId, sm.CreatedAt });
        builder.HasIndex(sm => sm.OrderId);

        builder.HasOne(sm => sm.Product)
            .WithMany()
            .HasForeignKey(sm => sm.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(sm => sm.Order)
            .WithMany()
            .HasForeignKey(sm => sm.OrderId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(sm => sm.ActorUser)
            .WithMany()
            .HasForeignKey(sm => sm.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class FraudAlertConfiguration : IEntityTypeConfiguration<FraudAlert>
{
    public void Configure(EntityTypeBuilder<FraudAlert> builder)
    {
        builder.ToTable("fraud_alerts");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.RuleCode)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(a => a.Category)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.Severity)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.Summary)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(a => a.MetadataJson)
            .HasColumnType("jsonb");

        builder.Property(a => a.ResolutionNote)
            .HasMaxLength(500);

        builder.HasIndex(a => new { a.Status, a.Severity, a.CreatedAt });
        builder.HasIndex(a => new { a.SubjectUserId, a.CreatedAt });
        builder.HasIndex(a => a.RuleCode);

        builder.HasOne(a => a.SubjectUser)
            .WithMany()
            .HasForeignKey(a => a.SubjectUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(a => a.ResolvedByUser)
            .WithMany()
            .HasForeignKey(a => a.ResolvedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class SecurityAuditLogConfiguration : IEntityTypeConfiguration<SecurityAuditLog>
{
    public void Configure(EntityTypeBuilder<SecurityAuditLog> builder)
    {
        builder.ToTable("security_audit_logs");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Action)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(l => l.TargetType)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(l => l.TargetId)
            .HasMaxLength(128);

        builder.Property(l => l.IpAddress)
            .HasMaxLength(64);

        builder.Property(l => l.DetailsJson)
            .HasColumnType("jsonb");

        builder.HasIndex(l => l.CreatedAt);
        builder.HasIndex(l => new { l.ActorUserId, l.CreatedAt });
    }
}
