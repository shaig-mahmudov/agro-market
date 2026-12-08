using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.BuyerRequests;

public static class ManageBuyerRequest
{
    public sealed record UpdateStatusRequest(BuyerRequestStatus Status);

    public sealed class UpdateStatusValidator : AbstractValidator<UpdateStatusRequest>
    {
        public UpdateStatusValidator()
        {
            RuleFor(x => x.Status)
                .IsInEnum()
                .Must(s => s is BuyerRequestStatus.Open or BuyerRequestStatus.Fulfilled or BuyerRequestStatus.Cancelled)
                .WithMessage("Status must be Open, Fulfilled, or Cancelled.");
        }
    }

    public static async Task<Results<Ok<BuyerRequestDto>, NotFound, ProblemHttpResult>> HandleUpdateStatus(
        Guid id,
        UpdateStatusRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var userRole = principal.GetUserRole();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var entity = await db.BuyerRequests
            .Include(r => r.Buyer)
                .ThenInclude(b => b.BusinessProfile)
            .Include(r => r.Offers)
                .ThenInclude(o => o.Farmer)
                    .ThenInclude(f => f.BusinessProfile)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity is null)
        {
            return TypedResults.NotFound();
        }

        if (entity.BuyerId != userId && userRole != UserRole.Admin)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only the request owner or an admin can update this buyer request.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (request.Status == BuyerRequestStatus.Open && entity.NeededByDate < today)
        {
            return TypedResults.Problem(
                title: "Request expired",
                detail: "Cannot reopen a request whose needed-by date is already in the past.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (request.Status == BuyerRequestStatus.Open && entity.AcceptedOfferId.HasValue)
        {
            return TypedResults.Problem(
                title: "Offer already accepted",
                detail: "Cannot reopen a request that already has an accepted farmer offer.",
                statusCode: StatusCodes.Status409Conflict);
        }

        entity.Status = request.Status;
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(BuyerRequestMappings.ToDto(entity, userId, userRole, today));
    }

    public static async Task<Results<NoContent, NotFound, ProblemHttpResult>> HandleDelete(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var userRole = principal.GetUserRole();

        var entity = await db.BuyerRequests
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity is null)
        {
            return TypedResults.NotFound();
        }

        if (entity.BuyerId != userId && userRole != UserRole.Admin)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only the request owner or an admin can delete this buyer request.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (entity.AcceptedOfferId.HasValue && userRole != UserRole.Admin)
        {
            return TypedResults.Problem(
                title: "Cannot delete fulfilled request",
                detail: "A request with an accepted offer cannot be deleted.",
                statusCode: StatusCodes.Status409Conflict);
        }

        db.BuyerRequests.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.NoContent();
    }
}
