using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.BuyerRequests;

public static class CreateBuyerRequest
{
    public sealed record Request(
        BuyerType BuyerType,
        string Category,
        string ProductName,
        decimal QuantityKg,
        DateOnly NeededByDate,
        string Region,
        string? DeliveryAddress = null,
        decimal? TargetMaxPricePerKg = null,
        FulfillmentType FulfillmentType = FulfillmentType.PlatformCourier,
        bool IsOrganicPreferred = false,
        string? ContactPhone = null,
        string? Notes = null);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.BuyerType).IsInEnum();
            RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
            RuleFor(x => x.ProductName).NotEmpty().MinimumLength(2).MaximumLength(200);
            RuleFor(x => x.QuantityKg).GreaterThan(0).LessThanOrEqualTo(100000);
            RuleFor(x => x.NeededByDate)
                .Must(date => date >= DateOnly.FromDateTime(DateTime.UtcNow))
                .WithMessage("NeededByDate cannot be in the past.");
            RuleFor(x => x.Region).NotEmpty().MaximumLength(120);
            RuleFor(x => x.DeliveryAddress).MaximumLength(400);
            RuleFor(x => x.TargetMaxPricePerKg)
                .GreaterThan(0)
                .LessThanOrEqualTo(10000)
                .When(x => x.TargetMaxPricePerKg.HasValue);
            RuleFor(x => x.FulfillmentType).IsInEnum();
            RuleFor(x => x.ContactPhone).MaximumLength(32);
            RuleFor(x => x.Notes).MaximumLength(1500);
        }
    }

    public static async Task<Results<Created<BuyerRequestDto>, ProblemHttpResult>> Handle(
        Request request,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.BusinessProfile)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return TypedResults.Problem(
                title: "Account not found",
                detail: "Authenticated user account was not found.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        if (user.IsSuspended)
        {
            return TypedResults.Problem(
                title: "Account suspended",
                detail: "Your account is currently suspended and cannot post buyer requests.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var contactPhone = !string.IsNullOrWhiteSpace(request.ContactPhone)
            ? request.ContactPhone.Trim()
            : user.PhoneNumber;

        var entity = new BuyerRequest
        {
            Id = Guid.NewGuid(),
            BuyerId = userId,
            BuyerType = request.BuyerType,
            Category = request.Category.Trim(),
            ProductName = request.ProductName.Trim(),
            QuantityKg = decimal.Round(request.QuantityKg, 2),
            NeededByDate = request.NeededByDate,
            Region = request.Region.Trim(),
            DeliveryAddress = string.IsNullOrWhiteSpace(request.DeliveryAddress)
                ? user.BusinessProfile?.Address
                : request.DeliveryAddress.Trim(),
            TargetMaxPricePerKg = request.TargetMaxPricePerKg.HasValue
                ? decimal.Round(request.TargetMaxPricePerKg.Value, 2)
                : null,
            FulfillmentType = request.FulfillmentType,
            IsOrganicPreferred = request.IsOrganicPreferred,
            ContactPhone = contactPhone,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Status = BuyerRequestStatus.Open,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.BuyerRequests.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        entity.Buyer = user;
        var dto = BuyerRequestMappings.ToDto(entity, userId, user.Role, today);
        return TypedResults.Created($"/api/buyer-requests/{entity.Id}", dto);
    }
}
