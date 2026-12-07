using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AgroMarket.Api.Features.Products;

public sealed record PriceTierInput(decimal MinQuantityKg, decimal PricePerKg);

public sealed record PriceTierDto(Guid Id, decimal MinQuantityKg, decimal PricePerKg);

public sealed record ProductMetadataDto(
    string? Variety,
    DateOnly? HarvestDate,
    string? Grade,
    string? Packaging,
    bool IsOrganic);

public sealed record FarmerSummaryDto(
    Guid Id,
    string FullName,
    string? BusinessName,
    string? Region,
    decimal AverageRating = 0m,
    int ReviewCount = 0,
    int? ApproxDeliveryHoursMin = null,
    int? ApproxDeliveryHoursMax = null,
    bool IsHighlighted = false,
    string? HighlightBadge = null,
    bool IsTopRated = false);

public sealed record ProductDto(
    Guid Id,
    Guid FarmerId,
    string Category,
    string Title,
    string? Description,
    decimal AvailableStockKg,
    decimal MinOrderKg,
    decimal BasePricePerKg,
    ProductMetadataDto Metadata,
    string[] ImageUrls,
    bool IsActive,
    DateTimeOffset UpdatedAt,
    uint RowVersion,
    IReadOnlyList<PriceTierDto> PriceTiers,
    FarmerSummaryDto? Farmer = null,
    StockStatus StockStatus = StockStatus.InStock,
    decimal? LowStockThresholdKg = null,
    bool AutoPauseWhenOutOfStock = true,
    bool IsAutoPaused = false,
    decimal? DailyAutoRestockKg = null,
    bool IsHighlighted = false);

public static class ProductMappings
{
    public static bool IsFarmerHighlightedActive(BusinessProfile? bp, DateTimeOffset now)
        => bp is not null && bp.IsHighlighted && (bp.HighlightedUntil is null || bp.HighlightedUntil > now);

    public static bool IsFarmerTopRated(BusinessProfile? bp, bool isSuspended = false)
        => bp is not null && !isSuspended && bp.AverageRating >= 4.5m && bp.ReviewCount >= 3;

    public static FarmerSummaryDto ToFarmerSummary(User farmer, DateTimeOffset? now = null)
    {
        var ts = now ?? DateTimeOffset.UtcNow;
        var bp = farmer.BusinessProfile;
        var highlighted = IsFarmerHighlightedActive(bp, ts);
        return new FarmerSummaryDto(
            farmer.Id,
            farmer.FullName,
            bp?.BusinessName,
            bp?.Region,
            bp?.AverageRating ?? 0m,
            bp?.ReviewCount ?? 0,
            bp?.ApproxDeliveryHoursMin,
            bp?.ApproxDeliveryHoursMax,
            highlighted,
            highlighted ? bp?.HighlightBadge : null,
            IsFarmerTopRated(bp, farmer.IsSuspended));
    }

    public static ProductMetadata ToEntity(ProductMetadataDto? dto)
        => dto is null
            ? new ProductMetadata()
            : new ProductMetadata
            {
                Variety = dto.Variety?.Trim(),
                HarvestDate = dto.HarvestDate,
                Grade = dto.Grade?.Trim(),
                Packaging = dto.Packaging?.Trim(),
                IsOrganic = dto.IsOrganic
            };

    public static ProductDto ToDto(Product product, FarmerSummaryDto? farmer = null) => new(
        product.Id,
        product.FarmerId,
        product.Category,
        product.Title,
        product.Description,
        product.AvailableStockKg,
        product.MinOrderKg,
        product.BasePricePerKg,
        new ProductMetadataDto(
            product.Metadata.Variety,
            product.Metadata.HarvestDate,
            product.Metadata.Grade,
            product.Metadata.Packaging,
            product.Metadata.IsOrganic),
        product.ImageUrls,
        product.IsActive,
        product.UpdatedAt,
        product.RowVersion,
        product.PriceTiers
            .OrderBy(t => t.MinQuantityKg)
            .Select(t => new PriceTierDto(t.Id, t.MinQuantityKg, t.PricePerKg))
            .ToList(),
        farmer,
        StockControlService.ComputeStockStatus(product),
        product.LowStockThresholdKg,
        product.AutoPauseWhenOutOfStock,
        product.IsAutoPaused,
        product.DailyAutoRestockKg,
        product.IsHighlighted);

    public static decimal CalculateUnitPrice(decimal basePricePerKg, IEnumerable<PriceTier> tiers, decimal quantityKg)
    {
        var matchedTier = tiers
            .Where(t => quantityKg >= t.MinQuantityKg)
            .OrderByDescending(t => t.MinQuantityKg)
            .FirstOrDefault();

        return matchedTier?.PricePerKg ?? basePricePerKg;
    }

    public static bool HasUniqueTierQuantities(IReadOnlyList<PriceTierInput>? tiers)
    {
        if (tiers is null || tiers.Count == 0)
        {
            return true;
        }

        return tiers.Select(t => t.MinQuantityKg).Distinct().Count() == tiers.Count;
    }

    public static async Task<Results<Ok<MediaUploadResult>, ProblemHttpResult>> HandleUploadProductImage(
        IFormFile? file,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IImageStorageService imageStorage,
        CancellationToken cancellationToken)
    {
        var role = principal.GetUserRole();
        if (role is not (UserRole.Farmer or UserRole.Admin))
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only verified farmers or admins can upload produce photos.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (file is null)
        {
            return TypedResults.Problem(
                title: "Missing image file",
                detail: "Multipart form field 'file' is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = principal.GetUserId();
        var publicBaseUrl = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}{httpContext.Request.PathBase}";

        try
        {
            var result = await imageStorage.ConvertToWebpAndStoreAsync(
                db,
                userId,
                "products",
                file,
                publicBaseUrl,
                cancellationToken);

            return TypedResults.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return TypedResults.Problem(
                title: "Invalid image upload",
                detail: ex.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
