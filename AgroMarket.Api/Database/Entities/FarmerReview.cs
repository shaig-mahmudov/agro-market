namespace AgroMarket.Api.Database.Entities;

public sealed class FarmerReview
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid RestaurantId { get; set; }

    public int QualityRating { get; set; }
    public int AccuracyRating { get; set; }
    public int PackagingRating { get; set; }
    public int DeliveryRating { get; set; }
    public int CommunicationRating { get; set; }
    public int ValueRating { get; set; }
    public decimal OverallRating { get; set; }

    public string? Comment { get; set; }
    public string[] PhotoUrls { get; set; } = [];
    public string? FarmerReply { get; set; }
    public DateTimeOffset? FarmerRepliedAt { get; set; }

    public ReviewModerationStatus ModerationStatus { get; set; } = ReviewModerationStatus.Published;
    public string? ModerationNote { get; set; }
    public string? ReviewerIpAddress { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Order Order { get; set; } = null!;
    public User Farmer { get; set; } = null!;
    public User Restaurant { get; set; } = null!;
}
