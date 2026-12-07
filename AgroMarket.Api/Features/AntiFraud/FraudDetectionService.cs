using System.Text.Json;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AgroMarket.Api.Features.AntiFraud;

public sealed record FraudBlockDecision(bool IsBlocked, string? Title = null, string? Detail = null, int StatusCode = 403);

public interface IFraudDetectionService
{
    Task<FraudBlockDecision> ValidateCheckoutAsync(
        AppDbContext db,
        User restaurant,
        IReadOnlyCollection<User> farmers,
        decimal estimatedTotal,
        string? ipAddress,
        CancellationToken cancellationToken);

    Task EvaluatePostCheckoutAsync(
        AppDbContext db,
        Guid restaurantId,
        Guid checkoutGroupId,
        decimal estimatedTotal,
        CancellationToken cancellationToken);

    Task EvaluateOtpSendAsync(
        AppDbContext db,
        string normalizedPhone,
        string? ipAddress,
        CancellationToken cancellationToken);

    Task EvaluateOtpLockoutAsync(
        AppDbContext db,
        string normalizedPhone,
        string? ipAddress,
        CancellationToken cancellationToken);

    Task EvaluateProfileTaxIdAsync(
        AppDbContext db,
        Guid userId,
        string? taxId,
        CancellationToken cancellationToken);

    Task EvaluateDisputeAsync(
        AppDbContext db,
        Order order,
        CancellationToken cancellationToken);

    Task EvaluateReconciliationAsync(
        AppDbContext db,
        Order order,
        bool hadExcessiveVariance,
        CancellationToken cancellationToken);

    Task EvaluateFarmerRejectionAsync(
        AppDbContext db,
        Guid farmerId,
        Guid orderId,
        CancellationToken cancellationToken);

    Task<(bool ShouldFlagReview, string? Reason)> EvaluateReviewAsync(
        AppDbContext db,
        Order order,
        FarmerReview review,
        string? ipAddress,
        CancellationToken cancellationToken);

    Task EvaluateProductPriceAsync(
        AppDbContext db,
        Product product,
        CancellationToken cancellationToken);

    void RecordAudit(
        AppDbContext db,
        Guid? actorUserId,
        string action,
        string targetType,
        string? targetId,
        string? ipAddress,
        object? details = null);
}

