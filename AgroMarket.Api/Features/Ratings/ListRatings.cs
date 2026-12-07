using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Products;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Ratings;

public static class ListRatings
{
    public static async Task<Results<Ok<FarmerReviewsPageDto>, ProblemHttpResult>> HandleListFarmerReviews(
        Guid farmerId,
        AppDbContext db,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var farmer = await db.Users
            .AsNoTracking()
            .Include(u => u.BusinessProfile)
            .FirstOrDefaultAsync(u => u.Id == farmerId && u.Role == UserRole.Farmer, cancellationToken);

        if (farmer is null)
        {
            return TypedResults.Problem(title: "Farmer not found", statusCode: StatusCodes.Status404NotFound);
        }

        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);

        var publishedQuery = db.FarmerReviews
            .AsNoTracking()
            .Where(r => r.FarmerId == farmerId && r.ModerationStatus == ReviewModerationStatus.Published);

        var totalCount = await publishedQuery.CountAsync(cancellationToken);

        var allOveralls = await publishedQuery
            .Select(r => r.OverallRating)
            .ToListAsync(cancellationToken);

        var dist = new Dictionary<int, int> { [1] = 0, [2] = 0, [3] = 0, [4] = 0, [5] = 0 };
        foreach (var score in allOveralls)
        {
            var bucket = Math.Clamp((int)Math.Round(score, MidpointRounding.AwayFromZero), 1, 5);
            dist[bucket]++;
        }

        var reviews = await publishedQuery
            .OrderByDescending(r => r.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Include(r => r.Restaurant)
                .ThenInclude(u => u.BusinessProfile)
            .ToListAsync(cancellationToken);

        var bp = farmer.BusinessProfile;
        var summary = new FarmerRatingSummaryDto(
            farmer.Id,
            bp?.AverageRating ?? 0m,
            bp?.ReviewCount ?? totalCount,
            bp?.AvgQualityRating ?? 0m,
            bp?.AvgAccuracyRating ?? 0m,
            bp?.AvgPackagingRating ?? 0m,
            bp?.AvgDeliveryRating ?? 0m,
            bp?.AvgCommunicationRating ?? 0m,
            bp?.AvgValueRating ?? 0m,
            dist,
            ProductMappings.IsFarmerTopRated(bp, farmer.IsSuspended));

        var paged = PagedResult<FarmerReviewDto>.Create(
            reviews.Select(RatingMappings.ToDto).ToList(),
            normalizedPage,
            normalizedSize,
            totalCount);

        return TypedResults.Ok(new FarmerReviewsPageDto(summary, paged));
    }
}
