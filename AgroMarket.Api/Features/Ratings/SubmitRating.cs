using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.AntiFraud;
using AgroMarket.Api.Infrastructure.Storage;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Ratings;

public static class SubmitRating
{
    public sealed record Request(
        int QualityRating,
        int AccuracyRating,
        int PackagingRating,
        int DeliveryRating,
        int CommunicationRating,
        int ValueRating,
        string? Comment = null,
        string[]? PhotoUrls = null);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.QualityRating).InclusiveBetween(1, 5);
            RuleFor(x => x.AccuracyRating).InclusiveBetween(1, 5);
            RuleFor(x => x.PackagingRating).InclusiveBetween(1, 5);
            RuleFor(x => x.DeliveryRating).InclusiveBetween(1, 5);
            RuleFor(x => x.CommunicationRating).InclusiveBetween(1, 5);
            RuleFor(x => x.ValueRating).InclusiveBetween(1, 5);
            RuleFor(x => x.Comment).MaximumLength(1000);
            RuleFor(x => x.PhotoUrls)
                .Must(urls => urls is null || urls.Length <= 4)
                .WithMessage("A review can include at most 4 photos.");
        }
    }

    public static async Task<Results<Created<FarmerReviewDto>, ProblemHttpResult>> Handle(
        Guid orderId,
        Request request,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFraudDetectionService fraudService,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var role = principal.GetUserRole();

        var reviewer = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (reviewer is null || !reviewer.IsVerified)
        {
            return TypedResults.Problem(
                title: "Verification required",
                detail: "Only verified accounts can submit farmer ratings.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (reviewer.IsSuspended)
        {
            return TypedResults.Problem(
                title: "Account suspended",
                detail: "Suspended accounts cannot submit ratings.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var order = await db.Orders
            .Include(o => o.Review)
            .Include(o => o.Farmer)
                .ThenInclude(f => f.BusinessProfile)
            .Include(o => o.Restaurant)
                .ThenInclude(r => r.BusinessProfile)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
        {
            return TypedResults.Problem(title: "Order not found", statusCode: StatusCodes.Status404NotFound);
        }

        if (role != UserRole.Admin && order.RestaurantId != userId)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only the ordering restaurant can rate this order.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (order.FarmerId == userId && role != UserRole.Admin)
        {
            return TypedResults.Problem(
                title: "Self-rating prohibited",
                detail: "Farmers cannot rate their own orders.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (order.Status != OrderStatus.Delivered)
        {
            return TypedResults.Problem(
                title: "Order not delivered",
                detail: "Only delivered orders can be rated.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (order.Review is not null)
        {
            return TypedResults.Problem(
                title: "Already rated",
                detail: "A rating has already been submitted for this order.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var now = DateTimeOffset.UtcNow;
        var deliveredAnchor = order.DeliveredAt ?? order.CreatedAt;
        if (role != UserRole.Admin && now > deliveredAnchor.AddDays(14))
        {
            return TypedResults.Problem(
                title: "Rating window expired",
                detail: "Orders can be rated within 14 days of delivery.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var overall = RatingMappings.ComputeOverallRating(
            request.QualityRating,
            request.AccuracyRating,
            request.PackagingRating,
            request.DeliveryRating,
            request.CommunicationRating,
            request.ValueRating);

        var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString();

        var review = new FarmerReview
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            FarmerId = order.FarmerId,
            RestaurantId = order.RestaurantId,
            QualityRating = request.QualityRating,
            AccuracyRating = request.AccuracyRating,
            PackagingRating = request.PackagingRating,
            DeliveryRating = request.DeliveryRating,
            CommunicationRating = request.CommunicationRating,
            ValueRating = request.ValueRating,
            OverallRating = overall,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            PhotoUrls = request.PhotoUrls?.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()).ToArray() ?? [],
            ModerationStatus = ReviewModerationStatus.Published,
            ReviewerIpAddress = ipAddress,
            CreatedAt = now,
            UpdatedAt = now,
            Restaurant = order.Restaurant
        };

        var (shouldFlag, flagReason) = await fraudService.EvaluateReviewAsync(db, order, review, ipAddress, cancellationToken);
        if (shouldFlag)
        {
            review.ModerationStatus = ReviewModerationStatus.Flagged;
            review.ModerationNote = flagReason;
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        db.FarmerReviews.Add(review);
        await db.SaveChangesAsync(cancellationToken);

        await RatingMappings.RecalculateFarmerAggregatesAsync(db, order.FarmerId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await tx.CommitAsync(cancellationToken);

        var dto = RatingMappings.ToDto(review);
        return TypedResults.Created($"/api/farmers/{order.FarmerId}/ratings", dto);
    }

    public static async Task<Results<Ok<MediaUploadResult>, ProblemHttpResult>> HandleUploadReviewPhoto(
        IFormFile? file,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IImageStorageService imageStorage,
        CancellationToken cancellationToken)
    {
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
                "reviews",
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
