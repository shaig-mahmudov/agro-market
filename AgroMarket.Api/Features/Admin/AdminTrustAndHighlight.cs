using System.Security.Claims;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.AntiFraud;
using AgroMarket.Api.Features.Products;
using AgroMarket.Api.Features.Ratings;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Admin;

public static class AdminTrustAndHighlight
{
    public sealed record HighlightFarmerRequest(
        bool IsHighlighted,
        string? HighlightBadge = null,
        int HighlightPriority = 0,
        DateTimeOffset? HighlightedUntil = null);

    public sealed record HighlightProductRequest(
        bool IsHighlighted,
        int HighlightPriority = 0);

    public sealed record SuspendUserRequest(
        bool IsSuspended,
        string? Reason = null,
        int? TrustScore = null);

    public sealed record ResolveFraudAlertRequest(
        FraudAlertStatus Status,
        string? ResolutionNote = null);

    public sealed record ModerateReviewRequest(
        ReviewModerationStatus Status,
        string? ModerationNote = null);

    public sealed record FraudAlertDto(
        Guid Id,
        string RuleCode,
        FraudAlertCategory Category,
        FraudAlertSeverity Severity,
        Guid? SubjectUserId,
        string? SubjectUserName,
        string? SubjectUserPhone,
        Guid? RelatedOrderId,
        Guid? RelatedProductId,
        Guid? RelatedReviewId,
        string Summary,
        string? MetadataJson,
        FraudAlertStatus Status,
        Guid? ResolvedByUserId,
        string? ResolutionNote,
        DateTimeOffset CreatedAt,
        DateTimeOffset? ResolvedAt);

    public sealed record AuditLogDto(
        Guid Id,
        Guid? ActorUserId,
        string Action,
        string TargetType,
        string? TargetId,
        string? IpAddress,
        string? DetailsJson,
        DateTimeOffset CreatedAt);

    public sealed class HighlightFarmerValidator : AbstractValidator<HighlightFarmerRequest>
    {
        public HighlightFarmerValidator()
        {
            RuleFor(x => x.HighlightBadge).MaximumLength(80);
            RuleFor(x => x.HighlightPriority).InclusiveBetween(0, 1000);
        }
    }

    public sealed class HighlightProductValidator : AbstractValidator<HighlightProductRequest>
    {
        public HighlightProductValidator()
        {
            RuleFor(x => x.HighlightPriority).InclusiveBetween(0, 1000);
        }
    }

    public sealed class SuspendUserValidator : AbstractValidator<SuspendUserRequest>
    {
        public SuspendUserValidator()
        {
            RuleFor(x => x.Reason).MaximumLength(400);
            RuleFor(x => x.TrustScore).InclusiveBetween(0, 100).When(x => x.TrustScore.HasValue);
        }
    }

    public sealed class ResolveFraudAlertValidator : AbstractValidator<ResolveFraudAlertRequest>
    {
        public ResolveFraudAlertValidator()
        {
            RuleFor(x => x.Status).IsInEnum();
            RuleFor(x => x.ResolutionNote).MaximumLength(500);
        }
    }

    public sealed class ModerateReviewValidator : AbstractValidator<ModerateReviewRequest>
    {
        public ModerateReviewValidator()
        {
            RuleFor(x => x.Status).IsInEnum();
            RuleFor(x => x.ModerationNote).MaximumLength(500);
        }
    }

