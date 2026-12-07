using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Ratings;

public static class ReplyToRating
{
    public sealed record Request(string Reply);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Reply).NotEmpty().MaximumLength(1000);
        }
    }

    public static async Task<Results<Ok<FarmerReviewDto>, ProblemHttpResult>> Handle(
        Guid ratingId,
        Request request,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var role = principal.GetUserRole();

        var review = await db.FarmerReviews
            .Include(r => r.Restaurant)
                .ThenInclude(u => u.BusinessProfile)
            .FirstOrDefaultAsync(r => r.Id == ratingId, cancellationToken);

        if (review is null)
        {
            return TypedResults.Problem(title: "Review not found", statusCode: StatusCodes.Status404NotFound);
        }

        if (role != UserRole.Admin && review.FarmerId != userId)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only the rated farmer can reply to this review.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var now = DateTimeOffset.UtcNow;
        review.FarmerReply = request.Reply.Trim();
        review.FarmerRepliedAt = now;
        review.UpdatedAt = now;

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(RatingMappings.ToDto(review));
    }
}