public sealed class FraudDetectionService(
    IOptions<AntiFraudOptions> options) : IFraudDetectionService
{
    private readonly AntiFraudOptions _opts = options.Value;

    public async Task<FraudBlockDecision> ValidateCheckoutAsync(
        AppDbContext db,
        User restaurant,
        IReadOnlyCollection<User> farmers,
        decimal estimatedTotal,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        if (restaurant.IsSuspended)
        {
            return new FraudBlockDecision(
                true,
                "Account suspended",
                "Your account is currently suspended and cannot place orders.",
                StatusCodes.Status403Forbidden);
        }

        // 1. Self-dealing check (same user, same TaxId, or same TelegramChatId)
        var buyerTaxId = restaurant.BusinessProfile?.TaxId?.Trim();
        foreach (var farmer in farmers)
        {
            if (farmer.IsSuspended)
            {
                return new FraudBlockDecision(
                    true,
                    "Seller unavailable",
                    "One or more selected farms are currently unavailable for ordering.",
                    StatusCodes.Status400BadRequest);
            }

            var sameUser = farmer.Id == restaurant.Id;
            var sameTaxId = !string.IsNullOrWhiteSpace(buyerTaxId)
                && !string.IsNullOrWhiteSpace(farmer.BusinessProfile?.TaxId)
                && string.Equals(buyerTaxId, farmer.BusinessProfile.TaxId.Trim(), StringComparison.OrdinalIgnoreCase);
            var sameTelegram = restaurant.TelegramChatId.HasValue
                && farmer.TelegramChatId.HasValue
                && restaurant.TelegramChatId.Value == farmer.TelegramChatId.Value;

            if (sameUser || sameTaxId || sameTelegram)
            {
                AddAlert(
                    db,
                    ruleCode: "SELF_DEALING_SIGNAL",
                    category: FraudAlertCategory.Order,
                    severity: FraudAlertSeverity.High,
                    subjectUserId: restaurant.Id,
                    summary: $"Blocked potential self-dealing checkout between buyer {restaurant.PhoneNumber} and farm {farmer.PhoneNumber}.",
                    metadata: new { restaurant.Id, farmerId = farmer.Id, sameUser, sameTaxId, sameTelegram, ipAddress });
                await db.SaveChangesAsync(cancellationToken);

                return new FraudBlockDecision(
                    true,
                    "Order blocked by anti-fraud policy",
                    "Self-ordering between linked buyer and farmer accounts is not permitted.",
                    StatusCodes.Status403Forbidden);
            }
        }

        // 2. Pending order inventory-hoarding guard
        var now = DateTimeOffset.UtcNow;
        var activePendingCount = await db.Orders
            .AsNoTracking()
            .CountAsync(
                o => o.RestaurantId == restaurant.Id
                     && o.Status == OrderStatus.Pending
                     && o.ExpiresAt > now,
                cancellationToken);

        if (activePendingCount >= _opts.MaxConcurrentPendingOrdersPerBuyer)
        {
            AddAlert(
                db,
                ruleCode: "INVENTORY_HOARDING_LIMIT",
                category: FraudAlertCategory.Inventory,
                severity: FraudAlertSeverity.Medium,
                subjectUserId: restaurant.Id,
                summary: $"Buyer {restaurant.PhoneNumber} hit concurrent pending order limit ({activePendingCount}/{_opts.MaxConcurrentPendingOrdersPerBuyer}).",
                metadata: new { activePendingCount, limit = _opts.MaxConcurrentPendingOrdersPerBuyer, ipAddress });
            await db.SaveChangesAsync(cancellationToken);

            return new FraudBlockDecision(
                true,
                "Too many pending orders",
                $"You already have {activePendingCount} unconfirmed pending orders. Wait for farmer confirmation before placing more orders.",
                StatusCodes.Status429TooManyRequests);
        }

        return new FraudBlockDecision(false);
    }

    public async Task EvaluatePostCheckoutAsync(
        AppDbContext db,
        Guid restaurantId,
        Guid checkoutGroupId,
        decimal estimatedTotal,
        CancellationToken cancellationToken)
    {
        var previousTotals = await db.CheckoutGroups
            .AsNoTracking()
            .Where(cg => cg.RestaurantId == restaurantId && cg.Id != checkoutGroupId)
            .Select(cg => cg.Orders.Sum(o => o.EstimatedTotalAmount))
            .OrderByDescending(x => x)
            .Take(20)
            .ToListAsync(cancellationToken);

        if (previousTotals.Count == 0 && estimatedTotal >= _opts.FirstOrderValueAlertThreshold)
        {
            AddAlert(
                db,
                ruleCode: "ABNORMAL_FIRST_ORDER_VALUE",
                category: FraudAlertCategory.Order,
                severity: FraudAlertSeverity.Medium,
                subjectUserId: restaurantId,
                summary: $"High-value first checkout (${estimatedTotal:F2}) exceeded threshold (${_opts.FirstOrderValueAlertThreshold:F2}).",
                metadata: new { checkoutGroupId, estimatedTotal, threshold = _opts.FirstOrderValueAlertThreshold });
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (previousTotals.Count >= 3)
        {
            var avg = previousTotals.Average();
            if (avg > 0m && estimatedTotal >= avg * _opts.AbnormalOrderMultiplier)
            {
                AddAlert(
                    db,
                    ruleCode: "ABNORMAL_ORDER_VALUE",
                    category: FraudAlertCategory.Order,
                    severity: FraudAlertSeverity.Medium,
                    subjectUserId: restaurantId,
                    summary: $"Checkout value (${estimatedTotal:F2}) is {estimatedTotal / avg:F1}x higher than buyer average (${avg:F2}).",
                    metadata: new { checkoutGroupId, estimatedTotal, historicalAverage = avg });
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }

    public async Task EvaluateOtpSendAsync(
        AppDbContext db,
        string normalizedPhone,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            return;
        }

        var since = DateTimeOffset.UtcNow.AddHours(-1);
        var distinctPhones = await db.OtpChallenges
            .AsNoTracking()
            .Where(c => c.RequestIpAddress == ipAddress && c.CreatedAt >= since)
            .Select(c => c.PhoneNumber)
            .Distinct()
            .CountAsync(cancellationToken);

        if (distinctPhones >= _opts.OtpDistinctPhonesPerIpPerHour)
        {
            var alreadyOpen = await db.FraudAlerts
                .AsNoTracking()
                .AnyAsync(a => a.RuleCode == "OTP_IP_VELOCITY"
                               && a.Status == FraudAlertStatus.Open
                               && a.CreatedAt >= since
                               && a.Summary.Contains(ipAddress), cancellationToken);
            if (!alreadyOpen)
            {
                AddAlert(
                    db,
                    ruleCode: "OTP_IP_VELOCITY",
                    category: FraudAlertCategory.Auth,
                    severity: FraudAlertSeverity.High,
                    subjectUserId: null,
                    summary: $"IP {ipAddress} requested OTPs for {distinctPhones} distinct phone numbers in the last hour.",
                    metadata: new { ipAddress, distinctPhones, latestPhone = normalizedPhone });
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }

    public async Task EvaluateOtpLockoutAsync(
        AppDbContext db,
        string normalizedPhone,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.PhoneNumber == normalizedPhone, cancellationToken);

        AddAlert(
            db,
            ruleCode: "OTP_BRUTE_FORCE",
            category: FraudAlertCategory.Auth,
            severity: FraudAlertSeverity.Medium,
            subjectUserId: user?.Id,
            summary: $"OTP challenge locked after repeated invalid verification attempts for {normalizedPhone}.",
            metadata: new { phoneNumber = normalizedPhone, ipAddress });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task EvaluateProfileTaxIdAsync(
        AppDbContext db,
        Guid userId,
        string? taxId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(taxId))
        {
            return;
        }

        var normalized = taxId.Trim();
        var duplicateUsers = await db.BusinessProfiles
            .AsNoTracking()
            .Where(bp => bp.UserId != userId && bp.TaxId != null && bp.TaxId == normalized)
            .Select(bp => bp.UserId)
            .ToListAsync(cancellationToken);

        if (duplicateUsers.Count > 0)
        {
            AddAlert(
                db,
                ruleCode: "DUPLICATE_TAX_ID",
                category: FraudAlertCategory.Profile,
                severity: FraudAlertSeverity.High,
                subjectUserId: userId,
                summary: $"Tax ID '{normalized}' is already registered on {duplicateUsers.Count} other account(s).",
                metadata: new { taxId = normalized, matchingUserIds = duplicateUsers });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task EvaluateDisputeAsync(
        AppDbContext db,
        Order order,
        CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.UtcNow.AddDays(-30);
        var disputeCount = await db.Orders
            .AsNoTracking()
            .CountAsync(
                o => o.RestaurantId == order.RestaurantId
                     && o.Status == OrderStatus.Disputed
                     && o.CreatedAt >= since,
                cancellationToken);

        if (disputeCount >= _opts.DisputesIn30DaysThreshold)
        {
            AddAlert(
                db,
                ruleCode: "HIGH_DISPUTE_RATE",
                category: FraudAlertCategory.Delivery,
                severity: FraudAlertSeverity.Medium,
                subjectUserId: order.RestaurantId,
                relatedOrderId: order.Id,
                summary: $"Buyer has {disputeCount} disputed orders in the last 30 days.",
                metadata: new { order.RestaurantId, disputeCount, orderId = order.Id });
            await AdjustTrustScoreAsync(db, order.RestaurantId, -5, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task EvaluateReconciliationAsync(
        AppDbContext db,
        Order order,
        bool hadExcessiveVariance,
        CancellationToken cancellationToken)
    {
        if (!hadExcessiveVariance)
        {
            return;
        }

        var since = DateTimeOffset.UtcNow.AddDays(-30);
        var flaggedCount = await db.Orders
            .AsNoTracking()
            .CountAsync(
                o => o.FarmerId == order.FarmerId
                     && o.CreatedAt >= since
                     && (o.Status == OrderStatus.DeliveredPendingApproval || o.Status == OrderStatus.Disputed),
                cancellationToken);

        if (flaggedCount >= _opts.HighVarianceOrdersIn30DaysThreshold)
        {
            AddAlert(
                db,
                ruleCode: "HIGH_VARIANCE_RATE",
                category: FraudAlertCategory.Delivery,
                severity: FraudAlertSeverity.Medium,
                subjectUserId: order.FarmerId,
                relatedOrderId: order.Id,
                summary: $"Farmer has {flaggedCount} high-variance or rejected deliveries in the last 30 days.",
                metadata: new { order.FarmerId, flaggedCount, orderId = order.Id });
            await AdjustTrustScoreAsync(db, order.FarmerId, -5, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task EvaluateFarmerRejectionAsync(
        AppDbContext db,
        Guid farmerId,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.UtcNow.AddDays(-14);
        var cancelledCount = await db.Orders
            .AsNoTracking()
            .CountAsync(
                o => o.FarmerId == farmerId
                     && o.Status == OrderStatus.Cancelled
                     && o.CancelledAt >= since,
                cancellationToken);

        if (cancelledCount >= _opts.FarmerRejectionsIn14DaysThreshold)
        {
            AddAlert(
                db,
                ruleCode: "REPEATED_ORDER_REJECTIONS",
                category: FraudAlertCategory.Order,
                severity: FraudAlertSeverity.Low,
                subjectUserId: farmerId,
                relatedOrderId: orderId,
                summary: $"Farmer had {cancelledCount} rejected or expired orders in the last 14 days.",
                metadata: new { farmerId, cancelledCount, orderId });
            await AdjustTrustScoreAsync(db, farmerId, -3, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<(bool ShouldFlagReview, string? Reason)> EvaluateReviewAsync(
        AppDbContext db,
        Order order,
        FarmerReview review,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var reasons = new List<string>();

        // 1. Check collusion signals (same TaxId, TelegramChatId, or exact address)
        var buyerProfile = order.Restaurant?.BusinessProfile;
        var farmerProfile = order.Farmer?.BusinessProfile;
        if (!string.IsNullOrWhiteSpace(buyerProfile?.TaxId)
            && !string.IsNullOrWhiteSpace(farmerProfile?.TaxId)
            && string.Equals(buyerProfile.TaxId.Trim(), farmerProfile.TaxId.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add("Buyer and farmer share the same Tax ID.");
        }

        if (!string.IsNullOrWhiteSpace(buyerProfile?.Address)
            && !string.IsNullOrWhiteSpace(farmerProfile?.Address)
            && string.Equals(buyerProfile.Address.Trim(), farmerProfile.Address.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add("Buyer and farmer share the same business address.");
        }

        // 2. Review burst targeting the same farmer
        var windowStart = DateTimeOffset.UtcNow.AddMinutes(-_opts.ReviewBurstWindowMinutes);
        var recentForFarmer = await db.FarmerReviews
            .AsNoTracking()
            .CountAsync(r => r.FarmerId == order.FarmerId && r.CreatedAt >= windowStart, cancellationToken);

        if (recentForFarmer + 1 >= _opts.ReviewBurstCount)
        {
            reasons.Add($"Review burst detected ({recentForFarmer + 1} reviews within {_opts.ReviewBurstWindowMinutes} minutes).");
        }

        // 3. Same IP submitting multiple reviews quickly
        if (!string.IsNullOrWhiteSpace(ipAddress))
        {
            var recentFromIp = await db.FarmerReviews
                .AsNoTracking()
                .CountAsync(r => r.ReviewerIpAddress == ipAddress && r.CreatedAt >= DateTimeOffset.UtcNow.AddHours(-1), cancellationToken);
            if (recentFromIp + 1 >= _opts.ReviewBurstCount)
            {
                reasons.Add($"High review velocity from IP {ipAddress}.");
            }
        }

        if (reasons.Count == 0)
        {
            return (false, null);
        }

        var combinedReason = string.Join(" ", reasons);
        AddAlert(
            db,
            ruleCode: "SUSPICIOUS_REVIEW_PATTERN",
            category: FraudAlertCategory.Review,
            severity: FraudAlertSeverity.Medium,
            subjectUserId: review.RestaurantId,
            relatedOrderId: order.Id,
            relatedReviewId: review.Id,
            summary: $"Review held for moderation: {combinedReason}",
            metadata: new { reviewId = review.Id, farmerId = review.FarmerId, restaurantId = review.RestaurantId, ipAddress, reasons });

        return (true, combinedReason);
    }

    public async Task EvaluateProductPriceAsync(
        AppDbContext db,
        Product product,
        CancellationToken cancellationToken)
    {
        var peerPrices = await db.Products
            .AsNoTracking()
            .NotDeleted()
            .Where(p => p.Id != product.Id && p.IsActive && EF.Functions.ILike(p.Category, product.Category))
            .Select(p => p.BasePricePerKg)
            .OrderBy(p => p)
            .ToListAsync(cancellationToken);

        if (peerPrices.Count < 3)
        {
            return;
        }

        var median = peerPrices[peerPrices.Count / 2];
        if (median <= 0m)
        {
            return;
        }

        var ratio = product.BasePricePerKg / median;
        if (ratio < _opts.PriceAnomalyLowRatio || ratio > _opts.PriceAnomalyHighRatio)
        {
            AddAlert(
                db,
                ruleCode: "PRICE_ANOMALY",
                category: FraudAlertCategory.Inventory,
                severity: FraudAlertSeverity.Low,
                subjectUserId: product.FarmerId,
                relatedProductId: product.Id,
                summary: $"Product '{product.Title}' price (${product.BasePricePerKg:F2}/kg) deviates sharply from '{product.Category}' median (${median:F2}/kg).",
                metadata: new { product.Id, product.Category, product.BasePricePerKg, categoryMedian = median, ratio });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public void RecordAudit(
        AppDbContext db,
        Guid? actorUserId,
        string action,
        string targetType,
        string? targetId,
        string? ipAddress,
        object? details = null)
    {
        db.SecurityAuditLogs.Add(new SecurityAuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            IpAddress = ipAddress,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details),
            CreatedAt = DateTimeOffset.UtcNow
        });
    }

    private static void AddAlert(
        AppDbContext db,
        string ruleCode,
        FraudAlertCategory category,
        FraudAlertSeverity severity,
        Guid? subjectUserId,
        string summary,
        object? metadata = null,
        Guid? relatedOrderId = null,
        Guid? relatedProductId = null,
        Guid? relatedReviewId = null)
    {
        db.FraudAlerts.Add(new FraudAlert
        {
            Id = Guid.NewGuid(),
            RuleCode = ruleCode,
            Category = category,
            Severity = severity,
            SubjectUserId = subjectUserId,
            RelatedOrderId = relatedOrderId,
            RelatedProductId = relatedProductId,
            RelatedReviewId = relatedReviewId,
            Summary = summary.Length > 500 ? summary[..500] : summary,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata),
            Status = FraudAlertStatus.Open,
            CreatedAt = DateTimeOffset.UtcNow
        });
    }

    private static async Task AdjustTrustScoreAsync(
        AppDbContext db,
        Guid userId,
        int delta,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is not null)
        {
            user.TrustScore = Math.Clamp(user.TrustScore + delta, 0, 100);
        }
    }
}
