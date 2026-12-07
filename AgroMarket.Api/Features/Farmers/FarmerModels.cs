using AgroMarket.Api.Features.Products;

namespace AgroMarket.Api.Features.Farmers;

public sealed record FarmerDirectoryItemDto(
    Guid Id,
    string FullName,
    string? BusinessName,
    string? Region,
    string? PreferredDeliveryWindow,
    int? ApproxDeliveryHoursMin,
    int? ApproxDeliveryHoursMax,
    string[] SupportedFulfillmentTypes,
    decimal AverageRating,
    int ReviewCount,
    decimal AvgQualityRating,
    decimal AvgAccuracyRating,
    decimal AvgPackagingRating,
    decimal AvgDeliveryRating,
    decimal AvgCommunicationRating,
    decimal AvgValueRating,
    bool IsHighlighted,
    string? HighlightBadge,
    int HighlightPriority,
    bool IsTopRated,
    int ActiveProductCount,
    IReadOnlyList<string> Categories,
    bool HasOrganicProducts);

public sealed record HighlightedFarmerDto(
    FarmerDirectoryItemDto Farmer,
    IReadOnlyList<ProductDto> TopProducts);
