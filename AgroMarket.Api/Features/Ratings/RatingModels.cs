using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Products;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Ratings;

public sealed record FarmerReviewDto(
    Guid Id,
    Guid OrderId,
    Guid FarmerId,
    Guid RestaurantId,
    string? RestaurantName,
    int QualityRating,
    int AccuracyRating,
    int PackagingRating,
    int DeliveryRating,
    int CommunicationRating,
    int ValueRating,
    decimal OverallRating,
    string? Comment,
    string[] PhotoUrls,
    string? FarmerReply,
    DateTimeOffset? FarmerRepliedAt,
    ReviewModerationStatus ModerationStatus,
    string? ModerationNote,
    DateTimeOffset CreatedAt);

public sealed record FarmerRatingSummaryDto(
    Guid FarmerId,
    decimal AverageRating,
    int ReviewCount,
    decimal AvgQualityRating,
    decimal AvgAccuracyRating,
    decimal AvgPackagingRating,
    decimal AvgDeliveryRating,
    decimal AvgCommunicationRating,
    decimal AvgValueRating,
    IReadOnlyDictionary<int, int> StarDistribution,
    bool IsTopRated);

public sealed record FarmerReviewsPageDto(
    FarmerRatingSummaryDto Summary,
    PagedResult<FarmerReviewDto> Reviews);

public static class RatingMappings
{
    public static decimal ComputeOverallRating(
        int quality,
        int accuracy,
        int packaging,
        int delivery,
        int communication,
        int value)
        => decimal.Round((quality + accuracy + packaging + delivery + communication + value) / 6m, 2);

    public static FarmerReviewDto ToDto(FarmerReview r) => new(
        r.Id,
        r.OrderId,
        r.FarmerId,
        r.RestaurantId,
        r.Restaurant?.BusinessProfile?.BusinessName ?? r.Restaurant?.FullName,
        r.QualityRating,
        r.AccuracyRating,
        r.PackagingRating,
        r.DeliveryRating,
        r.CommunicationRating,
        r.ValueRating,
        r.OverallRating,
        r.Comment,
        r.PhotoUrls,
        r.FarmerReply,
        r.FarmerRepliedAt,
        r.ModerationStatus,
        r.ModerationNote,
        r.CreatedAt);

    public static async Task RecalculateFarmerAggregatesAsync(
        AppDbContext db,
        Guid farmerId,
        CancellationToken cancellationToken)
    {
        var profile = await db.BusinessProfiles
            .FirstOrDefaultAsync(bp => bp.UserId == farmerId, cancellationToken);

        if (profile is null)
        {
            return;
        }

        var published = await db.FarmerReviews
            .AsNoTracking()
            .Where(r => r.FarmerId == farmerId && r.ModerationStatus == ReviewModerationStatus.Published)
            .Select(r => new
            {
                r.OverallRating,
                r.QualityRating,
                r.AccuracyRating,
                r.PackagingRating,
                r.DeliveryRating,
                r.CommunicationRating,
                r.ValueRating
            })
            .ToListAsync(cancellationToken);

        if (published.Count == 0)
        {
            profile.ReviewCount = 0;
            profile.AverageRating = 0m;
            profile.AvgQualityRating = 0m;
            profile.AvgAccuracyRating = 0m;
            profile.AvgPackagingRating = 0m;
            profile.AvgDeliveryRating = 0m;
            profile.AvgCommunicationRating = 0m;
            profile.AvgValueRating = 0m;
            return;
        }

        profile.ReviewCount = published.Count;
        profile.AverageRating = decimal.Round(published.Average(x => x.OverallRating), 2);
        profile.AvgQualityRating = decimal.Round((decimal)published.Average(x => x.QualityRating), 2);
        profile.AvgAccuracyRating = decimal.Round((decimal)published.Average(x => x.AccuracyRating), 2);
        profile.AvgPackagingRating = decimal.Round((decimal)published.Average(x => x.PackagingRating), 2);
        profile.AvgDeliveryRating = decimal.Round((decimal)published.Average(x => x.DeliveryRating), 2);
        profile.AvgCommunicationRating = decimal.Round((decimal)published.Average(x => x.CommunicationRating), 2);
        profile.AvgValueRating = decimal.Round((decimal)published.Average(x => x.ValueRating), 2);
    }
}
