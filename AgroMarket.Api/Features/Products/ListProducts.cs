using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Products;

public static class ListProducts
{
    public static async Task<Ok<PagedResult<ProductDto>>> HandleList(
        AppDbContext db,
        string? category = null,
        string? region = null,
        string? search = null,
        Guid? farmerId = null,
        bool? isOrganic = null,
        decimal? minStockKg = null,
        decimal? minRating = null,
        int? maxDeliveryHours = null,
        decimal? minPrice = null,
        decimal? maxPrice = null,
        decimal? maxMinOrderKg = null,
        string? grade = null,
        bool? inStockOnly = null,
        bool? highlightedOnly = null,
        FulfillmentType? fulfillmentType = null,
        string? sortBy = null,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);
        var now = DateTimeOffset.UtcNow;

        var query = db.Products
            .AsNoTracking()
            .ActiveCatalog()
            .Where(p => p.Farmer.IsVerified && !p.Farmer.IsSuspended);

        var resolvedCategory = ProductSearchHelper.ResolveCategoryFilter(category);
        if (!string.IsNullOrWhiteSpace(resolvedCategory))
        {
            query = query.Where(p => EF.Functions.ILike(p.Category, resolvedCategory));
        }

        var regionPredicate = ProductSearchHelper.BuildRegionPredicate(region);
        if (regionPredicate is not null)
        {
            query = query.Where(regionPredicate);
        }

        var searchPredicate = ProductSearchHelper.BuildSearchPredicate(search);
        if (searchPredicate is not null)
        {
            query = query.Where(searchPredicate);
        }

        if (farmerId.HasValue)
        {
            query = query.Where(p => p.FarmerId == farmerId.Value);
        }

        if (isOrganic.HasValue)
        {
            query = query.Where(p => p.Metadata.IsOrganic == isOrganic.Value);
        }

        if (minStockKg.HasValue)
        {
            query = query.Where(p => p.AvailableStockKg >= minStockKg.Value);
        }

        if (inStockOnly == true)
        {
            query = query.Where(p => p.AvailableStockKg >= p.MinOrderKg);
        }

        if (minRating.HasValue)
        {
            query = query.Where(p =>
                p.Farmer.BusinessProfile != null &&
                p.Farmer.BusinessProfile.ReviewCount > 0 &&
                p.Farmer.BusinessProfile.AverageRating >= minRating.Value);
        }

        if (maxDeliveryHours.HasValue)
        {
            query = query.Where(p =>
                p.Farmer.BusinessProfile != null &&
                (p.Farmer.BusinessProfile.ApproxDeliveryHoursMax ?? p.Farmer.BusinessProfile.ApproxDeliveryHoursMin ?? 24) <= maxDeliveryHours.Value);
        }

        if (minPrice.HasValue)
        {
            query = query.Where(p => p.BasePricePerKg >= minPrice.Value);
        }

        if (maxPrice.HasValue)
        {
            query = query.Where(p => p.BasePricePerKg <= maxPrice.Value);
        }

        if (maxMinOrderKg.HasValue)
        {
            query = query.Where(p => p.MinOrderKg <= maxMinOrderKg.Value);
        }

        if (!string.IsNullOrWhiteSpace(grade))
        {
            var gradeTerm = $"%{grade.Trim()}%";
            query = query.Where(p => p.Metadata.Grade != null && EF.Functions.ILike(p.Metadata.Grade, gradeTerm));
        }

        if (highlightedOnly == true)
        {
            query = query.Where(p =>
                p.IsHighlighted ||
                (p.Farmer.BusinessProfile != null &&
                 p.Farmer.BusinessProfile.IsHighlighted &&
                 (p.Farmer.BusinessProfile.HighlightedUntil == null || p.Farmer.BusinessProfile.HighlightedUntil > now)));
        }

