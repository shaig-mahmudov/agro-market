using AgroMarket.Api.Database.Entities;

namespace AgroMarket.Api.Features.BuyerRequests;

public sealed record BuyerRequestBuyerSummaryDto(
    Guid Id,
    string FullName,
    string? BusinessName,
    string? Region,
    bool IsVerified,
    string? PhoneNumber);

public sealed record BuyerRequestOfferDto(
    Guid Id,
    Guid BuyerRequestId,
    Guid FarmerId,
    string FarmerName,
    string? FarmerBusinessName,
    string? FarmerRegion,
    string? FarmerPhoneNumber,
    decimal FarmerAverageRating,
    int FarmerReviewCount,
    bool FarmerIsVerified,
    decimal OfferedPricePerKg,
    decimal AvailableQuantityKg,
    DateOnly ProposedDeliveryDate,
    string? Message,
    BuyerRequestOfferStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record BuyerRequestDto(
    Guid Id,
    Guid BuyerId,
    BuyerType BuyerType,
    string Category,
    string ProductName,
    decimal QuantityKg,
    DateOnly NeededByDate,
    string Region,
    string? DeliveryAddress,
    decimal? TargetMaxPricePerKg,
    FulfillmentType FulfillmentType,
    bool IsOrganicPreferred,
    string? ContactPhone,
    string? Notes,
    BuyerRequestStatus Status,
    Guid? AcceptedOfferId,
    int OfferCount,
    decimal? LowestOfferPricePerKg,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    BuyerRequestBuyerSummaryDto Buyer,
    BuyerRequestOfferDto? MyOffer,
    IReadOnlyList<BuyerRequestOfferDto> Offers);

public sealed record FarmerSentOfferItemDto(
    BuyerRequestOfferDto Offer,
    BuyerRequestDto Request);

public static class BuyerRequestMappings
{
    public static BuyerRequestStatus ComputeEffectiveStatus(BuyerRequest entity, DateOnly today)
    {
        if (entity.Status == BuyerRequestStatus.Open && entity.NeededByDate < today)
        {
            return BuyerRequestStatus.Expired;
        }

        return entity.Status;
    }

    public static BuyerRequestOfferDto ToOfferDto(BuyerRequestOffer offer, bool includeFarmerPhone)
    {
        var profile = offer.Farmer?.BusinessProfile;
        return new BuyerRequestOfferDto(
            offer.Id,
            offer.BuyerRequestId,
            offer.FarmerId,
            offer.Farmer?.FullName ?? string.Empty,
            profile?.BusinessName,
            profile?.Region,
            includeFarmerPhone ? offer.Farmer?.PhoneNumber : null,
            profile?.AverageRating ?? 0m,
            profile?.ReviewCount ?? 0,
            offer.Farmer?.IsVerified ?? false,
            offer.OfferedPricePerKg,
            offer.AvailableQuantityKg,
            offer.ProposedDeliveryDate,
            offer.Message,
            offer.Status,
            offer.CreatedAt,
            offer.UpdatedAt);
    }

    public static BuyerRequestDto ToDto(
        BuyerRequest entity,
        Guid? viewerUserId,
        UserRole? viewerRole,
        DateOnly today)
    {
        var isOwnerOrAdmin = (viewerUserId.HasValue && viewerUserId.Value == entity.BuyerId)
            || viewerRole == UserRole.Admin;
        var canSeeBuyerContact = isOwnerOrAdmin || viewerRole == UserRole.Farmer;

        var activeOffers = entity.Offers
            .Where(o => o.Status is BuyerRequestOfferStatus.Pending or BuyerRequestOfferStatus.Accepted)
            .ToList();

        var offerCount = activeOffers.Count;
        var lowestOffer = activeOffers.Count > 0
            ? activeOffers.Min(o => o.OfferedPricePerKg)
            : (decimal?)null;

        BuyerRequestOfferDto? myOffer = null;
        if (viewerUserId.HasValue)
        {
            var own = entity.Offers.FirstOrDefault(o => o.FarmerId == viewerUserId.Value);
            if (own is not null)
            {
                myOffer = ToOfferDto(own, includeFarmerPhone: true);
            }
        }

        IReadOnlyList<BuyerRequestOfferDto> visibleOffers = isOwnerOrAdmin
            ? entity.Offers
                .Where(o => o.Status != BuyerRequestOfferStatus.Withdrawn)
                .OrderBy(o => o.Status == BuyerRequestOfferStatus.Accepted ? 0
                    : o.Status == BuyerRequestOfferStatus.Pending ? 1 : 2)
                .ThenBy(o => o.OfferedPricePerKg)
                .ThenByDescending(o => o.CreatedAt)
                .Select(o => ToOfferDto(o, includeFarmerPhone: true))
                .ToList()
            : [];

        var buyerProfile = entity.Buyer?.BusinessProfile;
        var effectivePhone = string.IsNullOrWhiteSpace(entity.ContactPhone)
            ? entity.Buyer?.PhoneNumber
            : entity.ContactPhone;

        var buyerSummary = new BuyerRequestBuyerSummaryDto(
            entity.BuyerId,
            entity.Buyer?.FullName ?? string.Empty,
            buyerProfile?.BusinessName,
            buyerProfile?.Region,
            entity.Buyer?.IsVerified ?? false,
            canSeeBuyerContact ? effectivePhone : null);

        return new BuyerRequestDto(
            entity.Id,
            entity.BuyerId,
            entity.BuyerType,
            entity.Category,
            entity.ProductName,
            entity.QuantityKg,
            entity.NeededByDate,
            entity.Region,
            canSeeBuyerContact ? entity.DeliveryAddress : null,
            entity.TargetMaxPricePerKg,
            entity.FulfillmentType,
            entity.IsOrganicPreferred,
            canSeeBuyerContact ? effectivePhone : null,
            entity.Notes,
            ComputeEffectiveStatus(entity, today),
            entity.AcceptedOfferId,
            offerCount,
            lowestOffer,
            entity.CreatedAt,
            entity.UpdatedAt,
            buyerSummary,
            myOffer,
            visibleOffers);
    }
}
