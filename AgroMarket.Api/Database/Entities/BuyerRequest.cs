namespace AgroMarket.Api.Database.Entities;

public sealed class BuyerRequest
{
    public Guid Id { get; set; }
    public Guid BuyerId { get; set; }
    public BuyerType BuyerType { get; set; } = BuyerType.Restaurant;
    public string Category { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal QuantityKg { get; set; }
    public DateOnly NeededByDate { get; set; }
    public string Region { get; set; } = string.Empty;
    public string? DeliveryAddress { get; set; }
    public decimal? TargetMaxPricePerKg { get; set; }
    public FulfillmentType FulfillmentType { get; set; } = FulfillmentType.PlatformCourier;
    public bool IsOrganicPreferred { get; set; }
    public string? ContactPhone { get; set; }
    public string? Notes { get; set; }
    public BuyerRequestStatus Status { get; set; } = BuyerRequestStatus.Open;
    public Guid? AcceptedOfferId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User Buyer { get; set; } = null!;
    public ICollection<BuyerRequestOffer> Offers { get; set; } = [];
}

public sealed class BuyerRequestOffer
{
    public Guid Id { get; set; }
    public Guid BuyerRequestId { get; set; }
    public Guid FarmerId { get; set; }
    public decimal OfferedPricePerKg { get; set; }
    public decimal AvailableQuantityKg { get; set; }
    public DateOnly ProposedDeliveryDate { get; set; }
    public string? Message { get; set; }
    public BuyerRequestOfferStatus Status { get; set; } = BuyerRequestOfferStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public BuyerRequest BuyerRequest { get; set; } = null!;
    public User Farmer { get; set; } = null!;
}
