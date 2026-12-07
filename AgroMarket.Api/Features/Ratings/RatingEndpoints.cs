using AgroMarket.Api.Common;

namespace AgroMarket.Api.Features.Ratings;

public static class RatingEndpoints
{
    public static IEndpointRouteBuilder MapRatingEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapPost("/orders/{orderId:guid}/rating", SubmitRating.Handle)
            .WithTags("Ratings")
            .RequireAuthorization(AuthorizationPolicies.VerifiedUser)
            .WithValidation<SubmitRating.Request>()
            .WithName("SubmitOrderRating")
            .WithSummary("Submit a multi-criteria farmer rating for a delivered order");

        api.MapGet("/farmers/{farmerId:guid}/ratings", ListRatings.HandleListFarmerReviews)
            .WithTags("Ratings")
            .WithName("ListFarmerRatings")
            .WithSummary("Get a farmer's aggregate rating summary and published verified reviews");

        api.MapPost("/ratings/{ratingId:guid}/reply", ReplyToRating.Handle)
            .WithTags("Ratings")
            .RequireAuthorization(AuthorizationPolicies.VerifiedUser)
            .WithValidation<ReplyToRating.Request>()
            .WithName("ReplyToFarmerRating")
            .WithSummary("Post or update a farmer's public response to a buyer review");

        api.MapPost("/ratings/photos", SubmitRating.HandleUploadReviewPhoto)
            .WithTags("Ratings")
            .RequireAuthorization(AuthorizationPolicies.VerifiedUser)
            .DisableAntiforgery()
            .WithName("UploadReviewPhoto")
            .WithSummary("Upload an optional produce quality review photo (converted to WebP)");

        return api;
    }
}
