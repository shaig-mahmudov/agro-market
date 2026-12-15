using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Orders;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AgroMarket.Api.Features.BuyerRequests;

public static class ConvertOfferToOrder
{
    public sealed record Request(PaymentMethod PaymentMethod = PaymentMethod.CashOnDelivery);

    public static async Task<Results<Created<CheckoutGroupDto>, NotFound, ProblemHttpResult>> Handle(
        Guid id,
        Request? request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IOptions<MarketplaceOptions> options,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var role = principal.GetUserRole();
        var opts = options.Value;
        var paymentMethod = request?.PaymentMethod ?? PaymentMethod.CashOnDelivery;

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

        if (buyerRequest.BuyerId != userId && role != UserRole.Admin)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "Only the request owner or an admin can convert an accepted offer to a marketplace order.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (buyerRequest.Status != BuyerRequestStatus.Fulfilled || !buyerRequest.AcceptedOfferId.HasValue)
        {
            return TypedResults.Problem(
                title: "Offer not accepted",
                detail: "Only fulfilled buyer requests with an accepted farmer offer can be converted into an order.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var acceptedOffer = buyerRequest.Offers.FirstOrDefault(o => o.Id == buyerRequest.AcceptedOfferId.Value);
        if (acceptedOffer is null)
        {
            return TypedResults.Problem(
                title: "Accepted offer missing",
                detail: "The accepted offer record could not be located.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var now = DateTimeOffset.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var farmerProduct = await db.Products
            .Where(p => !p.IsDeleted && p.FarmerId == acceptedOffer.FarmerId)
            .OrderByDescending(p => EF.Functions.ILike(p.Category, buyerRequest.Category))
            .ThenByDescending(p => p.IsActive)
            .FirstOrDefaultAsync(cancellationToken);

        if (farmerProduct is null)
        {
            farmerProduct = new Product
            {
                Id = Guid.NewGuid(),
                FarmerId = acceptedOffer.FarmerId,
                Category = buyerRequest.Category,
                Title = buyerRequest.ProductName,
                Description = "Custom quote product generated from an accepted Buyer Request offer.",
                AvailableStockKg = 0m,
                MinOrderKg = 1m,
                BasePricePerKg = acceptedOffer.OfferedPricePerKg,
                Metadata = new ProductMetadata { IsOrganic = buyerRequest.IsOrganicPreferred },
                ImageUrls = [],
                IsActive = false,
                IsDeleted = false,
                AutoPauseWhenOutOfStock = false,
                UpdatedAt = now
            };
            db.Products.Add(farmerProduct);
        }

        var weightKg = decimal.Round(
            Math.Max(1m, Math.Min(buyerRequest.QuantityKg, acceptedOffer.AvailableQuantityKg)),
            2);
        var unitPrice = decimal.Round(acceptedOffer.OfferedPricePerKg, 2);
        var estimatedProduceTotal = decimal.Round(weightKg * unitPrice, 2);
        var platformFee = decimal.Round(estimatedProduceTotal * opts.PlatformFeeRate, 2);
        var deliveryFee = buyerRequest.FulfillmentType == FulfillmentType.BuyerPickup
            ? 0m
            : decimal.Round(opts.DefaultDeliveryFee, 2);
        var finalTotal = estimatedProduceTotal + platformFee + deliveryFee;

        var deliveryAddress = !string.IsNullOrWhiteSpace(buyerRequest.DeliveryAddress)
            ? buyerRequest.DeliveryAddress.Trim()
            : !string.IsNullOrWhiteSpace(buyerRequest.Buyer?.BusinessProfile?.Address)
                ? buyerRequest.Buyer.BusinessProfile.Address
                : buyerRequest.Region;

        var checkoutGroupId = Guid.NewGuid();
        var orderId = Guid.NewGuid();

        var order = new Order
        {
            Id = orderId,
            CheckoutGroupId = checkoutGroupId,
            RestaurantId = buyerRequest.BuyerId,
            FarmerId = acceptedOffer.FarmerId,
            FulfillmentType = buyerRequest.FulfillmentType,
            Status = OrderStatus.Confirmed,
            EstimatedTotalAmount = estimatedProduceTotal,
            PlatformFeeAmount = platformFee,
            DeliveryFeeAmount = deliveryFee,
            FinalTotalAmount = finalTotal,
            PaymentMethod = paymentMethod,
            PaymentStatus = PaymentStatus.Unpaid,
            ExpiresAt = now.AddMinutes(opts.OrderConfirmExpiryMinutes),
            ConfirmedAt = now,
            CreatedAt = now,
            Items =
            [
                new OrderItem
                {
                    Id = Guid.NewGuid(),
                    OrderId = orderId,
                    ProductId = farmerProduct.Id,
                    ProductTitleSnapshot = buyerRequest.ProductName,
                    UnitPriceApplied = unitPrice,
                    EstimatedWeightKg = weightKg
                }
            ]
        };

        var checkoutGroup = new CheckoutGroup
        {
            Id = checkoutGroupId,
            RestaurantId = buyerRequest.BuyerId,
            DeliveryAddress = deliveryAddress,
            ScheduledDeliveryDate = acceptedOffer.ProposedDeliveryDate,
            CutoffAt = now.AddHours(1),
            TotalDeliveryFee = deliveryFee,
            CreatedAt = now,
            Orders = [order]
        };

        db.CheckoutGroups.Add(checkoutGroup);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        checkoutGroup.Restaurant = buyerRequest.Buyer!;
        order.Restaurant = buyerRequest.Buyer!;
        order.Farmer = acceptedOffer.Farmer!;

        var dto = OrderMappings.ToCheckoutGroupDto(checkoutGroup);
        return TypedResults.Created($"/api/orders/checkout-groups/{checkoutGroup.Id}", dto);
    }
}