    public static async Task<Results<Ok<VerifyUser.AdminUserItem>, ProblemHttpResult>> HandleHighlightFarmer(
        Guid id,
        HighlightFarmerRequest request,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFraudDetectionService fraudService,
        CancellationToken cancellationToken)
    {
        var user = await db.Users
            .Include(u => u.BusinessProfile)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        if (user is null)
        {
            return TypedResults.Problem(title: "User not found", statusCode: StatusCodes.Status404NotFound);
        }

        if (user.Role != UserRole.Farmer)
        {
            return TypedResults.Problem(
                title: "Invalid user role",
                detail: "Only farmer accounts can be highlighted.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (user.BusinessProfile is null)
        {
            user.BusinessProfile = new BusinessProfile
            {
                UserId = user.Id,
                BusinessName = user.FullName,
                Region = "Azerbaijan",
                Address = ""
            };
            db.BusinessProfiles.Add(user.BusinessProfile);
        }

        user.BusinessProfile.IsHighlighted = request.IsHighlighted;
        user.BusinessProfile.HighlightBadge = request.IsHighlighted
            ? (string.IsNullOrWhiteSpace(request.HighlightBadge) ? "Featured Farm" : request.HighlightBadge.Trim())
            : null;
        user.BusinessProfile.HighlightPriority = request.IsHighlighted ? request.HighlightPriority : 0;
        user.BusinessProfile.HighlightedUntil = request.IsHighlighted ? request.HighlightedUntil : null;

        fraudService.RecordAudit(
            db,
            principal.GetUserId(),
            request.IsHighlighted ? "FARMER_HIGHLIGHTED" : "FARMER_UNHIGHLIGHTED",
            "User",
            user.Id.ToString(),
            httpContext.Connection.RemoteIpAddress?.ToString(),
            new { request.IsHighlighted, request.HighlightBadge, request.HighlightPriority, request.HighlightedUntil });

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(VerifyUser.ToAdminUserItem(user));
    }

    public static async Task<Results<Ok<ProductDto>, ProblemHttpResult>> HandleHighlightProduct(
        Guid id,
        HighlightProductRequest request,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFraudDetectionService fraudService,
        CancellationToken cancellationToken)
    {
        var product = await db.Products
            .NotDeleted()
            .Include(p => p.PriceTiers)
            .Include(p => p.Farmer)
                .ThenInclude(f => f.BusinessProfile)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product is null)
        {
            return TypedResults.Problem(title: "Product not found", statusCode: StatusCodes.Status404NotFound);
        }

        product.IsHighlighted = request.IsHighlighted;
        product.HighlightPriority = request.IsHighlighted ? request.HighlightPriority : 0;
        product.UpdatedAt = DateTimeOffset.UtcNow;

        fraudService.RecordAudit(
            db,
            principal.GetUserId(),
            request.IsHighlighted ? "PRODUCT_HIGHLIGHTED" : "PRODUCT_UNHIGHLIGHTED",
            "Product",
            product.Id.ToString(),
            httpContext.Connection.RemoteIpAddress?.ToString(),
            new { request.IsHighlighted, request.HighlightPriority });

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(ProductMappings.ToDto(product, ProductMappings.ToFarmerSummary(product.Farmer)));
    }

    public static async Task<Results<Ok<VerifyUser.AdminUserItem>, ProblemHttpResult>> HandleSuspendUser(
        Guid id,
        SuspendUserRequest request,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFraudDetectionService fraudService,
        CancellationToken cancellationToken)
    {
        var user = await db.Users
            .Include(u => u.BusinessProfile)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        if (user is null)
        {
            return TypedResults.Problem(title: "User not found", statusCode: StatusCodes.Status404NotFound);
        }

        if (user.Role == UserRole.Admin && request.IsSuspended)
        {
            return TypedResults.Problem(
                title: "Cannot suspend admin",
                detail: "Admin accounts cannot be suspended via this endpoint.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var now = DateTimeOffset.UtcNow;
        user.IsSuspended = request.IsSuspended;
        user.SuspendedReason = request.IsSuspended ? request.Reason?.Trim() : null;
        user.SuspendedAt = request.IsSuspended ? now : null;
        if (request.TrustScore.HasValue)
        {
            user.TrustScore = Math.Clamp(request.TrustScore.Value, 0, 100);
        }
        else if (request.IsSuspended)
        {
            user.TrustScore = Math.Min(user.TrustScore, 20);
        }

        if (request.IsSuspended)
        {
            var activeTokens = await db.RefreshTokens
                .Where(rt => rt.UserId == user.Id && rt.RevokedAt == null && rt.ExpiresAt > now)
                .ToListAsync(cancellationToken);
            foreach (var token in activeTokens)
            {
                token.RevokedAt = now;
            }
        }

        fraudService.RecordAudit(
            db,
            principal.GetUserId(),
            request.IsSuspended ? "USER_SUSPENDED" : "USER_UNSUSPENDED",
            "User",
            user.Id.ToString(),
            httpContext.Connection.RemoteIpAddress?.ToString(),
            new { request.IsSuspended, request.Reason, user.TrustScore });

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(VerifyUser.ToAdminUserItem(user));
    }

    public static async Task<Ok<PagedResult<FraudAlertDto>>> HandleListFraudAlerts(
        AppDbContext db,
        FraudAlertStatus? status = null,
        FraudAlertSeverity? severity = null,
        FraudAlertCategory? category = null,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);

        var query = db.FraudAlerts.AsNoTracking();
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (severity.HasValue) query = query.Where(a => a.Severity == severity.Value);
        if (category.HasValue) query = query.Where(a => a.Category == category.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.Status == FraudAlertStatus.Open)
            .ThenByDescending(a => a.Severity)
            .ThenByDescending(a => a.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Include(a => a.SubjectUser)
            .Select(a => new FraudAlertDto(
                a.Id,
                a.RuleCode,
                a.Category,
                a.Severity,
                a.SubjectUserId,
                a.SubjectUser != null ? a.SubjectUser.FullName : null,
                a.SubjectUser != null ? a.SubjectUser.PhoneNumber : null,
                a.RelatedOrderId,
                a.RelatedProductId,
                a.RelatedReviewId,
                a.Summary,
                a.MetadataJson,
                a.Status,
                a.ResolvedByUserId,
                a.ResolutionNote,
                a.CreatedAt,
                a.ResolvedAt))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(PagedResult<FraudAlertDto>.Create(items, normalizedPage, normalizedSize, totalCount));
    }

    public static async Task<Results<Ok<FraudAlertDto>, ProblemHttpResult>> HandleResolveFraudAlert(
        Guid id,
        ResolveFraudAlertRequest request,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFraudDetectionService fraudService,
        CancellationToken cancellationToken)
    {
        var alert = await db.FraudAlerts
            .Include(a => a.SubjectUser)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (alert is null)
        {
            return TypedResults.Problem(title: "Fraud alert not found", statusCode: StatusCodes.Status404NotFound);
        }

        var adminId = principal.GetUserId();
        alert.Status = request.Status;
        alert.ResolutionNote = string.IsNullOrWhiteSpace(request.ResolutionNote) ? null : request.ResolutionNote.Trim();
        if (request.Status is FraudAlertStatus.Resolved or FraudAlertStatus.Dismissed)
        {
            alert.ResolvedByUserId = adminId;
            alert.ResolvedAt = DateTimeOffset.UtcNow;
        }

        fraudService.RecordAudit(
            db,
            adminId,
            "FRAUD_ALERT_UPDATED",
            "FraudAlert",
            alert.Id.ToString(),
            httpContext.Connection.RemoteIpAddress?.ToString(),
            new { request.Status, request.ResolutionNote });

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new FraudAlertDto(
            alert.Id,
            alert.RuleCode,
            alert.Category,
            alert.Severity,
            alert.SubjectUserId,
            alert.SubjectUser?.FullName,
            alert.SubjectUser?.PhoneNumber,
            alert.RelatedOrderId,
            alert.RelatedProductId,
            alert.RelatedReviewId,
            alert.Summary,
            alert.MetadataJson,
            alert.Status,
            alert.ResolvedByUserId,
            alert.ResolutionNote,
            alert.CreatedAt,
            alert.ResolvedAt));
    }

    public static async Task<Ok<PagedResult<FarmerReviewDto>>> HandleListReviewsForModeration(
        AppDbContext db,
        ReviewModerationStatus? status = null,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);

        var query = db.FarmerReviews.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(r => r.ModerationStatus == status.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var reviews = await query
            .OrderByDescending(r => r.ModerationStatus == ReviewModerationStatus.Flagged)
            .ThenByDescending(r => r.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Include(r => r.Restaurant)
                .ThenInclude(u => u.BusinessProfile)
            .ToListAsync(cancellationToken);

        var items = reviews.Select(RatingMappings.ToDto).ToList();
        return TypedResults.Ok(PagedResult<FarmerReviewDto>.Create(items, normalizedPage, normalizedSize, totalCount));
    }

    public static async Task<Results<Ok<FarmerReviewDto>, ProblemHttpResult>> HandleModerateReview(
        Guid id,
        ModerateReviewRequest request,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        AppDbContext db,
        IFraudDetectionService fraudService,
        CancellationToken cancellationToken)
    {
        var review = await db.FarmerReviews
            .Include(r => r.Restaurant)
                .ThenInclude(u => u.BusinessProfile)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (review is null)
        {
            return TypedResults.Problem(title: "Review not found", statusCode: StatusCodes.Status404NotFound);
        }

        review.ModerationStatus = request.Status;
        review.ModerationNote = string.IsNullOrWhiteSpace(request.ModerationNote) ? review.ModerationNote : request.ModerationNote.Trim();
        review.UpdatedAt = DateTimeOffset.UtcNow;

        fraudService.RecordAudit(
            db,
            principal.GetUserId(),
            "REVIEW_MODERATED",
            "FarmerReview",
            review.Id.ToString(),
            httpContext.Connection.RemoteIpAddress?.ToString(),
            new { request.Status, request.ModerationNote });

        await db.SaveChangesAsync(cancellationToken);
        await RatingMappings.RecalculateFarmerAggregatesAsync(db, review.FarmerId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(RatingMappings.ToDto(review));
    }

    public static async Task<Ok<PagedResult<AuditLogDto>>> HandleListAuditLogs(
        AppDbContext db,
        int? page = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedSize) = PaginationDefaults.Normalize(page, pageSize);

        var query = db.SecurityAuditLogs.AsNoTracking();
        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Select(l => new AuditLogDto(
                l.Id,
                l.ActorUserId,
                l.Action,
                l.TargetType,
                l.TargetId,
                l.IpAddress,
                l.DetailsJson,
                l.CreatedAt))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(PagedResult<AuditLogDto>.Create(items, normalizedPage, normalizedSize, totalCount));
    }
}
