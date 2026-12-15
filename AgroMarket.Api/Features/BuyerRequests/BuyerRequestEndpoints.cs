using AgroMarket.Api.Common;

namespace AgroMarket.Api.Features.BuyerRequests;

public static class BuyerRequestEndpoints
{
    public static IEndpointRouteBuilder MapBuyerRequestEndpoints(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/buyer-requests")
            .WithTags("BuyerRequests");

        group.MapGet("/", ListBuyerRequests.HandleList)
            .WithName("ListBuyerRequests")
            .WithSummary("Browse open customer demand requests with EN/AZ search and filters");

        group.MapGet("/mine", ListBuyerRequests.HandleListMine)
            .RequireAuthorization()
            .WithName("ListMyBuyerRequests")
            .WithSummary("List buyer requests posted by the signed-in customer with incoming farmer offers");

        group.MapGet("/my-offers", ListBuyerRequests.HandleListMyOffers)
            .RequireAuthorization()
            .WithName("ListMyFarmerOffers")
            .WithSummary("List offers submitted by the signed-in farmer on buyer requests");

        group.MapGet("/{id:guid}", ListBuyerRequests.HandleGetById)
            .WithName("GetBuyerRequestById")
            .WithSummary("Get details for a single buyer request");

        group.MapPost("/", CreateBuyerRequest.Handle)
            .RequireAuthorization()
            .WithValidation<CreateBuyerRequest.Request>()
            .WithName("CreateBuyerRequest")
            .WithSummary("Post a new customer demand request (e.g. X kg of Y product by date)");

        group.MapPatch("/{id:guid}/status", ManageBuyerRequest.HandleUpdateStatus)
            .RequireAuthorization()
            .WithValidation<ManageBuyerRequest.UpdateStatusRequest>()
            .WithName("UpdateBuyerRequestStatus")
            .WithSummary("Update status of a buyer request (Cancel, Fulfilled, Reopen)");

        group.MapDelete("/{id:guid}", ManageBuyerRequest.HandleDelete)
            .RequireAuthorization()
            .WithName("DeleteBuyerRequest")
            .WithSummary("Delete an unfulfilled buyer request");

        group.MapPost("/{id:guid}/offers", SubmitBuyerRequestOffer.HandleSubmitOffer)
            .RequireAuthorization()
            .WithValidation<SubmitBuyerRequestOffer.CreateOfferRequest>()
            .WithName("SubmitBuyerRequestOffer")
            .WithSummary("Submit or update a farmer quote on an open buyer request");

        group.MapPatch("/{id:guid}/offers/{offerId:guid}/respond", SubmitBuyerRequestOffer.HandleRespondOffer)
            .RequireAuthorization()
            .WithName("RespondBuyerRequestOffer")
            .WithSummary("Accept or decline a farmer's offer on a buyer request");

        group.MapPatch("/{id:guid}/offers/{offerId:guid}/withdraw", SubmitBuyerRequestOffer.HandleWithdrawOffer)
            .RequireAuthorization()
            .WithName("WithdrawBuyerRequestOffer")
            .WithSummary("Withdraw a farmer's pending offer");

        group.MapPost("/{id:guid}/convert-to-order", ConvertOfferToOrder.Handle)
            .RequireAuthorization()
            .WithName("ConvertBuyerRequestOfferToOrder")
            .WithSummary("Convert an accepted buyer request offer into a confirmed marketplace order");

        return api;
    }
}
