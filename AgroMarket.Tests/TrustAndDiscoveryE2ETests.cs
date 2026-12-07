using System.Net;
using System.Net.Http.Json;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Admin;
using AgroMarket.Api.Features.Farmers;
using AgroMarket.Api.Features.Orders;
using AgroMarket.Api.Features.Products;
using AgroMarket.Api.Features.Profiles;
using AgroMarket.Api.Features.Ratings;

namespace AgroMarket.Tests;

public sealed class TrustAndDiscoveryE2ETests : IClassFixture<PostgresWebAppFactory>
{
    private readonly PostgresWebAppFactory _factory;

    public TrustAndDiscoveryE2ETests(PostgresWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AllFiveFeatures_EndToEndFlow_WorksWithoutBreakingCoreFlows()
    {
        using var anon = _factory.CreateClient();

        // 1. Setup Admin, Farmer, and Restaurant
        var adminAuth = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994500000000", "Platform Admin");
        using var adminClient = PostgresWebAppFactory.CreateAuthedClient(_factory, adminAuth.AccessToken);

        var farmerSeed = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994508800001", "Orchard Master", UserRole.Farmer);
        var buyerSeed = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994508800002", "Baku Chef Kitchen", UserRole.Restaurant);

        await PostgresWebAppFactory.VerifyUserAsync(adminClient, farmerSeed.User.Id);
        await PostgresWebAppFactory.VerifyUserAsync(adminClient, buyerSeed.User.Id);

        var farmerAuth = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994508800001");
        var buyerAuth = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994508800002");

        using var farmerClient = PostgresWebAppFactory.CreateAuthedClient(_factory, farmerAuth.AccessToken);
        using var buyerClient = PostgresWebAppFactory.CreateAuthedClient(_factory, buyerAuth.AccessToken);

        // Set farmer profile with approx delivery hours
        var profileResp = await farmerClient.PutAsJsonAsync("/api/profiles/me", new UpsertBusinessProfile.Request(
            FullName: "Orchard Master",
            BusinessName: "Quba Prime Farms",
            Region: "Guba-Khachmaz",
            Address: "Orchard Way 5, Guba",
            ApproxDeliveryHoursMin: 6,
            ApproxDeliveryHoursMax: 12,
            TaxId: "8800000001"), PostgresWebAppFactory.JsonOptions);
        profileResp.EnsureSuccessStatusCode();

        // 2. Auto Stock Control: Create product with stock=20, minOrder=10, autoPause=true
        var createResp = await farmerClient.PostAsJsonAsync("/api/products", new CreateProduct.Request(
            Category: "Tomatoes",
            Title: "Quba Vine Tomato",
            Description: "Fresh harvest",
            AvailableStockKg: 20m,
            MinOrderKg: 10m,
            BasePricePerKg: 1.50m,
            LowStockThresholdKg: 15m,
            AutoPauseWhenOutOfStock: true), PostgresWebAppFactory.JsonOptions);
        createResp.EnsureSuccessStatusCode();
        var product = (await createResp.Content.ReadFromJsonAsync<ProductDto>(PostgresWebAppFactory.JsonOptions))!;

        // Buyer orders 15kg -> remaining 5kg < minOrder 10kg -> auto-paused!
        var checkoutResp = await buyerClient.PostAsJsonAsync("/api/orders/checkout", new Checkout.Request(
            Items: [new Checkout.CartLineInput(product.Id, 15m)],
            DeliveryAddress: "Nizami St 10, Baku",
            FulfillmentType: FulfillmentType.FarmerDelivery), PostgresWebAppFactory.JsonOptions);
        checkoutResp.EnsureSuccessStatusCode();
        var checkout = (await checkoutResp.Content.ReadFromJsonAsync<CheckoutGroupDto>(PostgresWebAppFactory.JsonOptions))!;
        var orderId = checkout.Orders[0].Id;

        var afterOrder = await anon.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", PostgresWebAppFactory.JsonOptions);
        Assert.NotNull(afterOrder);
        Assert.Equal(5m, afterOrder!.AvailableStockKg);
        Assert.False(afterOrder.IsActive);
        Assert.True(afterOrder.IsAutoPaused);
        Assert.Equal(StockStatus.AutoPaused, afterOrder.StockStatus);

        // Verify stock movements recorded
        var movements = await farmerClient.GetFromJsonAsync<PagedResult<StockMovementDto>>(
            $"/api/products/{product.Id}/stock-movements",
            PostgresWebAppFactory.JsonOptions);
        Assert.NotNull(movements);
        Assert.Contains(movements!.Items, m => m.MovementType == StockMovementType.CheckoutReserve);
        Assert.Contains(movements.Items, m => m.MovementType == StockMovementType.AutoPause);

        // Farmer restocks to 50kg -> auto-reactivates!
        var restockResp = await farmerClient.PatchAsJsonAsync($"/api/products/{product.Id}", new UpdateProduct.Request(
            AvailableStockKg: 50m), PostgresWebAppFactory.JsonOptions);
        restockResp.EnsureSuccessStatusCode();
        var restocked = (await restockResp.Content.ReadFromJsonAsync<ProductDto>(PostgresWebAppFactory.JsonOptions))!;
        Assert.True(restocked.IsActive);
        Assert.False(restocked.IsAutoPaused);

        // 3. Complete delivery & submit multi-criteria Farmer Rating
        var acceptResp = await farmerClient.PatchAsJsonAsync($"/api/orders/{orderId}/respond", new FarmerRespond.Request(true), PostgresWebAppFactory.JsonOptions);
        acceptResp.EnsureSuccessStatusCode();

        var reconcileResp = await farmerClient.PatchAsJsonAsync($"/api/orders/{orderId}/reconcile", new ReconcileDelivery.Request(
            [new ReconcileDelivery.ItemReconciliationInput(checkout.Orders[0].Items[0].Id, 15m, 0m)]), PostgresWebAppFactory.JsonOptions);
        reconcileResp.EnsureSuccessStatusCode();

        var rateResp = await buyerClient.PostAsJsonAsync($"/api/orders/{orderId}/rating", new SubmitRating.Request(
            QualityRating: 5,
            AccuracyRating: 5,
            PackagingRating: 4,
            DeliveryRating: 5,
            CommunicationRating: 5,
            ValueRating: 5,
            Comment: "Crisp tomatoes and punctual delivery!"), PostgresWebAppFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Created, rateResp.StatusCode);
        var review = (await rateResp.Content.ReadFromJsonAsync<FarmerReviewDto>(PostgresWebAppFactory.JsonOptions))!;
        Assert.Equal(4.83m, review.OverallRating);

        // Duplicate rating blocked
        var dupRateResp = await buyerClient.PostAsJsonAsync($"/api/orders/{orderId}/rating", new SubmitRating.Request(
            5, 5, 5, 5, 5, 5), PostgresWebAppFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, dupRateResp.StatusCode);

        // Farmer posts public reply
        var replyResp = await farmerClient.PostAsJsonAsync($"/api/ratings/{review.Id}/reply", new ReplyToRating.Request("Thank you!"), PostgresWebAppFactory.JsonOptions);
        replyResp.EnsureSuccessStatusCode();

        // 4. Highlight farmer & verify Advanced Filtering + Farmers Directory
        var hlResp = await adminClient.PatchAsJsonAsync(
            $"/api/admin/farmers/{farmerSeed.User.Id}/highlight",
            new AdminTrustAndHighlight.HighlightFarmerRequest(true, "Editor's Choice", 100),
            PostgresWebAppFactory.JsonOptions);
        hlResp.EnsureSuccessStatusCode();

        var highlightedList = await anon.GetFromJsonAsync<IReadOnlyList<HighlightedFarmerDto>>(
            "/api/farmers/highlighted",
            PostgresWebAppFactory.JsonOptions);
        Assert.NotNull(highlightedList);
        Assert.Contains(highlightedList!, h => h.Farmer.Id == farmerSeed.User.Id);

        var filteredProducts = await anon.GetFromJsonAsync<PagedResult<ProductDto>>(
            "/api/products?minRating=4.5&maxDeliveryHours=12&highlightedOnly=true&inStockOnly=true&sortBy=rating_desc",
            PostgresWebAppFactory.JsonOptions);
        Assert.NotNull(filteredProducts);
        Assert.Contains(filteredProducts!.Items, p => p.Id == product.Id);

        var filteredFarmers = await anon.GetFromJsonAsync<PagedResult<FarmerDirectoryItemDto>>(
            "/api/farmers?minRating=4.5&maxDeliveryHours=12&highlightedOnly=true",
            PostgresWebAppFactory.JsonOptions);
        Assert.NotNull(filteredFarmers);
        Assert.Contains(filteredFarmers!.Items, f => f.Id == farmerSeed.User.Id);

        // 5. Anti-Fraud: Suspend buyer and confirm checkout is blocked with 403
        var suspendResp = await adminClient.PatchAsJsonAsync(
            $"/api/admin/users/{buyerSeed.User.Id}/suspend",
            new AdminTrustAndHighlight.SuspendUserRequest(true, "Suspicious activity test"),
            PostgresWebAppFactory.JsonOptions);
        suspendResp.EnsureSuccessStatusCode();

        var blockedCheckout = await buyerClient.PostAsJsonAsync("/api/orders/checkout", new Checkout.Request(
            Items: [new Checkout.CartLineInput(product.Id, 10m)],
            DeliveryAddress: "Nizami St 10, Baku"), PostgresWebAppFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, blockedCheckout.StatusCode);
    }
}
