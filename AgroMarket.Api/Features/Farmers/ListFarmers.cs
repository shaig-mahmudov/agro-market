using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Products;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Farmers;

public static class ListFarmers
{
    public static async Task<Ok<PagedResult<FarmerDirectoryItemDto>>> HandleList(
        AppDbContext db,
        string? search = null,
        string? region = null,
        string? category = null,
        decimal? minRating = null,
        int? maxDeliveryHours = null,
        bool? isOrganic = null,
        bool? highlightedOnly = null,
        FulfillmentType? fulfillmentType = null,
        string? sortBy = null,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);
        var now = DateTimeOffset.UtcNow;

        var baseQuery = db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Farmer && u.IsVerified && !u.IsSuspended);

        var regionPredicate = ProductSearchHelper.BuildFarmerRegionPredicate(region);
        if (regionPredicate is not null)
        {
            baseQuery = baseQuery.Where(regionPredicate);
        }

        var resolvedCategory = ProductSearchHelper.ResolveCategoryFilter(category);
        if (!string.IsNullOrWhiteSpace(resolvedCategory))
        {
            baseQuery = baseQuery.Where(u => u.Products.Any(p =>
                !p.IsDeleted && p.IsActive && EF.Functions.ILike(p.Category, resolvedCategory)));
        }

        if (minRating.HasValue)
        {
            baseQuery = baseQuery.Where(u =>
                u.BusinessProfile != null &&
                u.BusinessProfile.ReviewCount > 0 &&
                u.BusinessProfile.AverageRating >= minRating.Value);
        }

        if (maxDeliveryHours.HasValue)
        {
            baseQuery = baseQuery.Where(u =>
                u.BusinessProfile != null &&
                (u.BusinessProfile.ApproxDeliveryHoursMax ?? u.BusinessProfile.ApproxDeliveryHoursMin ?? 24) <= maxDeliveryHours.Value);
        }

        if (isOrganic == true)
        {
            baseQuery = baseQuery.Where(u => u.Products.Any(p => !p.IsDeleted && p.IsActive && p.Metadata.IsOrganic));
        }

        if (highlightedOnly == true)
        {
            baseQuery = baseQuery.Where(u =>
                u.BusinessProfile != null &&
                u.BusinessProfile.IsHighlighted &&
                (u.BusinessProfile.HighlightedUntil == null || u.BusinessProfile.HighlightedUntil > now));
        }

        if (fulfillmentType.HasValue)
        {
            var name = fulfillmentType.Value.ToString();
            baseQuery = baseQuery.Where(u =>
                u.BusinessProfile == null ||
                u.BusinessProfile.SupportedFulfillmentTypes.Length == 0 ||
                u.BusinessProfile.SupportedFulfillmentTypes.Contains(name));
        }

        var query = baseQuery;
        var farmerSearchPredicate = ProductSearchHelper.BuildFarmerSearchPredicate(search);
        if (farmerSearchPredicate is not null)
        {
            query = query.Where(farmerSearchPredicate);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Fuzzy fallback for farmers directory when strict ILIKE finds 0 results
        if (totalCount == 0 && !string.IsNullOrWhiteSpace(search))
        {
            var candidates = await baseQuery
                .Take(200)
                .Include(u => u.BusinessProfile)
                .Include(u => u.Products.Where(p => !p.IsDeleted && p.IsActive))
                .ToListAsync(cancellationToken);

            var scored = candidates
                .Select(f =>
                {
                    var fields = new List<string?>
                    {
                        f.FullName,
                        f.BusinessProfile?.BusinessName,
                        f.BusinessProfile?.Region
                    };
                    foreach (var p in f.Products)
                    {
                        fields.Add(p.Title);
                        fields.Add(p.Category);
                    }
                    return new
                    {
                        Farmer = f,
                        Score = ProductSearchHelper.ComputeFuzzyRecordScore(search, fields.ToArray())
                    };
                })
                .Where(x => x.Score >= 0.60)
                .OrderByDescending(x => x.Score)
                .ToList();

            var fuzzyPage = scored
                .Skip((normalizedPage - 1) * normalizedSize)
                .Take(normalizedSize)
                .Select(x => ToDirectoryItem(x.Farmer, now))
                .ToList();

            return TypedResults.Ok(PagedResult<FarmerDirectoryItemDto>.Create(fuzzyPage, normalizedPage, normalizedSize, scored.Count));
        }

        IOrderedQueryable<User> ordered = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "rating_desc" => query
                .OrderByDescending(u => u.BusinessProfile != null ? u.BusinessProfile.AverageRating : 0m)
                .ThenByDescending(u => u.BusinessProfile != null ? u.BusinessProfile.ReviewCount : 0),
            "delivery_asc" => query
                .OrderBy(u => u.BusinessProfile != null
                    ? (u.BusinessProfile.ApproxDeliveryHoursMax ?? u.BusinessProfile.ApproxDeliveryHoursMin ?? 24)
                    : 24)
                .ThenByDescending(u => u.BusinessProfile != null ? u.BusinessProfile.AverageRating : 0m),
            "reviews_desc" => query
                .OrderByDescending(u => u.BusinessProfile != null ? u.BusinessProfile.ReviewCount : 0)
                .ThenByDescending(u => u.BusinessProfile != null ? u.BusinessProfile.AverageRating : 0m),
            _ => query
                .OrderByDescending(u => u.BusinessProfile != null &&
                    u.BusinessProfile.IsHighlighted &&
                    (u.BusinessProfile.HighlightedUntil == null || u.BusinessProfile.HighlightedUntil > now))
                .ThenByDescending(u => u.BusinessProfile != null ? u.BusinessProfile.HighlightPriority : 0)
                .ThenByDescending(u => u.BusinessProfile != null ? u.BusinessProfile.AverageRating : 0m)
                .ThenByDescending(u => u.CreatedAt)
        };

        var farmers = await ordered
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Include(u => u.BusinessProfile)
            .Include(u => u.Products.Where(p => !p.IsDeleted && p.IsActive))
            .ToListAsync(cancellationToken);

        var items = farmers.Select(f => ToDirectoryItem(f, now)).ToList();
        return TypedResults.Ok(PagedResult<FarmerDirectoryItemDto>.Create(items, normalizedPage, normalizedSize, totalCount));
    }

    public static async Task<Ok<IReadOnlyList<HighlightedFarmerDto>>> HandleListHighlighted(
        AppDbContext db,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var maxCount = Math.Clamp(limit ?? 6, 1, 20);
        var now = DateTimeOffset.UtcNow;

        var highlightedFarmers = await db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Farmer
                        && u.IsVerified
                        && !u.IsSuspended
                        && u.BusinessProfile != null
                        && ((u.BusinessProfile.IsHighlighted
                             && (u.BusinessProfile.HighlightedUntil == null || u.BusinessProfile.HighlightedUntil > now))
                            || (u.BusinessProfile.AverageRating >= 4.5m && u.BusinessProfile.ReviewCount >= 3)))
            .OrderByDescending(u => u.BusinessProfile!.IsHighlighted
                                    && (u.BusinessProfile.HighlightedUntil == null || u.BusinessProfile.HighlightedUntil > now))
            .ThenByDescending(u => u.BusinessProfile!.HighlightPriority)
            .ThenByDescending(u => u.BusinessProfile!.AverageRating)
            .Take(maxCount)
            .Include(u => u.BusinessProfile)
            .Include(u => u.Products.Where(p => !p.IsDeleted && p.IsActive))
                .ThenInclude(p => p.PriceTiers)
            .ToListAsync(cancellationToken);

        // Exclude farmers with open High/Critical fraud alerts from automatic Top Rated highlights
        var candidateIds = highlightedFarmers.Select(f => f.Id).ToList();
        var flaggedFarmerIds = await db.FraudAlerts
            .AsNoTracking()
            .Where(a => a.SubjectUserId != null
                        && candidateIds.Contains(a.SubjectUserId.Value)
                        && (a.Status == FraudAlertStatus.Open || a.Status == FraudAlertStatus.Investigating)
                        && (a.Severity == FraudAlertSeverity.High || a.Severity == FraudAlertSeverity.Critical))
            .Select(a => a.SubjectUserId!.Value)
            .Distinct()
            .ToHashSetAsync(cancellationToken);

        var result = new List<HighlightedFarmerDto>();
        foreach (var farmer in highlightedFarmers)
        {
            var manuallyHighlighted = ProductMappings.IsFarmerHighlightedActive(farmer.BusinessProfile, now);
            if (!manuallyHighlighted && flaggedFarmerIds.Contains(farmer.Id))
            {
                continue;
            }

            var summary = ProductMappings.ToFarmerSummary(farmer, now);
            var topProducts = farmer.Products
                .OrderByDescending(p => p.IsHighlighted)
                .ThenByDescending(p => p.HighlightPriority)
                .ThenByDescending(p => p.UpdatedAt)
                .Take(3)
                .Select(p => ProductMappings.ToDto(p, summary))
                .ToList();

            result.Add(new HighlightedFarmerDto(ToDirectoryItem(farmer, now), topProducts));
        }

        return TypedResults.Ok<IReadOnlyList<HighlightedFarmerDto>>(result);
    }

    private static FarmerDirectoryItemDto ToDirectoryItem(User farmer, DateTimeOffset now)
    {
        var bp = farmer.BusinessProfile;
        var highlighted = ProductMappings.IsFarmerHighlightedActive(bp, now);
        var activeProducts = farmer.Products.Where(p => !p.IsDeleted && p.IsActive).ToList();
        var categories = activeProducts
            .Select(p => p.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        return new FarmerDirectoryItemDto(
            farmer.Id,
            farmer.FullName,
            bp?.BusinessName,
            bp?.Region,
            bp?.PreferredDeliveryWindow,
            bp?.ApproxDeliveryHoursMin,
            bp?.ApproxDeliveryHoursMax,
            bp?.SupportedFulfillmentTypes ?? [],
            bp?.AverageRating ?? 0m,
            bp?.ReviewCount ?? 0,
            bp?.AvgQualityRating ?? 0m,
            bp?.AvgAccuracyRating ?? 0m,
            bp?.AvgPackagingRating ?? 0m,
            bp?.AvgDeliveryRating ?? 0m,
            bp?.AvgCommunicationRating ?? 0m,
            bp?.AvgValueRating ?? 0m,
            highlighted,
            highlighted ? bp?.HighlightBadge : null,
            bp?.HighlightPriority ?? 0,
            ProductMappings.IsFarmerTopRated(bp, farmer.IsSuspended),
            activeProducts.Count,
            categories,
            activeProducts.Any(p => p.Metadata.IsOrganic));
    }
}
