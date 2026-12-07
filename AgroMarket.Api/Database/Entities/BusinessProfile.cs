namespace AgroMarket.Api.Database.Entities;

public sealed class BusinessProfile
{
    public Guid UserId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? PreferredDeliveryWindow { get; set; }
    public string? TaxId { get; set; }

    // Discovery & Delivery Estimation
    public int? ApproxDeliveryHoursMin { get; set; }
    public int? ApproxDeliveryHoursMax { get; set; }
    public string[] SupportedFulfillmentTypes { get; set; } = ["PlatformCourier", "FarmerDelivery", "BuyerPickup"];

    // Highlighted Farmer
    public bool IsHighlighted { get; set; }
    public string? HighlightBadge { get; set; }
    public int HighlightPriority { get; set; }
    public DateTimeOffset? HighlightedUntil { get; set; }

    // Cached Rating Aggregates
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public decimal AvgQualityRating { get; set; }
    public decimal AvgAccuracyRating { get; set; }
    public decimal AvgPackagingRating { get; set; }
    public decimal AvgDeliveryRating { get; set; }
    public decimal AvgCommunicationRating { get; set; }
    public decimal AvgValueRating { get; set; }

    public User User { get; set; } = null!;
}