        if (fulfillmentType.HasValue)
        {
            var fulfillmentName = fulfillmentType.Value.ToString();
            query = query.Where(p =>
                p.Farmer.BusinessProfile == null ||
                p.Farmer.BusinessProfile.SupportedFulfillmentTypes.Length == 0 ||
                p.Farmer.BusinessProfile.SupportedFulfillmentTypes.Contains(fulfillmentName));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        IOrderedQueryable<Product> orderedQuery = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "rating_desc" => query
                .OrderByDescending(p => p.Farmer.BusinessProfile != null ? p.Farmer.BusinessProfile.AverageRating : 0m)
                .ThenByDescending(p => p.Farmer.BusinessProfile != null ? p.Farmer.BusinessProfile.ReviewCount : 0)
                .ThenByDescending(p => p.UpdatedAt),
            "delivery_asc" => query
                .OrderBy(p => p.Farmer.BusinessProfile != null
                    ? (p.Farmer.BusinessProfile.ApproxDeliveryHoursMax ?? p.Farmer.BusinessProfile.ApproxDeliveryHoursMin ?? 24)
                    : 24)
                .ThenByDescending(p => p.Farmer.BusinessProfile != null ? p.Farmer.BusinessProfile.AverageRating : 0m)
                .ThenByDescending(p => p.UpdatedAt),
            "price_asc" => query
                .OrderBy(p => p.BasePricePerKg)
                .ThenByDescending(p => p.UpdatedAt),
            "price_desc" => query
                .OrderByDescending(p => p.BasePricePerKg)
                .ThenByDescending(p => p.UpdatedAt),
            "newest" => query
                .OrderByDescending(p => p.UpdatedAt),
            _ => query
                .OrderByDescending(p => p.IsHighlighted ||
                    (p.Farmer.BusinessProfile != null &&
                     p.Farmer.BusinessProfile.IsHighlighted &&
                     (p.Farmer.BusinessProfile.HighlightedUntil == null || p.Farmer.BusinessProfile.HighlightedUntil > now)))
                .ThenByDescending(p => p.HighlightPriority)
                .ThenByDescending(p => p.Farmer.BusinessProfile != null ? p.Farmer.BusinessProfile.HighlightPriority : 0)
                .ThenByDescending(p => p.UpdatedAt)
        };

        var entities = await orderedQuery
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Include(p => p.PriceTiers)
            .Include(p => p.Farmer)
                .ThenInclude(f => f.BusinessProfile)
            .ToListAsync(cancellationToken);

        var items = entities
            .Select(p => ProductMappings.ToDto(p, ProductMappings.ToFarmerSummary(p.Farmer, now)))
            .ToList();

        return TypedResults.Ok(PagedResult<ProductDto>.Create(items, normalizedPage, normalizedSize, totalCount));
    }

    public static async Task<Ok<PagedResult<ProductDto>>> HandleListMine(
        ClaimsPrincipal principal,
        AppDbContext db,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var farmerId = principal.GetUserId();
        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);

        var query = db.Products
            .AsNoTracking()
            .NotDeleted()
            .Where(p => p.FarmerId == farmerId);

        var totalCount = await query.CountAsync(cancellationToken);

        var entities = await query
            .OrderByDescending(p => p.UpdatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Include(p => p.PriceTiers)
            .ToListAsync(cancellationToken);

        var items = entities
            .Select(p => ProductMappings.ToDto(p, null))
            .ToList();

        return TypedResults.Ok(PagedResult<ProductDto>.Create(items, normalizedPage, normalizedSize, totalCount));
    }

    public static async Task<Results<Ok<ProductDto>, ProblemHttpResult>> HandleGetById(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var entity = await db.Products
            .AsNoTracking()
            .NotDeleted()
            .Include(p => p.PriceTiers)
            .Include(p => p.Farmer)
                .ThenInclude(f => f.BusinessProfile)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return entity is null
            ? TypedResults.Problem(title: "Product not found", statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(ProductMappings.ToDto(entity, ProductMappings.ToFarmerSummary(entity.Farmer, now)));
    }
}
