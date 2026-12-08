using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Products;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.BuyerRequests;

public static class ListBuyerRequests
{
    public static async Task<Ok<PagedResult<BuyerRequestDto>>> HandleList(
        ClaimsPrincipal principal,
        AppDbContext db,
        string? search = null,
        string? category = null,
        BuyerType? buyerType = null,
        string? region = null,
        string? status = "Open",
        int? neededWithinDays = null,
        DateOnly? maxNeededDate = null,
        decimal? minQuantityKg = null,
        bool? organicOnly = null,
        string? sortBy = "soonest",
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedPageSize) = PaginationDefaults.Normalize(page, pageSize);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (viewerId, viewerRole) = TryGetViewer(principal);

        var baseQuery = db.BuyerRequests
            .AsNoTracking()
            .Include(r => r.Buyer)
                .ThenInclude(u => u.BusinessProfile)
            .Include(r => r.Offers)
                .ThenInclude(o => o.Farmer)
                    .ThenInclude(f => f.BusinessProfile)
            .Where(r => !r.Buyer.IsSuspended);

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status.Trim(), "All", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<BuyerRequestStatus>(status.Trim(), ignoreCase: true, out var parsedStatus))
            {
                if (parsedStatus == BuyerRequestStatus.Open)
                {
                    baseQuery = baseQuery.Where(r => r.Status == BuyerRequestStatus.Open && r.NeededByDate >= today);
                }
                else if (parsedStatus == BuyerRequestStatus.Expired)
                {
                    baseQuery = baseQuery.Where(r =>
                        r.Status == BuyerRequestStatus.Expired
                        || (r.Status == BuyerRequestStatus.Open && r.NeededByDate < today));
                }
                else
                {
                    baseQuery = baseQuery.Where(r => r.Status == parsedStatus);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var resolvedCategory = ProductSearchHelper.ResolveCategoryFilter(category);
            if (!string.IsNullOrWhiteSpace(resolvedCategory))
            {
                baseQuery = baseQuery.Where(r => EF.Functions.ILike(r.Category, resolvedCategory));
            }
        }

        if (buyerType.HasValue)
        {
            baseQuery = baseQuery.Where(r => r.BuyerType == buyerType.Value);
        }

        if (neededWithinDays.HasValue && neededWithinDays.Value >= 0)
        {
            var cutoff = today.AddDays(neededWithinDays.Value);
            baseQuery = baseQuery.Where(r => r.NeededByDate >= today && r.NeededByDate <= cutoff);
        }

        if (maxNeededDate.HasValue)
        {
            baseQuery = baseQuery.Where(r => r.NeededByDate <= maxNeededDate.Value);
        }

        if (minQuantityKg.HasValue && minQuantityKg.Value > 0)
        {
            baseQuery = baseQuery.Where(r => r.QuantityKg >= minQuantityKg.Value);
        }

        if (organicOnly == true)
        {
            baseQuery = baseQuery.Where(r => r.IsOrganicPreferred);
        }

        var regionPredicate = ProductSearchHelper.BuildBuyerRequestRegionPredicate(region);
        if (regionPredicate is not null)
        {
            baseQuery = baseQuery.Where(regionPredicate);
        }

        var filteredQuery = baseQuery;
        var searchPredicate = ProductSearchHelper.BuildBuyerRequestSearchPredicate(search);
        if (searchPredicate is not null)
        {
            filteredQuery = filteredQuery.Where(searchPredicate);
        }

        var totalCount = await filteredQuery.CountAsync(cancellationToken);

        // Typo-tolerant EN/AZ fuzzy fallback when SQL ILIKE returns 0 matches
        if (totalCount == 0 && !string.IsNullOrWhiteSpace(search))
        {
            var candidates = await baseQuery.Take(500).ToListAsync(cancellationToken);
            var fuzzyMatched = candidates
                .Select(r => new
                {
                    Request = r,
                    Score = ProductSearchHelper.ComputeFuzzyRecordScore(
                        search,
                        r.ProductName,
                        r.Category,
                        r.Region,
                        r.Notes,
                        r.Buyer.FullName,
                        r.Buyer.BusinessProfile?.BusinessName)
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Request.NeededByDate)
                .Select(x => x.Request)
                .ToList();

            var fuzzyTotal = fuzzyMatched.Count;
            var fuzzyPage = fuzzyMatched
                .Skip((normalizedPage - 1) * normalizedPageSize)
                .Take(normalizedPageSize)
                .Select(r => BuyerRequestMappings.ToDto(r, viewerId, viewerRole, today))
                .ToList();

            return TypedResults.Ok(PagedResult<BuyerRequestDto>.Create(
                fuzzyPage, normalizedPage, normalizedPageSize, fuzzyTotal));
        }

        var orderedQuery = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "newest" => filteredQuery.OrderByDescending(r => r.CreatedAt),
            "quantity_desc" => filteredQuery.OrderByDescending(r => r.QuantityKg).ThenBy(r => r.NeededByDate),
            "budget_desc" => filteredQuery
                .OrderByDescending(r => r.TargetMaxPricePerKg.HasValue)
                .ThenByDescending(r => r.TargetMaxPricePerKg)
                .ThenBy(r => r.NeededByDate),
            _ => filteredQuery.OrderBy(r => r.NeededByDate).ThenByDescending(r => r.CreatedAt)
        };

        var items = await orderedQuery
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = items
            .Select(r => BuyerRequestMappings.ToDto(r, viewerId, viewerRole, today))
            .ToList();

        return TypedResults.Ok(PagedResult<BuyerRequestDto>.Create(
            dtos, normalizedPage, normalizedPageSize, totalCount));
    }

    public static async Task<Results<Ok<BuyerRequestDto>, NotFound>> HandleGetById(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (viewerId, viewerRole) = TryGetViewer(principal);

        var entity = await db.BuyerRequests
            .AsNoTracking()
            .Include(r => r.Buyer)
                .ThenInclude(u => u.BusinessProfile)
            .Include(r => r.Offers)
                .ThenInclude(o => o.Farmer)
                    .ThenInclude(f => f.BusinessProfile)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(BuyerRequestMappings.ToDto(entity, viewerId, viewerRole, today));
    }

    public static async Task<Ok<PagedResult<BuyerRequestDto>>> HandleListMine(
        ClaimsPrincipal principal,
        AppDbContext db,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedPageSize) = PaginationDefaults.Normalize(page, pageSize);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var userId = principal.GetUserId();
        var userRole = principal.GetUserRole();

        var query = db.BuyerRequests
            .AsNoTracking()
            .Include(r => r.Buyer)
                .ThenInclude(u => u.BusinessProfile)
            .Include(r => r.Offers)
                .ThenInclude(o => o.Farmer)
                    .ThenInclude(f => f.BusinessProfile)
            .Where(r => r.BuyerId == userId);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = items
            .Select(r => BuyerRequestMappings.ToDto(r, userId, userRole, today))
            .ToList();

        return TypedResults.Ok(PagedResult<BuyerRequestDto>.Create(
            dtos, normalizedPage, normalizedPageSize, totalCount));
    }

    public static async Task<Ok<PagedResult<FarmerSentOfferItemDto>>> HandleListMyOffers(
        ClaimsPrincipal principal,
        AppDbContext db,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedPageSize) = PaginationDefaults.Normalize(page, pageSize);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var farmerId = principal.GetUserId();
        var userRole = principal.GetUserRole();

        var query = db.BuyerRequestOffers
            .AsNoTracking()
            .Include(o => o.Farmer)
                .ThenInclude(f => f.BusinessProfile)
            .Include(o => o.BuyerRequest)
                .ThenInclude(r => r.Buyer)
                    .ThenInclude(b => b.BusinessProfile)
            .Include(o => o.BuyerRequest)
                .ThenInclude(r => r.Offers)
                    .ThenInclude(of => of.Farmer)
                        .ThenInclude(f => f.BusinessProfile)
            .Where(o => o.FarmerId == farmerId);

        var totalCount = await query.CountAsync(cancellationToken);
        var offers = await query
            .OrderByDescending(o => o.UpdatedAt)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        var items = offers
            .Select(o => new FarmerSentOfferItemDto(
                BuyerRequestMappings.ToOfferDto(o, includeFarmerPhone: true),
                BuyerRequestMappings.ToDto(o.BuyerRequest, farmerId, userRole, today)))
            .ToList();

        return TypedResults.Ok(PagedResult<FarmerSentOfferItemDto>.Create(
            items, normalizedPage, normalizedPageSize, totalCount));
    }

    private static (Guid? UserId, UserRole? Role) TryGetViewer(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return (null, null);
        }

        var rawId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
        var rawRole = principal.FindFirstValue(ClaimTypes.Role) ?? principal.FindFirstValue("role");

        Guid? userId = Guid.TryParse(rawId, out var parsedId) ? parsedId : null;
        UserRole? role = Enum.TryParse<UserRole>(rawRole, ignoreCase: true, out var parsedRole) ? parsedRole : null;
        return (userId, role);
    }
}
