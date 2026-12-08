using System.Net;
using System.Net.Http.Json;
using AgroMarket.Api.Common;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.BuyerRequests;
using AgroMarket.Api.Features.Products;

namespace AgroMarket.Tests;

public sealed class BuyerRequestsUnitTests
{
    [Fact]
    public void CreateBuyerRequestValidator_RejectsPastDateAndInvalidQuantity()
    {
        var validator = new CreateBuyerRequest.Validator();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

        var invalid = new CreateBuyerRequest.Request(
            BuyerType: BuyerType.Market,
            Category: "Tomatoes",
            ProductName: "Pink Tomatoes",
            QuantityKg: 0m,
            NeededByDate: yesterday,
            Region: "Baku");

        var result = validator.Validate(invalid);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateBuyerRequest.Request.QuantityKg));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateBuyerRequest.Request.NeededByDate));
    }

    [Fact]
    public void BuyerRequestMappings_RespectsPrivacyAndComputesExpirationAndLowestOffer()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var buyerId = Guid.NewGuid();
        var farmerA = Guid.NewGuid();
        var farmerB = Guid.NewGuid();

        var request = new BuyerRequest
        {
            Id = Guid.NewGuid(),
            BuyerId = buyerId,
            BuyerType = BuyerType.Market,
            Category = "Tomatoes",
            ProductName = "Zira Pink Tomatoes",
            QuantityKg = 100m,
            NeededByDate = today.AddDays(2),
            Region = "Baku",
            DeliveryAddress = "Nizami St 10",
            ContactPhone = "+994502220001",
            Status = BuyerRequestStatus.Open,
            Buyer = new User
            {
                Id = buyerId,
                FullName = "Araz Market",
                PhoneNumber = "+994502220001",
                Role = UserRole.Restaurant,
                IsVerified = true
            },
            Offers =
            [
                new BuyerRequestOffer
                {
                    Id = Guid.NewGuid(),
                    FarmerId = farmerA,
                    OfferedPricePerKg = 0.50m,
                    AvailableQuantityKg = 100m,
                    ProposedDeliveryDate = today.AddDays(2),
                    Status = BuyerRequestOfferStatus.Pending,
                    Farmer = new User { Id = farmerA, FullName = "Farmer A", PhoneNumber = "+994501110001", IsVerified = true }
                },
                new BuyerRequestOffer
                {
                    Id = Guid.NewGuid(),
                    FarmerId = farmerB,
                    OfferedPricePerKg = 0.42m,
                    AvailableQuantityKg = 100m,
                    ProposedDeliveryDate = today.AddDays(2),
                    Status = BuyerRequestOfferStatus.Pending,
                    Farmer = new User { Id = farmerB, FullName = "Farmer B", PhoneNumber = "+994501110002", IsVerified = true }
                }
            ]
        };

        // Anonymous viewer: cannot see phone, address, or competing offers, but sees offer count & lowest price
        var anonDto = BuyerRequestMappings.ToDto(request, null, null, today);
        Assert.Null(anonDto.ContactPhone);
        Assert.Null(anonDto.DeliveryAddress);
        Assert.Empty(anonDto.Offers);
        Assert.Equal(2, anonDto.OfferCount);
        Assert.Equal(0.42m, anonDto.LowestOfferPricePerKg);

        // Farmer A viewer: can see buyer contact phone and their own offer, but not Farmer B's offer
        var farmerADto = BuyerRequestMappings.ToDto(request, farmerA, UserRole.Farmer, today);
        Assert.Equal("+994502220001", farmerADto.ContactPhone);
        Assert.NotNull(farmerADto.MyOffer);
        Assert.Equal(0.50m, farmerADto.MyOffer!.OfferedPricePerKg);
        Assert.Empty(farmerADto.Offers);

        // Buyer owner: sees all offers sorted by lowest price first
        var ownerDto = BuyerRequestMappings.ToDto(request, buyerId, UserRole.Restaurant, today);
        Assert.Equal(2, ownerDto.Offers.Count);
        Assert.Equal(0.42m, ownerDto.Offers[0].OfferedPricePerKg);
        Assert.Equal(0.50m, ownerDto.Offers[1].OfferedPricePerKg);

        // Expired status computed when NeededByDate < today
        request.NeededByDate = today.AddDays(-1);
        var expiredDto = BuyerRequestMappings.ToDto(request, null, null, today);
        Assert.Equal(BuyerRequestStatus.Expired, expiredDto.Status);
    }

    [Fact]
    public void SearchHelper_MatchesAzerbaijaniQueriesForBuyerRequests()
    {
        var scorePomidor = ProductSearchHelper.ComputeFuzzyRecordScore(
            "pomidor",
            "Zira Pink Beefsteak Tomatoes",
            "Tomatoes",
            "Baku");
        Assert.True(scorePomidor >= 0.8);

        var scoreTypo = ProductSearchHelper.ComputeFuzzyRecordScore(
            "kartoflr",
            "Khachmaz Agria Roasting Potatoes",
            "Potatoes",
            "Baku");
        Assert.True(scoreTypo >= 0.6);
    }
}

