using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.BuyerRequests;

public static class SubmitBuyerRequestOffer
{
    public sealed record CreateOfferRequest(
        decimal OfferedPricePerKg,
        decimal AvailableQuantityKg,
        DateOnly ProposedDeliveryDate,
        string? Message = null);

    public sealed record RespondOfferRequest(bool Accept);

    public sealed class CreateOfferValidator : AbstractValidator<CreateOfferRequest>
    {
        public CreateOfferValidator()
        {
            RuleFor(x => x.OfferedPricePerKg).GreaterThan(0).LessThanOrEqualTo(10000);
            RuleFor(x => x.AvailableQuantityKg).GreaterThan(0).LessThanOrEqualTo(100000);
            RuleFor(x => x.ProposedDeliveryDate)
                .Must(date => date >= DateOnly.FromDateTime(DateTime.UtcNow))
                .WithMessage("ProposedDeliveryDate cannot be in the past.");
            RuleFor(x => x.Message).MaximumLength(1000);
        }
    }

    public static async Task<Results<Created<BuyerRequestOfferDto>, Ok<BuyerRequestOfferDto>, NotFound, ProblemHttpResult>> HandleSubmitOffer(
        Guid id,
        CreateOfferRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var farmerId = principal.GetUserId();
        var farmer = await db.Users
            .AsNoTracking()
            .Include(u => u.BusinessProfile)
            .FirstOrDefaultAsync(u => u.Id == farmerId, cancellationToken);

        if (farmer is null || farmer.Role is not (UserRole.Farmer or UserRole.Admin))
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only farmers can send offers on buyer requests.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (farmer.Role == UserRole.Farmer && !farmer.IsVerified)
        {
            return TypedResults.Problem(
                title: "Verification required",
                detail: "Only verified farmers can send offers on buyer requests.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (farmer.IsSuspended)
        {
            return TypedResults.Problem(
                title: "Account suspended",
                detail: "Your account is currently suspended and cannot submit offers.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var buyerRequest = await db.BuyerRequests
            .Include(r => r.Offers)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (buyerRequest is null)
        {
            return TypedResults.NotFound();
        }

        if (buyerRequest.BuyerId == farmerId)
        {
            return TypedResults.Problem(
                title: "Invalid offer",
                detail: "You cannot submit an offer on your own buyer request.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (buyerRequest.Status != BuyerRequestStatus.Open || buyerRequest.NeededByDate < today)
        {
            return TypedResults.Problem(
                title: "Request closed",
                detail: "This buyer request is no longer open for offers.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var now = DateTimeOffset.UtcNow;
        var existing = buyerRequest.Offers.FirstOrDefault(o => o.FarmerId == farmerId);

        if (existing is not null)
        {
            if (existing.Status == BuyerRequestOfferStatus.Accepted)
            {
                return TypedResults.Problem(
                    title: "Offer already accepted",
                    detail: "Your offer has already been accepted and cannot be modified.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            existing.OfferedPricePerKg = decimal.Round(request.OfferedPricePerKg, 2);
            existing.AvailableQuantityKg = decimal.Round(request.AvailableQuantityKg, 2);
            existing.ProposedDeliveryDate = request.ProposedDeliveryDate;
            existing.Message = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim();
            existing.Status = BuyerRequestOfferStatus.Pending;
            existing.UpdatedAt = now;

            await db.SaveChangesAsync(cancellationToken);

            existing.Farmer = farmer;
            return TypedResults.Ok(BuyerRequestMappings.ToOfferDto(existing, includeFarmerPhone: true));
        }

        var offer = new BuyerRequestOffer
        {
            Id = Guid.NewGuid(),
            BuyerRequestId = buyerRequest.Id,
            FarmerId = farmerId,
            OfferedPricePerKg = decimal.Round(request.OfferedPricePerKg, 2),
            AvailableQuantityKg = decimal.Round(request.AvailableQuantityKg, 2),
            ProposedDeliveryDate = request.ProposedDeliveryDate,
            Message = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim(),
            Status = BuyerRequestOfferStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.BuyerRequestOffers.Add(offer);
        await db.SaveChangesAsync(cancellationToken);

        offer.Farmer = farmer;
        return TypedResults.Created(
            $"/api/buyer-requests/{buyerRequest.Id}/offers/{offer.Id}",
            BuyerRequestMappings.ToOfferDto(offer, includeFarmerPhone: true));
    }

    public static async Task<Results<Ok<BuyerRequestDto>, NotFound, ProblemHttpResult>> HandleRespondOffer(
        Guid id,
        Guid offerId,
        RespondOfferRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var userRole = principal.GetUserRole();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var buyerRequest = await db.BuyerRequests
            .Include(r => r.Buyer)
                .ThenInclude(b => b.BusinessProfile)
            .Include(r => r.Offers)
                .ThenInclude(o => o.Farmer)
                    .ThenInclude(f => f.BusinessProfile)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (buyerRequest is null)
        {
            return TypedResults.NotFound();
        }

        if (buyerRequest.BuyerId != userId && userRole != UserRole.Admin)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only the buyer who posted this request can respond to offers.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var targetOffer = buyerRequest.Offers.FirstOrDefault(o => o.Id == offerId);
        if (targetOffer is null)
        {
            return TypedResults.NotFound();
        }

        if (targetOffer.Status != BuyerRequestOfferStatus.Pending)
        {
            return TypedResults.Problem(
                title: "Offer not pending",
                detail: "Only pending offers can be accepted or declined.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var now = DateTimeOffset.UtcNow;

        if (request.Accept)
        {
            if (buyerRequest.Status != BuyerRequestStatus.Open)
            {
                return TypedResults.Problem(
                    title: "Request not open",
                    detail: "Only open requests can accept an offer.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            targetOffer.Status = BuyerRequestOfferStatus.Accepted;
            targetOffer.UpdatedAt = now;

            foreach (var other in buyerRequest.Offers.Where(o => o.Id != offerId && o.Status == BuyerRequestOfferStatus.Pending))
            {
                other.Status = BuyerRequestOfferStatus.Rejected;
                other.UpdatedAt = now;
            }

            buyerRequest.Status = BuyerRequestStatus.Fulfilled;
            buyerRequest.AcceptedOfferId = targetOffer.Id;
            buyerRequest.UpdatedAt = now;
        }
        else
        {
            targetOffer.Status = BuyerRequestOfferStatus.Rejected;
            targetOffer.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(BuyerRequestMappings.ToDto(buyerRequest, userId, userRole, today));
    }

    public static async Task<Results<Ok<BuyerRequestOfferDto>, NotFound, ProblemHttpResult>> HandleWithdrawOffer(
        Guid id,
        Guid offerId,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var farmerId = principal.GetUserId();

        var offer = await db.BuyerRequestOffers
            .Include(o => o.Farmer)
                .ThenInclude(f => f.BusinessProfile)
            .FirstOrDefaultAsync(o => o.Id == offerId && o.BuyerRequestId == id, cancellationToken);

        if (offer is null)
        {
            return TypedResults.NotFound();
        }

        if (offer.FarmerId != farmerId)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "You can only withdraw your own offer.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (offer.Status != BuyerRequestOfferStatus.Pending)
        {
            return TypedResults.Problem(
                title: "Cannot withdraw offer",
                detail: "Only pending offers can be withdrawn.",
                statusCode: StatusCodes.Status409Conflict);
        }

        offer.Status = BuyerRequestOfferStatus.Withdrawn;
        offer.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(BuyerRequestMappings.ToOfferDto(offer, includeFarmerPhone: true));
    }
}
