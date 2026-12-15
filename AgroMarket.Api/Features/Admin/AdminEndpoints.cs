using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace AgroMarket.Api.Features.Admin;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/admin")
            .WithTags("Admin")
            .RequireAuthorization(AuthorizationPolicies.Admin);

        group.MapGet("/users", VerifyUser.HandleListUsers)
            .WithName("AdminListUsers")
            .WithSummary("List marketplace users for onboarding review and verification");

        group.MapGet("/overview", AdminDashboard.HandleGetOverview)
            .WithName("AdminGetOverview")
            .WithSummary("Platform KPI overview across users, catalog, orders, GMV, and trust alerts");

        group.MapPatch("/users/{id:guid}/verify", VerifyUser.HandleVerify)
            .WithValidation<VerifyUser.Request>()
            .WithName("AdminVerifyUser")
            .WithSummary("Approve or update verification status and role for a user");

        group.MapPatch("/orders/{id:guid}/payment", MarkOrderPaid.Handle)
            .WithValidation<MarkOrderPaid.Request>()
            .WithName("AdminMarkOrderPayment")
            .WithSummary("Reconcile COD, Bank Transfer, or Weekly Invoice payment settlement");

        group.MapPatch("/farmers/{id:guid}/highlight", AdminTrustAndHighlight.HandleHighlightFarmer)
            .WithValidation<AdminTrustAndHighlight.HighlightFarmerRequest>()
            .WithName("AdminHighlightFarmer")
            .WithSummary("Highlight or unhighlight a verified farmer with badge, priority, and optional expiry");

        group.MapPatch("/products/{id:guid}/highlight", AdminTrustAndHighlight.HandleHighlightProduct)
            .WithValidation<AdminTrustAndHighlight.HighlightProductRequest>()
            .WithName("AdminHighlightProduct")
            .WithSummary("Highlight or unhighlight a produce listing");

        group.MapPatch("/users/{id:guid}/suspend", AdminTrustAndHighlight.HandleSuspendUser)
            .WithValidation<AdminTrustAndHighlight.SuspendUserRequest>()
            .WithName("AdminSuspendUser")
            .WithSummary("Suspend or unsuspend a user account and revoke active refresh tokens");

        group.MapGet("/fraud-alerts", AdminTrustAndHighlight.HandleListFraudAlerts)
            .WithName("AdminListFraudAlerts")
            .WithSummary("List anti-fraud alerts filtered by status, severity, or category");

        group.MapPatch("/fraud-alerts/{id:guid}", AdminTrustAndHighlight.HandleResolveFraudAlert)
            .WithValidation<AdminTrustAndHighlight.ResolveFraudAlertRequest>()
            .WithName("AdminResolveFraudAlert")
            .WithSummary("Update fraud alert status and record resolution notes");

        group.MapGet("/ratings", AdminTrustAndHighlight.HandleListReviewsForModeration)
            .WithName("AdminListRatings")
            .WithSummary("List buyer reviews for anti-fraud moderation");

        group.MapPatch("/ratings/{id:guid}/moderation", AdminTrustAndHighlight.HandleModerateReview)
            .WithValidation<AdminTrustAndHighlight.ModerateReviewRequest>()
            .WithName("AdminModerateRating")
            .WithSummary("Publish or hide a flagged buyer review and recalculate farmer rating aggregates");

        group.MapGet("/audit-logs", AdminTrustAndHighlight.HandleListAuditLogs)
            .WithName("AdminListAuditLogs")
            .WithSummary("List security and admin action audit logs");

        group.MapPost("/seed", async (
            AppDbContext db,
            IOptions<AuthBootstrapOptions> bootstrapOptions,
            IOptions<SeedOptions> seedOptions,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var result = await DatabaseSeeder.SeedAsync(
                db,
                bootstrapOptions.Value,
                new SeedOptions { Enabled = true, SeedSampleData = seedOptions.Value.SeedSampleData || true },
                loggerFactory.CreateLogger("DatabaseSeeder"),
                cancellationToken);
            return TypedResults.Ok(result);
        })
        .WithName("AdminSeedSampleData")
        .WithSummary("Idempotently seed bootstrap accounts, business profiles, products, orders, and milk-run delivery runs");

        return api;
    }
}