public sealed class BuyerRequestsE2ETests : IClassFixture<PostgresWebAppFactory>
{
    private readonly PostgresWebAppFactory _factory;

    public BuyerRequestsE2ETests(PostgresWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task BuyerRequestBoard_PostOfferAndAcceptFlow_WorksEndToEnd()
    {
        using var anon = _factory.CreateClient();

        var adminAuth = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994500000000", "Platform Admin");
        using var adminClient = PostgresWebAppFactory.CreateAuthedClient(_factory, adminAuth.AccessToken);

        var buyerSeed = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994509900001", "Fresh Mart Buyer", UserRole.Restaurant);
        var farmerSeed = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994509900002", "Shamkir Grower", UserRole.Farmer);
        await PostgresWebAppFactory.VerifyUserAsync(adminClient, farmerSeed.User.Id);

        var farmerAuth = await PostgresWebAppFactory.AuthenticateUserAsync(anon, "+994509900002");
        using var buyerClient = PostgresWebAppFactory.CreateAuthedClient(_factory, buyerSeed.AccessToken);
        using var farmerClient = PostgresWebAppFactory.CreateAuthedClient(_factory, farmerAuth.AccessToken);

        var neededDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);

        // 1. Even a newly registered customer (market/individual) can post a buyer request
        var createResp = await buyerClient.PostAsJsonAsync("/api/buyer-requests", new CreateBuyerRequest.Request(
            BuyerType: BuyerType.Market,
            Category: "Tomatoes",
            ProductName: "Shamkir Greenhouse Tomatoes",
            QuantityKg: 180m,
            NeededByDate: neededDate,
            Region: "Baku",
            DeliveryAddress: "Narimanov Ave 20, Baku",
            TargetMaxPricePerKg: 0.55m,
            FulfillmentType: FulfillmentType.FarmerDelivery,
            IsOrganicPreferred: true,
            Notes: "Need morning delivery in 15kg crates"), PostgresWebAppFactory.JsonOptions);

        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<BuyerRequestDto>(PostgresWebAppFactory.JsonOptions))!;
        Assert.Equal(BuyerType.Market, created.BuyerType);
        Assert.Equal(180m, created.QuantityKg);
        Assert.Equal(BuyerRequestStatus.Open, created.Status);

        // 2. Farmer searches in Azerbaijani ("pomidor") and discovers the request
        var browse = await farmerClient.GetFromJsonAsync<PagedResult<BuyerRequestDto>>(
            "/api/buyer-requests?search=pomidor&buyerType=Market",
            PostgresWebAppFactory.JsonOptions);
        Assert.NotNull(browse);
        Assert.Contains(browse!.Items, r => r.Id == created.Id && r.ContactPhone == "+994509900001");

        // 3. Farmer submits a quick offer
        var offerResp = await farmerClient.PostAsJsonAsync(
            $"/api/buyer-requests/{created.Id}/offers",
            new SubmitBuyerRequestOffer.CreateOfferRequest(
                OfferedPricePerKg: 0.49m,
                AvailableQuantityKg: 180m,
                ProposedDeliveryDate: neededDate,
                Message: "Freshly harvested at dawn, can deliver directly."),
            PostgresWebAppFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Created, offerResp.StatusCode);
        var offer = (await offerResp.Content.ReadFromJsonAsync<BuyerRequestOfferDto>(PostgresWebAppFactory.JsonOptions))!;
        Assert.Equal(BuyerRequestOfferStatus.Pending, offer.Status);

        // 4. Buyer views their requests and accepts the farmer's offer
        var mine = await buyerClient.GetFromJsonAsync<PagedResult<BuyerRequestDto>>(
            "/api/buyer-requests/mine",
            PostgresWebAppFactory.JsonOptions);
        Assert.NotNull(mine);
        var myReq = Assert.Single(mine!.Items, r => r.Id == created.Id);
        Assert.Single(myReq.Offers);

        var acceptResp = await buyerClient.PatchAsJsonAsync(
            $"/api/buyer-requests/{created.Id}/offers/{offer.Id}/respond",
            new SubmitBuyerRequestOffer.RespondOfferRequest(Accept: true),
            PostgresWebAppFactory.JsonOptions);
        acceptResp.EnsureSuccessStatusCode();
        var fulfilled = (await acceptResp.Content.ReadFromJsonAsync<BuyerRequestDto>(PostgresWebAppFactory.JsonOptions))!;
        Assert.Equal(BuyerRequestStatus.Fulfilled, fulfilled.Status);
        Assert.Equal(offer.Id, fulfilled.AcceptedOfferId);
        Assert.Equal(BuyerRequestOfferStatus.Accepted, fulfilled.Offers[0].Status);
    }
}
