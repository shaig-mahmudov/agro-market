using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Admin;

public static class AdminDashboard
{
    public sealed record AdminOverviewDto(
        int TotalUsers,
        int VerifiedUsers,
        int PendingUsers,
        int SuspendedUsers,
        int FarmersCount,
        int RestaurantsCount,
        int DriversCount,
        int ActiveProductsCount,
        int LowStockProductsCount,
        int AutoPausedProductsCount,
        int HighlightedProductsCount,
        int TotalOrdersCount,
        int PendingOrdersCount,
        int ConfirmedOrdersCount,
        int InTransitOrdersCount,
        int PendingApprovalOrdersCount,
        int DeliveredOrdersCount,
        int DisputedOrdersCount,
        int CancelledOrdersCount,
        decimal TotalGmvUsd,
        decimal TotalPlatformFeesUsd,
        decimal PaidAmountUsd,
        decimal UnpaidAmountUsd,
        int ActiveDeliveryRunsCount,
        int OpenFraudAlertsCount,
        int FlaggedReviewsCount,
        int OpenBuyerRequestsCount);

    public static async Task<Ok<AdminOverviewDto>> HandleGetOverview(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var now = DateTimeOffset.UtcNow;

        var users = await db.Users
            .AsNoTracking()
            .Select(u => new { u.Role, u.IsVerified, u.IsSuspended })
            .ToListAsync(cancellationToken);

        var products = await db.Products
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .Select(p => new
            {
                p.IsActive,
                p.IsAutoPaused,
                p.AvailableStockKg,
                p.MinOrderKg,
                p.LowStockThresholdKg,
                p.IsHighlighted
            })
            .ToListAsync(cancellationToken);

        var orders = await db.Orders
            .AsNoTracking()
            .Select(o => new
            {
                o.Status,
                o.PaymentStatus,
                o.FinalTotalAmount,
                o.PlatformFeeAmount
            })
            .ToListAsync(cancellationToken);

        var activeRunsCount = await db.DeliveryRuns
            .AsNoTracking()
            .CountAsync(r => r.Status != DeliveryRunStatus.Completed, cancellationToken);

        var openAlertsCount = await db.FraudAlerts
            .AsNoTracking()
            .CountAsync(a => a.Status == FraudAlertStatus.Open || a.Status == FraudAlertStatus.Investigating, cancellationToken);

        var flaggedReviewsCount = await db.FarmerReviews
            .AsNoTracking()
            .CountAsync(r => r.ModerationStatus == ReviewModerationStatus.Flagged, cancellationToken);

        var openBuyerRequestsCount = await db.BuyerRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == BuyerRequestStatus.Open && r.NeededByDate >= today, cancellationToken);

        var highlightedProductsCount = await db.Products
            .AsNoTracking()
            .CountAsync(p => !p.IsDeleted && p.IsActive && (
                p.IsHighlighted ||
                (p.Farmer.BusinessProfile != null &&
                 p.Farmer.BusinessProfile.IsHighlighted &&
                 (p.Farmer.BusinessProfile.HighlightedUntil == null || p.Farmer.BusinessProfile.HighlightedUntil > now))),
                cancellationToken);

        var nonCancelledOrders = orders.Where(o => o.Status != OrderStatus.Cancelled).ToList();

        return TypedResults.Ok(new AdminOverviewDto(
            TotalUsers: users.Count,
            VerifiedUsers: users.Count(u => u.IsVerified),
            PendingUsers: users.Count(u => !u.IsVerified),
            SuspendedUsers: users.Count(u => u.IsSuspended),
            FarmersCount: users.Count(u => u.Role == UserRole.Farmer),
            RestaurantsCount: users.Count(u => u.Role == UserRole.Restaurant),
            DriversCount: users.Count(u => u.Role == UserRole.Driver),
            ActiveProductsCount: products.Count(p => p.IsActive),
            LowStockProductsCount: products.Count(p =>
                p.AvailableStockKg >= p.MinOrderKg &&
                p.LowStockThresholdKg.HasValue &&
                p.AvailableStockKg <= p.LowStockThresholdKg.Value),
            AutoPausedProductsCount: products.Count(p => p.IsAutoPaused),
            HighlightedProductsCount: highlightedProductsCount,
            TotalOrdersCount: orders.Count,
            PendingOrdersCount: orders.Count(o => o.Status == OrderStatus.Pending),
            ConfirmedOrdersCount: orders.Count(o => o.Status == OrderStatus.Confirmed),
            InTransitOrdersCount: orders.Count(o => o.Status is OrderStatus.PickedUp or OrderStatus.InTransit),
            PendingApprovalOrdersCount: orders.Count(o => o.Status == OrderStatus.DeliveredPendingApproval),
            DeliveredOrdersCount: orders.Count(o => o.Status == OrderStatus.Delivered),
            DisputedOrdersCount: orders.Count(o => o.Status == OrderStatus.Disputed),
            CancelledOrdersCount: orders.Count(o => o.Status == OrderStatus.Cancelled),
            TotalGmvUsd: decimal.Round(nonCancelledOrders.Sum(o => o.FinalTotalAmount), 2),
            TotalPlatformFeesUsd: decimal.Round(nonCancelledOrders.Sum(o => o.PlatformFeeAmount), 2),
            PaidAmountUsd: decimal.Round(nonCancelledOrders.Where(o => o.PaymentStatus == PaymentStatus.Paid).Sum(o => o.FinalTotalAmount), 2),
            UnpaidAmountUsd: decimal.Round(nonCancelledOrders.Where(o => o.PaymentStatus != PaymentStatus.Paid).Sum(o => o.FinalTotalAmount), 2),
            ActiveDeliveryRunsCount: activeRunsCount,
            OpenFraudAlertsCount: openAlertsCount,
            FlaggedReviewsCount: flaggedReviewsCount,
            OpenBuyerRequestsCount: openBuyerRequestsCount));
    }
}
