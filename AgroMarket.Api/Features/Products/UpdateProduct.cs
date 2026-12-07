using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.AntiFraud;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Products;

public static class UpdateProduct
{
    public sealed record Request(
        string? Category = null,
        string? Title = null,
        string? Description = null,
        decimal? AvailableStockKg = null,
        decimal? MinOrderKg = null,
        decimal? BasePricePerKg = null,
        ProductMetadataDto? Metadata = null,
        string[]? ImageUrls = null,
        bool? IsActive = null,
        IReadOnlyList<PriceTierInput>? PriceTiers = null,
        uint? RowVersion = null,
        decimal? LowStockThresholdKg = null,
        bool? ClearLowStockThreshold = null,
        bool? AutoPauseWhenOutOfStock = null,
        decimal? DailyAutoRestockKg = null,
        bool? ClearDailyAutoRestock = null);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Category).NotEmpty().MaximumLength(80).When(x => x.Category is not null);
            RuleFor(x => x.Title).NotEmpty().MaximumLength(200).When(x => x.Title is not null);
            RuleFor(x => x.Description).MaximumLength(2000);
            RuleFor(x => x.AvailableStockKg).GreaterThanOrEqualTo(0).When(x => x.AvailableStockKg.HasValue);
            RuleFor(x => x.MinOrderKg).GreaterThan(0).When(x => x.MinOrderKg.HasValue);
            RuleFor(x => x.BasePricePerKg).GreaterThan(0).When(x => x.BasePricePerKg.HasValue);
            RuleFor(x => x.LowStockThresholdKg).GreaterThanOrEqualTo(0).When(x => x.LowStockThresholdKg.HasValue);
            RuleFor(x => x.DailyAutoRestockKg).GreaterThan(0).When(x => x.DailyAutoRestockKg.HasValue);

            RuleFor(x => x.ImageUrls)
                .Must(urls => urls is null || urls.Length <= 8)
                .WithMessage("A product can have at most 8 images.");

            RuleFor(x => x.PriceTiers)
                .Must(ProductMappings.HasUniqueTierQuantities)
                .WithMessage("PriceTiers must have unique MinQuantityKg thresholds.");

            RuleForEach(x => x.PriceTiers).ChildRules(tier =>
            {
                tier.RuleFor(t => t.MinQuantityKg).GreaterThan(0);
                tier.RuleFor(t => t.PricePerKg).GreaterThan(0);
            });
        }
    }

    public static async Task<Results<Ok<ProductDto>, ProblemHttpResult>> HandleUpdate(
        Guid id,
        Request request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFraudDetectionService fraudService,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var role = principal.GetUserRole();

        var product = await db.Products
            .NotDeleted()
            .Include(p => p.PriceTiers)
            .Include(p => p.Farmer)
                .ThenInclude(f => f.BusinessProfile)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product is null)
        {
            return TypedResults.Problem(
                title: "Product not found",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (role != UserRole.Admin && product.FarmerId != userId)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "You can only update your own produce listings.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (request.RowVersion.HasValue && request.RowVersion.Value != product.RowVersion)
        {
            return TypedResults.Problem(
                title: "Concurrency conflict",
                detail: "This product was modified concurrently. Refresh and retry.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var now = DateTimeOffset.UtcNow;

        if (request.Category is not null) product.Category = request.Category.Trim();
        if (request.Title is not null) product.Title = request.Title.Trim();
        if (request.Description is not null) product.Description = request.Description.Trim();
        if (request.MinOrderKg.HasValue) product.MinOrderKg = decimal.Round(request.MinOrderKg.Value, 2);
        if (request.BasePricePerKg.HasValue) product.BasePricePerKg = decimal.Round(request.BasePricePerKg.Value, 2);
        if (request.Metadata is not null) product.Metadata = ProductMappings.ToEntity(request.Metadata);
        if (request.ImageUrls is not null)
        {
            product.ImageUrls = request.ImageUrls
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => u.Trim())
                .ToArray();
        }
        if (request.ClearLowStockThreshold == true) product.LowStockThresholdKg = null;
        else if (request.LowStockThresholdKg.HasValue) product.LowStockThresholdKg = decimal.Round(request.LowStockThresholdKg.Value, 2);

        if (request.AutoPauseWhenOutOfStock.HasValue) product.AutoPauseWhenOutOfStock = request.AutoPauseWhenOutOfStock.Value;

        if (request.ClearDailyAutoRestock == true) product.DailyAutoRestockKg = null;
        else if (request.DailyAutoRestockKg.HasValue) product.DailyAutoRestockKg = decimal.Round(request.DailyAutoRestockKg.Value, 2);

        if (request.IsActive.HasValue)
        {
            product.IsActive = request.IsActive.Value;
            if (!request.IsActive.Value)
            {
                // Manual pause clears IsAutoPaused so auto-reactivate doesn't override farmer intent.
                product.IsAutoPaused = false;
            }
            else
            {
                product.IsAutoPaused = false;
            }
        }

        if (request.AvailableStockKg.HasValue)
        {
            StockControlService.ApplyStockChange(
                db,
                product,
                request.AvailableStockKg.Value,
                StockMovementType.ManualAdjustment,
                orderId: null,
                actorUserId: userId,
                reason: "Farmer manual stock update.",
                now: now);
        }

        if (request.PriceTiers is not null)
        {
            var incomingByQty = request.PriceTiers.ToDictionary(
                t => decimal.Round(t.MinQuantityKg, 2),
                t => decimal.Round(t.PricePerKg, 2));

            var toRemove = product.PriceTiers
                .Where(existing => !incomingByQty.ContainsKey(decimal.Round(existing.MinQuantityKg, 2)))
                .ToList();
            foreach (var oldTier in toRemove)
            {
                db.PriceTiers.Remove(oldTier);
                product.PriceTiers.Remove(oldTier);
            }

            var remainingByQty = product.PriceTiers
                .ToDictionary(t => decimal.Round(t.MinQuantityKg, 2));

            foreach (var (minQty, pricePerKg) in incomingByQty)
            {
                if (remainingByQty.TryGetValue(minQty, out var existingTier))
                {
                    existingTier.PricePerKg = pricePerKg;
                }
                else
                {
                    var newTier = new PriceTier
                    {
                        Id = Guid.NewGuid(),
                        ProductId = product.Id,
                        MinQuantityKg = minQty,
                        PricePerKg = pricePerKg
                    };
                    db.PriceTiers.Add(newTier);
                    product.PriceTiers.Add(newTier);
                }
            }
        }

        product.UpdatedAt = now;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Problem(
                title: "Concurrency conflict",
                detail: "This product was updated by another operation. Refresh and retry.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (request.BasePricePerKg.HasValue)
        {
            await fraudService.EvaluateProductPriceAsync(db, product, cancellationToken);
        }

        var farmerSummary = ProductMappings.ToFarmerSummary(product.Farmer, now);

        return TypedResults.Ok(ProductMappings.ToDto(product, farmerSummary));
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> HandleDelete(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var role = principal.GetUserRole();

        var product = await db.Products
            .NotDeleted()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product is null)
        {
            return TypedResults.Problem(
                title: "Product not found",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (role != UserRole.Admin && product.FarmerId != userId)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "You can only delete your own produce listings.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        product.IsDeleted = true;
        product.IsActive = false;
        product.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
