using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Infrastructure.Notifications;

namespace AgroMarket.Api.Features.Products;

public sealed record StockAlertInfo(
    Guid FarmerId,
    long? TelegramChatId,
    string ProductTitle,
    decimal AvailableStockKg,
    decimal MinOrderKg,
    bool WasAutoPaused);

public static class StockControlService
{
    public static decimal GetEffectiveLowStockThreshold(Product product)
        => product.LowStockThresholdKg ?? decimal.Round(product.MinOrderKg * 2m, 2);

    public static StockStatus ComputeStockStatus(Product product)
    {
        if (product.IsAutoPaused)
        {
            return StockStatus.AutoPaused;
        }

        if (product.AvailableStockKg < product.MinOrderKg)
        {
            return StockStatus.OutOfStock;
        }

        if (product.AvailableStockKg <= GetEffectiveLowStockThreshold(product))
        {
            return StockStatus.LowStock;
        }

        return StockStatus.InStock;
    }

    public static StockAlertInfo? ApplyStockChange(
        AppDbContext db,
        Product product,
        decimal targetStockKg,
        StockMovementType movementType,
        Guid? orderId,
        Guid? actorUserId,
        string? reason,
        DateTimeOffset now)
    {
        var before = product.AvailableStockKg;
        var after = Math.Max(0m, decimal.Round(targetStockKg, 2));
        var delta = decimal.Round(after - before, 2);

        product.AvailableStockKg = after;
        product.UpdatedAt = now;

        if (delta != 0m || movementType is StockMovementType.ScheduledRestock)
        {
            db.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                OrderId = orderId,
                ActorUserId = actorUserId,
                MovementType = movementType,
                DeltaKg = delta,
                BalanceBeforeKg = before,
                BalanceAfterKg = after,
                Reason = reason,
                CreatedAt = now
            });
        }

        // Auto-pause if stock drops below MinOrderKg
        if (product.AutoPauseWhenOutOfStock && product.IsActive && after < product.MinOrderKg)
        {
            product.IsActive = false;
            product.IsAutoPaused = true;
            db.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                OrderId = orderId,
                ActorUserId = actorUserId,
                MovementType = StockMovementType.AutoPause,
                DeltaKg = 0m,
                BalanceBeforeKg = after,
                BalanceAfterKg = after,
                Reason = $"Auto-paused because available stock ({after:F2} kg) fell below minimum order ({product.MinOrderKg:F2} kg).",
                CreatedAt = now
            });
        }
        // Auto-reactivate if stock recovered above MinOrderKg and it was auto-paused
        else if (product.IsAutoPaused && !product.IsActive && after >= product.MinOrderKg)
        {
            product.IsActive = true;
            product.IsAutoPaused = false;
            db.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                OrderId = orderId,
                ActorUserId = actorUserId,
                MovementType = StockMovementType.AutoReactivate,
                DeltaKg = 0m,
                BalanceBeforeKg = after,
                BalanceAfterKg = after,
                Reason = $"Auto-reactivated after stock recovered to {after:F2} kg.",
                CreatedAt = now
            });
        }

        // Check low-stock threshold alert (throttled to once every 6 hours per product)
        var threshold = GetEffectiveLowStockThreshold(product);
        if (after <= threshold &&
            (product.LastLowStockAlertAt is null || now - product.LastLowStockAlertAt.Value >= TimeSpan.FromHours(6)))
        {
            product.LastLowStockAlertAt = now;
            return new StockAlertInfo(
                product.FarmerId,
                product.Farmer?.TelegramChatId,
                product.Title,
                after,
                product.MinOrderKg,
                product.IsAutoPaused);
        }

        return null;
    }

    public static async Task NotifyLowStockAlertsAsync(
        ITelegramNotifier? telegramNotifier,
        IEnumerable<StockAlertInfo> alerts,
        CancellationToken cancellationToken)
    {
        if (telegramNotifier is null)
        {
            return;
        }

        foreach (var alert in alerts)
        {
            if (alert.TelegramChatId is not { } chatId)
            {
                continue;
            }

            var message = alert.WasAutoPaused
                ? $"[Auto Stock Control] '{alert.ProductTitle}' dropped to {alert.AvailableStockKg:F2} kg (< min order {alert.MinOrderKg:F2} kg) and was automatically paused. Restock in Farmer Hub to resume."
                : $"[Low Stock Alert] '{alert.ProductTitle}' is running low: {alert.AvailableStockKg:F2} kg remaining.";

            await telegramNotifier.SendTextAsync(chatId, message, cancellationToken);
        }
    }
}
