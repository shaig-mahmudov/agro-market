using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Products;

public sealed record StockMovementDto(
    Guid Id,
    Guid ProductId,
    Guid? OrderId,
    StockMovementType MovementType,
    decimal DeltaKg,
    decimal BalanceBeforeKg,
    decimal BalanceAfterKg,
    string? Reason,
    DateTimeOffset CreatedAt);

public static class ListStockMovements
{
    public static async Task<Results<Ok<PagedResult<StockMovementDto>>, ProblemHttpResult>> Handle(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext db,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var userId = principal.GetUserId();
        var role = principal.GetUserRole();

        var product = await db.Products
            .AsNoTracking()
            .NotDeleted()
            .Select(p => new { p.Id, p.FarmerId })
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product is null)
        {
            return TypedResults.Problem(title: "Product not found", statusCode: StatusCodes.Status404NotFound);
        }

        if (role != UserRole.Admin && product.FarmerId != userId)
        {
            return TypedResults.Problem(
                title: "Forbidden",
                detail: "You can only view stock movements for your own listings.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);

        var query = db.StockMovements
            .AsNoTracking()
            .Where(sm => sm.ProductId == id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(sm => sm.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Select(sm => new StockMovementDto(
                sm.Id,
                sm.ProductId,
                sm.OrderId,
                sm.MovementType,
                sm.DeltaKg,
                sm.BalanceBeforeKg,
                sm.BalanceAfterKg,
                sm.Reason,
                sm.CreatedAt))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(PagedResult<StockMovementDto>.Create(items, normalizedPage, normalizedSize, totalCount));
    }
}
